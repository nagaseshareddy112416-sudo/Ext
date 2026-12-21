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

    public async Task<OrganizationRole> EnsureOrganizationAccessAsync(
        Guid organizationId,
        OrganizationRole? minimumRole = null,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new ForbiddenException("Authentication required.");
        var membership = await _db.OrganizationMembers
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrganizationId == organizationId && m.UserId == userId && m.IsActive, ct);

        if (membership is null)
            throw new ForbiddenException("You do not have access to this organization.");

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
}
