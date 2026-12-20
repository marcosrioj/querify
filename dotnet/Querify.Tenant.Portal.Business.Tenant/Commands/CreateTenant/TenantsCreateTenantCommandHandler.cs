using MediatR;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Common.Enums;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.CreateTenant;

public sealed class TenantsCreateTenantCommandHandler(TenantDbContext dbContext, ISessionService sessionService)
    : IRequestHandler<TenantsCreateTenantCommand, Guid>
{
    public async Task<Guid> Handle(TenantsCreateTenantCommand request, CancellationToken cancellationToken)
    {
        var userId = sessionService.GetUserId();
        var tenantId = Guid.NewGuid();
        var connection = await dbContext.GetCurrentTenantConnection(ModuleEnum.QnA, cancellationToken);

        var tenant = new Querify.Common.EntityFramework.Tenant.Entities.Tenant
        {
            Id = tenantId,
            Slug = await dbContext.GenerateUniqueSlugAsync(request.Name, tenantId: null, cancellationToken),
            Name = request.Name,
            Edition = request.Edition,
            Module = ModuleEnum.QnA,
            ConnectionString = connection.ConnectionString,
            IsActive = true
        };
        TenantUserHelper.SetOwner(tenant.TenantUsers, tenantId, userId);

        await dbContext.Tenants.AddAsync(tenant, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return tenantId;
    }
}
