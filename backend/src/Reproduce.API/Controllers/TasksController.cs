using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Common;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/tasks")]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IPermissionService _perms;

    public TasksController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IPermissionService perms)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _perms = perms;
    }

    public record CreateTaskRequest(Guid ProjectId, string Title, string? Description, Guid AssignedToUserId, BugPriority Priority = BugPriority.Normal, DateTime? DueDate = null, Guid? SessionId = null);
    public record UpdateTaskStatusRequest(TestingTaskStatus Status);

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetTasks(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        [FromQuery] bool? assignedToMe,
        CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        await _perms.EnsurePermissionAsync(PermissionCatalog.TaskView, orgId, projectId, ct);

        var userId = _currentUser.UserId!.Value;
        var role = await _tenantAuth.EnsureOrganizationAccessAsync(orgId, null, ct);
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);

        var query = _db.TestingTasks.AsNoTracking().Where(t => t.OrganizationId == orgId);
        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            query = query.Where(t => t.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            query = query.Where(t => allowedProjectIds.Contains(t.ProjectId));
        }

        // Testers/Employees only see their own assigned tasks
        if (assignedToMe == true || (!await _tenantAuth.IsSuperAdminAsync(ct) && role > OrganizationRole.QaLead))
        {
            query = query.Where(t => t.AssignedToUserId == userId);
        }

        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => (object)new
            {
                t.Id,
                t.ProjectId,
                ProjectName = t.Project.Name,
                t.SessionId,
                t.Title,
                t.Description,
                t.AssignedToUserId,
                AssignedToName = t.AssignedToUser.FullName,
                t.AssignedByUserId,
                AssignedByName = t.AssignedByUser.FullName,
                t.Status,
                t.Priority,
                t.DueDate,
                t.CompletedAt,
                t.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(items));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> CreateTask([FromBody] CreateTaskRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _perms.EnsurePermissionAsync(PermissionCatalog.TaskAssign, project.OrganizationId, req.ProjectId, ct);

        var assigneeInOrg = await _db.OrganizationMembers.AsNoTracking()
            .AnyAsync(m => m.OrganizationId == project.OrganizationId && m.UserId == req.AssignedToUserId && m.IsActive, ct);
        if (!assigneeInOrg)
            return BadRequest(ApiResponse<object>.Fail("Assignee must be an active member of the organization."));

        var task = new TestingTask
        {
            OrganizationId = project.OrganizationId,
            ProjectId = req.ProjectId,
            SessionId = req.SessionId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim(),
            AssignedToUserId = req.AssignedToUserId,
            AssignedByUserId = _currentUser.UserId!.Value,
            Status = TestingTaskStatus.Pending,
            Priority = req.Priority,
            DueDate = req.DueDate
        };

        _db.TestingTasks.Add(task);
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { task.Id, task.Title, task.Status, task.ProjectId }));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateStatus(Guid id, [FromBody] UpdateTaskStatusRequest req, CancellationToken ct)
    {
        var task = await _db.TestingTasks.FirstOrDefaultAsync(t => t.Id == id, ct)
                   ?? throw new NotFoundException("Task not found.");
        await _perms.EnsurePermissionAsync(PermissionCatalog.TaskUpdate, task.OrganizationId, task.ProjectId, ct);

        var userId = _currentUser.UserId!.Value;
        var role = await _tenantAuth.EnsureOrganizationAccessAsync(task.OrganizationId, null, ct);
        if (!await _tenantAuth.IsSuperAdminAsync(ct) && role > OrganizationRole.QaLead && task.AssignedToUserId != userId)
            throw new ForbiddenException("You can only update your own assigned tasks.");

        task.Status = req.Status;
        task.CompletedAt = req.Status == TestingTaskStatus.Completed ? DateTime.UtcNow : null;
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { task.Id, task.Status, task.CompletedAt }));
    }
}
