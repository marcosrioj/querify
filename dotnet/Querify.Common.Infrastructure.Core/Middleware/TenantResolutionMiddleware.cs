using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Constants;
using Querify.Common.Infrastructure.Core.Extensions;

namespace Querify.Common.Infrastructure.Core.Middleware;

public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public const string TenantHeaderName = "X-Tenant-Id";

    public async Task Invoke(HttpContext context, ISessionService session, ITenantMembership membership)
    {
        var metadata = context.GetEndpoint()?.Metadata;
        if (metadata?.GetMetadata<WorkspaceRequiredAttribute>() != null && metadata.GetMetadata<IAllowAnonymous>() == null)
        {
            var tenantId = context.GetTenantIdFromHeader();
            if (!await membership.IsMember(tenantId, session.GetUserId(), context.RequestAborted))
                throw new ApiErrorException("The selected workspace is not available for the current user.", 403);

            context.Items[TenantContextKeys.TenantIdItemKey] = tenantId;
        }
        await next(context);
    }
}
