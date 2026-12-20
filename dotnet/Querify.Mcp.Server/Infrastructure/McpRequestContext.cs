using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Querify.Common.EntityFramework.Tenant;
using Querify.Mcp.Server.Options;

namespace Querify.Mcp.Server.Infrastructure;

public sealed class McpRequestContext(
    McpSessionContext session,
    TenantDbContext db,
    IHttpContextAccessor accessor,
    IOptions<McpServerOptions> options)
{
    public McpSessionContext Session => session;
    public bool WriteEnabled => options.Value.EnableWriteTools;

    public async Task<bool> AuthorizeHttp(Guid tenantId, string? subject, IReadOnlySet<string> scopes, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(subject)) return false;
        var member = await db.ActiveMemberships
            .Where(m => m.TenantId == tenantId && m.User.ExternalId == subject)
            .Select(m => new { m.UserId, m.User.GivenName })
            .SingleOrDefaultAsync(ct);
        if (member == null) return false;
        session.Set(tenantId, member.UserId, member.GivenName, scopes);
        return true;
    }

    public Task<bool> StillAuthorized(CancellationToken ct)
    {
        var subject = accessor.HttpContext?.User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(subject)) return Task.FromResult(false);
        return db.ActiveMemberships.AnyAsync(m => m.UserId == session.UserId &&
            m.TenantId == session.TenantId && m.User.ExternalId == subject, ct);
    }
}
