using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Common.Domain.Entities;

namespace Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext.TenantIntegrity;

internal static class IntegrationProfileTenantIntegrityExtension
{
    internal static void EnsureOwnership(this IntegrationsDbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var authorized = entry.Entity switch
            {
                IntegrationProfile p => p.TenantId == db.TenantId && p.UserId == db.UserId &&
                                        !entry.Property(nameof(p.TenantId)).IsModified &&
                                        !entry.Property(nameof(p.UserId)).IsModified &&
                                        !entry.Property(nameof(p.Kind)).IsModified,
                PlanRegistration registration => registration.UserId == db.UserId,
                _ => false
            };
            if (!authorized || db.UserId == Guid.Empty || db.TenantId == Guid.Empty)
                throw new ApiErrorException("The selected workspace is not available for the current user.", 403);
            entry.Property(nameof(IntegrationProfile.Revision)).CurrentValue = Guid.NewGuid();
        }
    }
}
