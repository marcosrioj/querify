using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Querify.Common.Infrastructure.Signalr.Portal.Abstractions;
using Querify.Common.Infrastructure.Signalr.Portal.Hubs;
using Querify.Common.Infrastructure.Signalr.Portal.Models;
using Querify.Common.Infrastructure.Signalr.Portal.Options;
using Querify.Common.Infrastructure.Core.Abstractions;

namespace Querify.Common.Infrastructure.Signalr.Portal.Publishers;

public sealed class SignalRPortalNotificationPublisher(
    IHubContext<PortalNotificationsHub> hubContext,
    ITenantMembership membership,
    IOptions<PortalSignalROptions> options)
    : IPortalNotificationPublisher
{
    public async Task PublishAsync(PortalNotificationEnvelope envelope, CancellationToken cancellationToken)
    {
        // Membership can change during a long-lived SignalR connection.
        var users = await membership.GetMemberIds(envelope.TenantId, cancellationToken);
        if (users.Length == 0) return;
        await hubContext.Clients.Groups(users.Select(PortalNotificationGroups.User).ToArray())
            .SendAsync(options.Value.NotificationClientMethod, envelope, cancellationToken);
    }
}
