using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Session;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.TaskItem.Extensions;

namespace Querify.Planning.Portal.Test.IntegrationTests;

internal sealed class PlanningFixture : IDisposable
{
    private readonly SqliteInMemoryDatabase database = new();
    public Guid Tenant { get; } = Guid.NewGuid();
    public Guid User { get; } = Guid.NewGuid();

    public ServiceProvider Open(Guid? tenant = null, Guid? user = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddScoped<ISessionService>(_ => new IntegrationTestSessionService(tenant ?? Tenant, user ?? User));
        var postgres = Environment.GetEnvironmentVariable("QUERIFY_PLANNING_TEST_DB");
        services.AddDbContext<PlanningDbContext>(options =>
        {
            if (postgres == null) options.UseSqlite(database.Connection);
            else options.UseNpgsql(postgres, PlanningDbContext.ConfigurePostgres);
        });
        services.AddPlanningBusiness();
        var provider = services.BuildServiceProvider();
        var db = provider.GetRequiredService<PlanningDbContext>();
        if (postgres == null) db.Database.EnsureCreated();

        return provider;
    }

    public void Dispose() => database.Dispose();
}
