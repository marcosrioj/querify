using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Constants;
using Querify.Models.User.Enums;

namespace Querify.Common.EntityFramework.Tenant;

public sealed class UserResolutionMiddleware(RequestDelegate next, bool adminOnly)
{
    public async Task Invoke(HttpContext context, IClaimService claims, TenantDbContext tenants)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAuthorizeData>() != null &&
            endpoint.Metadata.GetMetadata<IAllowAnonymous>() == null)
        {
            var subject = claims.GetExternalUserId();
            if (context.User.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(subject))
                throw new ApiErrorException("An authenticated subject is required.", 401);

            var userId = adminOnly
                ? await tenants.Users.Where(u => u.ExternalId == subject && u.Role == UserRoleType.Admin)
                    .Select(u => u.Id).SingleOrDefaultAsync(context.RequestAborted)
                : await tenants.EnsureUser(subject, claims.GetName(), claims.GetEmail(), claims.IsEmailVerified(), context.RequestAborted);
            if (userId == Guid.Empty)
                throw new ApiErrorException("Administrator access is required.", 403);

            context.Items[TenantContextKeys.UserIdItemKey] = userId;
        }

        await next(context);
    }
}
