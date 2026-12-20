using Querify.Common.EntityFramework.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.Tools.Migration.Configuration;
using Querify.Tools.Migration.Services;
using Querify.Tools.Migration.Utilities;

namespace Querify.Tools.Migration.Factories;

public sealed class QnADbContextFactory : IDesignTimeDbContextFactory<QnADbContext>
{
    public QnADbContext CreateDbContext(string[] args)
    {
        var configuration = MigrationsConfiguration.Build(SolutionRootLocator.Find());
        return Create(PostgresConnections.Read(configuration, "QnADb").ConnectionString);
    }

    internal static QnADbContext Create(string connection)
    {
        var options = new DbContextOptionsBuilder<QnADbContext>()
            .UseNpgsql(connection)
            .Options;

        return new QnADbContext(options, new MigrationsSessionService());
    }
}
