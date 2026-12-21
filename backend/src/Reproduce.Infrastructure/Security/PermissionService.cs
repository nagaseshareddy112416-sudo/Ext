using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Common;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Security;

public class PermissionService : IPermissionService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;

    public PermissionService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
    }

    public async Task<IReadOnlyList<string>> GetEffectivePermissionsAsync(
        Guid? organizationId = null,
        Guid? projectId = null,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId;
        if (!userId.HasValue) return Array.Empty<string>();

        if (await _tenantAuth.IsSuperAdminAsync(ct))
            return PermissionCatalog.GetPermissionsForRoleKey("super_admin");

        var orgId = organizationId ?? _currentUser.ActiveOrganizationId;
        if (!orgId.HasValue || orgId.Value == Guid.Empty)
        {
            var first = await _db.OrganizationMembers.AsNoTracking()
                .Where(m => m.UserId == userId.Value && m.IsActive)
                .OrderBy(m => m.JoinedAt)
                .FirstOrDefaultAsync(ct);
            if (first is null) return new[] { PermissionCatalog.SettingsProfile };
            orgId = first.OrganizationId;
        }

        var member = await _db.OrganizationMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrganizationId == orgId.Value && m.UserId == userId.Value && m.IsActive, ct);
        if (member is null) return Array.Empty<string>();

        var effectiveRole = member.Role;
        if (projectId.HasValue && projectId.Value != Guid.Empty && effectiveRole > OrganizationRole.Administrator)
        {
            var projMember = await _db.ProjectMembers.AsNoTracking()
                .FirstOrDefaultAsync(pm => pm.ProjectId == projectId.Value && pm.UserId == userId.Value, ct);
            if (projMember is not null)
                effectiveRole = projMember.AssignedRole;
        }

        var roleKey = PermissionCatalog.MapRoleKey(effectiveRole, false);
        var dbPerms = await _db.RolePermissions
            .AsNoTracking()
            .Where(rp => rp.Role.Key == roleKey)
            .Select(rp => rp.Permission.Key)
            .ToListAsync(ct);

        return dbPerms.Count > 0 ? dbPerms : PermissionCatalog.GetPermissionsForRoleKey(roleKey);
    }

    public async Task EnsurePermissionAsync(
        string permission,
        Guid? organizationId = null,
        Guid? projectId = null,
        CancellationToken ct = default)
    {
        if (await _tenantAuth.IsSuperAdminAsync(ct)) return;

        if (projectId.HasValue && projectId.Value != Guid.Empty)
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
        else if (organizationId.HasValue && organizationId.Value != Guid.Empty)
            await _tenantAuth.EnsureOrganizationAccessAsync(organizationId.Value, null, ct);

        var perms = await GetEffectivePermissionsAsync(organizationId, projectId, ct);
        if (!perms.Contains(permission, StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException($"Missing required permission: {permission}");
    }

    public async Task SeedRolesAndPermissionsAsync(CancellationToken ct = default)
    {
        var roleDefs = new (string Key, string Name, string Scope, string Desc)[]
        {
            ("super_admin", "Super Admin", "platform", "Full platform-level control across all organizations"),
            ("org_admin", "Organization Admin", "organization", "Full control over assigned organization and its projects"),
            ("team_lead", "Team Lead", "project", "Manage assigned projects, tasks, and team testing"),
            ("tester", "Employee / Tester", "project", "Execute tests, submit bugs, and view assigned tasks")
        };

        var existingRoles = await _db.Roles.ToListAsync(ct);
        foreach (var rd in roleDefs)
        {
            if (existingRoles.All(r => r.Key != rd.Key))
            {
                var r = new Role { Key = rd.Key, Name = rd.Name, Scope = rd.Scope, Description = rd.Desc, IsSystem = true };
                _db.Roles.Add(r);
                existingRoles.Add(r);
            }
        }

        var existingPerms = await _db.Permissions.ToListAsync(ct);
        foreach (var pd in PermissionCatalog.All)
        {
            if (existingPerms.All(p => p.Key != pd.Key))
            {
                var p = new Permission { Key = pd.Key, Category = pd.Category, Description = pd.Description };
                _db.Permissions.Add(p);
                existingPerms.Add(p);
            }
        }

        await _db.SaveChangesAsync(ct);

        var existingMappings = await _db.RolePermissions
            .Select(rp => new { rp.RoleId, rp.PermissionId })
            .ToListAsync(ct);
        var mapSet = existingMappings.Select(x => (x.RoleId, x.PermissionId)).ToHashSet();

        foreach (var role in existingRoles)
        {
            var permKeys = PermissionCatalog.GetPermissionsForRoleKey(role.Key);
            foreach (var pk in permKeys)
            {
                var perm = existingPerms.FirstOrDefault(p => p.Key == pk);
                if (perm is not null && !mapSet.Contains((role.Id, perm.Id)))
                {
                    _db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = perm.Id });
                    mapSet.Add((role.Id, perm.Id));
                }
            }
        }

        await _db.SaveChangesAsync(ct);
    }
}
