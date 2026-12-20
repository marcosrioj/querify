using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Querify.QnA.Common.Domain.Options;
using Querify.QnA.Worker.Business.Source.Abstractions;
using Querify.QnA.Worker.Business.Source.Commands.VerifyUploadedSource;
using Querify.QnA.Worker.Business.Source.Consumers;
using Querify.QnA.Worker.Business.Source.HostedServices;
using Querify.QnA.Worker.Business.Source.Options;
using Querify.QnA.Worker.Business.Source.Services;

namespace Querify.QnA.Worker.Business.Source.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSourceWorker(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddOptions<SourceUploadOptions>()
            .BindConfiguration(SourceUploadOptions.SectionName)
            .Validate(options => options.MaxUploadBytes > 0, "Source upload max size must be greater than zero.")
            .Validate(options => options.PendingExpirationHours > 0,
                "Source upload pending expiration hours must be greater than zero.")
            .Validate(options => options.AllowedContentTypes.Length > 0,
                "At least one source upload content type must be allowed.")
            .ValidateOnStart();

        services.AddOptions<PendingSourceUploadExpiryOptions>()
            .BindConfiguration(PendingSourceUploadExpiryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddMediatR(config =>
            config.RegisterServicesFromAssemblyContaining<VerifyUploadedSourceCommandHandler>());

        services.AddScoped<ISourceUploadCompletedConsumerService, SourceUploadCompletedConsumerService>();
        services.AddScoped<IPendingSourceUploadExpiryProcessorService, PendingSourceUploadExpiryProcessorService>();
        services.AddHostedService<PendingSourceUploadExpiryHostedService>();

        ConfigureThreatScanner(services, configuration, environment);

        return services;
    }

    private static void ConfigureThreatScanner(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var options = configuration.GetSection(SourceUploadOptions.SectionName);
        var mode = options["ThreatScanningMode"];
        if (environment.IsDevelopment() && string.Equals(mode, "Noop", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IUploadThreatScanner, NoopUploadThreatScanner>();
            return;
        }

        var path = options["ClamAvSocketPath"];
        if (string.Equals(mode, "ClamAV", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path))
        {
            services.AddSingleton<IUploadThreatScanner>(new ClamAvUploadThreatScanner(path));
            return;
        }

        throw new InvalidOperationException(
            "Configure SourceUpload:ThreatScanningMode=ClamAV and an absolute SourceUpload:ClamAvSocketPath. " +
            "Noop is allowed only in Development.");
    }
}
