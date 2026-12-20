using Querify.Tenant.Worker.Business.Email.Abstractions;
using Querify.Tenant.Worker.Business.Email.Commands.SendEmailOutbox;
using Querify.Tenant.Worker.Business.Email.Options;
using Querify.Tenant.Worker.Business.Email.Infrastructure;
using Querify.Tenant.Worker.Business.Email.Services;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Querify.Tenant.Worker.Business.Email.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEmailBusiness(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<EmailProcessingOptions>()
            .Bind(configuration.GetSection(EmailProcessingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var systemEmail = services.AddOptions<SystemEmailOptions>()
            .Bind(configuration.GetSection(SystemEmailOptions.SectionName))
            .Validate<IHostEnvironment>((options, environment) => options.CanDeliver(environment),
                "Configure a single SystemEmail sender, SMTP endpoint and STARTTLS for Querify notifications.");
        if (configuration.GetValue<bool>($"{EmailProcessingOptions.SectionName}:{nameof(EmailProcessingOptions.PlanningRemindersEnabled)}"))
            systemEmail.ValidateOnStart();

        services.AddMediatR(config =>
            config.RegisterServicesFromAssemblyContaining<SendEmailOutboxCommandHandler>());

        services.AddScoped<ISystemEmailTransport, SmtpEmailTransport>();
        services.AddScoped<IEmailOutboxProcessorService, EmailOutboxProcessorService>();

        return services;
    }
}
