using System.Net;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.Mcp.Server.Infrastructure;

public sealed class McpSessionContext : ISessionService
{
    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string? UserName { get; private set; }

    public bool IsConfigured { get; private set; }

    public IReadOnlySet<string> Scopes { get; private set; } = new HashSet<string>();

    public Guid GetTenantId() => IsConfigured ? TenantId : throw MissingContext();
    public Guid GetUserId() => IsConfigured ? UserId : throw MissingContext();
    public string? GetUserName() => UserName;

    private static ApiErrorException MissingContext() =>
        new("The authenticated workspace is required.", (int)HttpStatusCode.Forbidden);

    public void Set(Guid tenantId, Guid userId, string? userName, IReadOnlySet<string>? scopes = null)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ApiErrorException(
                "MCP tenant context requires a non-empty tenantId.",
                (int)HttpStatusCode.BadRequest);
        }

        if (userId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "The authenticated MCP user is missing.");
        }

        TenantId = tenantId;
        UserId = userId;
        UserName = userName;
        Scopes = scopes ?? new HashSet<string>();
        IsConfigured = true;
    }
}
