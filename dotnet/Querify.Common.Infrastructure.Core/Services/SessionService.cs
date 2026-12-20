using System.Net;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Constants;
using Microsoft.AspNetCore.Http;

namespace Querify.Common.Infrastructure.Core.Services;

public sealed class SessionService : ISessionService
{
    private readonly IClaimService _claimService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public SessionService(
        IClaimService claimService,
        IHttpContextAccessor httpContextAccessor)
    {
        _claimService = claimService;
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid GetTenantId()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is null ||
            !httpContext.Items.TryGetValue(TenantContextKeys.TenantIdItemKey, out var tenantIdValue) ||
            tenantIdValue is not Guid tenantId || tenantId == Guid.Empty)
        {
            throw new ApiErrorException(
                "Tenant context is missing from the current request.",
                errorCode: (int)HttpStatusCode.BadRequest);
        }

        return tenantId;
    }

    public Guid GetUserId()
    {
        return _httpContextAccessor.HttpContext?.Items[TenantContextKeys.UserIdItemKey] is Guid userId
            ? userId
            : Guid.Empty;
    }

    public string? GetUserName()
    {
        return _claimService.GetName() ?? _claimService.GetEmail();
    }
}
