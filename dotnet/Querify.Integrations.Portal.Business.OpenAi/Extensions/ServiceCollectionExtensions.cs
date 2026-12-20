using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Integrations.Portal.Business.OpenAi.Platform;
using Querify.Integrations.Portal.Business.OpenAi.Service;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Querify.Integrations.Portal.Business.OpenAi.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOpenAiBusiness(this IServiceCollection services)
    {
        services.AddSingleton<ChatGptCallback>();
        services.AddScoped(provider => new ChatGptAccount(
            provider.GetRequiredService<IntegrationVault>(),
            provider.GetRequiredService<TimeProvider>(),
            Provider(TimeSpan.FromSeconds(20), 256 * 1024),
            provider.GetRequiredService<ChatGptCallback>()
        ));
        services.AddScoped<PlatformAccount>();
        services.AddSingleton(_ => new OpenAiCatalog(Provider(TimeSpan.FromSeconds(20), 2 * 1024 * 1024)));
        // The handlers bound each request separately. Keep the transport limit above them.
        services.AddSingleton(_ => new OpenAiResponses(Provider(TimeSpan.FromSeconds(60), 4 * 1024 * 1024)));
        services.AddScoped<OpenAiConnections>();
        services.AddScoped<IOpenAiService, OpenAiService>();
        return services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<OpenAiService>());
    }

    private static HttpClient Provider(TimeSpan timeout, long buffer) =>
        new(
            new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false,
                ActivityHeadersPropagator = null,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            }
        )
        {
            Timeout = timeout,
            MaxResponseContentBufferSize = buffer,
        };
}
