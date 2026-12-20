using Querify.Models.Tenant.Enums;

namespace Querify.Models.Tenant.Dtos.TenantUser;

public class TenantUserUpdateRequestDto
{
    public required TenantUserRoleType Role { get; set; }
}
