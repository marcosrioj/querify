using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.Tools.Seed.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Querify.Tools.Seed.Infrastructure;

public sealed class DbContextFactory : IDbContextFactory
{
    public TenantDbContext CreateTenantDbContext(
        string connectionString,
        IConfiguration configuration,
        ISessionService sessionService)
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new TenantDbContext(
            options,
            sessionService,
            configuration);
    }

    public QnADbContext CreateQnADbContext(
        string connectionString,
        ISessionService sessionService)
    {
        var options = new DbContextOptionsBuilder<QnADbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new QnADbContext(
            options,
            sessionService);
    }

    public PlanningDbContext CreatePlanningDbContext(
        string connectionString,
        ISessionService sessionService)
    {
        var options = new DbContextOptionsBuilder<PlanningDbContext>()
            .UseNpgsql(connectionString, PlanningDbContext.ConfigurePostgres)
            .Options;

        return new PlanningDbContext(
            options,
            sessionService);
    }

    public IntegrationsDbContext CreateIntegrationsDbContext(
        string connectionString,
        ISessionService sessionService)
    {
        var options = new DbContextOptionsBuilder<IntegrationsDbContext>()
            .UseNpgsql(connectionString, IntegrationsDbContext.ConfigurePostgres)
            .Options;

        return new IntegrationsDbContext(options, sessionService);
    }
}
