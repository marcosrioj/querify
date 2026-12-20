using Querify.Common.Infrastructure.Core.Abstractions;
using System.Net;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Constants;
using Microsoft.AspNetCore.Http;

namespace Querify.Common.Infrastructure.Core.Middleware;

public sealed class ClientKeyResolutionMiddleware(RequestDelegate next)
{
    public const string ClientKeyHeaderName = "X-Client-Key";

    public async Task Invoke(HttpContext context, ITenantClientKeyResolver resolver)
    {
        var keys = context.Request.Headers[ClientKeyHeaderName];
        if (keys.Count != 1 || string.IsNullOrWhiteSpace(keys[0]))
        {
            throw new ApiErrorException(
                $"A single '{ClientKeyHeaderName}' header is required.",
                errorCode: (int)HttpStatusCode.BadRequest);
        }

        context.Items[TenantContextKeys.TenantIdItemKey] =
            await resolver.ResolveTenantId(keys[0]!.Trim(), context.RequestAborted);
        await next(context);
    }
}
