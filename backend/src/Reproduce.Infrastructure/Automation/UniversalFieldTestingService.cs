using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Automation;

public interface IUniversalFieldTestingService
{
    Task<IReadOnlyList<DiscoveredFieldDto>> DiscoverFieldsAsync(Guid organizationId, DiscoverFieldsRequest req, CancellationToken ct = default);
    Task<object> RunUniversalFieldTestsAsync(Guid organizationId, Guid userId, RunUniversalFieldTestRequest req, CancellationToken ct = default);
}

public class UniversalFieldTestingService : IUniversalFieldTestingService
{
    private readonly IApplicationDbContext _db;
    private readonly INotificationDispatcher _notifications;
    private readonly ILogger<UniversalFieldTestingService> _logger;

    public UniversalFieldTestingService(
        IApplicationDbContext db,
        INotificationDispatcher notifications,
        ILogger<UniversalFieldTestingService> logger)
    {
        _db = db;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DiscoveredFieldDto>> DiscoverFieldsAsync(
        Guid organizationId, DiscoverFieldsRequest req, CancellationToken ct = default)
    {
        var env = await _db.Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == req.EnvironmentId && e.ProjectId == req.ProjectId && e.OrganizationId == organizationId, ct)
            ?? throw new NotFoundException("Target environment not found.");

        if (env.Type == EnvironmentType.Production || !env.AllowBreakerTesting)
            throw new ForbiddenException("Field discovery & testing is disabled on Production environments.");

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();
        page.SetDefaultTimeout(15000);

        await TryPerformPreLoginAsync(page, req.PreLogin, req.TargetUrl);
        await page.GotoAsync(req.TargetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 25000 });
        await page.WaitForTimeoutAsync(800);
        return await ExtractFieldsFromPageAsync(page);
    }

    /// <summary>
    /// Signs into the target application in the isolated Playwright session when optional QA test credentials are provided.
    /// Credentials are used in-memory only and never persisted.
    /// </summary>
    private static async Task TryPerformPreLoginAsync(IPage page, PreLoginCredentials? preLogin, string targetUrl)
    {
        if (preLogin is null || string.IsNullOrWhiteSpace(preLogin.Username) || string.IsNullOrWhiteSpace(preLogin.Password))
            return;

        var loginEntryUrl = string.IsNullOrWhiteSpace(preLogin.LoginUrl) ? targetUrl : preLogin.LoginUrl.Trim();
        await page.GotoAsync(loginEntryUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 25000 });
        await page.WaitForTimeoutAsync(800);

        var passwordInput = page.Locator("input[type='password']:visible").First;
        if (await passwordInput.CountAsync() == 0)
            return; // Already authenticated (e.g. redirected directly into app)

        var userInput = page.Locator(
            "input[type='email']:visible, input[name*='user' i]:visible, input[id*='user' i]:visible, input[name*='login' i]:visible, input[id*='login' i]:visible, input[name*='email' i]:visible, input[type='text']:visible"
        ).First;

        if (await userInput.CountAsync() == 0)
            throw new AppException("Pre-login failed: could not locate a visible username/email input on the login page.");

        await userInput.FillAsync(preLogin.Username);
        await passwordInput.FillAsync(preLogin.Password);

        var submitBtn = page.Locator(
            "button[type='submit']:visible, input[type='submit']:visible, button:has-text('Login'):visible, button:has-text('Log in'):visible, button:has-text('Sign in'):visible"
        ).First;

        var preLoginUrl = page.Url;
        if (await submitBtn.CountAsync() > 0)
            await submitBtn.ClickAsync();
        else
            await passwordInput.PressAsync("Enter");

        try { await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new PageWaitForLoadStateOptions { Timeout = 8000 }); }
        catch { /* SPAs may keep background connections open */ }
        await page.WaitForTimeoutAsync(1200);

        var stillHasPassword = await page.Locator("input[type='password']:visible").CountAsync() > 0;
        if (stillHasPassword && string.Equals(page.Url, preLoginUrl, StringComparison.OrdinalIgnoreCase))
            throw new AppException("Pre-login failed: still on login screen. Verify your Login URL and QA test credentials.");
    }

    public async Task<object> RunUniversalFieldTestsAsync(
        Guid organizationId, Guid userId, RunUniversalFieldTestRequest req, CancellationToken ct = default)
    {
        if (!req.ConfirmAuthorized)
            throw new AppException("Explicit authorization confirmation is required before running Universal Field Tests.");

        if (req.Mode == FieldTestMode.StressTesting && !req.ConfirmStressTest)
            throw new AppException("Explicit stress-test confirmation is required for 5,000+ character stress payloads.");

        var env = await _db.Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == req.EnvironmentId && e.ProjectId == req.ProjectId && e.OrganizationId == organizationId, ct)
            ?? throw new NotFoundException("Target environment not found.");

        if (env.Type == EnvironmentType.Production || !env.AllowBreakerTesting)
            throw new ForbiddenException("Field testing is blocked on Production environments.");

        var run = new TestRun
        {
            OrganizationId = organizationId,
            ProjectId = req.ProjectId,
            EnvironmentId = env.Id,
            TriggeredByUserId = userId,
            TargetUrl = req.TargetUrl,
            Status = TestRunStatus.Running,
            StartedAt = DateTime.UtcNow
        };
        _db.TestRuns.Add(run);
        await _db.SaveChangesAsync(ct);

        var fieldSummaries = new List<FieldSummaryDto>();
        var combinationOutcomes = new List<FieldTestCaseOutcomeDto>();

        try
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
            var context = await browser.NewContextAsync();
            var page = await context.NewPageAsync();
            page.SetDefaultTimeout(10000);

            await TryPerformPreLoginAsync(page, req.PreLogin, req.TargetUrl);
            await page.GotoAsync(req.TargetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 25000 });
            await page.WaitForTimeoutAsync(800);
            var discovered = await ExtractFieldsFromPageAsync(page);

            var targetFields = req.SelectedFieldSelectors is { Count: > 0 }
                ? discovered.Where(f => req.SelectedFieldSelectors.Contains(f.Selector)).ToList()
                : discovered.ToList();

            foreach (var field in targetFields)
            {
                ct.ThrowIfCancellationRequested();
                var fieldSw = Stopwatch.StartNew();
                var cases = GenerateCasesForField(field, req.Mode, req.CustomLengths);
                var outcomes = new List<FieldTestCaseOutcomeDto>();
                var acceptedLengths = new List<int>();
                var acceptedValues = new List<string>();
                var rejectedValues = new List<string>();

                foreach (var tc in cases)
                {
                    ct.ThrowIfCancellationRequested();
                    var outcome = await ExecuteFieldCaseAsync(page, req.TargetUrl, discovered, field, tc);
                    outcomes.Add(outcome);
                    run.TotalCases++;
                    IncrementRunCounter(run, outcome.Category);

                    if (outcome.Category == TestResultCategory.Passed || outcome.FrontendValid && (outcome.HttpStatusCode is null or < 400))
                    {
                        acceptedLengths.Add(tc.Value.Length);
                        if (acceptedValues.Count < 6) acceptedValues.Add(Truncate(tc.Value, 40));
                    }
                    else
                    {
                        if (rejectedValues.Count < 6) rejectedValues.Add(Truncate(tc.Value, 40));
                    }

                    _db.TestResults.Add(new TestResult
                    {
                        OrganizationId = organizationId,
                        TestRunId = run.Id,
                        TestCaseName = $"{field.Label}: {tc.Name}",
                        CategoryKey = outcome.Classification,
                        FieldName = field.Label,
                        InputValuePreview = outcome.InputValuePreview,
                        ExpectedResult = outcome.ExpectedResult,
                        ActualResult = outcome.ActualResult,
                        HttpStatusCode = outcome.HttpStatusCode,
                        ExecutionTimeMs = outcome.ExecutionTimeMs,
                        Category = outcome.Category,
                        Severity = outcome.Category == TestResultCategory.Failed ? BugSeverity.High : BugSeverity.Medium,
                        SuggestedDiagnosis = outcome.SuggestedDiagnosis
                    });
                }

                fieldSw.Stop();
                var rules = new List<string>();
                if (field.IsRequired) rules.Add("Required");
                if (field.MinLength.HasValue) rules.Add($"minlength={field.MinLength}");
                if (field.MaxLength.HasValue) rules.Add($"maxlength={field.MaxLength}");
                if (!string.IsNullOrEmpty(field.Min)) rules.Add($"min={field.Min}");
                if (!string.IsNullOrEmpty(field.Max)) rules.Add($"max={field.Max}");
                if (!string.IsNullOrEmpty(field.Pattern)) rules.Add($"pattern={field.Pattern}");

                fieldSummaries.Add(new FieldSummaryDto(
                    field.Label,
                    field.SemanticType,
                    outcomes.Count,
                    outcomes.Count(o => o.Category == TestResultCategory.Passed),
                    outcomes.Count(o => o.Category == TestResultCategory.Failed),
                    outcomes.Count(o => o.Category is TestResultCategory.Warning or TestResultCategory.ValidationIssue or TestResultCategory.SecurityConcern),
                    acceptedLengths.Count > 0 ? acceptedLengths.Min() : null,
                    acceptedLengths.Count > 0 ? acceptedLengths.Max() : null,
                    acceptedValues,
                    rejectedValues,
                    rules,
                    fieldSw.ElapsedMilliseconds,
                    outcomes));
            }

            // Cross-field combination testing
            if (req.RunCombinations && targetFields.Count >= 2)
            {
                var comboOutcome = await ExecuteCombinationTestAsync(page, req.TargetUrl, targetFields);
                combinationOutcomes.Add(comboOutcome);
                run.TotalCases++;
                IncrementRunCounter(run, comboOutcome.Category);
                _db.TestResults.Add(new TestResult
                {
                    OrganizationId = organizationId,
                    TestRunId = run.Id,
                    TestCaseName = comboOutcome.TestCaseName,
                    CategoryKey = comboOutcome.Classification,
                    FieldName = "Multi-Field Combination",
                    InputValuePreview = comboOutcome.InputValuePreview,
                    ExpectedResult = comboOutcome.ExpectedResult,
                    ActualResult = comboOutcome.ActualResult,
                    HttpStatusCode = comboOutcome.HttpStatusCode,
                    ExecutionTimeMs = comboOutcome.ExecutionTimeMs,
                    Category = comboOutcome.Category,
                    Severity = comboOutcome.Category == TestResultCategory.Failed ? BugSeverity.High : BugSeverity.Medium,
                    SuggestedDiagnosis = comboOutcome.SuggestedDiagnosis
                });
            }

            run.Status = TestRunStatus.Completed;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Universal Field Testing run {RunId} failed", run.Id);
            run.Status = TestRunStatus.Failed;
        }

        run.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _notifications.DispatchAsync(
            organizationId, userId, userId, NotificationType.TestSuiteCompleted,
            "Universal Field Test Run Completed",
            $"Tested {fieldSummaries.Count} field(s), {run.TotalCases} total cases: {run.PassedCount} passed, {run.FailedCount} failed.",
            "TestRun", run.Id, $"/testing/runs/{run.Id}", ct);

        return new
        {
            run.Id,
            run.TargetUrl,
            run.Status,
            run.TotalCases,
            run.PassedCount,
            run.FailedCount,
            run.WarningCount,
            run.ValidationIssueCount,
            run.SecurityConcernCount,
            DiscoveredCount = fieldSummaries.Count,
            Fields = fieldSummaries,
            Combinations = combinationOutcomes
        };
    }

    private static async Task<List<DiscoveredFieldDto>> ExtractFieldsFromPageAsync(IPage page)
    {
        var json = await page.EvaluateAsync<string>(@"() => {
            const els = Array.from(document.querySelectorAll('input, textarea, select'))
                .filter(el => {
                    if (el.disabled || el.type === 'hidden') return false;
                    const r = el.getBoundingClientRect();
                    return r.width > 0 && r.height > 0;
                });
            return JSON.stringify(els.map((el, idx) => {
                let label = '';
                if (el.id) {
                    const l = document.querySelector('label[for=""' + CSS.escape(el.id) + '""]');
                    if (l) label = l.textContent.trim();
                }
                if (!label) {
                    const pLbl = el.closest('div')?.querySelector('label, span');
                    if (pLbl && pLbl.textContent.length < 60) label = pLbl.textContent.trim();
                }
                if (!label) label = el.getAttribute('aria-label') || el.placeholder || el.name || el.id || ('Field ' + (idx + 1));

                const hint = (label + ' ' + (el.name || '') + ' ' + (el.id || '') + ' ' + (el.placeholder || '') + ' ' + (el.type || '')).toLowerCase();
                let semantic = 'Text';
                if (el.tagName === 'SELECT') semantic = 'Dropdown';
                else if (el.tagName === 'TEXTAREA') semantic = 'Textarea';
                else if (el.type === 'password') semantic = 'Password';
                else if (el.type === 'email' || hint.includes('email')) semantic = 'Email';
                else if (el.type === 'tel' || hint.includes('phone') || hint.includes('mobile')) semantic = 'Phone';
                else if (el.type === 'number' || hint.includes('age') || hint.includes('salary') || hint.includes('amount') || hint.includes('qty') || hint.includes('progress')) semantic = 'Number';
                else if (el.type === 'date' || el.type === 'datetime-local') semantic = 'Date';
                else if (el.type === 'time') semantic = 'Time';
                else if (el.type === 'url' || hint.includes('url') || hint.includes('website')) semantic = 'Url';
                else if (el.type === 'file') semantic = 'File';
                else if (el.type === 'search') semantic = 'Search';
                else if (el.type === 'checkbox') semantic = 'Checkbox';
                else if (el.type === 'radio') semantic = 'Radio';
                else if (hint.includes('name')) semantic = 'Name';

                let selector = el.id ? '#' + CSS.escape(el.id) : (el.name ? el.tagName.toLowerCase() + '[name=""' + CSS.escape(el.name) + '""]' : el.tagName.toLowerCase() + ':nth-of-type(' + (idx + 1) + ')');
                const options = el.tagName === 'SELECT' ? Array.from(el.options).map(o => o.value).filter(v => v !== '') : [];

                return {
                    fieldId: el.id || el.name || ('f_' + idx),
                    name: el.name || el.id || ('field_' + idx),
                    label,
                    selector,
                    htmlType: el.type || el.tagName.toLowerCase(),
                    semanticType: semantic,
                    placeholder: el.placeholder || null,
                    isRequired: !!el.required,
                    minLength: el.minLength > 0 ? el.minLength : null,
                    maxLength: el.maxLength > 0 && el.maxLength < 524288 ? el.maxLength : null,
                    min: el.min || null,
                    max: el.max || null,
                    step: el.step || null,
                    pattern: el.pattern || null,
                    options,
                    validationMessage: el.validationMessage || null,
                    currentlyValid: el.checkValidity ? el.checkValidity() : true
                };
            }));
        }");

        return JsonSerializer.Deserialize<List<DiscoveredFieldDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
    }

    private record GeneratedCase(string Name, string CategoryKey, string Value, bool ShouldBeValid, string ExpectedBehavior);

    private static List<GeneratedCase> GenerateCasesForField(DiscoveredFieldDto f, FieldTestMode mode, IReadOnlyList<int>? customLengths)
    {
        var list = new List<GeneratedCase>();
        var isQuick = mode == FieldTestMode.QuickScan;

        // Password: metadata-safe synthetic length/complexity checks only
        if (f.SemanticType == "Password")
        {
            list.Add(new("Empty password", "Required", "", !f.IsRequired, f.IsRequired ? "Reject empty required password" : "Allow optional"));
            list.Add(new("Short synthetic password (3 chars)", "MinLength", "Ab1", false, "Reject weak/short password"));
            list.Add(new("Valid synthetic test password", "Valid", "TestSynth!2026", true, "Accept compliant test password"));
            return list;
        }

        if (f.SemanticType == "Dropdown")
        {
            list.Add(new("Default / empty selection", "Required", "", !f.IsRequired, f.IsRequired ? "Reject unselected required dropdown" : "Allow optional"));
            foreach (var opt in f.Options.Take(isQuick ? 2 : 6))
                list.Add(new($"Select option '{Truncate(opt, 24)}'", "Option", opt, true, "Accept declared dropdown option"));
            return list;
        }

        if (f.SemanticType is "Checkbox" or "Radio" or "File")
        {
            list.Add(new("Control state check", "State", f.SemanticType, true, "Verify control accessibility & state"));
            return list;
        }

        // Universal Empty / Required check
        list.Add(new("Empty value", "Empty", "", !f.IsRequired, f.IsRequired ? "Reject empty required field" : "Allow optional empty field"));

        if (f.SemanticType is "Number")
        {
            list.Add(new("Zero", "Zero", "0", true, "Handle zero boundary"));
            list.Add(new("Negative (-123)", "Negative", "-123", false, "Reject negative if non-negative constraint applies"));
            list.Add(new("Decimal (98.75)", "Decimal", "98.75", true, "Check decimal acceptance & precision"));
            list.Add(new("Letters (abc)", "InvalidType", "abc", false, "Reject non-numeric text"));
            list.Add(new("Very large overflow (20 digits)", "Overflow", "99999999999999999999", false, "Prevent numeric overflow"));
            if (!isQuick)
            {
                list.Add(new("1 digit", "Length", "1", true, "Accept single digit"));
                list.Add(new("10 digits", "Length", "1234567890", true, "Check 10-digit integer"));
                list.Add(new("18 digits", "Length", "123456789012345678", false, "Check 64-bit / precision boundary"));
            }
            return list;
        }

        if (f.SemanticType == "Phone")
        {
            list.Add(new("Normal 10-digit phone", "Valid", "9876543210", true, "Accept standard 10-digit phone"));
            list.Add(new("Too few digits (5)", "MinDigits", "98765", false, "Reject short phone number"));
            list.Add(new("Too many digits (15)", "MaxDigits", "987654321012345", false, "Validate max phone digits"));
            list.Add(new("Leading zeros (001234)", "LeadingZeros", "001234", true, "Check if leading zeros are preserved"));
            list.Add(new("Letters (abc)", "InvalidType", "abc", false, "Reject alphabetic characters"));
            list.Add(new("Negative (-123)", "Negative", "-123", false, "Reject negative phone number"));
            if (!isQuick)
            {
                list.Add(new("Mixed (987abc)", "Mixed", "987abc", false, "Reject mixed alphanumeric"));
                list.Add(new("Decimal (98.75)", "Decimal", "98.75", false, "Reject decimal in phone"));
                list.Add(new("Special chars (@#$)", "SpecialChars", "@#$", false, "Reject special characters"));
                list.Add(new("Unicode digits", "Unicode", "९८७६५४३२१०", false, "Handle non-ASCII digits"));
            }
            return list;
        }

        if (f.SemanticType == "Email")
        {
            list.Add(new("Valid email", "Valid", "qa.tester@acme.example", true, "Accept valid email"));
            list.Add(new("Invalid double-dot / @@", "InvalidFormat", "invalid-email@@example", false, "Reject malformed email"));
            list.Add(new("Missing domain", "InvalidFormat", "missing-domain@", false, "Reject missing domain"));
            list.Add(new("Spaces in email", "Whitespace", "bad email@acme.com", false, "Reject whitespace in email"));
            if (!isQuick)
                list.Add(new("Long 260-char email", "MaxLength", $"{new string('a', 245)}@acme.example", false, "Enforce RFC/DB email length"));
            return list;
        }

        if (f.SemanticType == "Date")
        {
            list.Add(new("Valid date", "Valid", "2026-11-27", true, "Accept valid calendar date"));
            list.Add(new("Impossible date (Feb 30)", "InvalidDate", "2026-02-30", false, "Reject invalid date"));
            list.Add(new("Leap year (2024-02-29)", "Boundary", "2024-02-29", true, "Accept valid leap day"));
            return list;
        }

        if (f.SemanticType == "Url")
        {
            list.Add(new("Valid HTTPS URL", "Valid", "https://staging.example.com", true, "Accept valid HTTPS URL"));
            list.Add(new("Malformed URL", "InvalidFormat", "not-a-valid-url", false, "Reject malformed URL"));
            list.Add(new("Missing domain", "InvalidFormat", "https://", false, "Reject URL without host"));
            return list;
        }

        // Text / Name / Textarea / Search
        list.Add(new("Single character", "MinBoundary", "A", true, "Test minimum 1-char input"));
        list.Add(new("Normal text", "Valid", "Priya Nair", true, "Accept normal text"));
        list.Add(new("Apostrophe (O'Brien)", "SpecialChars", "Sinéad O'Brien", true, "Handle apostrophe safely without SQL/500 error"));
        list.Add(new("Unicode (Zoë Müller 🚀)", "Unicode", "Zoë Müller 🚀 日本語", true, "Preserve UTF-8 / emoji characters"));
        list.Add(new("Whitespace only", "Whitespace", "     ", !f.IsRequired, "Reject blank whitespace on required fields"));
        list.Add(new("HTML markup", "Markup", "<b>Bold</b> &amp; test", true, "Encode/escape HTML markup safely"));

        if (!isQuick || mode is FieldTestMode.LengthTesting or FieldTestMode.FullFieldScan or FieldTestMode.StressTesting)
        {
            var lengths = customLengths is { Count: > 0 }
                ? customLengths
                : mode == FieldTestMode.StressTesting
                    ? new[] { 10, 50, 255, 1000, 5000, 10000 }
                    : new[] { 10, 50, 100, 255, 500, 1000 };

            if (f.MinLength.HasValue && f.MinLength.Value > 1)
                list.Add(new($"MinLength - 1 ({f.MinLength.Value - 1})", "Boundary", new string('a', f.MinLength.Value - 1), false, $"Reject below minlength={f.MinLength}"));
            if (f.MaxLength.HasValue)
                list.Add(new($"MaxLength + 1 ({f.MaxLength.Value + 1})", "Boundary", new string('a', f.MaxLength.Value + 1), false, $"Enforce maxlength={f.MaxLength}"));

            foreach (var len in lengths.Distinct().Where(l => l > 0 && l <= 10000))
            {
                var expectValid = !f.MaxLength.HasValue || len <= f.MaxLength.Value;
                list.Add(new($"Length {len} chars", "Length", new string('A', len), expectValid, expectValid ? $"Accept {len} chars" : $"Reject/limit above {f.MaxLength} chars"));
            }
        }

        return list;
    }

    private static async Task<FieldTestCaseOutcomeDto> ExecuteFieldCaseAsync(
        IPage page, string targetUrl, List<DiscoveredFieldDto> allFields, DiscoveredFieldDto field, GeneratedCase tc)
    {
        var sw = Stopwatch.StartNew();
        int? httpStatus = null;
        string? pageError = null;
        string? apiBody = null;

        async void OnResponse(object? _, IResponse resp)
        {
            if (resp.Request.Method is "POST" or "PUT" or "PATCH")
            {
                httpStatus = resp.Status;
                try { apiBody = await resp.TextAsync(); } catch { /* ignore */ }
            }
        }
        void OnPageError(object? _, string err) => pageError = err;

        page.Response += OnResponse;
        page.PageError += OnPageError;

        bool frontendValid = true;
        string? validationMsg = null;
        bool truncated = false;

        try
        {
            await page.GotoAsync(targetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });

            // Fill baseline values on other required fields so form submit can reach API
            foreach (var other in allFields.Where(o => o.Selector != field.Selector && o.IsRequired))
            {
                var otherLoc = page.Locator(other.Selector).First;
                if (await otherLoc.CountAsync() > 0)
                {
                    if (other.SemanticType == "Dropdown" && other.Options.Count > 0)
                        await otherLoc.SelectOptionAsync(other.Options[0]);
                    else if (other.SemanticType == "Email")
                        await otherLoc.FillAsync("baseline@acme.example");
                    else if (other.SemanticType == "Number")
                        await otherLoc.FillAsync("10");
                    else
                        await otherLoc.FillAsync("Baseline Value");
                }
            }

            var loc = page.Locator(field.Selector).First;
            if (await loc.CountAsync() == 0)
            {
                sw.Stop();
                return new FieldTestCaseOutcomeDto(field.Label, field.SemanticType, tc.Name, tc.CategoryKey,
                    Truncate(tc.Value, 80), tc.ExpectedBehavior, "Field not found on page", false, null, null,
                    "Not Verified — No Direct DB Access", "Warning", TestResultCategory.Warning, sw.ElapsedMilliseconds,
                    "Verify selector stability.");
            }

            if (field.SemanticType == "Dropdown")
            {
                if (!string.IsNullOrEmpty(tc.Value)) await loc.SelectOptionAsync(tc.Value);
            }
            else if (field.SemanticType is not ("Checkbox" or "Radio" or "File"))
            {
                await loc.FillAsync(tc.Value);
                var actualLen = await loc.EvaluateAsync<int>("el => (el.value || '').length");
                if (tc.Value.Length > 0 && actualLen < tc.Value.Length) truncated = true;
            }

            frontendValid = await loc.EvaluateAsync<bool>("el => el.checkValidity ? el.checkValidity() : true");
            validationMsg = await loc.EvaluateAsync<string?>("el => el.validationMessage || null");

            if (await TryClickVisibleSubmitAsync(page, loc, 350))
            {
                // Submitted via visible form button
            }
        }
        catch (Exception ex)
        {
            pageError = ex.Message;
        }
        finally
        {
            page.Response -= OnResponse;
            page.PageError -= OnPageError;
        }

        sw.Stop();
        var (category, classification, actual, diagnosis) = ClassifyOutcome(tc, frontendValid, validationMsg, truncated, httpStatus, pageError, apiBody);

        return new FieldTestCaseOutcomeDto(
            field.Label,
            field.SemanticType,
            tc.Name,
            tc.CategoryKey,
            Truncate(tc.Value, 80),
            tc.ExpectedBehavior,
            actual,
            frontendValid,
            validationMsg,
            httpStatus,
            "Not Verified — No Direct DB Access",
            classification,
            category,
            sw.ElapsedMilliseconds,
            diagnosis);
    }

    private static (TestResultCategory Cat, string Class, string Actual, string? Diag) ClassifyOutcome(
        GeneratedCase tc, bool frontendValid, string? validationMsg, bool truncated, int? httpStatus, string? pageError, string? apiBody)
    {
        if (!string.IsNullOrEmpty(pageError))
            return (TestResultCategory.Failed, "ApplicationCrash", $"Runtime error: {pageError}", "Inspect browser console & stack trace.");

        if (httpStatus >= 500)
            return (TestResultCategory.Failed, "ApiError", $"Server crashed with HTTP {httpStatus}.", "Check backend exception handling & query parameterization.");

        if (truncated)
            return (TestResultCategory.Warning, "DataTruncation", $"Browser truncated input before submission ({validationMsg ?? "maxlength"}).", "Ensure user sees explicit length feedback.");

        if (!tc.ShouldBeValid && frontendValid && httpStatus is >= 200 and < 300)
            return (TestResultCategory.ValidationIssue, "MissingValidation", $"Invalid input accepted by both browser and API (HTTP {httpStatus}).", "Add client and server validation for this constraint.");

        if (!tc.ShouldBeValid && !frontendValid && httpStatus is >= 200 and < 300)
            return (TestResultCategory.ValidationIssue, "FrontendBackendMismatch", "Browser flagged invalid but API accepted.", "Enforce matching server-side validation.");

        if (tc.ShouldBeValid && (!frontendValid || httpStatus >= 400))
            return (TestResultCategory.Failed, "IncorrectRejectionOfValidData", $"Valid input rejected (Frontend={frontendValid}, HTTP={httpStatus}). {validationMsg}", "Review overly strict validation rules.");

        return (TestResultCategory.Passed, "Passed", httpStatus.HasValue ? $"Handled as expected (HTTP {httpStatus})." : $"Frontend check: {(frontendValid ? "Valid" : $"Rejected ({validationMsg})")}.", null);
    }

    private static async Task<FieldTestCaseOutcomeDto> ExecuteCombinationTestAsync(
        IPage page, string targetUrl, List<DiscoveredFieldDto> fields)
    {
        var sw = Stopwatch.StartNew();
        int? httpStatus = null;
        void OnResponse(object? _, IResponse resp)
        {
            if (resp.Request.Method is "POST" or "PUT" or "PATCH") httpStatus = resp.Status;
        }
        page.Response += OnResponse;
        try
        {
            await page.GotoAsync(targetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
            foreach (var f in fields.Take(6))
            {
                var loc = page.Locator(f.Selector).First;
                if (await loc.CountAsync() == 0) continue;
                if (f.SemanticType == "Dropdown" && f.Options.Count > 0) await loc.SelectOptionAsync(f.Options[0]);
                else if (f.SemanticType == "Email") await loc.FillAsync("o'brien+test@acme.example");
                else if (f.SemanticType == "Number") await loc.FillAsync("999999");
                else if (f.SemanticType is not ("Password" or "Checkbox" or "Radio" or "File")) await loc.FillAsync($"Zoë O'Brien {new string('A', 260)}");
            }
            await TryClickVisibleSubmitAsync(page, null, 400);
        }
        finally { page.Response -= OnResponse; }
        sw.Stop();

        var cat = httpStatus >= 500 ? TestResultCategory.Failed : TestResultCategory.Passed;
        return new FieldTestCaseOutcomeDto(
            "Multi-Field Combination", "Combination",
            "Long Unicode Name + Special-Char Email + Boundary Number", "Combination",
            "270-char Unicode + o'brien+test@acme.example + 999999",
            "Graceful validation or clean save without 500 crash",
            httpStatus.HasValue ? $"HTTP {httpStatus}" : "Client-side handled",
            true, null, httpStatus, "Not Verified — No Direct DB Access",
            cat == TestResultCategory.Failed ? "ApiError" : "Passed",
            cat, sw.ElapsedMilliseconds,
            cat == TestResultCategory.Failed ? "Multi-field payload caused server 500." : null);
    }

    private static async Task<bool> TryClickVisibleSubmitAsync(IPage page, ILocator? fieldLocator, int waitMs)
    {
        ILocator? submit = null;
        if (fieldLocator is not null)
        {
            var form = fieldLocator.Locator("xpath=ancestor::form[1]");
            if (await form.CountAsync() > 0)
            {
                var formSubmit = form.Locator("button[type='submit']:visible, input[type='submit']:visible").First;
                if (await formSubmit.CountAsync() > 0) submit = formSubmit;
            }
        }

        if (submit is null)
        {
            var pageSubmit = page.Locator("button[type='submit']:visible, input[type='submit']:visible").First;
            if (await pageSubmit.CountAsync() > 0) submit = pageSubmit;
        }

        if (submit is null || !await submit.IsVisibleAsync() || !await submit.IsEnabledAsync())
            return false;

        await submit.ClickAsync(new LocatorClickOptions { Timeout = 3000 });
        await page.WaitForTimeoutAsync(waitMs);
        return true;
    }

    private static void IncrementRunCounter(TestRun run, TestResultCategory cat)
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

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "...";
}
