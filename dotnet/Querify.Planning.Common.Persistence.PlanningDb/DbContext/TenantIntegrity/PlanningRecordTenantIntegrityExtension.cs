using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Core.Tenant.DbContext.TenantIntegrity;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.Entities;

namespace Querify.Planning.Common.Persistence.PlanningDb.DbContext.TenantIntegrity;

internal static class PlanningRecordTenantIntegrityExtension
{
    internal static void EnsureOwner(this PlanningDbContext db, Guid tenantId, Guid userId)
    {
        TenantIntegrityGuard.EnsureTenantMatch(db.TenantId, tenantId, "Planning");
        if (db.UserId != userId) throw new ApiErrorException("The record belongs to a different user.", 403);
    }

    internal static void EnsureRecordTenantIntegrity(this PlanningDbContext db)
    {
        var lists = new HashSet<Guid>();
        var parents = new HashSet<(Guid, Guid?)>();
        foreach (var entry in db.ChangeTracker.Entries<PlanningRecord>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var record = entry.Entity;
            db.EnsureOwner(record.TenantId, record.UserId);
            if (record.ListId is Guid listId && lists.Add(listId) &&
                !db.Lists.Any(l => l.Id == listId))
                throw new ApiErrorException("Task list was not found.", 404);
            if (record.ParentId is Guid parentId && parents.Add((parentId, record.ListId)) &&
                !db.Records.Any(r => r.Id == parentId && r.Kind == "task" &&
                    r.ParentId == null && r.ListId == record.ListId))
                throw new ApiErrorException("Parent task was not found in this list.", 404);
        }
    }
}
