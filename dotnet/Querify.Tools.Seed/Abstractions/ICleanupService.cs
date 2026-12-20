using Querify.Common.EntityFramework.Tenant;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.QnA.Common.Persistence.QnADb.DbContext;

namespace Querify.Tools.Seed.Abstractions;

public interface ICleanupService
{
    void CleanTenantDb(TenantDbContext dbContext);
    void CleanQnADb(QnADbContext dbContext);
    void CleanPlanningDb(PlanningDbContext dbContext);
    void CleanIntegrationsDb(IntegrationsDbContext dbContext);
    void CleanBigDataQnADb(QnADbContext dbContext);
}
