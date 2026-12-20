using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Querify.Common.Infrastructure.Telemetry.Extensions;

public static class TelemetryServiceCollectionExtensions
{
    public static IServiceCollection AddTelemetry(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        params string[] additionalActivitySources)
    {
        var otlpEndpoint = configuration["OpenTelemetry:Otlp:Endpoint"];
        if (string.IsNullOrWhiteSpace(otlpEndpoint)) return services;

        var serviceName = configuration["OpenTelemetry:ServiceName"] ?? environment.ApplicationName;
        var serviceVersion = typeof(TelemetryServiceCollectionExtensions).Assembly.GetName().Version?.ToString() ??
                             "unknown";

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName: serviceName, serviceVersion: serviceVersion)
                .AddAttributes(new[]
                {
                    new KeyValuePair<string, object>("deployment.environment.name", environment.EnvironmentName)
                }))
            .WithTracing(tracing =>
            {
                tracing
                    .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(0.1)))
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation()
                    .AddSource("MassTransit");

                foreach (var source in additionalActivitySources.Where(x => !string.IsNullOrWhiteSpace(x)))
                {
                    tracing.AddSource(source);
                }

                tracing.AddOtlpExporter(exporter => exporter.Endpoint = new Uri(otlpEndpoint));
            });

        return services;
    }
}