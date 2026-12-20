using Querify.Models.Tenant.Dtos.TenantUser;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using Querify.Tenant.Portal.Business.Tenant.Commands.AddTenantMember;
using Querify.Tenant.Portal.Business.Tenant.Commands.DeleteTenantUser;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetTenantUserList;
using MediatR;

namespace Querify.Tenant.Portal.Business.Tenant.Service;

public class TenantUserService(IMediator mediator) : ITenantUserService
{
    public Task<List<TenantUserDto>> GetAll(CancellationToken token)
    {
        return mediator.Send(new TenantUsersGetTenantUserListQuery(), token);
    }

    public Task<Guid> AddTenantMember(AddTenantMemberRequestDto requestDto, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(requestDto);

        return mediator.Send(new TenantUsersAddTenantMemberCommand
        {
            Name = requestDto.Name,
            Email = requestDto.Email
        }, token);
    }

    public Task Delete(Guid id, CancellationToken token)
    {
        return mediator.Send(new TenantUsersDeleteTenantUserCommand { Id = id }, token);
    }
}
