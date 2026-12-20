using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Microsoft.Extensions.Configuration;

namespace Querify.Tools.Seed.Abstractions;

public interface IDbContextFactory
{
    TenantDbContext CreateTenantDbContext(
        string connectionString,
        IConfiguration configuration,
        ISessionService sessionService);

    QnADbContext CreateQnADbContext(
        string connectionString,
        ISessionService sessionService);

    PlanningDbContext CreatePlanningDbContext(
        string connectionString,
        ISessionService sessionService);

    IntegrationsDbContext CreateIntegrationsDbContext(
        string connectionString,
        ISessionService sessionService);
}
