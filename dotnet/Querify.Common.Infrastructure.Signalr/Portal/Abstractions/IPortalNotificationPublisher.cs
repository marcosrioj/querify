using Querify.Common.Infrastructure.Signalr.Portal.Models;

namespace Querify.Common.Infrastructure.Signalr.Portal.Abstractions;

public interface IPortalNotificationPublisher
{
    Task PublishAsync(PortalNotificationEnvelope envelope, CancellationToken cancellationToken);
}
