using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/bugs")]
[Authorize]
public class BugsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IStorageService _storage;
    private readonly INotificationDispatcher _notifications;

    public BugsController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IStorageService storage,
        INotificationDispatcher notifications)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _storage = storage;
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<object>>>> GetAll(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        [FromQuery] BugStatus? status,
        [FromQuery] BugSeverity? severity,
        [FromQuery] bool? assignedToMe,
        [FromQuery] bool? reportedByMe,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);
        var userId = _currentUser.UserId!.Value;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.BugReports.AsNoTracking().Where(b => b.OrganizationId == orgId);
        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            query = query.Where(b => b.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            query = query.Where(b => allowedProjectIds.Contains(b.ProjectId));
        }
        if (status.HasValue) query = query.Where(b => b.Status == status.Value);
        if (severity.HasValue) query = query.Where(b => b.Severity == severity.Value);
        if (assignedToMe == true) query = query.Where(b => b.AssigneeId == userId);
        if (reportedByMe == true) query = query.Where(b => b.ReporterId == userId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(b => b.Title.ToLower().Contains(term) || b.BugKey.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(b => b.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(b => (object)new
            {
                b.Id, b.BugKey, b.Title, b.Status, b.Severity, b.Priority, b.IsDraft,
                b.ProjectId, ProjectName = b.Project.Name,
                b.EnvironmentId, EnvironmentName = b.Environment != null ? b.Environment.Name : null,
                b.SessionId, b.ReporterId, ReporterName = b.Reporter.FullName,
                b.AssigneeId, AssigneeName = b.Assignee != null ? b.Assignee.FullName : null,
                b.ApplicationUrl, b.BrowserName, b.CreatedAt, b.UpdatedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<PagedResult<object>>.Ok(new PagedResult<object>
        {
            Items = items, Page = page, PageSize = pageSize, TotalCount = total
        }));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetById(Guid id, CancellationToken ct)
    {
        var bug = await _db.BugReports.AsNoTracking()
            .Include(b => b.Project)
            .Include(b => b.Environment)
            .Include(b => b.Reporter)
            .Include(b => b.Assignee)
            .Include(b => b.Attachments)
            .Include(b => b.Comments).ThenInclude(c => c.Author)
            .Include(b => b.History.OrderByDescending(h => h.CreatedAt)).ThenInclude(h => h.ActorUser)
            .Include(b => b.ReplayRuns.OrderByDescending(r => r.CreatedAt))
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundException("Bug report not found.");

        await _tenantAuth.EnsureOrganizationAccessAsync(bug.OrganizationId, null, ct);

        var attachments = new List<object>();
        foreach (var att in bug.Attachments)
        {
            var url = await _storage.GetSignedUrlAsync(att.StoragePath, 3600, ct);
            attachments.Add(new { att.Id, att.FileName, att.ContentType, att.FileSizeBytes, att.IsScreenshot, Url = url, att.CreatedAt });
        }

        return Ok(ApiResponse<object>.Ok(new
        {
            bug.Id, bug.OrganizationId, bug.ProjectId, ProjectName = bug.Project.Name,
            bug.EnvironmentId, EnvironmentName = bug.Environment?.Name,
            bug.SessionId, bug.BugKey, bug.Title, bug.Description, bug.Status, bug.Severity, bug.Priority, bug.IsDraft,
            bug.ApplicationUrl, bug.BrowserName, bug.BrowserVersion, bug.OperatingSystem, bug.BuildVersion, bug.TestIdentity,
            bug.ExpectedResult, bug.ActualResult, bug.StepsToReproduceMarkdown, bug.DeveloperNotes, bug.TesterNotes,
            bug.DuplicateOfBugId, bug.ReopenCount, bug.CreatedAt, bug.UpdatedAt, bug.SubmittedAt, bug.ReproducedAt, bug.FixedAt, bug.VerifiedAt, bug.ClosedAt,
            Reporter = new { bug.Reporter.Id, bug.Reporter.FullName, bug.Reporter.Email },
            Assignee = bug.Assignee != null ? new { bug.Assignee.Id, bug.Assignee.FullName, bug.Assignee.Email } : null,
            Attachments = attachments,
            Comments = bug.Comments.OrderBy(c => c.CreatedAt).Select(c => new
            {
                c.Id, c.Content, c.CreatedAt, Author = new { c.Author.Id, c.Author.FullName }
            }),
            History = bug.History.Select(h => new
            {
                h.Id, h.Action, h.FieldName, h.OldValue, h.NewValue, h.Notes, h.CreatedAt,
                ActorName = h.ActorUser.FullName
            }),
            ReplayRuns = bug.ReplayRuns.Select(r => new
            {
                r.Id, r.EnvironmentId, r.Status, r.ReproducedIssue, r.PassedSteps, r.TotalSteps, r.FailedStepOrder, r.FailureDiagnosis, r.CreatedAt, r.CompletedAt
            })
        }));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> Create([FromBody] CreateBugRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureProjectAccessAsync(project.Id, OrganizationRole.Developer, ct);

        var userId = _currentUser.UserId!.Value;
        var seq = project.NextBugSequence;
        var bugKey = $"{project.Key}-{seq}";
        while (await _db.BugReports.IgnoreQueryFilters().AnyAsync(b => b.OrganizationId == project.OrganizationId && b.BugKey == bugKey, ct))
        {
            seq++;
            bugKey = $"{project.Key}-{seq}";
        }
        project.NextBugSequence = seq + 1;

        var bug = new BugReport
        {
            OrganizationId = project.OrganizationId,
            ProjectId = project.Id,
            EnvironmentId = req.EnvironmentId,
            SessionId = req.SessionId,
            ReporterId = userId,
            BugKey = bugKey,
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            Severity = req.Severity,
            Priority = req.Priority,
            Status = BugStatus.New,
            IsDraft = req.IsDraft,
            ApplicationUrl = req.ApplicationUrl.Trim(),
            ExpectedResult = req.ExpectedResult,
            ActualResult = req.ActualResult,
            StepsToReproduceMarkdown = req.StepsToReproduceMarkdown,
            TesterNotes = req.TesterNotes,
            LabelsJson = JsonSerializer.Serialize(req.Labels ?? Array.Empty<string>()),
            SubmittedAt = req.IsDraft ? null : DateTime.UtcNow
        };

        _db.BugReports.Add(bug);
        _db.BugHistory.Add(new BugHistory
        {
            OrganizationId = project.OrganizationId,
            BugReport = bug,
            ActorUserId = userId,
            Action = "BugCreated",
            NewValue = bugKey
        });
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { bug.Id, bug.BugKey, bug.Title, bug.Status }));
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<object>>> ChangeStatus(Guid id, [FromBody] ChangeBugStatusRequest req, CancellationToken ct)
    {
        var bug = await _db.BugReports.FirstOrDefaultAsync(b => b.Id == id, ct)
                  ?? throw new NotFoundException("Bug report not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(bug.OrganizationId, OrganizationRole.Developer, ct);

        var oldStatus = bug.Status;
        bug.Status = req.Status;
        var now = DateTime.UtcNow;
        if (req.Status == BugStatus.Reproduced) bug.ReproducedAt = now;
        else if (req.Status == BugStatus.Fixed) bug.FixedAt = now;
        else if (req.Status == BugStatus.Verified) bug.VerifiedAt = now;
        else if (req.Status == BugStatus.Closed) bug.ClosedAt = now;
        else if (req.Status == BugStatus.Reopened) bug.ReopenCount++;

        var actorId = _currentUser.UserId!.Value;
        _db.BugHistory.Add(new BugHistory
        {
            OrganizationId = bug.OrganizationId,
            BugReportId = bug.Id,
            ActorUserId = actorId,
            Action = "StatusChanged",
            FieldName = "Status",
            OldValue = oldStatus.ToString(),
            NewValue = req.Status.ToString(),
            Notes = req.Notes
        });

        await _db.SaveChangesAsync(ct);

        if (bug.ReporterId != actorId)
        {
            await _notifications.DispatchAsync(
                bug.OrganizationId, bug.ReporterId, actorId,
                req.Status == BugStatus.Reopened ? NotificationType.BugReopened :
                req.Status == BugStatus.Verified ? NotificationType.BugVerified : NotificationType.BugStatusChanged,
                $"{bug.BugKey} moved to {req.Status}",
                $"Bug '{bug.Title}' status changed from {oldStatus} to {req.Status}.",
                "BugReport", bug.Id, $"/bugs/{bug.Id}", ct);
        }

        return Ok(ApiResponse<object>.Ok(new { bug.Id, bug.Status }));
    }

    [HttpPut("{id:guid}/assign")]
    public async Task<ActionResult<ApiResponse<object>>> Assign(Guid id, [FromBody] AssignBugRequest req, CancellationToken ct)
    {
        var bug = await _db.BugReports.FirstOrDefaultAsync(b => b.Id == id, ct)
                  ?? throw new NotFoundException("Bug report not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(bug.OrganizationId, OrganizationRole.Developer, ct);

        var actorId = _currentUser.UserId!.Value;
        bug.AssigneeId = req.AssigneeId;
        if (req.AssigneeId.HasValue && bug.Status == BugStatus.New) bug.Status = BugStatus.Assigned;

        if (req.AssigneeId.HasValue)
        {
            var isProjectMember = await _db.ProjectMembers.AnyAsync(
                pm => pm.ProjectId == bug.ProjectId && pm.UserId == req.AssigneeId.Value, ct);
            if (!isProjectMember)
            {
                var orgMember = await _db.OrganizationMembers.AsNoTracking()
                    .FirstOrDefaultAsync(m => m.OrganizationId == bug.OrganizationId && m.UserId == req.AssigneeId.Value && m.IsActive, ct);
                if (orgMember is not null)
                {
                    _db.ProjectMembers.Add(new ProjectMember
                    {
                        OrganizationId = bug.OrganizationId,
                        ProjectId = bug.ProjectId,
                        UserId = req.AssigneeId.Value,
                        AssignedRole = orgMember.Role,
                        AssignedByUserId = actorId
                    });
                }
            }

            _db.BugAssignments.Add(new BugAssignment
            {
                OrganizationId = bug.OrganizationId,
                BugReportId = bug.Id,
                AssignedToUserId = req.AssigneeId.Value,
                AssignedByUserId = actorId
            });
        }

        _db.BugHistory.Add(new BugHistory
        {
            OrganizationId = bug.OrganizationId,
            BugReportId = bug.Id,
            ActorUserId = actorId,
            Action = "Assigned",
            NewValue = req.AssigneeId?.ToString() ?? "Unassigned",
            Notes = req.Notes
        });
        await _db.SaveChangesAsync(ct);

        if (req.AssigneeId.HasValue && req.AssigneeId.Value != actorId)
        {
            await _notifications.DispatchAsync(
                bug.OrganizationId, req.AssigneeId.Value, actorId, NotificationType.BugAssigned,
                $"Assigned {bug.BugKey}", $"You were assigned to '{bug.Title}'.",
                "BugReport", bug.Id, $"/bugs/{bug.Id}", ct);
        }

        return Ok(ApiResponse<object>.Ok(new { bug.Id, bug.AssigneeId, bug.Status }));
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<ApiResponse<object>>> AddComment(Guid id, [FromBody] AddBugCommentRequest req, CancellationToken ct)
    {
        var bug = await _db.BugReports.FirstOrDefaultAsync(b => b.Id == id, ct)
                  ?? throw new NotFoundException("Bug report not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(bug.OrganizationId, null, ct);

        var actorId = _currentUser.UserId!.Value;
        var comment = new BugComment
        {
            OrganizationId = bug.OrganizationId,
            BugReportId = bug.Id,
            AuthorId = actorId,
            Content = req.Content.Trim(),
            MentionedUserIdsJson = req.MentionedUserIds is not null ? JsonSerializer.Serialize(req.MentionedUserIds) : null
        };
        _db.BugComments.Add(comment);
        await _db.SaveChangesAsync(ct);

        if (bug.ReporterId != actorId)
        {
            await _notifications.DispatchAsync(
                bug.OrganizationId, bug.ReporterId, actorId, NotificationType.CommentAdded,
                $"New comment on {bug.BugKey}", req.Content.Length > 100 ? req.Content[..100] + "..." : req.Content,
                "BugReport", bug.Id, $"/bugs/{bug.Id}", ct);
        }

        return Ok(ApiResponse<object>.Ok(new { comment.Id, comment.Content, comment.CreatedAt }));
    }
}
