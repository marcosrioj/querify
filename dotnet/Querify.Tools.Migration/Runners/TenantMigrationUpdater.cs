using Querify.Common.EntityFramework.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Querify.Common.EntityFramework.Tenant;
using Querify.Models.Common.Enums;
using Querify.Tools.Migration.Factories;

namespace Querify.Tools.Migration.Runners;

internal static class TenantMigrationUpdater
{
    public static void ApplyAll(IConfiguration configuration, ModuleEnum module)
    {
        var targets = GetTargets(configuration, module);
        Console.WriteLine($"Applying migrations for {module} ({targets.Count} database(s))...");

        for (var index = 0; index < targets.Count; index++)
        {
            var connection = targets[index].ConnectionString;
            Console.WriteLine($"[{index + 1}/{targets.Count}] Updating {module} database...");
            using DbContext context = module switch
            {
                ModuleEnum.Tenant => TenantDbContextFactory.Create(connection, configuration),
                ModuleEnum.Integrations => IntegrationsDbContextFactory.Create(connection),
                ModuleEnum.QnA => QnADbContextFactory.Create(connection),
                ModuleEnum.Planning => PlanningDbContextFactory.Create(connection),
                _ => throw new InvalidOperationException($"Database update is not supported for {module}.")
            };

            context.Database.Migrate();
        }

        Console.WriteLine("Database update completed.");
    }

    private static IReadOnlyList<NpgsqlConnectionStringBuilder> GetTargets(IConfiguration configuration, ModuleEnum module)
    {
        var controlPlane = PostgresConnections.Read(configuration, "TenantDb");
        if (module is ModuleEnum.Tenant or ModuleEnum.Integrations)
            return [controlPlane];

        using var tenants = TenantDbContextFactory.Create(controlPlane.ConnectionString, configuration);
        var targets = WorkspaceRoutes(tenants, module)
            .AsEnumerable()
            .Select(value => PostgresConnections.Parse(value, $"{module} workspace route"))
            .DistinctBy(route => (route.Host, route.Port, route.Database, route.SearchPath))
            .ToList();

        if (targets.Count == 0)
            throw new InvalidOperationException($"No configured database for {module}.");

        return targets;
    }

    internal static IQueryable<string> WorkspaceRoutes(TenantDbContext tenants, ModuleEnum module)
    {
        var current = tenants.TenantConnections
            .Where(connection => connection.Module == module && connection.IsCurrent)
            .Select(connection => connection.ConnectionString);
        var primary = tenants.Tenants
            .Where(tenant => tenant.Module == module)
            .Select(tenant => tenant.ConnectionString);

        return current.Concat(primary);
    }
}
