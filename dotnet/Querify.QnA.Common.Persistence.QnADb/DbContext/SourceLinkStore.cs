using Microsoft.EntityFrameworkCore;
using Npgsql;
using Querify.Common.EntityFramework.Core.Entities;
using Querify.QnA.Common.Domain.Entities;

namespace Querify.QnA.Common.Persistence.QnADb.DbContext;

public static class SourceLinkStore
{
    public static Task<Guid> EnsureAsync(QnADbContext db, QuestionSourceLink link, CancellationToken token) =>
        EnsureAsync(db, link, db.QuestionSourceLinks.Where(row =>
                row.TenantId == link.TenantId && row.QuestionId == link.QuestionId &&
                row.SourceId == link.SourceId && row.Role == link.Role && row.Order == link.Order),
            "IX_QuestionSourceLink_QuestionId_SourceId_Role_Order", token);

    public static Task<Guid> EnsureAsync(QnADbContext db, AnswerSourceLink link, CancellationToken token) =>
        EnsureAsync(db, link, db.AnswerSourceLinks.Where(row =>
                row.TenantId == link.TenantId && row.AnswerId == link.AnswerId &&
                row.SourceId == link.SourceId && row.Role == link.Role && row.Order == link.Order),
            "IX_AnswerSourceLink_AnswerId_SourceId_Role_Order", token);

    private static async Task<Guid> EnsureAsync<T>(QnADbContext db, T link, IQueryable<T> matches,
        string index, CancellationToken token) where T : BaseEntity
    {
        // The unique indexes include removed links. Keep the workspace filter when restoring one.
        var existing = await matches.IgnoreQueryFilters(["SoftDelete"]).FirstOrDefaultAsync(token);
        if (existing != null)
        {
            if (!existing.IsDeleted) return existing.Id;
            existing.IsDeleted = false;
            existing.DeletedBy = null;
            existing.DeletedDate = null;
            await db.SaveChangesAsync(token);
            return existing.Id;
        }

        db.Add(link);
        try
        {
            await db.SaveChangesAsync(token);
            return link.Id;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation } pg && pg.ConstraintName == index)
        {
            // Another request won this exact insert. Never mask a different database failure.
            db.Entry(link).State = EntityState.Detached;
            var winner = await matches.AsNoTracking().Select(row => (Guid?)row.Id).FirstOrDefaultAsync(token);
            if (winner.HasValue) return winner.Value;
            throw;
        }
    }
}
