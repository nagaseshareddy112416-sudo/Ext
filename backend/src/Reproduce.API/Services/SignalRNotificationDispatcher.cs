using Microsoft.AspNetCore.SignalR;
using Reproduce.API.Hubs;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Services;

public class SignalRNotificationDispatcher : INotificationDispatcher
{
    private readonly IApplicationDbContext _db;
    private readonly IHubContext<NotificationsHub> _hub;

    public SignalRNotificationDispatcher(IApplicationDbContext db, IHubContext<NotificationsHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    public async Task DispatchAsync(
        Guid organizationId,
        Guid recipientUserId,
        Guid? actorUserId,
        NotificationType type,
        string title,
        string message,
        string? entityType = null,
        Guid? entityId = null,
        string? actionUrl = null,
        CancellationToken ct = default)
    {
        var notification = new Notification
        {
            OrganizationId = organizationId,
            RecipientUserId = recipientUserId,
            ActorUserId = actorUserId,
            Type = type,
            Title = title,
            Message = message,
            EntityType = entityType,
            EntityId = entityId,
            ActionUrl = actionUrl
        };

        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(ct);

        await _hub.Clients.User(recipientUserId.ToString()).SendAsync("NotificationReceived", new
        {
            notification.Id,
            notification.OrganizationId,
            notification.Type,
            notification.Title,
            notification.Message,
            notification.EntityType,
            notification.EntityId,
            notification.ActionUrl,
            notification.IsRead,
            notification.CreatedAt
        }, ct);
    }

    public async Task BroadcastToOrganizationAsync(
        Guid organizationId,
        string eventName,
        object payload,
        CancellationToken ct = default)
    {
        await _hub.Clients.Group($"org:{organizationId}").SendAsync(eventName, payload, ct);
    }
}
