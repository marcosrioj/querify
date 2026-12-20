namespace Querify.Common.Infrastructure.Signalr.Portal.Models;

internal static class PortalNotificationGroups
{
    public static string User(Guid userId) => $"user:{userId:N}";
}
