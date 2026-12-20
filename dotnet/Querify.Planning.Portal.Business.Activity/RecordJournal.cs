using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.Activity;

public static class RecordJournal
{
    public static async Task<PlanningRecord> ForChange(PlanningDbContext db, Guid id, string kind, string etag,
        CancellationToken token)
    {
        var record = await db.Records.FirstOrDefaultAsync(r => r.Id == id && r.Kind == kind, token)
            ?? throw new ApiErrorException("Planning record was not found.", 404);
        if (!Guid.TryParseExact(etag, "D", out var revision) || record.Revision != revision)
            throw new ApiErrorException("This record changed. Refresh and try again.", 409);
        return record;
    }

    public static async Task<Guid?> Existing(PlanningDbContext db, string? externalId, CancellationToken token)
    {
        if (externalId == null) return null;
        // Replayed notifications must not recreate a task or event the user already deleted.
        return await db.Records.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
            .Where(r => r.ExternalId == externalId)
            .Select(r => (Guid?)r.Id).FirstOrDefaultAsync(token);
    }

    public static async Task Save(PlanningDbContext db, PlanningRecord record, string source, string action,
        string? details, CancellationToken token)
    {
        record.Revision = Guid.NewGuid();
        var changes = db.Entry(record).Properties
            .Where(p => p.IsModified && p.Metadata.Name != nameof(PlanningRecord.Revision))
            .Select(p => $"{p.Metadata.Name}: {p.OriginalValue} → {p.CurrentValue}");
        var description = action == "update" ? string.Join("\n", changes) : "";
        db.Activities.Add(new PlanningActivity
        {
            Id = Guid.CreateVersion7(), TenantId = db.TenantId, UserId = db.UserId, RecordId = record.Id,
            Kind = record.Kind, Title = record.Title, Source = source, Action = action, Status = "success",
            Details = string.Join("\n", new[] { details, description }.Where(v => !string.IsNullOrWhiteSpace(v)))
        });
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApiErrorException("This record changed. Refresh and try again.", 409);
        }
    }
}
