namespace Querify.Common.Infrastructure.Core.Abstractions;

public interface ITenantMembership
{
    Task<bool> IsMember(Guid tenantId, Guid userId, CancellationToken token);
    Task<Guid[]> GetMemberIds(Guid tenantId, CancellationToken token);
}
