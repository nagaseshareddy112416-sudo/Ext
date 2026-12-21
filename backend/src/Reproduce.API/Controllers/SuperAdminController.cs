using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/super-admin")]
[Authorize]
public class SuperAdminController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly INotificationDispatcher _notifications;

    public SuperAdminController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        INotificationDispatcher notifications)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _notifications = notifications;
    }

    public record RejectOrganizationRequest(string? Reason);
    public record UpdateOrganizationStatusRequest(OrganizationStatus Status);

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<object>>> GetPlatformDashboard(CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);

        var orgs = await _db.Organizations.AsNoTracking()
            .Select(o => new { o.Id, o.Name, o.Status, o.CreatedAt })
            .ToListAsync(ct);

        var totalProjects = await _db.Projects.AsNoTracking().CountAsync(ct);
        var totalUsers = await _db.Users.AsNoTracking().CountAsync(ct);
        var totalBugs = await _db.BugReports.AsNoTracking().CountAsync(ct);
        var totalSessions = await _db.BrowserSessions.AsNoTracking().CountAsync(ct);

        return Ok(ApiResponse<object>.Ok(new
        {
            TotalOrganizations = orgs.Count,
            PendingApprovals = orgs.Count(o => o.Status == OrganizationStatus.PendingApproval),
            ActiveOrganizations = orgs.Count(o => o.Status == OrganizationStatus.Active),
            SuspendedOrganizations = orgs.Count(o => o.Status == OrganizationStatus.Suspended),
            RejectedOrganizations = orgs.Count(o => o.Status == OrganizationStatus.Rejected),
            TotalProjects = totalProjects,
            TotalUsers = totalUsers,
            TotalBugs = totalBugs,
            TotalSessions = totalSessions
        }));
    }

    [HttpGet("organizations")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetAllOrganizations(
        [FromQuery] OrganizationStatus? status,
        CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);

        var query = _db.Organizations.AsNoTracking();
        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);

        var items = await query
            .OrderByDescending(o => o.Status == OrganizationStatus.PendingApproval)
            .ThenByDescending(o => o.CreatedAt)
            .Select(o => new
            {
                o.Id,
                o.Name,
                o.Slug,
                o.Description,
                o.PlanTier,
                o.Status,
                o.RejectionReason,
                o.ApprovedAt,
                o.CreatedAt,
                MemberCount = o.Members.Count(m => m.IsActive),
                ProjectCount = o.Projects.Count(),
                Admin = o.Members
                    .Where(m => m.Role == OrganizationRole.Owner || m.Role == OrganizationRole.Administrator)
                    .OrderBy(m => m.Role)
                    .Select(m => new { m.User.Id, m.User.FullName, m.User.Email })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(items));
    }

    [HttpPost("organizations/{id:guid}/approve")]
    public async Task<ActionResult<ApiResponse<object>>> ApproveOrganization(Guid id, CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct)
                  ?? throw new NotFoundException("Organization not found.");

        org.Status = OrganizationStatus.Active;
        org.RejectionReason = null;
        org.ApprovedAt = DateTime.UtcNow;
        org.ApprovedByUserId = _currentUser.UserId;
        await _db.SaveChangesAsync(ct);

        var ownerId = await _db.OrganizationMembers.AsNoTracking()
            .Where(m => m.OrganizationId == id && m.Role == OrganizationRole.Owner)
            .Select(m => m.UserId)
            .FirstOrDefaultAsync(ct);
        if (ownerId != Guid.Empty)
        {
            await _notifications.DispatchAsync(
                id, ownerId, _currentUser.UserId, NotificationType.OrganizationRegistration,
                "Organization Approved",
                $"{org.Name} has been approved by the Super Admin. Your workspace is now active.",
                "Organization", id, "/dashboard", ct);
        }

        return Ok(ApiResponse<object>.Ok(new { org.Id, org.Status }, "Organization approved."));
    }

    [HttpPost("organizations/{id:guid}/reject")]
    public async Task<ActionResult<ApiResponse<object>>> RejectOrganization(Guid id, [FromBody] RejectOrganizationRequest? req, CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct)
                  ?? throw new NotFoundException("Organization not found.");

        org.Status = OrganizationStatus.Rejected;
        org.RejectionReason = string.IsNullOrWhiteSpace(req?.Reason) ? "Registration rejected by Super Admin." : req!.Reason.Trim();
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { org.Id, org.Status, org.RejectionReason }, "Organization rejected."));
    }

    [HttpPost("organizations/{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateStatus(Guid id, [FromBody] UpdateOrganizationStatusRequest req, CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct)
                  ?? throw new NotFoundException("Organization not found.");

        org.Status = req.Status;
        if (req.Status == OrganizationStatus.Active)
        {
            org.RejectionReason = null;
            org.ApprovedAt ??= DateTime.UtcNow;
            org.ApprovedByUserId ??= _currentUser.UserId;
        }
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { org.Id, org.Status }, "Organization status updated."));
    }

    [HttpGet("projects")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetAllProjects(
        [FromQuery] Guid? organizationId,
        CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var query = _db.Projects.AsNoTracking();
        if (organizationId.HasValue)
            query = query.Where(p => p.OrganizationId == organizationId.Value);

        var projects = await query
            .OrderBy(p => p.Organization.Name).ThenBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.OrganizationId,
                OrganizationName = p.Organization.Name,
                p.Name,
                p.Key,
                p.BaseUrl,
                OpenBugCount = p.BugReports.Count(b => b.Status != BugStatus.Closed && b.Status != BugStatus.Verified),
                SessionCount = p.Sessions.Count(),
                p.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(projects));
    }

    [HttpGet("users")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetAllUsers(
        [FromQuery] Guid? organizationId,
        CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var query = _db.OrganizationMembers.AsNoTracking();
        if (organizationId.HasValue)
            query = query.Where(m => m.OrganizationId == organizationId.Value);

        var users = await query
            .OrderBy(m => m.Organization.Name).ThenBy(m => m.Role)
            .Select(m => new
            {
                m.UserId,
                m.User.Email,
                m.User.FullName,
                m.User.IsSuperAdmin,
                m.OrganizationId,
                OrganizationName = m.Organization.Name,
                OrganizationStatus = m.Organization.Status,
                m.Role,
                m.IsActive,
                m.JoinedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(users));
    }
}
