using Microsoft.AspNetCore.Http.Features;
using Querify.Common.Infrastructure.Core.Extensions;
using Querify.Mcp.Common.Security;
using Querify.Mcp.Server.Extensions;

namespace Querify.Mcp.Server.Infrastructure;

public sealed class McpHttpAccess(RequestDelegate next, string origin)
{
    public async Task InvokeAsync(HttpContext http, McpRequestContext access)
    {
        var request = http.Request;
        if (request.Path != McpOAuthExtensions.Endpoint || request.QueryString.HasValue ||
            request.Headers.ContainsKey("Content-Encoding") ||
            request.Headers.TryGetValue("Origin", out var browserOrigin) &&
            !string.Equals(browserOrigin, origin, StringComparison.OrdinalIgnoreCase))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (!http.TryGetTenantIdFromHeader(out var tenantId))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var scopes = McpToolAuthorization.GrantedScopes(http.User);
        if (!scopes.Overlaps(McpToolAuthorization.SupportedScopes(access.WriteEnabled)))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            http.Response.Headers.WWWAuthenticate = $"Bearer error=\"insufficient_scope\", " +
                $"resource_metadata=\"{origin}/.well-known/oauth-protected-resource/api/mcp\", scope=\"knowledge:read planning:read\"";
            return;
        }
        if (!await access.AuthorizeHttp(tenantId, http.User.FindFirst("sub")?.Value, scopes, http.RequestAborted))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var maxSize = access.WriteEnabled && (scopes.Contains("mail:send") || scopes.Contains("mail:write")) ? 16 * 1024 * 1024 : 72 * 1024;
        if (request.ContentLength > maxSize)
        {
            http.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } body)
            body.MaxRequestBodySize = maxSize;

        // Activity records use trusted connection data and an explicit MCP channel.
        request.Headers.Remove("X-Forwarded-For");
        request.Headers.UserAgent = "Querify.Mcp.Server";
        http.Items[typeof(McpSessionContext)] = access.Session;
        await next(http);
    }
}
