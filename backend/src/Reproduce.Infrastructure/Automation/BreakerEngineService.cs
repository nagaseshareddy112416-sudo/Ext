using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Automation;

public interface IBreakerEngineService
{
    IReadOnlyList<CreateTestCaseInput> GetBuiltInEdgeCasePresets(string fieldName = "name", string fieldSelector = "input[name='name']");
    Task<TestRun> ExecuteBreakerRunAsync(Guid organizationId, Guid userId, RunBreakerRequest req, CancellationToken ct = default);
}

public class BreakerEngineService : IBreakerEngineService
{
    private readonly IApplicationDbContext _db;
    private readonly INotificationDispatcher _notifications;
    private readonly ILogger<BreakerEngineService> _logger;

    public BreakerEngineService(IApplicationDbContext db, INotificationDispatcher notifications, ILogger<BreakerEngineService> logger)
    {
        _db = db;
        _notifications = notifications;
        _logger = logger;
    }

    public IReadOnlyList<CreateTestCaseInput> GetBuiltInEdgeCasePresets(string fieldName = "name", string fieldSelector = "input[name='name']") =>
    [
        new("Empty value", "Empty", fieldName, fieldSelector, "", "Reject with 422/400 validation message", BugSeverity.Medium),
        new("Whitespace only", "Whitespace", fieldName, fieldSelector, "     ", "Reject blank whitespace input", BugSeverity.Low),
        new("Leading & trailing spaces", "Trimming", fieldName, fieldSelector, "  Alex Mercer  ", "Trim whitespace cleanly", BugSeverity.Low),
        new("Apostrophe (O'Brien)", "Apostrophe", fieldName, fieldSelector, "Sinéad O'Brien", "Accept and parameterize safely without 500/SQL error", BugSeverity.Critical),
        new("Accented & Unicode", "Unicode", fieldName, fieldSelector, "Zoë Müller 🚀 日本語", "Preserve UTF-8 characters cleanly", BugSeverity.Medium),
        new("Special characters", "SpecialChars", fieldName, fieldSelector, "!@#$%^&*()_+-=[]{}|;:,./<>?", "Handle or validate without crash", BugSeverity.Medium),
        new("Extremely long text (5,000 chars)", "MaxLength", fieldName, fieldSelector, new string('A', 5000), "Enforce max-length validation rather than truncating silently or crashing", BugSeverity.Medium),
        new("HTML markup probe", "HtmlMarkup", fieldName, fieldSelector, "<b>Bold</b> &amp; test", "Encode/escape HTML safely without rendering raw markup", BugSeverity.High),
        new("Script-like input probe", "ScriptLike", fieldName, fieldSelector, "<script>/*reproduce-probe*/</script>", "Sanitize/reject script-like text safely (evidence-based check)", BugSeverity.High),
        new("Invalid email format", "InvalidEmail", "email", "input[type='email'],input[name='email']", "not-an-email@@example", "Reject invalid email with clear validation message", BugSeverity.Medium),
        new("Letters in phone field", "InvalidPhone", "phone", "input[name='phone']", "abc123xyz", "Reject non-numeric phone input", BugSeverity.Low),
        new("Negative number", "NegativeNumber", "phone", "input[name='phone']", "-999", "Reject negative values on positive-only fields", BugSeverity.Low),
        new("Zero value", "ZeroValue", "quantity", "input[name='quantity']", "0", "Validate zero boundary appropriately", BugSeverity.Low),
        new("Decimal value", "DecimalValue", "quantity", "input[name='quantity']", "12.345", "Validate decimal precision cleanly", BugSeverity.Low),
        new("Invalid date value", "InvalidDate", "date", "input[name='date']", "2026-02-30", "Reject impossible calendar dates", BugSeverity.Medium)
    ];

    public async Task<TestRun> ExecuteBreakerRunAsync(Guid organizationId, Guid userId, RunBreakerRequest req, CancellationToken ct = default)
    {
        if (!req.ConfirmAuthorized)
            throw new AppException("Explicit authorization confirmation is required before running automated edge-case tests.");

        var env = await _db.Environments.FirstOrDefaultAsync(e => e.Id == req.EnvironmentId && e.ProjectId == req.ProjectId && e.OrganizationId == organizationId, ct)
                  ?? throw new NotFoundException("Target environment not found.");

        if (env.Type == EnvironmentType.Production || !env.AllowBreakerTesting)
            throw new ForbiddenException("Breaker testing is disabled on Production environments.");

        var casesToRun = new List<(Guid? CaseId, CreateTestCaseInput Input)>();
        if (req.TestSuiteId.HasValue)
        {
            var suite = await _db.TestSuites.Include(s => s.TestCases.Where(c => c.IsEnabled).OrderBy(c => c.SortOrder))
                .FirstOrDefaultAsync(s => s.Id == req.TestSuiteId.Value && s.OrganizationId == organizationId, ct)
                ?? throw new NotFoundException("Test suite not found.");
            foreach (var tc in suite.TestCases)
            {
                casesToRun.Add((tc.Id, new CreateTestCaseInput(tc.Name, tc.CategoryKey, tc.TargetFieldName, tc.TargetFieldSelector, tc.InputValue, tc.ExpectedBehavior, tc.DefaultSeverity)));
            }
        }
        else if (req.AdHocCases is { Count: > 0 })
        {
            casesToRun.AddRange(req.AdHocCases.Select(c => ((Guid?)null, c)));
        }
        else
        {
            casesToRun.AddRange(GetBuiltInEdgeCasePresets().Select(c => ((Guid?)null, c)));
        }

        var run = new TestRun
        {
            OrganizationId = organizationId,
            ProjectId = req.ProjectId,
            TestSuiteId = req.TestSuiteId,
            EnvironmentId = env.Id,
            TriggeredByUserId = userId,
            TargetUrl = req.TargetUrl,
            Status = TestRunStatus.Running,
            TotalCases = casesToRun.Count,
            StartedAt = DateTime.UtcNow
        };
        _db.TestRuns.Add(run);
        await _db.SaveChangesAsync(ct);

        try
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
            var context = await browser.NewContextAsync();
            var page = await context.NewPageAsync();
            page.SetDefaultTimeout(10000);

            foreach (var (caseId, tc) in casesToRun)
            {
                ct.ThrowIfCancellationRequested();
                var sw = Stopwatch.StartNew();
                int? lastStatus = null;
                string? pageError = null;

                void OnResponse(object? _, IResponse resp)
                {
                    if (resp.Request.Method is "POST" or "PUT" or "PATCH")
                        lastStatus = resp.Status;
                }
                void OnPageError(object? _, string err) => pageError = err;

                page.Response += OnResponse;
                page.PageError += OnPageError;

                TestResultCategory category;
                string actualResult;
                string? diagnosis = null;

                try
                {
                    await page.GotoAsync(req.TargetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                    var field = page.Locator(tc.TargetFieldSelector).First;
                    if (await field.CountAsync() == 0)
                    {
                        category = TestResultCategory.Warning;
                        actualResult = $"Target field selector '{tc.TargetFieldSelector}' not found on page.";
                        diagnosis = "Verify the form selector or field name matches the target page.";
                    }
                    else
                    {
                        await field.FillAsync(tc.InputValue);
                        if (!string.IsNullOrWhiteSpace(req.SubmitSelector))
                        {
                            var submit = page.Locator(req.SubmitSelector).First;
                            if (await submit.CountAsync() > 0) await submit.ClickAsync();
                        }
                        else
                        {
                            var btn = page.Locator("button[type='submit'], input[type='submit']").First;
                            if (await btn.CountAsync() > 0) await btn.ClickAsync();
                        }
                        await page.WaitForTimeoutAsync(500);

                        if (lastStatus >= 500 || !string.IsNullOrEmpty(pageError))
                        {
                            category = TestResultCategory.Failed;
                            actualResult = $"Server/runtime error observed (HTTP {lastStatus?.ToString() ?? "N/A"}). {pageError}".Trim();
                            diagnosis = tc.CategoryKey == "Apostrophe"
                                ? "Input containing an apostrophe caused a 500/runtime failure. Check for unparameterized SQL or unescaped string interpolation."
                                : "Unhandled server or client exception triggered by edge-case input.";
                        }
                        else if (tc.CategoryKey is "ScriptLike" or "HtmlMarkup" && lastStatus is >= 200 and < 300)
                        {
                            category = TestResultCategory.SecurityConcern;
                            actualResult = $"Accepted with HTTP {lastStatus}. Verify output encoding on render (evidence-based review recommended).";
                            diagnosis = "Server accepted HTML/script-like text without rejection; ensure context-aware output encoding is enforced.";
                        }
                        else if (tc.CategoryKey is "Empty" or "InvalidEmail" or "InvalidPhone" or "NegativeNumber" or "MaxLength" && lastStatus is >= 200 and < 300)
                        {
                            category = TestResultCategory.ValidationIssue;
                            actualResult = $"Accepted with HTTP {lastStatus} without server-side validation error.";
                            diagnosis = "Add server-side validation rules for boundary and format constraints.";
                        }
                        else
                        {
                            category = TestResultCategory.Passed;
                            actualResult = lastStatus.HasValue ? $"Handled cleanly (HTTP {lastStatus})." : "Handled cleanly on client.";
                        }
                    }
                }
                catch (Exception ex)
                {
                    category = TestResultCategory.Warning;
                    actualResult = $"Execution error: {ex.Message}";
                    diagnosis = "Check network reachability or form selectors.";
                }
                finally
                {
                    page.Response -= OnResponse;
                    page.PageError -= OnPageError;
                }

                sw.Stop();
                IncrementCounter(run, category);

                _db.TestResults.Add(new TestResult
                {
                    OrganizationId = organizationId,
                    TestRunId = run.Id,
                    TestCaseId = caseId,
                    TestCaseName = tc.Name,
                    CategoryKey = tc.CategoryKey,
                    FieldName = tc.TargetFieldName,
                    InputValuePreview = tc.InputValue.Length > 120 ? tc.InputValue[..120] + "... (truncated)" : tc.InputValue,
                    ExpectedResult = tc.ExpectedBehavior,
                    ActualResult = actualResult,
                    HttpStatusCode = lastStatus,
                    ExecutionTimeMs = sw.ElapsedMilliseconds,
                    ErrorDetails = pageError,
                    Category = category,
                    Severity = tc.DefaultSeverity,
                    SuggestedDiagnosis = diagnosis
                });
            }

            run.Status = TestRunStatus.Completed;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Breaker run {RunId} failed", run.Id);
            run.Status = TestRunStatus.Failed;
        }

        run.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _notifications.DispatchAsync(
            organizationId, userId, userId, NotificationType.TestSuiteCompleted,
            "Breaker test run completed",
            $"Completed {run.TotalCases} checks: {run.PassedCount} passed, {run.FailedCount} failed, {run.SecurityConcernCount} security concerns, {run.ValidationIssueCount} validation issues.",
            "TestRun", run.Id, $"/testing/runs/{run.Id}", ct);

        return run;
    }

    private static void IncrementCounter(TestRun run, TestResultCategory cat)
    {
        switch (cat)
        {
            case TestResultCategory.Passed: run.PassedCount++; break;
            case TestResultCategory.Failed: run.FailedCount++; break;
            case TestResultCategory.Warning: run.WarningCount++; break;
            case TestResultCategory.SecurityConcern: run.SecurityConcernCount++; break;
            case TestResultCategory.ValidationIssue: run.ValidationIssueCount++; break;
        }
    }
}
