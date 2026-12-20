using Querify.Models.Tenant.Dtos.Tenant;

namespace Querify.Tenant.Portal.Business.Tenant.Abstractions;

public interface ITenantService
{
    Task<List<TenantSummaryDto>> GetAll(CancellationToken token);
    Task<Guid> Create(TenantPortalCreateRequestDto requestDto, CancellationToken token);
    Task<bool> Update(TenantPortalUpdateRequestDto requestDto, CancellationToken token);
    Task<string?> GetClientKey(CancellationToken token);
    Task<string> GenerateNewClientKey(CancellationToken token);
}
