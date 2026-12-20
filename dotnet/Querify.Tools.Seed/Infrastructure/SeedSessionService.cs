using Querify.Common.Infrastructure.Core.Abstractions;

namespace Querify.Tools.Seed.Infrastructure;

public sealed class SeedSessionService(Guid userId, Guid tenantId, string? userName = "seed") : ISessionService
{
    public Guid GetTenantId()
    {
        return tenantId;
    }

    public Guid GetUserId()
    {
        return userId;
    }

    public string? GetUserName()
    {
        return userName;
    }
}
