using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.MassTransit.Models;
using RabbitMQ.Client;

namespace Querify.Common.Infrastructure.MassTransit.Extensions;

public static class RabbitMqServiceCollectionExtensions
{
    public static IServiceCollection AddFanoutConsumer<TConsumer, TIncoming, TOutgoing>(
        this IServiceCollection services, RabbitMqOption? options, string queueName,
        string incomingExchange, string outgoingExchange)
        where TConsumer : class, IConsumer<TIncoming>
        where TIncoming : class
        where TOutgoing : class
    {
        if (options == null || string.IsNullOrWhiteSpace(options.Hostname) ||
            options.Port is < 1 or > ushort.MaxValue || options.PrefetchCount is < 1 or > ushort.MaxValue ||
            options.ConcurrencyLimit < 1 || options.Retry.Count < 0 || options.Retry.IntervalMilliseconds < 1)
            throw new InvalidOperationException("Invalid RabbitMQ connection, concurrency or retry settings.");

        services.AddMassTransit(registration =>
        {
            registration.AddConsumer<TConsumer>();
            registration.UsingRabbitMq((context, bus) =>
            {
                bus.Host(options.Hostname, (ushort)options.Port, "/", host =>
                {
                    host.Username(options.Username);
                    host.Password(options.Password);
                });

                bus.Message<TIncoming>(message => message.SetEntityName(incomingExchange));
                bus.Message<TOutgoing>(message => message.SetEntityName(outgoingExchange));
                bus.Publish<TOutgoing>(publish => publish.ExchangeType = ExchangeType.Fanout);
                bus.ReceiveEndpoint(queueName, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.PrefetchCount = (ushort)options.PrefetchCount;
                    endpoint.ConcurrentMessageLimit = options.ConcurrencyLimit;
                    if (options.Retry.Count > 0)
                        endpoint.UseMessageRetry(retry => retry.Interval(
                            options.Retry.Count, TimeSpan.FromMilliseconds(options.Retry.IntervalMilliseconds)));
                    endpoint.Bind(incomingExchange, bind => bind.ExchangeType = ExchangeType.Fanout);
                    endpoint.ConfigureConsumer<TConsumer>(context);
                });
            });
        });
        return services;
    }
}
