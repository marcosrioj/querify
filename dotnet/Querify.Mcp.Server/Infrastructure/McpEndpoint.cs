using Microsoft.AspNetCore.Http.Features;

namespace Querify.Mcp.Server.Infrastructure;

// Routing runs before the JWT challenge. Use the same canonical path for discovery and access.
internal sealed record McpEndpoint(Guid? WorkspaceId)
{
    public const string BasePath = "/api/mcp";
    public const string WorkspacePattern = BasePath + "/w/{workspaceId}";
    public const string MetadataPrefix = "/.well-known/oauth-protected-resource";

    public string Path => WorkspaceId is Guid id ? $"{BasePath}/w/{id:D}" : BasePath;

    public static McpEndpoint? FromRoute(HttpRequest request)
    {
        if (!request.RouteValues.TryGetValue("workspaceId", out var value))
            return new(WorkspaceId: null);

        // Kestrel decodes unreserved escapes before binding route values.
        var target = request.HttpContext.Features.Get<IHttpRequestFeature>()?.RawTarget;
        if (!request.QueryString.HasValue && target?.Contains('%') == true)
            return null;

        return value is string text && Guid.TryParseExact(text, "D", out var id) &&
               id != Guid.Empty && text == id.ToString("D")
            ? new(id)
            : null;
    }

    public bool Matches(HttpRequest request, bool metadata = false) =>
        !request.QueryString.HasValue && request.Path.Value == (metadata ? MetadataPrefix + Path : Path);

    public string Challenge(string origin, bool insufficientScope = false)
    {
        var error = insufficientScope ? "error=\"insufficient_scope\", " : "";
        return $"Bearer {error}resource_metadata=\"{origin}{MetadataPrefix}{Path}\", scope=\"knowledge:read planning:read\"";
    }
}
