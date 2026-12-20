using Querify.Common.Infrastructure.MassTransit.Extensions;
using Querify.Common.Infrastructure.MassTransit.Models;
using Querify.Common.Infrastructure.Signalr.Portal.Extensions;
using Querify.Models.QnA.Events;
using Querify.QnA.Portal.Api.Consumers;
using Querify.QnA.Portal.Api.Events;
using Querify.QnA.Portal.Business.Source.Abstractions;

namespace Querify.QnA.Portal.Api.Extensions;

public static class EventsServiceCollectionExtensions
{
    public static IServiceCollection AddEventsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPortalSignalR(configuration);
        services.AddScoped<ISourceUploadCompletedEventPublisher, MassTransitSourceUploadCompletedEventPublisher>();

        return services.AddFanoutConsumer<SourceUploadStatusChangedConsumer,
            SourceUploadStatusChangedIntegrationEvent, SourceUploadCompletedIntegrationEvent>(
            configuration.GetRequiredSection(RabbitMqOption.Name).Get<RabbitMqOption>(),
            SourceUploadIntegrationEventNames.StatusChangedQueueName,
            SourceUploadIntegrationEventNames.StatusChangedExchangeName,
            SourceUploadIntegrationEventNames.CompletedExchangeName);
    }
}
