using MediatR;
using Querify.Models.Tenant.Enums;

namespace Querify.Tenant.Portal.Business.Tenant.Commands.UpdateTenant;

public sealed class TenantsUpdateTenantCommand : IRequest<bool>
{
    public required string Name { get; set; }
    public required TenantEdition Edition { get; set; }
}
