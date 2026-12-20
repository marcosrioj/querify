using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.AddTenantMember;

public class TenantUsersAddTenantMemberCommandHandler(
    TenantDbContext dbContext,
    ITenantPortalAccessService tenantPortalAccessService)
    : IRequestHandler<TenantUsersAddTenantMemberCommand, Guid>
{
    public async Task<Guid> Handle(TenantUsersAddTenantMemberCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        await tenantPortalAccessService.EnsureOwnerAccessAsync(tenantId, cancellationToken);
        return await dbContext.AddMembershipAsync(tenantId, request.Email, request.Name,
            TenantUserRoleType.Member, cancellationToken);
    }
}
