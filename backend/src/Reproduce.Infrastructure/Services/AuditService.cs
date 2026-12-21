using Reproduce.Application.Common.Interfaces;
using Reproduce.Domain.Entities;

namespace Reproduce.Infrastructure.Services;

public interface IAuditService
{
    Task LogAsync(Guid organizationId, Guid? userId, string action, string entityType, Guid? entityId = null, string? detailsJson = null, CancellationToken ct = default);
}

public class AuditService : IAuditService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditService(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task LogAsync(Guid organizationId, Guid? userId, string action, string entityType, Guid? entityId = null, string? detailsJson = null, CancellationToken ct = default)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            OrganizationId = organizationId,
            UserId = userId ?? _currentUser.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = _currentUser.IpAddress,
            UserAgent = _currentUser.UserAgent,
            DetailsJson = detailsJson
        });
        await _db.SaveChangesAsync(ct);
    }
}
