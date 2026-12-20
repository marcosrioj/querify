using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Tenant.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.BackOffice.Business.Tenant.Commands.CreateTenant;

public class TenantsCreateTenantCommandHandler(
    TenantDbContext dbContext)
    : IRequestHandler<TenantsCreateTenantCommand, Guid>
{
    public async Task<Guid> Handle(TenantsCreateTenantCommand request, CancellationToken cancellationToken)
    {
        await dbContext.EnsureOwnerExistsAsync(request.UserId, cancellationToken);

        var tenantId = Guid.NewGuid();
        var tenant = new Common.EntityFramework.Tenant.Entities.Tenant
        {
            Id = tenantId,
            Slug = request.Slug,
            Name = request.Name,
            Edition = request.Edition,
            Module = request.Module,
            ConnectionString = request.ConnectionString,
            IsActive = request.IsActive
        };
        TenantUserHelper.SetOwner(tenant.TenantUsers, tenantId, request.UserId);

        await dbContext.Tenants.AddAsync(tenant, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return tenant.Id;
    }
}
