using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Extensions;
using Querify.Integrations.Portal.Business.OpenAi.Extensions;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Recording;
using Querify.Integrations.Portal.Business.Mail.Service;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Microsoft.Extensions.DependencyInjection;

namespace Querify.Integrations.Portal.Business.Mail.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddIntegrationsBusiness(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddIntegrationsDb(configuration);
        services.AddOpenAiBusiness();
        services.AddScoped<MailStore>();
        services.AddScoped<MailPushIdentity>();
        services.AddHttpClient<GoogleMailCredentials>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.MaxResponseContentBufferSize = 128 * 1024;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() =>
            new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ActivityHeadersPropagator = null });
        services.AddScoped<IGoogleMailCredentials>(provider => provider.GetRequiredService<GoogleMailCredentials>());
        services.AddSingleton(provider => new PushToken(
            new HttpClient(
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    UseProxy = false,
                    ActivityHeadersPropagator = null,
                }
            )
            {
                Timeout = TimeSpan.FromSeconds(12),
                MaxResponseContentBufferSize = 64 * 1024,
            },
            provider.GetRequiredService<TimeProvider>()
        ));
        services.AddScoped<MailTriage>();
        services.AddScoped<MailHistory>();
        services.AddScoped<IMailService, MailService>();
        services
            .AddHttpClient<GoogleMail>(client =>
            {
                // Each call sets its own deadline. This bound only stops a call that ignores it.
                client.Timeout = TimeSpan.FromSeconds(120);
                // Room for a 10 MB attachment as base64url JSON or a long conversation.
                client.MaxResponseContentBufferSize = 16 * 1024 * 1024;
            })
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    UseProxy = false,
                    ActivityHeadersPropagator = null,
                }
            );
        return services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<MailService>());
    }
}
