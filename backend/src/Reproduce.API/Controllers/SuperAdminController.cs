using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Services;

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
    private readonly IAuditService _audit;

    public SuperAdminController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        INotificationDispatcher notifications,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _notifications = notifications;
        _audit = audit;
    }

    public record RejectOrganizationRequest(string? Reason);
    public record ReviewOrganizationRequest(string? ReviewerNotes);
    public record UpdateOrganizationStatusRequest(OrganizationStatus Status);
    public record CreateOrgBySuperAdminRequest(
        string Name,
        string? Description,
        string? PlanTier,
        string AdminFullName,
        string AdminEmail,
        string? AdminPassword,
        string? DefaultProjectName,
        string? DefaultProjectKey,
        string? DefaultProjectUrl);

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

    [HttpPost("organizations")]
    public async Task<ActionResult<ApiResponse<object>>> CreateOrganization([FromBody] CreateOrgBySuperAdminRequest req, CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.AdminEmail))
            return BadRequest(ApiResponse<object>.Fail("Organization Name and Admin Email are required."));

        var email = req.AdminEmail.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            var pwd = string.IsNullOrWhiteSpace(req.AdminPassword) ? "12345678" : req.AdminPassword;
            user = new User
            {
                Email = email,
                FullName = string.IsNullOrWhiteSpace(req.AdminFullName) ? email.Split('@')[0] : req.AdminFullName.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(pwd),
                EmailVerified = true,
                IsActive = true
            };
            _db.Users.Add(user);
            _db.UserPreferences.Add(new UserPreference { User = user, Theme = "dark" });
        }

        var cleanSlug = new string(req.Name.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray()).Trim().Replace(' ', '-');
        if (string.IsNullOrWhiteSpace(cleanSlug)) cleanSlug = "org";

        var org = new Organization
        {
            Name = req.Name.Trim(),
            Slug = $"{cleanSlug}-{RandomNumberGenerator.GetHexString(4).ToLowerInvariant()}",
            Description = req.Description?.Trim(),
            PlanTier = string.IsNullOrWhiteSpace(req.PlanTier) ? "enterprise" : req.PlanTier.Trim().ToLowerInvariant(),
            Status = OrganizationStatus.Active,
            ApprovedAt = DateTime.UtcNow,
            ApprovedByUserId = _currentUser.UserId
        };
        var member = new OrganizationMember { Organization = org, User = user, Role = OrganizationRole.Owner, IsActive = true };

        var projName = string.IsNullOrWhiteSpace(req.DefaultProjectName) ? "Default Web App" : req.DefaultProjectName.Trim();
        var projKey = string.IsNullOrWhiteSpace(req.DefaultProjectKey) ? "APP" : req.DefaultProjectKey.Trim().ToUpperInvariant();
        var projUrl = string.IsNullOrWhiteSpace(req.DefaultProjectUrl) ? "https://staging.example.com" : req.DefaultProjectUrl.Trim();
        var project = new Project { Organization = org, Name = projName, Key = projKey, BaseUrl = projUrl, Description = "Initial project workspace" };
        var env = new ProjectEnvironment { OrganizationId = org.Id, Project = project, Name = "Staging", Type = EnvironmentType.Staging, BaseUrl = projUrl, AllowReplay = true, AllowBreakerTesting = true, IsDefault = true };

        _db.Organizations.Add(org);
        _db.OrganizationMembers.Add(member);
        _db.Projects.Add(project);
        _db.Environments.Add(env);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(org.Id, _currentUser.UserId, "OrganizationCreatedBySuperAdmin", "Organization", org.Id, null, ct);

        return Ok(ApiResponse<object>.Ok(new { org.Id, org.Name, org.Slug, org.Status }, "Organization created and activated."));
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
        var reqRecord = await _db.OrganizationRequests.FirstOrDefaultAsync(r => r.OrganizationId == id, ct);
        if (reqRecord is not null)
        {
            reqRecord.Status = OrganizationStatus.Active;
            reqRecord.ReviewedByUserId = _currentUser.UserId;
            reqRecord.ReviewedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "OrganizationApproved", "Organization", id, null, ct);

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
        var reqRecord = await _db.OrganizationRequests.FirstOrDefaultAsync(r => r.OrganizationId == id, ct);
        if (reqRecord is not null)
        {
            reqRecord.Status = OrganizationStatus.Rejected;
            reqRecord.ReviewerNotes = org.RejectionReason;
            reqRecord.ReviewedByUserId = _currentUser.UserId;
            reqRecord.ReviewedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "OrganizationRejected", "Organization", id, null, ct);

        return Ok(ApiResponse<object>.Ok(new { org.Id, org.Status, org.RejectionReason }, "Organization rejected."));
    }

    [HttpPost("organizations/{id:guid}/review")]
    public async Task<ActionResult<ApiResponse<object>>> ReviewOrganization(Guid id, [FromBody] ReviewOrganizationRequest? req, CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct)
                  ?? throw new NotFoundException("Organization not found.");

        org.Status = OrganizationStatus.UnderReview;
        var reqRecord = await _db.OrganizationRequests.FirstOrDefaultAsync(r => r.OrganizationId == id, ct);
        if (reqRecord is not null)
        {
            reqRecord.Status = OrganizationStatus.UnderReview;
            reqRecord.ReviewerNotes = req?.ReviewerNotes?.Trim();
            reqRecord.ReviewedByUserId = _currentUser.UserId;
            reqRecord.ReviewedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "OrganizationUnderReview", "Organization", id, null, ct);

        return Ok(ApiResponse<object>.Ok(new { org.Id, org.Status }, "Organization marked under review."));
    }

    [HttpGet("requests")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetRequests(CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var reqs = await _db.OrganizationRequests.AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => (object)new
            {
                r.Id, r.OrganizationId, r.OrganizationName, r.AdminEmail, r.AdminName,
                r.Status, r.Notes, r.ReviewerNotes, r.ReviewedAt, r.CreatedAt
            })
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(reqs));
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetPlatformAuditLogs(CancellationToken ct)
    {
        await _tenantAuth.EnsureSuperAdminAsync(ct);
        var logs = await _db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(100)
            .Select(a => (object)new { a.Id, a.OrganizationId, a.UserId, a.Action, a.EntityType, a.EntityId, a.IpAddress, a.CreatedAt })
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(logs));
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
