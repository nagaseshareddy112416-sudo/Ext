using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Security;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var val = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue("sub");
            return Guid.TryParse(val, out var id) ? id : null;
        }
    }

    public string? Email => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);

    public Guid? ActiveOrganizationId
    {
        get
        {
            var header = _httpContextAccessor.HttpContext?.Request?.Headers["X-Organization-Id"].FirstOrDefault();
            if (Guid.TryParse(header, out var orgId)) return orgId;
            var claim = _httpContextAccessor.HttpContext?.User?.FindFirstValue("org_id");
            return Guid.TryParse(claim, out var claimOrgId) ? claimOrgId : null;
        }
    }

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;
    public bool IsSuperAdmin => string.Equals(_httpContextAccessor.HttpContext?.User?.FindFirstValue("is_super_admin"), "true", StringComparison.OrdinalIgnoreCase);
    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();
    public string? UserAgent => _httpContextAccessor.HttpContext?.Request?.Headers.UserAgent.FirstOrDefault();
}

public class TenantAuthorizationService : ITenantAuthorizationService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public TenantAuthorizationService(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<bool> IsSuperAdminAsync(CancellationToken ct = default)
    {
        var userId = _currentUser.UserId;
        if (!userId.HasValue) return false;
        return await _db.Users.AsNoTracking().AnyAsync(u => u.Id == userId.Value && u.IsSuperAdmin && u.IsActive, ct);
    }

    public async Task EnsureSuperAdminAsync(CancellationToken ct = default)
    {
        if (!await IsSuperAdminAsync(ct))
            throw new ForbiddenException("Super Admin privileges are required.");
    }

    public async Task<OrganizationRole> EnsureOrganizationAccessAsync(
        Guid organizationId,
        OrganizationRole? minimumRole = null,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException("Authentication required.");
        if (await IsSuperAdminAsync(ct))
            return OrganizationRole.Owner;

        var membership = await _db.OrganizationMembers
            .AsNoTracking()
            .Include(m => m.Organization)
            .FirstOrDefaultAsync(m => m.OrganizationId == organizationId && m.UserId == userId && m.IsActive, ct);

        if (membership is null)
            throw new ForbiddenException("You do not have access to this organization.");

        if (membership.Organization.Status == OrganizationStatus.PendingApproval)
            throw new ForbiddenException("Your organization is pending Super Admin approval.");
        if (membership.Organization.Status == OrganizationStatus.UnderReview)
            throw new ForbiddenException("Your organization registration is currently under Super Admin review.");
        if (membership.Organization.Status == OrganizationStatus.Rejected)
            throw new ForbiddenException("Your organization registration was rejected.");
        if (membership.Organization.Status == OrganizationStatus.Suspended)
            throw new ForbiddenException("Your organization has been suspended.");

        // Lower numeric enum value = higher privilege (Owner = 1 ... Viewer = 6)
        if (minimumRole.HasValue && membership.Role > minimumRole.Value)
            throw new ForbiddenException($"Requires at least {minimumRole.Value} role.");

        return membership.Role;
    }

    public async Task<Guid> ResolveAndAuthorizeOrganizationAsync(
        Guid? requestedOrgId = null,
        OrganizationRole? minimumRole = null,
        CancellationToken ct = default)
    {
        var orgId = requestedOrgId ?? _currentUser.ActiveOrganizationId;
        if (!orgId.HasValue || orgId.Value == Guid.Empty)
        {
            var userId = _currentUser.UserId ?? throw new ForbiddenException("Authentication required.");
            if (await IsSuperAdminAsync(ct))
            {
                var firstOrg = await _db.Organizations.AsNoTracking().OrderBy(o => o.CreatedAt).FirstOrDefaultAsync(ct)
                    ?? throw new ForbiddenException("No organizations exist.");
                return firstOrg.Id;
            }

            var firstMembership = await _db.OrganizationMembers
                .AsNoTracking()
                .Where(m => m.UserId == userId && m.IsActive)
                .OrderBy(m => m.JoinedAt)
                .FirstOrDefaultAsync(ct);

            if (firstMembership is null)
                throw new ForbiddenException("No active organization membership found.");

            orgId = firstMembership.OrganizationId;
        }

        await EnsureOrganizationAccessAsync(orgId.Value, minimumRole, ct);
        return orgId.Value;
    }

    public async Task EnsureProjectAccessAsync(Guid projectId, OrganizationRole? minimumRole = null, CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException("Authentication required.");
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, ct)
                      ?? throw new NotFoundException("Project not found.");

        var role = await EnsureOrganizationAccessAsync(project.OrganizationId, minimumRole, ct);
        if (await IsSuperAdminAsync(ct) || role <= OrganizationRole.Administrator)
            return;

        var assigned = await _db.ProjectMembers.AsNoTracking()
            .AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId, ct);
        if (!assigned)
            throw new ForbiddenException("You are not assigned to this project.");
    }

    public async Task<IReadOnlyList<Guid>?> GetAuthorizedProjectIdsAsync(Guid organizationId, CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException("Authentication required.");
        var role = await EnsureOrganizationAccessAsync(organizationId, null, ct);
        if (await IsSuperAdminAsync(ct) || role <= OrganizationRole.Administrator)
            return null; // Unrestricted within the organization

        return await _db.ProjectMembers
            .AsNoTracking()
            .Where(pm => pm.OrganizationId == organizationId && pm.UserId == userId)
            .Select(pm => pm.ProjectId)
            .ToListAsync(ct);
    }
}
