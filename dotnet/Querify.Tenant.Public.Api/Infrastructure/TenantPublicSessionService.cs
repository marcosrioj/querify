using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Constants;
using System.Net;

namespace Querify.Tenant.Public.Api.Infrastructure;

public sealed class TenantPublicSessionService(IHttpContextAccessor accessor) : ISessionService
{
    // Only a verified delivery can establish the owner. Public headers never select a workspace.
    public Guid GetTenantId()
    {
        if (accessor.HttpContext?.Items[TenantContextKeys.TenantIdItemKey] is Guid tenantId &&
            tenantId != Guid.Empty && GetUserId() != Guid.Empty)
            return tenantId;
        throw new ApiErrorException(
            "A verified workspace session is required.",
            (int)HttpStatusCode.InternalServerError);
    }

    public Guid GetUserId() => accessor.HttpContext?.Items[TenantContextKeys.UserIdItemKey] is Guid userId
        ? userId : Guid.Empty;

    public string? GetUserName() => "public";
}
