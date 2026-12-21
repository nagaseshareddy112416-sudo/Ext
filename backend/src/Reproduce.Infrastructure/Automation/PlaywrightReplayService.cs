using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Automation;

public interface IPlaywrightReplayService
{
    Task<ReplayRun> ExecuteReplayAsync(Guid bugReportId, Guid environmentId, Guid userId, double playbackSpeed, bool confirmNonProduction, CancellationToken ct = default);
}

public class PlaywrightReplayService : IPlaywrightReplayService
{
    private readonly IApplicationDbContext _db;
    private readonly IStorageService _storage;
    private readonly INotificationDispatcher _notifications;
    private readonly ILogger<PlaywrightReplayService> _logger;

    public PlaywrightReplayService(
        IApplicationDbContext db,
        IStorageService storage,
        INotificationDispatcher notifications,
        ILogger<PlaywrightReplayService> logger)
    {
        _db = db;
        _storage = storage;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<ReplayRun> ExecuteReplayAsync(
        Guid bugReportId,
        Guid environmentId,
        Guid userId,
        double playbackSpeed,
        bool confirmNonProduction,
        CancellationToken ct = default)
    {
        var bug = await _db.BugReports
            .Include(b => b.Session).ThenInclude(s => s!.Steps.OrderBy(st => st.StepOrder))
            .FirstOrDefaultAsync(b => b.Id == bugReportId, ct)
            ?? throw new NotFoundException("Bug report not found.");

        var env = await _db.Environments.FirstOrDefaultAsync(e => e.Id == environmentId && e.ProjectId == bug.ProjectId, ct)
                  ?? throw new NotFoundException("Target environment not found.");

        if (env.Type == EnvironmentType.Production || !env.AllowReplay)
            throw new ForbiddenException("Replay is blocked on Production or replay-disabled environments for safety.");

        if (!confirmNonProduction)
            throw new AppException("Explicit non-production replay confirmation is required.");

        var steps = bug.Session?.Steps.OrderBy(s => s.StepOrder).ToList() ?? new List<SessionStep>();
        if (steps.Count == 0)
            throw new AppException("This bug report has no recorded session steps to replay.");

        var run = new ReplayRun
        {
            OrganizationId = bug.OrganizationId,
            BugReportId = bug.Id,
            SessionId = bug.SessionId,
            EnvironmentId = env.Id,
            TriggeredByUserId = userId,
            Status = ReplayStatus.Running,
            TargetBaseUrl = env.BaseUrl,
            PlaybackSpeed = Math.Clamp(playbackSpeed, 0.25, 4.0),
            TotalSteps = steps.Count,
            StartedAt = DateTime.UtcNow
        };

        _db.ReplayRuns.Add(run);
        await _db.SaveChangesAsync(ct);

        var stepDelayMs = (int)(350 / run.PlaybackSpeed);
        var consoleErrors = new List<string>();
        var networkErrors = new List<string>();

        try
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
            var context = await browser.NewContextAsync(new BrowserNewContextOptions
            {
                ViewportSize = new ViewportSize
                {
                    Width = bug.Session?.ViewportWidth > 0 ? bug.Session.ViewportWidth : 1280,
                    Height = bug.Session?.ViewportHeight > 0 ? bug.Session.ViewportHeight : 800
                }
            });
            var page = await context.NewPageAsync();
            page.SetDefaultTimeout(15000);

            page.Console += (_, msg) =>
            {
                if (msg.Type == "error") consoleErrors.Add(msg.Text);
            };
            page.PageError += (_, err) => consoleErrors.Add(err);
            page.Response += (_, resp) =>
            {
                if (resp.Status >= 500)
                    networkErrors.Add($"{resp.Request.Method} {resp.Url} -> HTTP {resp.Status}");
            };

            // Navigate to target environment base URL if first step is not Navigate
            if (steps[0].ActionType != StepActionType.Navigate)
            {
                await page.GotoAsync(env.BaseUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
            }

            foreach (var src in steps)
            {
                ct.ThrowIfCancellationRequested();
                consoleErrors.Clear();
                networkErrors.Clear();

                var sw = Stopwatch.StartNew();
                var replayStep = new ReplayStep
                {
                    OrganizationId = bug.OrganizationId,
                    ReplayRunId = run.Id,
                    OriginalStepId = src.Id,
                    StepOrder = src.StepOrder,
                    ActionType = src.ActionType,
                    Description = src.Description
                };

                try
                {
                    var (status, selectorUsed, errorDetails) = await ExecuteSingleStepAsync(page, env.BaseUrl, src);
                    replayStep.Status = status;
                    replayStep.SelectorUsed = selectorUsed;
                    replayStep.ErrorDetails = errorDetails;

                    if (status == ReplayStepStatus.Passed) run.PassedSteps++;
                    else if (run.FailedStepOrder == 0) run.FailedStepOrder = src.StepOrder;
                }
                catch (Exception ex)
                {
                    replayStep.Status = ReplayStepStatus.Failed;
                    replayStep.ErrorDetails = ex.Message;
                    if (run.FailedStepOrder == 0) run.FailedStepOrder = src.StepOrder;
                }

                // Capture screenshot for step comparison
                try
                {
                    var pngBytes = await page.ScreenshotAsync(new PageScreenshotOptions { Type = ScreenshotType.Png });
                    await using var ms = new MemoryStream(pngBytes);
                    var path = $"org-{bug.OrganizationId}/replays/{run.Id}/step-{src.StepOrder}.png";
                    replayStep.ScreenshotStoragePath = await _storage.UploadAsync(path, ms, "image/png", ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not capture replay screenshot for step {StepOrder}", src.StepOrder);
                }

                if (consoleErrors.Count > 0)
                    replayStep.ConsoleErrorsJson = JsonSerializer.Serialize(consoleErrors);
                if (networkErrors.Count > 0)
                    replayStep.NetworkErrorsJson = JsonSerializer.Serialize(networkErrors);

                // If server returned 5xx or console errors occurred during this step, issue is reproduced!
                if (networkErrors.Count > 0 || consoleErrors.Count > 0)
                {
                    run.ReproducedIssue = true;
                    if (run.FailedStepOrder == 0) run.FailedStepOrder = src.StepOrder;
                    run.FailureDiagnosis = networkErrors.FirstOrDefault() ?? consoleErrors.FirstOrDefault();
                }

                sw.Stop();
                replayStep.DurationMs = sw.ElapsedMilliseconds;
                _db.ReplaySteps.Add(replayStep);

                if (stepDelayMs > 0) await Task.Delay(stepDelayMs, ct);
            }

            run.Status = run.ReproducedIssue
                ? ReplayStatus.Reproduced
                : (run.FailedStepOrder > 0 ? ReplayStatus.Failed : ReplayStatus.NotReproduced);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Playwright replay failed for bug {BugId}", bug.Id);
            run.Status = ReplayStatus.Failed;
            run.ErrorMessage = ex.Message;
        }

        run.CompletedAt = DateTime.UtcNow;
        if (run.ReproducedIssue && bug.Status != BugStatus.Reproduced)
        {
            bug.Status = BugStatus.Reproduced;
            bug.ReproducedAt = DateTime.UtcNow;
        }

        _db.BugHistory.Add(new BugHistory
        {
            OrganizationId = bug.OrganizationId,
            BugReportId = bug.Id,
            ActorUserId = userId,
            Action = "ReplayCompleted",
            NewValue = run.Status.ToString(),
            Notes = run.FailureDiagnosis ?? $"Passed {run.PassedSteps}/{run.TotalSteps} steps."
        });

        await _db.SaveChangesAsync(ct);

        await _notifications.DispatchAsync(
            bug.OrganizationId,
            bug.ReporterId,
            userId,
            NotificationType.ReplayCompleted,
            $"Replay {run.Status} for {bug.BugKey}",
            run.ReproducedIssue
                ? $"Issue reproduced on {env.Name} at step {run.FailedStepOrder}."
                : $"Replay completed on {env.Name} ({run.PassedSteps}/{run.TotalSteps} steps passed).",
            "ReplayRun",
            run.Id,
            $"/bugs/{bug.Id}",
            ct);

        return run;
    }

    private static async Task<(ReplayStepStatus Status, string? SelectorUsed, string? Error)> ExecuteSingleStepAsync(
        IPage page, string targetBaseUrl, SessionStep step)
    {
        if (step.ActionType == StepActionType.Navigate)
        {
            var url = ResolveTargetUrl(targetBaseUrl, step.PageUrl);
            await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
            return (ReplayStepStatus.Passed, url, null);
        }

        if (step.ActionType == StepActionType.Wait)
        {
            await page.WaitForTimeoutAsync(500);
            return (ReplayStepStatus.Passed, null, null);
        }

        if (step.ActionType is StepActionType.ManualNote or StepActionType.Screenshot or StepActionType.Scroll)
        {
            return (ReplayStepStatus.Passed, null, null);
        }

        var (locator, selectorUsed) = await ResolveLocatorAsync(page, step);
        if (locator is null)
            return (ReplayStepStatus.ElementNotFound, step.TargetSelector, $"Element not found using data-testid '{step.DataTestId}', label '{step.AccessibleLabel}', or selector '{step.TargetSelector}'.");

        switch (step.ActionType)
        {
            case StepActionType.Click:
                await locator.ClickAsync();
                break;
            case StepActionType.Input:
                if (!step.IsRedacted && step.InputValue is not null)
                    await locator.FillAsync(step.InputValue);
                break;
            case StepActionType.Select:
                if (!string.IsNullOrWhiteSpace(step.InputValue))
                    await locator.SelectOptionAsync(step.InputValue);
                break;
            case StepActionType.Submit:
                await locator.PressAsync("Enter");
                break;
            case StepActionType.AssertVisible:
                var visible = await locator.IsVisibleAsync();
                if (!visible) return (ReplayStepStatus.Failed, selectorUsed, "Expected element to be visible.");
                break;
        }

        return (ReplayStepStatus.Passed, selectorUsed, null);
    }

    private static async Task<(ILocator? Locator, string? SelectorUsed)> ResolveLocatorAsync(IPage page, SessionStep step)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(step.DataTestId))
            candidates.Add($"[data-testid=\"{step.DataTestId}\"]");
        if (!string.IsNullOrWhiteSpace(step.TargetSelector))
            candidates.Add(step.TargetSelector);

        if (!string.IsNullOrWhiteSpace(step.FallbackSelectorsJson))
        {
            try
            {
                var fallbacks = JsonSerializer.Deserialize<List<string>>(step.FallbackSelectorsJson);
                if (fallbacks is not null) candidates.AddRange(fallbacks);
            }
            catch { /* ignore malformed fallback json */ }
        }

        foreach (var sel in candidates.Distinct())
        {
            var loc = page.Locator(sel).First;
            if (await loc.CountAsync() > 0)
                return (loc, sel);
        }

        if (!string.IsNullOrWhiteSpace(step.AccessibleLabel))
        {
            var byLabel = page.GetByLabel(step.AccessibleLabel).First;
            if (await byLabel.CountAsync() > 0)
                return (byLabel, $"label:{step.AccessibleLabel}");
        }

        return (null, null);
    }

    private static string ResolveTargetUrl(string baseUrl, string? originalPageUrl)
    {
        if (string.IsNullOrWhiteSpace(originalPageUrl)) return baseUrl;
        if (Uri.TryCreate(originalPageUrl, UriKind.Absolute, out var orig) &&
            Uri.TryCreate(baseUrl, UriKind.Absolute, out var target))
        {
            return new UriBuilder(target)
            {
                Path = orig.AbsolutePath,
                Query = orig.Query.TrimStart('?')
            }.Uri.ToString();
        }
        return baseUrl;
    }
}
