using Querify.Common.EntityFramework.Core.Tenant.DbContext.TenantIntegrity;
using Querify.QnA.Common.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Querify.QnA.Common.Persistence.QnADb.DbContext.TenantIntegrity;

internal static class SpaceTagTenantIntegrityExtension
{
    internal static void EnsureSpaceTagTenantIntegrity(
        this QnADbContext dbContext,
        TenantIntegrityLookupCache cache)
    {
        foreach (var entry in dbContext.ChangeTracker.Entries<SpaceTag>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            var link = entry.Entity;
            TenantIntegrityGuard.EnsureTenantMatch(
                link.TenantId,
                cache.GetSpaceTenant(link.SpaceId),
                nameof(Space), link.SpaceId);
            TenantIntegrityGuard.EnsureTenantMatch(
                link.TenantId,
                cache.GetTagTenant(link.TagId),
                nameof(Tag), link.TagId);
        }
    }
}
