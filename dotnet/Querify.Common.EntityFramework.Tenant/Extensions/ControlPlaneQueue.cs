using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Enums;

namespace Querify.Common.EntityFramework.Tenant.Extensions;

public static class ControlPlaneQueue
{
    public static async IAsyncEnumerable<T> ClaimBatchAsync<T>(
        this DbSet<T> queue,
        Expression<Func<T, DateTime>> orderBy,
        int batchSize,
        TimeSpan leaseDuration,
        [EnumeratorCancellation] CancellationToken token) where T : ControlPlaneMessage
    {
        var now = DateTime.UtcNow;
        var due = queue.AsNoTracking().Where(item =>
            (item.Status == ControlPlaneMessageStatus.Pending || item.Status == ControlPlaneMessageStatus.Processing) &&
            item.ProcessedDateUtc == null &&
            (item.NextAttemptDateUtc == null || item.NextAttemptDateUtc <= now) &&
            (item.LockedUntilDateUtc == null || item.LockedUntilDateUtc <= now));

        var ids = await due.OrderBy(orderBy).ThenBy(item => item.Id)
            .Select(item => item.Id).Take(batchSize).ToListAsync(token);

        // Lease only the item about to run. Another worker can reclaim it after an interrupted attempt.
        foreach (var id in ids)
        {
            var claim = Guid.NewGuid();
            var started = DateTime.UtcNow;
            var expires = started.Add(leaseDuration);
            var updated = await due.Where(item => item.Id == id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Status, ControlPlaneMessageStatus.Processing)
                    .SetProperty(item => item.ProcessingToken, claim)
                    .SetProperty(item => item.LockedUntilDateUtc, expires)
                    .SetProperty(item => item.LastAttemptDateUtc, started)
                    .SetProperty(item => item.AttemptCount, item => item.AttemptCount + 1)
                    .SetProperty(item => item.LastError, (string?)null), token);

            if (updated == 0) continue;
            var message = await queue.AsNoTracking().SingleOrDefaultAsync(
                item => item.Id == id && item.ProcessingToken == claim, token);
            if (message != null) yield return message;
        }
    }

    public static Task<int> FinishAttemptAsync<T>(
        this DbSet<T> queue, T item, string? error, TimeSpan? retryAfter, CancellationToken token)
        where T : ControlPlaneMessage
    {
        var now = DateTime.UtcNow;
        var status = error == null ? ControlPlaneMessageStatus.Completed
            : retryAfter == null ? ControlPlaneMessageStatus.Failed : ControlPlaneMessageStatus.Pending;
        DateTime? retryAt = retryAfter.HasValue ? now.Add(retryAfter.Value) : null;

        return queue.Where(x => x.Id == item.Id && x.Status == ControlPlaneMessageStatus.Processing &&
                                x.ProcessingToken != null && x.ProcessingToken == item.ProcessingToken)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, status)
                .SetProperty(x => x.ProcessedDateUtc, error == null ? now : (DateTime?)null)
                .SetProperty(x => x.NextAttemptDateUtc, retryAt)
                .SetProperty(x => x.LockedUntilDateUtc, (DateTime?)null)
                .SetProperty(x => x.ProcessingToken, (Guid?)null)
                .SetProperty(x => x.LastError, error), token);
    }
}
