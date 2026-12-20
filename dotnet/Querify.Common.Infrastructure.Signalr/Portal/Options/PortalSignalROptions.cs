using Microsoft.Extensions.Configuration;

namespace Querify.Common.Infrastructure.Signalr.Portal.Options;

public sealed class PortalSignalROptions
{
    public const string SectionName = "PortalSignalR";
    public const string DefaultNotificationsHubPath = "/api/qna/hubs/portal-notifications";
    public const string DefaultNotificationClientMethod = "portalNotification";

    public string NotificationsHubPath { get; set; } = DefaultNotificationsHubPath;
    public string NotificationClientMethod { get; set; } = DefaultNotificationClientMethod;

    public static PortalSignalROptions FromConfiguration(IConfiguration configuration)
    {
        var options = configuration.GetSection(SectionName).Get<PortalSignalROptions>() ?? new PortalSignalROptions();
        options.Normalize();

        return options;
    }

    internal void Normalize()
    {
        if (string.IsNullOrWhiteSpace(NotificationsHubPath))
        {
            NotificationsHubPath = DefaultNotificationsHubPath;
        }

        if (string.IsNullOrWhiteSpace(NotificationClientMethod))
        {
            NotificationClientMethod = DefaultNotificationClientMethod;
        }
    }
}
