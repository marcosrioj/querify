using System.Net;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Tenant.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.BackOffice.Business.Tenant.Commands.UpdateTenantUser;

public class TenantUsersUpdateTenantUserCommandHandler(
    TenantDbContext dbContext)
    : IRequestHandler<TenantUsersUpdateTenantUserCommand>
{
    public async Task Handle(TenantUsersUpdateTenantUserCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .Include(entity => entity.TenantUsers)
            .FirstOrDefaultAsync(entity => entity.Id == request.TenantId, cancellationToken);

        if (tenant is null)
        {
            throw new ApiErrorException(
                $"Tenant '{request.TenantId}' was not found.",
                errorCode: (int)HttpStatusCode.NotFound);
        }

        var tenantUser = tenant.TenantUsers.FirstOrDefault(entity => entity.Id == request.Id);
        if (tenantUser is null)
        {
            throw new ApiErrorException(
                $"Tenant user '{request.Id}' was not found.",
                errorCode: (int)HttpStatusCode.NotFound);
        }

        if (!Enum.IsDefined(request.Role))
            throw new ApiErrorException("Invalid member role.", 400);

        if (tenantUser.Role == TenantUserRoleType.Owner && request.Role != TenantUserRoleType.Owner)
        {
            throw new ApiErrorException(
                "Promote another member to owner before demoting the current owner.",
                errorCode: (int)HttpStatusCode.BadRequest);
        }

        if (request.Role == TenantUserRoleType.Owner)
        {
            TenantUserHelper.SetOwner(tenant.TenantUsers, tenant.Id, tenantUser.UserId);
        }
        else
        {
            tenantUser.Role = request.Role;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
