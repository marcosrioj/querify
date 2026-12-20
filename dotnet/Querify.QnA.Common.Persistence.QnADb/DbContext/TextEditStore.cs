using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Querify.Common.EntityFramework.Core.Entities;
using Querify.Common.EntityFramework.Core.Tenant.Abstractions;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.QnA.Common.Persistence.QnADb.DbContext;

public static class TextEditStore
{
    // The original text is checked by the edit callback. Protect the interval from that
    // read through SaveChanges so two requests cannot both replace the same original.
    public static async Task<Guid> UpdateAsync<T>(QnADbContext db, IQueryable<T> records, Guid id,
        Action<T> edit, CancellationToken token) where T : BaseEntity, IMustHaveTenant
    {
        var tenantId = db.SessionTenantId;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        try
        {
            var entity = await records.SingleOrDefaultAsync(r => r.Id == id && r.TenantId == tenantId, token)
                ?? throw new ApiErrorException($"{typeof(T).Name} '{id}' was not found.", 404);
            edit(entity);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return id;
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException ||
            ex.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            throw new ApiErrorException("This record changed. Refresh and try again.", 409);
        }
    }
}
