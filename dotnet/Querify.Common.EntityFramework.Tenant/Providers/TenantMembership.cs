using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.Core.Abstractions;

namespace Querify.Common.EntityFramework.Tenant.Providers;

public sealed class TenantMembership(TenantDbContext db) : ITenantMembership
{
    public Task<bool> IsMember(Guid tenantId, Guid userId, CancellationToken token) =>
        db.ActiveMemberships.AnyAsync(m => m.TenantId == tenantId && m.UserId == userId, token);

    public Task<Guid[]> GetMemberIds(Guid tenantId, CancellationToken token) =>
        db.ActiveMemberships.Where(m => m.TenantId == tenantId).Select(m => m.UserId).ToArrayAsync(token);
}
