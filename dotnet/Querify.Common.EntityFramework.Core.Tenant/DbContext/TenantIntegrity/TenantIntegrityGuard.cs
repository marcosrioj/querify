using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using System.Net;

namespace Querify.Common.EntityFramework.Core.Tenant.DbContext.TenantIntegrity;

public static class TenantIntegrityGuard
{
    public static void EnsureTenantMatch(Guid expectedTenantId, Guid actualTenantId, string entityName, Guid referencedId)
    {
        if (actualTenantId != expectedTenantId)
            throw ReferenceNotFound(entityName, referencedId);
    }

    public static ApiErrorException ReferenceNotFound(string entityName, Guid referencedId) =>
        new($"Referenced {entityName} '{referencedId}' was not found.", (int)HttpStatusCode.NotFound);
}
