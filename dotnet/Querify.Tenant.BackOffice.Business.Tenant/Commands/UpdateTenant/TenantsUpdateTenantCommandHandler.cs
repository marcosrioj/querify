using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Querify.Tenant.BackOffice.Business.Tenant.Commands.UpdateTenant;

public class TenantsUpdateTenantCommandHandler(
    TenantDbContext dbContext)
    : IRequestHandler<TenantsUpdateTenantCommand>
{
    public async Task Handle(TenantsUpdateTenantCommand request, CancellationToken cancellationToken)
    {
        await dbContext.EnsureOwnerExistsAsync(request.UserId, cancellationToken);

        var tenant = await dbContext.Tenants
            .Include(entity => entity.TenantUsers)
            .FirstOrDefaultAsync(entity => entity.Id == request.Id, cancellationToken);
        if (tenant is null)
        {
            throw new ApiErrorException(
                $"Tenant '{request.Id}' was not found.",
                errorCode: (int)HttpStatusCode.NotFound);
        }

        tenant.Slug = request.Slug;
        tenant.Name = request.Name;
        tenant.Edition = request.Edition;
        // BackOffice reads redact the secret. Only a supplied replacement changes the route.
        if (!string.IsNullOrWhiteSpace(request.ConnectionString))
            tenant.ConnectionString = request.ConnectionString;
        tenant.IsActive = request.IsActive;
        TenantUserHelper.SetOwner(tenant.TenantUsers, tenant.Id, request.UserId);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
