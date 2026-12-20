using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Querify.Tenant.Worker.Business.Email.Extensions;
using Querify.Tenant.Worker.Business.Email.Options;
using Xunit;

namespace Querify.Tenant.Worker.Test.IntegrationTests.Tests.Email;

public sealed class SystemEmailOptionsTests
{
    [Fact]
    public void OnlyTheSystemSenderAndRelayAreBound()
    {
        var builder = Worker();
        builder.Configuration["SystemEmail:Host"] = "relay.example.test";
        builder.Configuration["SystemEmail:Port"] = "587";
        builder.Configuration["SystemEmail:EnableSsl"] = "true";
        builder.Configuration["SystemEmail:Username"] = "notifications";
        builder.Configuration["SystemEmail:Password"] = "fixture-password";
        builder.Configuration["Tenants:workspace:SystemEmail:FromAddress"] = "other@example.test";
        builder.Configuration["Integrations:Gmail:SystemEmail:Host"] = "gmail.example.test";
        using var provider = builder.Services.BuildServiceProvider();
        provider.GetRequiredService<IStartupValidator>().Validate();

        var smtp = provider.GetRequiredService<IOptions<SystemEmailOptions>>().Value;
        Assert.Equal("system@example.test", smtp.FromAddress);
        Assert.Equal("relay.example.test", smtp.Host);
    }

    [Theory]
    [InlineData("Production", "localhost", "")]
    [InlineData("Development", "remote.example.test", "")]
    [InlineData("Development", "smtp", "credentials")]
    public void UnencryptedDeliveryIsLimitedToAnonymousDevelopmentSink(string environment, string host, string username)
    {
        var builder = Worker(environment);
        builder.Configuration["SystemEmail:Host"] = host;
        builder.Configuration["SystemEmail:Username"] = username;
        builder.Configuration["SystemEmail:Password"] = username;
        using var provider = builder.Services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    [Fact]
    public void LocalCaptureAndWorkersWithoutMailCanStartWithoutCredentials()
    {
        var development = Worker(Environments.Development);
        using var capture = development.Services.BuildServiceProvider();
        capture.GetRequiredService<IStartupValidator>().Validate();

        var disabled = Worker(enabled: false);
        using var billing = disabled.Services.BuildServiceProvider();
        billing.GetRequiredService<IStartupValidator>().Validate();
    }

    private static HostApplicationBuilder Worker(string environment = "Production", bool enabled = true)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            EnvironmentName = environment
        });
        builder.Configuration["TenantWorker:EmailOutbox:PlanningRemindersEnabled"] = enabled.ToString();
        builder.Configuration["SystemEmail:FromName"] = "Querify";
        builder.Configuration["SystemEmail:FromAddress"] = "system@example.test";
        builder.Configuration["SystemEmail:Host"] = "smtp";
        builder.Configuration["SystemEmail:Port"] = "1025";
        builder.Services.AddEmailBusiness(builder.Configuration);
        return builder;
    }
}
