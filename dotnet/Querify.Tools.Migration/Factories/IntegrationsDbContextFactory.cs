using Querify.Common.EntityFramework.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Tools.Migration.Configuration;
using Querify.Tools.Migration.Services;
using Querify.Tools.Migration.Utilities;

namespace Querify.Tools.Migration.Factories;

public sealed class IntegrationsDbContextFactory : IDesignTimeDbContextFactory<IntegrationsDbContext>
{
    public IntegrationsDbContext CreateDbContext(string[] args)
    {
        var configuration = MigrationsConfiguration.Build(SolutionRootLocator.Find());
        return Create(PostgresConnections.Read(configuration, "TenantDb").ConnectionString);
    }

    internal static IntegrationsDbContext Create(string connection)
    {
        var options = new DbContextOptionsBuilder<IntegrationsDbContext>()
            .UseNpgsql(connection, IntegrationsDbContext.ConfigurePostgres)
            .Options;

        return new IntegrationsDbContext(options, new MigrationsSessionService());
    }
}
