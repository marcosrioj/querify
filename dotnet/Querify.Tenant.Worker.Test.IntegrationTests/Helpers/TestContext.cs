using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Models.Common.Enums;
using Querify.Models.Tenant.Enums;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Configuration;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Session;
using Querify.Common.EntityFramework.Tenant;

namespace Querify.Tenant.Worker.Test.IntegrationTests.Helpers;

public sealed class TestContext : IDisposable
{
    private readonly SqliteInMemoryDatabase _database;

    private TestContext(TenantDbContext dbContext, SqliteInMemoryDatabase database)
    {
        DbContext = dbContext;
        _database = database;
    }

    public TenantDbContext DbContext { get; }

    public static TestContext Create()
    {
        var database = new SqliteInMemoryDatabase();
        var session = new IntegrationTestSessionService(Guid.Empty, Guid.Empty, "tenant-worker");
        var configuration = IntegrationTestConfigurationFactory.Create();
        var db = SqliteInMemoryDbContextFactory.Create<TenantDbContext>(
            database, options => new TenantDbContext(options, session, configuration));

        return new TestContext(db, database);
    }

    public static TenantUser AddMember(TenantDbContext db)
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var owner = new TenantUser
        {
            Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId, Role = TenantUserRoleType.Member,
            User = new User { Id = userId, GivenName = "User", Email = $"{userId:N}@example.test", ExternalId = userId.ToString() },
            Tenant = new Querify.Common.EntityFramework.Tenant.Entities.Tenant
            {
                Id = tenantId, Name = "My workspace", Slug = $"workspace-{tenantId:N}", Module = ModuleEnum.Planning,
                Edition = TenantEdition.Free, ConnectionString = "memory"
            }
        };
        db.TenantUsers.Add(owner);
        return owner;
    }

    public void Dispose()
    {
        DbContext.Dispose();
        _database.Dispose();
    }
}
