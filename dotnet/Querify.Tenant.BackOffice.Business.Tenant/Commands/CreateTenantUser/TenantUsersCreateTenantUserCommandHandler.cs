using System.Net;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Tenant.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.BackOffice.Business.Tenant.Commands.CreateTenantUser;

public class TenantUsersCreateTenantUserCommandHandler(
    TenantDbContext dbContext)
    : IRequestHandler<TenantUsersCreateTenantUserCommand, Guid>
{
    public async Task<Guid> Handle(TenantUsersCreateTenantUserCommand request, CancellationToken cancellationToken)
    {
        var tenantExists = await dbContext.Tenants
            .AnyAsync(entity => entity.Id == request.TenantId, cancellationToken);

        if (!tenantExists)
        {
            throw new ApiErrorException(
                $"Tenant '{request.TenantId}' was not found.",
                errorCode: (int)HttpStatusCode.NotFound);
        }

        return await dbContext.AddMembershipAsync(request.TenantId, request.Email, request.Name,
            request.Role, cancellationToken);
    }
}
