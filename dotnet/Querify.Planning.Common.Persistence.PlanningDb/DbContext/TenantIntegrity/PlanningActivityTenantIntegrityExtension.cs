using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.Entities;

namespace Querify.Planning.Common.Persistence.PlanningDb.DbContext.TenantIntegrity;

internal static class PlanningActivityTenantIntegrityExtension
{
    internal static void EnsureActivityTenantIntegrity(this PlanningDbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries<PlanningActivity>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var activity = entry.Entity;
            db.EnsureOwner(activity.TenantId, activity.UserId);
            if (activity.ParentId is Guid parentId && !db.Activities.Any(a =>
                    a.Id == parentId))
                throw new ApiErrorException("Activity was not found.", 404);

            // External QnA references are opaque identifiers. Planning history outlives a soft-deleted record.
            if (activity.Kind is not ("task" or "event") || activity.RecordId is not Guid id) continue;
            // Local includes pending inserts and does not apply the Workspace or Owner filters.
            if (!db.Records.Local.Any(r => r.Id == id && r.TenantId == db.TenantId &&
                    r.UserId == db.UserId && r.Kind == activity.Kind) &&
                !db.Records.IgnoreQueryFilters(["SoftDelete"]).Any(r => r.Id == id && r.Kind == activity.Kind))
                throw new ApiErrorException("Planning record was not found.", 404);
        }
    }
}
