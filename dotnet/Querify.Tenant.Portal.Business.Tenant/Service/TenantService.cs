using Querify.Models.Tenant.Dtos.Tenant;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using Querify.Tenant.Portal.Business.Tenant.Commands.CreateTenant;
using Querify.Tenant.Portal.Business.Tenant.Commands.UpdateTenant;
using Querify.Tenant.Portal.Business.Tenant.Commands.GenerateNewClientKey;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetAllTenants;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetClientKey;
using MediatR;

namespace Querify.Tenant.Portal.Business.Tenant.Service;

public class TenantService(IMediator mediator) : ITenantService
{
    public Task<List<TenantSummaryDto>> GetAll(CancellationToken token)
    {
        return mediator.Send(new TenantsGetAllTenantsQuery(), token);
    }

    public Task<Guid> Create(TenantPortalCreateRequestDto requestDto, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(requestDto);
        return mediator.Send(new TenantsCreateTenantCommand
        {
            Name = requestDto.Name,
            Edition = requestDto.Edition
        }, token);
    }

    public Task<bool> Update(TenantPortalUpdateRequestDto requestDto, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(requestDto);
        return mediator.Send(new TenantsUpdateTenantCommand
        {
            Name = requestDto.Name,
            Edition = requestDto.Edition
        }, token);
    }

    public Task<string?> GetClientKey(CancellationToken token)
    {
        return mediator.Send(new TenantsGetClientKeyQuery(), token);
    }

    public Task<string> GenerateNewClientKey(CancellationToken token)
    {
        return mediator.Send(new TenantsGenerateNewClientKeyCommand(), token);
    }
}
