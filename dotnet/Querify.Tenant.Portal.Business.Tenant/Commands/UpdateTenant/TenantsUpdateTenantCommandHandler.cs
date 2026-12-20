using MediatR;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.UpdateTenant;

public sealed class TenantsUpdateTenantCommandHandler(
    TenantDbContext dbContext,
    ITenantPortalAccessService tenantPortalAccessService)
    : IRequestHandler<TenantsUpdateTenantCommand, bool>
{
    public async Task<bool> Handle(TenantsUpdateTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await tenantPortalAccessService.GetOwnedTenantAsync(cancellationToken);
        tenant.Slug = await dbContext.GenerateUniqueSlugAsync(request.Name, tenant.Id, cancellationToken);
        tenant.Name = request.Name;
        tenant.Edition = request.Edition;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
