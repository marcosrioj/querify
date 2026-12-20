using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Querify.Common.Infrastructure.Core.Extensions;
using Querify.Common.Infrastructure.Core.Options;
using Querify.Mcp.Common.Security;
using Querify.Mcp.Server.Infrastructure;

namespace Querify.Mcp.Server.Extensions;

public static class McpOAuthExtensions
{
    public static void AddMcpOAuth(this IServiceCollection services, ConfigurationManager configuration)
    {
        var jwt = configuration.GetRequiredSection(JwtAuthenticationOptions.Name).Get<JwtAuthenticationOptions>();
        if (!Uri.TryCreate(jwt?.Authority, UriKind.Absolute, out var issuer) || issuer.Scheme != "https" ||
            issuer.Fragment != "" || issuer.UserInfo != "" || issuer.Query != "" ||
            !Uri.TryCreate(jwt.Audience, UriKind.Absolute, out var audience) ||
            !(audience.Scheme == "https" || audience.Scheme == "http" && audience.IsLoopback) ||
            audience.PathAndQuery != McpEndpoint.BasePath || audience.Fragment != "" || audience.UserInfo != "")
            throw new InvalidOperationException("Configure JwtAuthentication:Authority (HTTPS) and Audience (public MCP URL).");

        var enabled = configuration.GetValue<bool>("McpServer:EnableWriteTools");
        var origin = audience.GetLeftPart(UriPartial.Authority);
        services.AddSingleton(new Resource(issuer.AbsoluteUri, origin, enabled));

        services.AddDefaultAuthentication(configuration);
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.RequireHttpsMetadata = true;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
            options.TokenValidationParameters.ValidIssuer = jwt.Authority;
            options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience = false;
            options.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
            options.Events.OnChallenge = context =>
            {
                context.HandleResponse();
                var endpoint = McpEndpoint.FromRoute(context.Request);
                if (endpoint == null)
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                else if (!endpoint.Matches(context.Request))
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                else
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.Headers.WWWAuthenticate = endpoint.Challenge(origin);
                }
                return Task.CompletedTask;
            };
            options.Events.OnTokenValidated = context =>
            {
                if (string.IsNullOrWhiteSpace(context.Principal?.FindFirst("sub")?.Value))
                    context.Fail("Missing subject.");
                return Task.CompletedTask;
            };
        });
        services.AddAuthorization();
    }

    public static void MapQuerifyMcp(this WebApplication app)
    {
        var resource = app.Services.GetRequiredService<Resource>();
        IResult Metadata(HttpRequest request)
        {
            var endpoint = McpEndpoint.FromRoute(request);
            if (endpoint == null || !endpoint.Matches(request, metadata: true))
                return Results.NotFound();

            // Discovery does not look up a tenant or reflect the request Host.
            return Results.Json(new
            {
                resource = resource.Origin + endpoint.Path,
                authorization_servers = new[] { resource.Issuer },
                scopes_supported = McpToolAuthorization.SupportedScopes(resource.WriteEnabled),
                bearer_methods_supported = new[] { "header" }
            });
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments(McpEndpoint.BasePath), branch =>
            branch.UseMiddleware<McpHttpAccess>(resource.Origin));
        foreach (var path in new[] { McpEndpoint.BasePath, McpEndpoint.WorkspacePattern })
        {
            app.MapGet(McpEndpoint.MetadataPrefix + path, Metadata).AllowAnonymous();
            app.MapMcp(path).RequireAuthorization();
        }
    }

    private sealed record Resource(string Issuer, string Origin, bool WriteEnabled);
}
