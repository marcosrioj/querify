using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Querify.Common.Infrastructure.Core.Extensions;
using Querify.Common.Infrastructure.Core.Options;
using Querify.Mcp.Common.Security;
using Querify.Mcp.Server.Infrastructure;

namespace Querify.Mcp.Server.Extensions;

public static class McpOAuthExtensions
{
    public const string Endpoint = "/api/mcp";
    private const string Metadata = "/.well-known/oauth-protected-resource" + Endpoint;

    public static void AddMcpOAuth(this IServiceCollection services, ConfigurationManager configuration)
    {
        var jwt = configuration.GetRequiredSection(JwtAuthenticationOptions.Name).Get<JwtAuthenticationOptions>();
        if (!Uri.TryCreate(jwt?.Authority, UriKind.Absolute, out var issuer) || issuer.Scheme != "https" ||
            issuer.Fragment != "" || issuer.UserInfo != "" || issuer.Query != "" ||
            !Uri.TryCreate(jwt.Audience, UriKind.Absolute, out var audience) ||
            !(audience.Scheme == "https" || audience.Scheme == "http" && audience.IsLoopback) ||
            audience.PathAndQuery != Endpoint || audience.Fragment != "" || audience.UserInfo != "")
            throw new InvalidOperationException("Configure JwtAuthentication:Authority (HTTPS) and Audience (public MCP URL).");

        var enabled = configuration.GetValue<bool>("McpServer:EnableWriteTools");
        var metadata = new Uri(audience, Metadata).AbsoluteUri;
        var origin = audience.GetLeftPart(UriPartial.Authority);
        services.AddSingleton(new Resource(issuer.AbsoluteUri, jwt.Audience, origin, enabled));

        services.AddDefaultAuthentication(configuration);
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.RequireHttpsMetadata = true;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
            options.TokenValidationParameters.ValidIssuer = jwt.Authority;
            options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience = false;
            options.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
            options.Challenge = $"Bearer resource_metadata=\"{metadata}\", scope=\"knowledge:read planning:read\"";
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
        app.MapGet(Metadata, () => Results.Json(new
        {
            resource = resource.Audience,
            authorization_servers = new[] { resource.Issuer },
            scopes_supported = McpToolAuthorization.SupportedScopes(resource.WriteEnabled),
            bearer_methods_supported = new[] { "header" }
        })).AllowAnonymous();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments(Endpoint), branch =>
            branch.UseMiddleware<McpHttpAccess>(resource.Origin));
        app.MapMcp(Endpoint).RequireAuthorization();
    }

    private sealed record Resource(string Issuer, string Audience, string Origin, bool WriteEnabled);
}
