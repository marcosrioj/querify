using Querify.Common.Infrastructure.Core.Abstractions;

namespace Querify.Tools.Migration.Services;

internal sealed class MigrationsSessionService : ISessionService
{
    public Guid GetTenantId() => Guid.Empty;
    public Guid GetUserId() => Guid.Empty;
    public string? GetUserName() => "migration";
}
