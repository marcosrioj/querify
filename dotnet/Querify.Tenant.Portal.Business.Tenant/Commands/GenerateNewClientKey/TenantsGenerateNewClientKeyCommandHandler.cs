using Querify.Common.EntityFramework.Tenant;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using MediatR;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.GenerateNewClientKey;

public class TenantsGenerateNewClientKeyCommandHandler(
    TenantDbContext dbContext,
    ITenantPortalAccessService tenantPortalAccessService)
    : IRequestHandler<TenantsGenerateNewClientKeyCommand, string>
{
    public async Task<string> Handle(TenantsGenerateNewClientKeyCommand request, CancellationToken cancellationToken)
    {
        var tenant = await tenantPortalAccessService.GetOwnedTenantAsync(request.TenantId, cancellationToken);

        var clientKey = tenant.RotateClientKey();

        await dbContext.SaveChangesAsync(cancellationToken);

        return clientKey;
    }
}
