using Microsoft.Extensions.Options;
using Querify.Tenant.Worker.Business.Billing.Abstractions;
using Querify.Tenant.Worker.Business.Billing.Options;
using Querify.Tenant.Worker.Business.Email.Abstractions;
using Querify.Tenant.Worker.Business.Email.Options;

namespace Querify.Tenant.Worker.Api.HostedServices;

internal sealed class QueueHostedService(
    IServiceScopeFactory scopes,
    IOptions<BillingProcessingOptions> billing,
    IOptions<EmailProcessingOptions> email,
    IHostApplicationLifetime lifetime,
    ILogger<QueueHostedService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var processors = new List<Task>();
        if (billing.Value.Enabled)
            processors.Add(PollAsync<IBillingWebhookInboxProcessorService>(
                billing.Value.PollingInterval, (worker, token) => worker.ProcessBatchAsync(token), stoppingToken));
        if (email.Value.PlanningRemindersEnabled)
            processors.Add(PollAsync<IEmailOutboxProcessorService>(
                email.Value.PollingInterval, (worker, token) => worker.ProcessBatchAsync(token), stoppingToken));

        if (processors.Count == 0)
        {
            logger.LogInformation("No tenant queue is enabled. Stopping the worker.");
            lifetime.StopApplication();
        }
        return Task.WhenAll(processors);
    }

    private async Task PollAsync<T>(TimeSpan interval, Func<T, CancellationToken, Task<bool>> process,
        CancellationToken stoppingToken) where T : notnull
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (await process(scope.ServiceProvider.GetRequiredService<T>(), stoppingToken)) continue;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Polling {Processor} failed with {ErrorType}.", typeof(T).Name, ex.GetType().Name);
            }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
