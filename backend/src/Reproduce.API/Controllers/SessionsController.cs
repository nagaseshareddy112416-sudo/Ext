using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Application.Services;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/sessions")]
[Authorize]
public class SessionsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IStorageService _storage;
    private readonly IBugReportGeneratorService _bugGen;
    private readonly INotificationDispatcher _notifications;

    public SessionsController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IStorageService storage,
        IBugReportGeneratorService bugGen,
        INotificationDispatcher notifications)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _storage = storage;
        _bugGen = bugGen;
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<BrowserSessionDto>>>> GetAll(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        [FromQuery] SessionStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var role = await _tenantAuth.EnsureOrganizationAccessAsync(orgId, null, ct);
        var userId = _currentUser.UserId!.Value;
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.BrowserSessions.AsNoTracking().Where(s => s.OrganizationId == orgId);
        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            query = query.Where(s => s.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            query = query.Where(s => allowedProjectIds.Contains(s.ProjectId));
        }

        if (!await _tenantAuth.IsSuperAdminAsync(ct))
        {
            if (role == OrganizationRole.Tester)
                query = query.Where(s => s.UserId == userId);
            else if (role == OrganizationRole.Developer)
                query = query.Where(s =>
                    _db.BugReports.Any(b => b.SessionId == s.Id && b.AssigneeId == userId) ||
                    _db.TestingTasks.Any(t => t.SessionId == s.Id && t.AssignedToUserId == userId));
        }
        if (status.HasValue) query = query.Where(s => s.Status == status.Value);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(s => s.StartedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new BrowserSessionDto(
                s.Id, s.ProjectId, s.Project.Name, s.EnvironmentId,
                s.Environment != null ? s.Environment.Name : null,
                s.UserId, s.User.FullName, s.Title, s.ApplicationUrl,
                s.BrowserName, s.BrowserVersion, s.OperatingSystem,
                s.ViewportWidth, s.ViewportHeight, s.BuildVersion, s.Status,
                s.StartedAt, s.EndedAt, s.DurationMs, s.StepCount, s.NetworkRequestCount, s.ErrorCount))
            .ToListAsync(ct);

        return Ok(ApiResponse<PagedResult<BrowserSessionDto>>.Ok(new PagedResult<BrowserSessionDto>
        {
            Items = items, Page = page, PageSize = pageSize, TotalCount = total
        }));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetById(Guid id, CancellationToken ct)
    {
        var session = await _db.BrowserSessions.AsNoTracking()
            .Include(s => s.Project)
            .Include(s => s.Environment)
            .Include(s => s.User)
            .Include(s => s.Steps.OrderBy(st => st.StepOrder))
            .Include(s => s.NetworkLogs.OrderBy(n => n.Timestamp))
            .Include(s => s.ConsoleLogs.OrderBy(c => c.Timestamp))
            .Include(s => s.Screenshots.OrderBy(sc => sc.CapturedAt))
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException("Session not found.");

        await _tenantAuth.EnsureOrganizationAccessAsync(session.OrganizationId, null, ct);

        var screenshotDtos = new List<object>();
        foreach (var sc in session.Screenshots)
        {
            var signedUrl = await _storage.GetSignedUrlAsync(sc.StoragePath, 3600, ct);
            screenshotDtos.Add(new { sc.Id, sc.StepId, sc.Caption, sc.Width, sc.Height, sc.CapturedAt, Url = signedUrl });
        }

        return Ok(ApiResponse<object>.Ok(new
        {
            session = new BrowserSessionDto(
                session.Id, session.ProjectId, session.Project.Name, session.EnvironmentId,
                session.Environment?.Name, session.UserId, session.User.FullName, session.Title,
                session.ApplicationUrl, session.BrowserName, session.BrowserVersion, session.OperatingSystem,
                session.ViewportWidth, session.ViewportHeight, session.BuildVersion, session.Status,
                session.StartedAt, session.EndedAt, session.DurationMs, session.StepCount,
                session.NetworkRequestCount, session.ErrorCount),
            steps = session.Steps.Select(st => new
            {
                st.Id, st.StepOrder, st.ActionType, st.Description, st.PageUrl, st.TargetSelector,
                st.DataTestId, st.AccessibleLabel, st.ElementTag, st.InputValue, st.IsRedacted, st.RecordedAt, st.ElapsedMs
            }),
            networkLogs = session.NetworkLogs.Select(n => new
            {
                n.Id, n.Method, n.Url, n.StatusCode, n.IsFailure, n.FailureReason, n.DurationMs,
                n.ResponseBodyUnavailable, n.Timestamp
            }),
            consoleLogs = session.ConsoleLogs.Select(c => new
            {
                c.Id, c.Level, c.Message, c.StackTrace, c.SourceUrl, c.LineNumber, c.Timestamp
            }),
            screenshots = screenshotDtos
        }));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BrowserSessionDto>>> Start([FromBody] StartSessionRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureProjectAccessAsync(project.Id, OrganizationRole.Developer, ct);

        var userId = _currentUser.UserId!.Value;
        var session = new BrowserSession
        {
            OrganizationId = project.OrganizationId,
            ProjectId = project.Id,
            EnvironmentId = req.EnvironmentId,
            UserId = userId,
            Title = string.IsNullOrWhiteSpace(req.Title) ? "Recorded Session" : req.Title.Trim(),
            ApplicationUrl = req.ApplicationUrl,
            BrowserName = req.BrowserName,
            BrowserVersion = req.BrowserVersion,
            OperatingSystem = req.OperatingSystem,
            ViewportWidth = req.ViewportWidth,
            ViewportHeight = req.ViewportHeight,
            BuildVersion = req.BuildVersion,
            TestIdentity = req.TestIdentity,
            Status = SessionStatus.Recording,
            StartedAt = DateTime.UtcNow
        };

        _db.BrowserSessions.Add(session);
        await _db.SaveChangesAsync(ct);

        var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        return Ok(ApiResponse<BrowserSessionDto>.Ok(new BrowserSessionDto(
            session.Id, session.ProjectId, project.Name, session.EnvironmentId, null,
            userId, user.FullName, session.Title, session.ApplicationUrl, session.BrowserName,
            session.BrowserVersion, session.OperatingSystem, session.ViewportWidth, session.ViewportHeight,
            session.BuildVersion, session.Status, session.StartedAt, session.EndedAt,
            session.DurationMs, 0, 0, 0)));
    }

    [HttpPost("{id:guid}/events")]
    public async Task<ActionResult<ApiResponse<object>>> IngestEvents(Guid id, [FromBody] IngestSessionEventsRequest req, CancellationToken ct)
    {
        var session = await _db.BrowserSessions.FirstOrDefaultAsync(s => s.Id == id, ct)
                      ?? throw new NotFoundException("Session not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(session.OrganizationId, OrganizationRole.Developer, ct);

        if (req.Steps is { Count: > 0 })
        {
            foreach (var st in req.Steps)
            {
                _db.SessionSteps.Add(new SessionStep
                {
                    OrganizationId = session.OrganizationId,
                    SessionId = session.Id,
                    StepOrder = st.StepOrder,
                    ActionType = st.ActionType,
                    Description = st.Description,
                    PageUrl = st.PageUrl,
                    TargetSelector = st.TargetSelector,
                    DataTestId = st.DataTestId,
                    AccessibleLabel = st.AccessibleLabel,
                    FallbackSelectorsJson = st.FallbackSelectors is not null ? JsonSerializer.Serialize(st.FallbackSelectors) : null,
                    ElementTag = st.ElementTag,
                    InputValue = st.IsRedacted ? "[REDACTED]" : st.InputValue,
                    IsRedacted = st.IsRedacted,
                    MetadataJson = st.MetadataJson,
                    RecordedAt = st.RecordedAt,
                    ElapsedMs = st.ElapsedMs
                });
            }
            session.StepCount += req.Steps.Count;
        }

        if (req.NetworkLogs is { Count: > 0 })
        {
            foreach (var net in req.NetworkLogs)
            {
                _db.SessionNetworkLogs.Add(new SessionNetworkLog
                {
                    OrganizationId = session.OrganizationId,
                    SessionId = session.Id,
                    Method = net.Method,
                    Url = net.Url,
                    StatusCode = net.StatusCode,
                    IsFailure = net.IsFailure,
                    FailureReason = net.FailureReason,
                    DurationMs = net.DurationMs,
                    RequestHeadersJson = net.RequestHeadersJson,
                    ResponseHeadersJson = net.ResponseHeadersJson,
                    RequestBodySnippet = net.RequestBodySnippet,
                    ResponseBodySnippet = net.ResponseBodySnippet,
                    ResponseBodyUnavailable = net.ResponseBodyUnavailable,
                    Timestamp = net.Timestamp
                });
            }
            session.NetworkRequestCount += req.NetworkLogs.Count;
            session.ErrorCount += req.NetworkLogs.Count(n => n.IsFailure || n.StatusCode >= 400);
        }

        if (req.ConsoleLogs is { Count: > 0 })
        {
            foreach (var con in req.ConsoleLogs)
            {
                _db.SessionConsoleLogs.Add(new SessionConsoleLog
                {
                    OrganizationId = session.OrganizationId,
                    SessionId = session.Id,
                    Level = con.Level,
                    Message = con.Message,
                    StackTrace = con.StackTrace,
                    SourceUrl = con.SourceUrl,
                    LineNumber = con.LineNumber,
                    ColumnNumber = con.ColumnNumber,
                    Timestamp = con.Timestamp
                });
            }
            session.ErrorCount += req.ConsoleLogs.Count(c => c.Level is "error" or "unhandledrejection");
        }

        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { ingested = true, session.StepCount, session.NetworkRequestCount, session.ErrorCount }));
    }

    [HttpPost("{id:guid}/screenshots")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> UploadScreenshot(Guid id, IFormFile file, [FromForm] string? caption, [FromForm] Guid? stepId, CancellationToken ct)
    {
        var session = await _db.BrowserSessions.FirstOrDefaultAsync(s => s.Id == id, ct)
                      ?? throw new NotFoundException("Session not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(session.OrganizationId, OrganizationRole.Developer, ct);

        if (file.Length == 0 || file.Length > 10 * 1024 * 1024)
            return BadRequest(ApiResponse<object>.Fail("Invalid screenshot file size."));

        var allowed = new[] { "image/png", "image/jpeg", "image/webp" };
        if (!allowed.Contains(file.ContentType.ToLowerInvariant()))
            return BadRequest(ApiResponse<object>.Fail("Only PNG, JPEG, and WebP screenshots are allowed."));

        var ext = file.ContentType.Contains("jpeg") ? "jpg" : file.ContentType.Contains("webp") ? "webp" : "png";
        var path = $"org-{session.OrganizationId}/sessions/{session.Id}/{Guid.NewGuid()}.{ext}";
        await using var stream = file.OpenReadStream();
        var storedPath = await _storage.UploadAsync(path, stream, file.ContentType, ct);

        var shot = new SessionScreenshot
        {
            OrganizationId = session.OrganizationId,
            SessionId = session.Id,
            StepId = stepId,
            StoragePath = storedPath,
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            Caption = caption
        };
        _db.SessionScreenshots.Add(shot);
        await _db.SaveChangesAsync(ct);

        var url = await _storage.GetSignedUrlAsync(storedPath, 3600, ct);
        return Ok(ApiResponse<object>.Ok(new { shot.Id, Url = url }));
    }

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ApiResponse<object>>> Complete(Guid id, CancellationToken ct)
    {
        var session = await _db.BrowserSessions.FirstOrDefaultAsync(s => s.Id == id, ct)
                      ?? throw new NotFoundException("Session not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(session.OrganizationId, OrganizationRole.Developer, ct);

        session.Status = SessionStatus.Completed;
        session.EndedAt = DateTime.UtcNow;
        session.DurationMs = (long)(session.EndedAt.Value - session.StartedAt).TotalMilliseconds;
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { session.Id, session.Status, session.DurationMs }));
    }

    [HttpPost("{id:guid}/generate-bug")]
    public async Task<ActionResult<ApiResponse<object>>> GenerateBug(Guid id, [FromBody] GenerateBugFromSessionRequest req, CancellationToken ct)
    {
        var session = await _db.BrowserSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                      ?? throw new NotFoundException("Session not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(session.OrganizationId, OrganizationRole.Developer, ct);

        var bug = await _bugGen.GenerateFromSessionAsync(id, _currentUser.UserId!.Value, req, ct);
        if (!bug.IsDraft)
        {
            await _notifications.BroadcastToOrganizationAsync(bug.OrganizationId, "BugSubmitted", new
            {
                bug.Id, bug.BugKey, bug.Title, bug.Severity, bug.Status, bug.CreatedAt
            }, ct);
        }

        return Ok(ApiResponse<object>.Ok(new { bug.Id, bug.BugKey, bug.Title, bug.Severity, bug.Status, bug.IsDraft }));
    }
}
