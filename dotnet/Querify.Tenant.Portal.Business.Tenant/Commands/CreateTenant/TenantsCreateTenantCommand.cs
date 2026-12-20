using MediatR;
using Querify.Models.Tenant.Enums;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.CreateTenant;

public sealed class TenantsCreateTenantCommand : IRequest<Guid>
{
    public required string Name { get; set; }
    public required TenantEdition Edition { get; set; }
}
