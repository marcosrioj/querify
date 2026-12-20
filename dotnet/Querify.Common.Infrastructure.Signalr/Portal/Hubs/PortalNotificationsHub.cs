using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Signalr.Portal.Models;

namespace Querify.Common.Infrastructure.Signalr.Portal.Hubs;

[Authorize]
public sealed class PortalNotificationsHub(ISessionService session) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, PortalNotificationGroups.User(session.GetUserId()),
            Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}
