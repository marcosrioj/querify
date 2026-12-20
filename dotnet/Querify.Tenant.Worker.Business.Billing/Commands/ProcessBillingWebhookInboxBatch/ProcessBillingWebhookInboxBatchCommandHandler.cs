using System.Text.Json;
using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Extensions;
using Querify.Tenant.Worker.Business.Billing.Commands.DispatchBillingWebhookInbox;
using Querify.Tenant.Worker.Business.Billing.Options;

namespace Querify.Tenant.Worker.Business.Billing.Commands.ProcessBillingWebhookInboxBatch;

public sealed class ProcessBillingWebhookInboxBatchCommandHandler(
    TenantDbContext dbContext,
    IMediator mediator,
    IOptionsMonitor<BillingProcessingOptions> optionsMonitor,
    ILogger<ProcessBillingWebhookInboxBatchCommandHandler> logger)
    : IRequestHandler<ProcessBillingWebhookInboxBatchCommand, bool>
{
    public async Task<bool> Handle(ProcessBillingWebhookInboxBatchCommand request, CancellationToken cancellationToken)
    {
        var options = optionsMonitor.CurrentValue;
        if (!options.Enabled) return false;

        var queue = dbContext.BillingWebhookInboxes;
        var processed = false;
        await foreach (var item in queue.ClaimBatchAsync(
                           x => x.ReceivedDateUtc, options.BatchSize, options.LeaseDuration, cancellationToken))
        {
            string? error = null;
            TimeSpan? retry = null;
            try
            {
                await mediator.Send(new DispatchBillingWebhookInboxCommand(item), cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or ApiErrorException { ErrorCode: 409 })
            {
                error = "Invalid billing event or conflicting tenant bindings.";
                logger.LogWarning("Rejected billing event {RecordId} with {ErrorType}.", item.Id, ex.GetType().Name);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError("Billing event processing failed for {RecordId} with {ErrorType}.", item.Id, ex.GetType().Name);
                error = "Billing event processing failed.";
                if (item.AttemptCount < options.MaxRetryCount) retry = options.FailureBackoff;
            }
            finally
            {
                // Failed changes from one tenant must never be saved with the next event.
                dbContext.ChangeTracker.Clear();
            }

            await queue.FinishAttemptAsync(item, error, retry, cancellationToken);
            processed = true;
        }

        return processed;
    }
}
