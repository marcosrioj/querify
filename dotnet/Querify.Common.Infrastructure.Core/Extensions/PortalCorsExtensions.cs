using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Querify.Common.Infrastructure.Core.Extensions;

public static class PortalCorsExtensions
{
    public static void AddPortalCors(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        bool signalR = false)
    {
        var configured = configuration["CORS:AllowedOrigins"];
        if (configured is null && environment.IsDevelopment())
            configured = "http://localhost:5500;http://127.0.0.1:5500;https://dev.portal.querify.net";

        var origins = configured?.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (origins is not { Length: > 0 } || !origins.All(IsOrigin))
            throw new InvalidOperationException("Set CORS:AllowedOrigins to explicit HTTP or HTTPS Portal origins.");

        services.AddCors(cors => cors.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader();
            if (signalR)
                policy.AllowCredentials();
        }));

        if (signalR)
        {
            services.Configure<WebSocketOptions>(options =>
            {
                foreach (var origin in origins)
                    options.AllowedOrigins.Add(origin);
            });
        }
    }

    private static bool IsOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
        uri.Scheme is "https" or "http" &&
        uri.UserInfo.Length == 0 &&
        uri.HostNameType != UriHostNameType.Unknown &&
        string.Equals(origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
}
