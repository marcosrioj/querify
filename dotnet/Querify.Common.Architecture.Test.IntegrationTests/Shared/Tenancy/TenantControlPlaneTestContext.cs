using Querify.Common.Architecture.Test.IntegrationTests.Shared.Configuration;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Session;
using Querify.Common.EntityFramework.Tenant;

namespace Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;

public sealed class TenantControlPlaneTestContext : IDisposable
{
    private readonly SqliteInMemoryDatabase _database;

    private TenantControlPlaneTestContext(TenantDbContext dbContext, SqliteInMemoryDatabase database)
    {
        DbContext = dbContext;
        _database = database;
    }

    public TenantDbContext DbContext { get; }

    public static TenantControlPlaneTestContext Create(Guid tenantId)
    {
        var database = new SqliteInMemoryDatabase();
        var sessionService = new IntegrationTestSessionService(tenantId, Guid.NewGuid());
        var configuration = IntegrationTestConfigurationFactory.Create();

        var dbContext = SqliteInMemoryDbContextFactory.Create<TenantDbContext>(
            database,
            options => new TenantDbContext(
                options,
                sessionService,
                configuration));

        return new TenantControlPlaneTestContext(dbContext, database);
    }

    public void Dispose()
    {
        DbContext.Dispose();
        _database.Dispose();
    }
}
