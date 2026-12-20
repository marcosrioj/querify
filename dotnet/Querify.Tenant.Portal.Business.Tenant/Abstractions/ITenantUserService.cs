using Querify.Models.Tenant.Dtos.TenantUser;

namespace Querify.Tenant.Portal.Business.Tenant.Abstractions;

public interface ITenantUserService
{
    Task<List<TenantUserDto>> GetAll(CancellationToken token);
    Task<Guid> AddTenantMember(AddTenantMemberRequestDto requestDto, CancellationToken token);
    Task Delete(Guid id, CancellationToken token);
}
