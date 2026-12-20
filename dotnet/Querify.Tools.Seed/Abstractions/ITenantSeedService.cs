using Querify.Common.EntityFramework.Tenant;
using Querify.Tools.Seed.Configuration;

namespace Querify.Tools.Seed.Abstractions;

public interface ITenantSeedService
{
    EssentialSeedResult EnsureEssentialData(TenantDbContext dbContext, SeedSettings request, SeedCounts counts);
}
