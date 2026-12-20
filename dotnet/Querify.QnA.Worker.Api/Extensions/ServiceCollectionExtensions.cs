using Querify.Common.Infrastructure.MassTransit.Extensions;
using Querify.Common.Infrastructure.MassTransit.Models;
using Querify.Models.QnA.Events;
using Querify.QnA.Worker.Api.Consumers;
using Querify.QnA.Worker.Api.Events;
using Querify.QnA.Worker.Business.Source.Abstractions;
using Querify.QnA.Worker.Business.Source.Extensions;

namespace Querify.QnA.Worker.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddQnAWorkerFeatures(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSourceWorker(configuration, environment);
        services.AddScoped<ISourceUploadStatusChangedEventPublisher, MassTransitSourceUploadStatusChangedEventPublisher>();

        services.AddFanoutConsumer<SourceUploadCompletedConsumer,
            SourceUploadCompletedIntegrationEvent, SourceUploadStatusChangedIntegrationEvent>(
            configuration.GetRequiredSection(RabbitMqOption.Name).Get<RabbitMqOption>(),
            SourceUploadIntegrationEventNames.CompletedQueueName,
            SourceUploadIntegrationEventNames.CompletedExchangeName,
            SourceUploadIntegrationEventNames.StatusChangedExchangeName);
    }
}
