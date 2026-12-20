using Querify.Common.EntityFramework.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Querify.Common.EntityFramework.Tenant;
using Querify.Tools.Migration.Configuration;
using Querify.Tools.Migration.Services;
using Querify.Tools.Migration.Utilities;

namespace Querify.Tools.Migration.Factories;

public sealed class TenantDbContextFactory : IDesignTimeDbContextFactory<TenantDbContext>
{
    public TenantDbContext CreateDbContext(string[] args)
    {
        var configuration = MigrationsConfiguration.Build(SolutionRootLocator.Find());
        return Create(PostgresConnections.Read(configuration, "TenantDb").ConnectionString, configuration);
    }

    internal static TenantDbContext Create(string connection, IConfiguration configuration)
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>()
            .UseNpgsql(connection)
            .Options;

        return new TenantDbContext(options, new MigrationsSessionService(), configuration);
    }
}
