using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Querify.Common.Infrastructure.Core.Extensions;
using Xunit;

namespace Querify.Common.Architecture.Test.IntegrationTests.Shared.Configuration;

public sealed class PortalCorsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("https://*.example.com")]
    [InlineData("https://portal.example.com/path")]
    [InlineData("https://user@portal.example.com")]
    [InlineData("https://portal.example.com;null")]
    public void ProductionRejectsMissingOrNonOriginValues(string? origins)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new() { EnvironmentName = Environments.Production });
        builder.Configuration["CORS:AllowedOrigins"] = origins;

        Assert.Throws<InvalidOperationException>(() =>
            builder.Services.AddPortalCors(builder.Configuration, builder.Environment));
    }

    [Fact]
    public void DevelopmentAllowsOnlyLocalPortalOriginsByDefault()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new() { EnvironmentName = Environments.Development });
        builder.Services.AddPortalCors(builder.Configuration, builder.Environment);
        using var services = builder.Services.BuildServiceProvider();

        var policy = Policy(services);
        Assert.True(policy.IsOriginAllowed("http://localhost:5500"));
        Assert.True(policy.IsOriginAllowed("http://127.0.0.1:5500"));
        Assert.True(policy.IsOriginAllowed("https://dev.portal.querify.net"));
        Assert.False(policy.IsOriginAllowed("https://other.example.com"));
        Assert.False(policy.SupportsCredentials);
    }

    [Fact]
    public void SignalRUsesTheSameExplicitOriginsForCorsAndWebSockets()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new() { EnvironmentName = Environments.Production });
        builder.Configuration["CORS:AllowedOrigins"] = "https://portal.example.com; https://other.example.com";
        builder.Services.AddPortalCors(builder.Configuration, builder.Environment, signalR: true);
        using var services = builder.Services.BuildServiceProvider();

        var policy = Policy(services);
        var sockets = services.GetRequiredService<IOptions<WebSocketOptions>>().Value;
        Assert.True(policy.SupportsCredentials);
        Assert.True(policy.IsOriginAllowed("https://portal.example.com"));
        Assert.True(policy.IsOriginAllowed("https://other.example.com"));
        Assert.False(policy.IsOriginAllowed("http://localhost:5500"));
        Assert.False(policy.IsOriginAllowed("https://portal.example.com.attacker.example"));
        Assert.Equal(policy.Origins, sockets.AllowedOrigins);
    }

    private static CorsPolicy Policy(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<CorsOptions>>().Value;
        return options.GetPolicy(options.DefaultPolicyName)!;
    }
}
