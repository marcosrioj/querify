using System.Net;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Common.Enums;

namespace Querify.Common.EntityFramework.Tenant.Providers;

public sealed class TenantConnectionStringProvider(TenantDbContext tenants) : ITenantConnectionStringProvider
{
    public string GetConnectionString(Guid tenantId, ModuleEnum module)
    {
        if (tenantId == Guid.Empty)
            throw new ApiErrorException("A workspace is required.", (int)HttpStatusCode.BadRequest);

        return tenants.GetTenantConnectionString(tenantId, module);
    }
}
