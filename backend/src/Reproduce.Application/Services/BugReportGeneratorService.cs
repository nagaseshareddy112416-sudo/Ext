using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.Application.Services;

public interface IBugReportGeneratorService
{
    Task<BugReport> GenerateFromSessionAsync(Guid sessionId, Guid userId, GenerateBugFromSessionRequest req, CancellationToken ct = default);
}

public class BugReportGeneratorService : IBugReportGeneratorService
{
    private readonly IApplicationDbContext _db;

    public BugReportGeneratorService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<BugReport> GenerateFromSessionAsync(Guid sessionId, Guid userId, GenerateBugFromSessionRequest req, CancellationToken ct = default)
    {
        var session = await _db.BrowserSessions
            .Include(s => s.Project)
            .Include(s => s.Environment)
            .Include(s => s.Steps.OrderBy(st => st.StepOrder))
            .Include(s => s.NetworkLogs.OrderBy(n => n.Timestamp))
            .Include(s => s.ConsoleLogs.OrderBy(c => c.Timestamp))
            .Include(s => s.Screenshots)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new NotFoundException("Recording session not found.");

        var existingForSession = await _db.BugReports.AsNoTracking()
            .Where(b => b.SessionId == sessionId)
            .Select(b => b.BugKey)
            .FirstOrDefaultAsync(ct);
        if (existingForSession is not null)
            throw new AppException($"Bug report {existingForSession} has already been submitted for this session.", 409);

        var failedRequests = session.NetworkLogs.Where(n => n.IsFailure || n.StatusCode >= 400).ToList();
        var consoleErrors = session.ConsoleLogs.Where(c => c.Level.Equals("error", StringComparison.OrdinalIgnoreCase) || c.Level.Equals("unhandledrejection", StringComparison.OrdinalIgnoreCase)).ToList();

        // Auto-generate clear bug title if not provided
        var autoTitle = req.Title;
        if (string.IsNullOrWhiteSpace(autoTitle))
        {
            if (failedRequests.Count > 0)
            {
                var firstFail = failedRequests.First();
                var path = Uri.TryCreate(firstFail.Url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : firstFail.Url;
                autoTitle = $"{firstFail.Method} {path} returned HTTP {firstFail.StatusCode?.ToString() ?? "Error"} during {session.Title}";
            }
            else if (consoleErrors.Count > 0)
            {
                var msg = consoleErrors.First().Message;
                autoTitle = msg.Length > 90 ? msg[..90] + "..." : msg;
            }
            else
            {
                autoTitle = $"Issue observed in {session.Title}";
            }
        }

        // Build structured Steps to Reproduce Markdown
        var stepsMd = new StringBuilder();
        stepsMd.AppendLine($"**Environment:** {session.Environment?.Name ?? "Unspecified"} ({session.BuildVersion ?? "unknown build"})");
        stepsMd.AppendLine($"**URL:** {session.ApplicationUrl}");
        stepsMd.AppendLine();
        stepsMd.AppendLine("### Recorded Steps");
        foreach (var step in session.Steps.Take(50))
        {
            var valInfo = step.IsRedacted ? " `[REDACTED]`" : (!string.IsNullOrWhiteSpace(step.InputValue) ? $" (`{step.InputValue}`)" : "");
            stepsMd.AppendLine($"{step.StepOrder}. **{step.ActionType}**: {step.Description}{valInfo}");
        }

        if (failedRequests.Count > 0)
        {
            stepsMd.AppendLine();
            stepsMd.AppendLine("### Failed Network Calls");
            foreach (var net in failedRequests.Take(10))
            {
                var detail = ExtractErrorDetail(net.ResponseBodySnippet) ?? net.FailureReason;
                var detailSuffix = !string.IsNullOrWhiteSpace(detail) ? $" — {detail}" : "";
                stepsMd.AppendLine($"- `{net.Method} {net.Url}` → **{net.StatusCode?.ToString() ?? "Network Failure"}** ({net.DurationMs} ms){detailSuffix}");
            }
        }

        if (consoleErrors.Count > 0)
        {
            stepsMd.AppendLine();
            stepsMd.AppendLine("### Console Errors");
            foreach (var err in consoleErrors.Take(10))
            {
                stepsMd.AppendLine($"- `{err.Message}`");
            }
        }

        var firstFailDetail = failedRequests.Count > 0
            ? (ExtractErrorDetail(failedRequests.First().ResponseBodySnippet) ?? failedRequests.First().FailureReason)
            : null;
        var actualResult = failedRequests.Count > 0
            ? $"Request `{failedRequests.First().Method} {failedRequests.First().Url}` failed with HTTP {failedRequests.First().StatusCode?.ToString() ?? "Error"}. {firstFailDetail ?? consoleErrors.FirstOrDefault()?.Message}".Trim()
            : consoleErrors.FirstOrDefault()?.Message ?? "Unexpected application behavior captured during session.";

        var autoSeverity = req.Severity ?? (failedRequests.Any(f => f.StatusCode >= 500) ? BugSeverity.Critical
            : failedRequests.Count > 0 || consoleErrors.Count > 0 ? BugSeverity.High
            : BugSeverity.Medium);

        var normalizedTitle = autoTitle.Trim();
        var duplicateBug = await _db.BugReports.AsNoTracking()
            .Where(b => b.OrganizationId == session.OrganizationId
                        && b.ProjectId == session.ProjectId
                        && b.Title == normalizedTitle
                        && b.Status != BugStatus.Closed
                        && b.Status != BugStatus.Verified)
            .Select(b => b.BugKey)
            .FirstOrDefaultAsync(ct);
        if (duplicateBug is not null)
            throw new AppException($"An open bug with this exact title already exists ({duplicateBug}).", 409);

        // Ensure unique bug key even under concurrent submissions or soft-deleted keys
        var seq = session.Project.NextBugSequence;
        var bugKey = $"{session.Project.Key}-{seq}";
        while (await _db.BugReports.IgnoreQueryFilters().AnyAsync(b => b.OrganizationId == session.OrganizationId && b.BugKey == bugKey, ct))
        {
            seq++;
            bugKey = $"{session.Project.Key}-{seq}";
        }
        session.Project.NextBugSequence = seq + 1;

        var techSummary = JsonSerializer.Serialize(new
        {
            session.BrowserName,
            session.BrowserVersion,
            session.OperatingSystem,
            Viewport = $"{session.ViewportWidth}x{session.ViewportHeight}",
            session.BuildVersion,
            FailedNetworkCount = failedRequests.Count,
            ConsoleErrorCount = consoleErrors.Count,
            ScreenshotCount = session.Screenshots.Count
        });

        var bug = new BugReport
        {
            OrganizationId = session.OrganizationId,
            ProjectId = session.ProjectId,
            EnvironmentId = session.EnvironmentId,
            SessionId = session.Id,
            ReporterId = userId,
            BugKey = bugKey,
            Title = autoTitle.Trim(),
            Description = string.IsNullOrWhiteSpace(req.Description) ? stepsMd.ToString() : req.Description.Trim(),
            Status = req.AssigneeId.HasValue ? BugStatus.Assigned : BugStatus.New,
            AssigneeId = req.AssigneeId,
            Severity = autoSeverity,
            Priority = req.Priority ?? (autoSeverity == BugSeverity.Critical ? BugPriority.Urgent : BugPriority.High),
            IsDraft = req.IsDraft,
            ApplicationUrl = session.ApplicationUrl,
            BrowserName = session.BrowserName,
            BrowserVersion = session.BrowserVersion,
            OperatingSystem = session.OperatingSystem,
            BuildVersion = session.BuildVersion,
            TestIdentity = session.TestIdentity,
            ExpectedResult = req.ExpectedResult ?? "Operation completes successfully without server or console errors.",
            ActualResult = actualResult,
            StepsToReproduceMarkdown = stepsMd.ToString(),
            TesterNotes = req.TesterNotes,
            TechnicalSummaryJson = techSummary,
            SubmittedAt = req.IsDraft ? null : DateTime.UtcNow
        };

        _db.BugReports.Add(bug);
        foreach (var shot in session.Screenshots)
        {
            _db.BugAttachments.Add(new BugAttachment
            {
                OrganizationId = session.OrganizationId,
                BugReport = bug,
                UploadedByUserId = userId,
                FileName = Path.GetFileName(shot.StoragePath),
                ContentType = shot.ContentType,
                FileSizeBytes = shot.FileSizeBytes,
                StoragePath = shot.StoragePath,
                IsScreenshot = true
            });
        }

        _db.BugHistory.Add(new BugHistory
        {
            OrganizationId = session.OrganizationId,
            BugReport = bug,
            ActorUserId = userId,
            Action = "BugAutoGenerated",
            NewValue = bugKey,
            Notes = $"Automatically generated from session '{session.Title}' ({session.Steps.Count} steps, {failedRequests.Count} failed requests)."
        });

        await _db.SaveChangesAsync(ct);
        return bug;
    }

    private static string? ExtractErrorDetail(string? snippet)
    {
        if (string.IsNullOrWhiteSpace(snippet)) return null;
        try
        {
            using var doc = JsonDocument.Parse(snippet);
            if (doc.RootElement.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                return msg.GetString();
            if (doc.RootElement.TryGetProperty("Message", out var msg2) && msg2.ValueKind == JsonValueKind.String)
                return msg2.GetString();
        }
        catch { /* not JSON, return raw snippet */ }
        return snippet.Length > 200 ? snippet[..200] + "..." : snippet;
    }
}
