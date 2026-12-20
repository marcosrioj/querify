using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Constants;

namespace Querify.Integrations.Portal.Business.Mail.Sync;

// Called only after the signed push audience, service account and subscription have matched.
// Planning resolves its usual user and connection. No tenant or user IDs are read from Google.
internal sealed class MailPushIdentity(
    IHttpContextAccessor accessor, TenantDbContext tenants)
{
    public async Task<IDisposable> Begin(Guid tenant, Guid user, CancellationToken ct)
    {
        var context = accessor.HttpContext ?? throw new ApiErrorException("invalid_origin", 403);
        if (!await tenants.ActiveMemberships.AnyAsync(m => m.TenantId == tenant && m.UserId == user, ct))
            throw new ApiErrorException("integration_access_denied", 403);

        var prior = new PriorSession(context);
        context.Items[TenantContextKeys.TenantIdItemKey] = tenant;
        context.Items[TenantContextKeys.UserIdItemKey] = user;
        return prior;
    }

    private sealed class PriorSession(HttpContext context) : IDisposable
    {
        private readonly object? userId = context.Items[TenantContextKeys.UserIdItemKey];
        private readonly object? tenantId = context.Items[TenantContextKeys.TenantIdItemKey];

        public void Dispose()
        {
            Restore(TenantContextKeys.UserIdItemKey, userId);
            Restore(TenantContextKeys.TenantIdItemKey, tenantId);
        }

        private void Restore(string key, object? value)
        {
            if (value == null) context.Items.Remove(key);
            else context.Items[key] = value;
        }
    }
}
