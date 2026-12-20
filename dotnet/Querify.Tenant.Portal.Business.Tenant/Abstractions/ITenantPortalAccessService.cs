using EntityTenant = Querify.Common.EntityFramework.Tenant.Entities.Tenant;

namespace Querify.Tenant.Portal.Business.Tenant.Abstractions;

public interface ITenantPortalAccessService
{
    Task<Guid> EnsureAccessAsync(CancellationToken cancellationToken);
    Task<Guid> EnsureOwnerAccessAsync(CancellationToken cancellationToken);

    Task<EntityTenant> GetOwnedTenantAsync(CancellationToken cancellationToken);
}
