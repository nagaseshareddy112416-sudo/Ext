using Reproduce.Domain.Enums;

namespace Reproduce.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    Guid? ActiveOrganizationId { get; }
    bool IsAuthenticated { get; }
    bool IsSuperAdmin { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
}

public interface ITenantAuthorizationService
{
    Task<bool> IsSuperAdminAsync(CancellationToken ct = default);
    Task EnsureSuperAdminAsync(CancellationToken ct = default);
    Task<OrganizationRole> EnsureOrganizationAccessAsync(Guid organizationId, OrganizationRole? minimumRole = null, CancellationToken ct = default);
    Task<Guid> ResolveAndAuthorizeOrganizationAsync(Guid? requestedOrgId = null, OrganizationRole? minimumRole = null, CancellationToken ct = default);
    Task EnsureProjectAccessAsync(Guid projectId, OrganizationRole? minimumRole = null, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>?> GetAuthorizedProjectIdsAsync(Guid organizationId, CancellationToken ct = default);
}

public interface IPermissionService
{
    Task<IReadOnlyList<string>> GetEffectivePermissionsAsync(Guid? organizationId = null, Guid? projectId = null, CancellationToken ct = default);
    Task EnsurePermissionAsync(string permission, Guid? organizationId = null, Guid? projectId = null, CancellationToken ct = default);
    Task SeedRolesAndPermissionsAsync(CancellationToken ct = default);
}

public interface IStorageService
{
    Task<string> UploadAsync(string path, Stream content, string contentType, CancellationToken ct = default);
    Task<string> GetSignedUrlAsync(string path, int expiresInSeconds = 3600, CancellationToken ct = default);
    Task DeleteAsync(string path, CancellationToken ct = default);
}

public interface INotificationDispatcher
{
    Task DispatchAsync(
        Guid organizationId,
        Guid recipientUserId,
        Guid? actorUserId,
        NotificationType type,
        string title,
        string message,
        string? entityType = null,
        Guid? entityId = null,
        string? actionUrl = null,
        CancellationToken ct = default);

    Task BroadcastToOrganizationAsync(
        Guid organizationId,
        string eventName,
        object payload,
        CancellationToken ct = default);
}
