using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Common.Enums;

namespace Querify.Common.EntityFramework.Core;

public static class WorkspaceDatabaseExtensions
{
    public static IServiceCollection AddWorkspaceDatabase<T>(this IServiceCollection services, ModuleEnum module,
        Action<NpgsqlDbContextOptionsBuilder>? configure = null)
        where T : DbContext =>
        services.AddDbContext<T>((provider, options) =>
        {
            if (options.IsConfigured) return;
            var tenantId = provider.GetRequiredService<ISessionService>().GetTenantId();
            var routes = provider.GetRequiredService<ITenantConnectionStringProvider>();
            options.UseNpgsql(routes.GetConnectionString(tenantId, module), configure);
        });
}
