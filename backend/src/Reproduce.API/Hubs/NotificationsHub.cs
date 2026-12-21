using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Reproduce.API.Hubs;

[Authorize]
public class NotificationsHub : Hub
{
    public async Task JoinOrganization(string organizationId)
    {
        if (Guid.TryParse(organizationId, out _))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"org:{organizationId}");
        }
    }

    public async Task LeaveOrganization(string organizationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"org:{organizationId}");
    }
}
