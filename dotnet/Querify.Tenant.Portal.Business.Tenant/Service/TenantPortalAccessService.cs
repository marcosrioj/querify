using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using EntityTenant = Querify.Common.EntityFramework.Tenant.Entities.Tenant;

namespace Querify.Tenant.Portal.Business.Tenant.Service;

public class TenantPortalAccessService(
    TenantDbContext dbContext,
    ISessionService sessionService)
    : ITenantPortalAccessService
{
    public Task EnsureAccessAsync(Guid tenantId, CancellationToken cancellationToken) =>
        CheckAccessAsync(tenantId, false, cancellationToken);

    public Task EnsureOwnerAccessAsync(Guid tenantId, CancellationToken cancellationToken) =>
        CheckAccessAsync(tenantId, true, cancellationToken);

    public async Task<EntityTenant> GetOwnedTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAccessAsync(tenantId, cancellationToken);
        return await dbContext.Tenants.SingleAsync(t => t.Id == tenantId && t.IsActive, cancellationToken);
    }

    private async Task CheckAccessAsync(Guid tenantId, bool ownerRequired, CancellationToken cancellationToken)
    {
        var userId = sessionService.GetUserId();
        var role = await dbContext.ActiveMemberships
            .Where(m => m.TenantId == tenantId && m.UserId == userId)
            .Select(m => (TenantUserRoleType?)m.Role)
            .SingleOrDefaultAsync(cancellationToken);

        if (role == null)
        {
            if (!await dbContext.Tenants.AnyAsync(t => t.Id == tenantId && t.IsActive, cancellationToken))
                throw new ApiErrorException($"Tenant '{tenantId}' was not found.", 404);
            throw new ApiErrorException("The selected workspace is not available for the current user.", 403);
        }

        if (ownerRequired && role != TenantUserRoleType.Owner)
            throw new ApiErrorException("Only the workspace owner can perform this action.", 403);
    }
}
