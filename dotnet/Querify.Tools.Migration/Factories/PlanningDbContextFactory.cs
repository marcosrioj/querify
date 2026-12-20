using Querify.Common.EntityFramework.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Tools.Migration.Configuration;
using Querify.Tools.Migration.Services;
using Querify.Tools.Migration.Utilities;

namespace Querify.Tools.Migration.Factories;

public sealed class PlanningDbContextFactory : IDesignTimeDbContextFactory<PlanningDbContext>
{
    public PlanningDbContext CreateDbContext(string[] args)
    {
        var configuration = MigrationsConfiguration.Build(SolutionRootLocator.Find());
        return Create(PostgresConnections.Read(configuration, "PlanningDb").ConnectionString);
    }

    internal static PlanningDbContext Create(string connection)
    {
        var options = new DbContextOptionsBuilder<PlanningDbContext>()
            .UseNpgsql(connection, PlanningDbContext.ConfigurePostgres)
            .Options;

        return new PlanningDbContext(options, new MigrationsSessionService());
    }
}
