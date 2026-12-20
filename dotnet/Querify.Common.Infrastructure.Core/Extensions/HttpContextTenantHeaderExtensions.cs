using System.Net;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Middleware;
using Microsoft.AspNetCore.Http;

namespace Querify.Common.Infrastructure.Core.Extensions;

public static class HttpContextTenantHeaderExtensions
{
    public static bool TryGetTenantIdFromHeader(this HttpContext context, out Guid tenantId)
    {
        tenantId = Guid.Empty;
        var values = context.Request.Headers[TenantResolutionMiddleware.TenantHeaderName];
        return values.Count == 1 && Guid.TryParse(values[0], out tenantId) && tenantId != Guid.Empty;
    }

    public static Guid GetTenantIdFromHeader(this HttpContext context) =>
        context.TryGetTenantIdFromHeader(out var tenantId)
            ? tenantId
            : throw new ApiErrorException(context.Request.Headers.ContainsKey(TenantResolutionMiddleware.TenantHeaderName)
                    ? $"Header '{TenantResolutionMiddleware.TenantHeaderName}' must be a valid GUID."
                    : $"Missing required header '{TenantResolutionMiddleware.TenantHeaderName}'.",
                errorCode: (int)HttpStatusCode.BadRequest);
}
