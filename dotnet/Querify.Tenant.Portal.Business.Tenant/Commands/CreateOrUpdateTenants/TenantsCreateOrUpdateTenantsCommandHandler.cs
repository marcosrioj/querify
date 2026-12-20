using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Common.Enums;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.CreateOrUpdateTenants;

public class TenantsCreateOrUpdateTenantsCommandHandler(
    TenantDbContext dbContext,
    ISessionService sessionService,
    ITenantPortalAccessService tenantPortalAccessService)
    : IRequestHandler<TenantsCreateOrUpdateTenantsCommand, bool>
{
    public async Task<bool> Handle(TenantsCreateOrUpdateTenantsCommand request,
        CancellationToken cancellationToken)
    {
        var userId = sessionService.GetUserId();
        var selectedTenantId = request.TenantId;

        if (selectedTenantId.HasValue)
        {
            await UpdateSelectedTenantAsync(
                request,
                selectedTenantId.Value,
                cancellationToken);
        }
        else
        {
            await CreateActiveTenantAsync(request, userId, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    private async Task CreateActiveTenantAsync(
        TenantsCreateOrUpdateTenantsCommand request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var tenantId = Guid.NewGuid();
        var connection = await dbContext.GetCurrentTenantConnection(ModuleEnum.QnA, cancellationToken);

        var tenant = new Querify.Common.EntityFramework.Tenant.Entities.Tenant
        {
            Id = tenantId,
            Slug = await GenerateUniqueSlugAsync(request.Name, tenantId: null, cancellationToken),
            Name = request.Name,
            Edition = request.Edition,
            Module = ModuleEnum.QnA,
            ConnectionString = connection.ConnectionString,
            IsActive = true
        };
        TenantUserHelper.SetOwner(tenant.TenantUsers, tenantId, userId);

        await dbContext.Tenants.AddAsync(tenant, cancellationToken);
    }

    private async Task UpdateSelectedTenantAsync(
        TenantsCreateOrUpdateTenantsCommand request,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var tenant = await tenantPortalAccessService.GetOwnedTenantAsync(tenantId, cancellationToken);

        tenant.Slug = await GenerateUniqueSlugAsync(request.Name, tenant.Id, cancellationToken);
        tenant.Name = request.Name;
        tenant.Edition = request.Edition;
    }

    private async Task<string> GenerateUniqueSlugAsync(
        string tenantName,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        var baseSlug = TenantHelper.GenerateSlug(tenantName);
        if (string.IsNullOrWhiteSpace(baseSlug))
        {
            baseSlug = $"tenant{Guid.NewGuid():N}";
        }

        var candidate = baseSlug;
        var counter = 2;

        while (await dbContext.Tenants
                   .AsNoTracking()
                   .AnyAsync(entity => entity.Id != tenantId && entity.Slug == candidate, cancellationToken))
        {
            candidate = $"{baseSlug}{counter}";
            counter++;
        }

        return candidate;
    }
}
