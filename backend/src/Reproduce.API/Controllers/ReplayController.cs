using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Automation;

namespace Reproduce.API.Controllers;

[ApiController]
[Authorize]
public class ReplayController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IPlaywrightReplayService _replayService;
    private readonly IStorageService _storage;

    public ReplayController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IPlaywrightReplayService replayService,
        IStorageService storage)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _replayService = replayService;
        _storage = storage;
    }

    [HttpPost("api/v1/bugs/{bugId:guid}/replay")]
    public async Task<ActionResult<ApiResponse<object>>> TriggerReplay(Guid bugId, [FromBody] TriggerReplayRequest req, CancellationToken ct)
    {
        var bug = await _db.BugReports.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bugId, ct)
                  ?? throw new NotFoundException("Bug report not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(bug.OrganizationId, OrganizationRole.Developer, ct);

        var run = await _replayService.ExecuteReplayAsync(bugId, req.EnvironmentId, _currentUser.UserId!.Value, req.PlaybackSpeed, req.ConfirmNonProduction, ct);
        return Ok(ApiResponse<object>.Ok(new
        {
            run.Id, run.Status, run.ReproducedIssue, run.TotalSteps, run.PassedSteps,
            run.FailedStepOrder, run.FailureDiagnosis, run.ErrorMessage, run.StartedAt, run.CompletedAt
        }));
    }

    [HttpGet("api/v1/replays/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetReplayRun(Guid id, CancellationToken ct)
    {
        var run = await _db.ReplayRuns.AsNoTracking()
            .Include(r => r.Environment)
            .Include(r => r.BugReport)
            .Include(r => r.Steps.OrderBy(s => s.StepOrder))
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Replay run not found.");

        await _tenantAuth.EnsureOrganizationAccessAsync(run.OrganizationId, null, ct);

        var steps = new List<object>();
        foreach (var s in run.Steps)
        {
            string? shotUrl = null;
            if (!string.IsNullOrWhiteSpace(s.ScreenshotStoragePath))
                shotUrl = await _storage.GetSignedUrlAsync(s.ScreenshotStoragePath, 3600, ct);

            steps.Add(new
            {
                s.Id, s.StepOrder, s.ActionType, s.Description, s.Status, s.SelectorUsed,
                ScreenshotUrl = shotUrl, s.ConsoleErrorsJson, s.NetworkErrorsJson, s.ErrorDetails, s.DurationMs
            });
        }

        return Ok(ApiResponse<object>.Ok(new
        {
            run.Id, run.BugReportId, BugKey = run.BugReport.BugKey, BugTitle = run.BugReport.Title,
            run.EnvironmentId, EnvironmentName = run.Environment.Name, run.TargetBaseUrl,
            run.Status, run.PlaybackSpeed, run.ReproducedIssue, run.TotalSteps, run.PassedSteps,
            run.FailedStepOrder, run.FailureDiagnosis, run.ErrorMessage, run.StartedAt, run.CompletedAt,
            Steps = steps
        }));
    }
}
