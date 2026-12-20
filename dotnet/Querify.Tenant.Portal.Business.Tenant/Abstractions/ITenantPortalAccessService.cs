using EntityTenant = Querify.Common.EntityFramework.Tenant.Entities.Tenant;

namespace Querify.Tenant.Portal.Business.Tenant.Abstractions;

public interface ITenantPortalAccessService
{
    Task EnsureAccessAsync(Guid tenantId, CancellationToken cancellationToken);
    Task EnsureOwnerAccessAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<EntityTenant> GetOwnedTenantAsync(Guid tenantId, CancellationToken cancellationToken);
}
