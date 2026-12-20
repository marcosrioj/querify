using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Extensions;
using Querify.Tenant.Worker.Business.Email.Commands.SendEmailOutbox;
using Querify.Tenant.Worker.Business.Email.Options;

namespace Querify.Tenant.Worker.Business.Email.Commands.ProcessEmailOutboxBatch;

public sealed class ProcessEmailOutboxBatchCommandHandler(
    TenantDbContext dbContext,
    IMediator mediator,
    IOptionsMonitor<EmailProcessingOptions> optionsMonitor,
    ILogger<ProcessEmailOutboxBatchCommandHandler> logger)
    : IRequestHandler<ProcessEmailOutboxBatchCommand, bool>
{
    public async Task<bool> Handle(ProcessEmailOutboxBatchCommand request, CancellationToken cancellationToken)
    {
        var options = optionsMonitor.CurrentValue;
        if (!options.PlanningRemindersEnabled) return false;

        var queue = dbContext.EmailOutboxes;
        var processed = false;
        await foreach (var item in queue.ClaimBatchAsync(
                           x => x.QueuedDateUtc, options.BatchSize, options.LeaseDuration, cancellationToken))
        {
            string? error = null;
            TimeSpan? retry = null;
            try
            {
                await mediator.Send(new SendEmailOutboxCommand(item.Id, item.TenantUserId, item.ProcessingToken!.Value),
                    cancellationToken);
            }
            catch (ReminderUnavailableException)
            {
                error = "Reminder expired, revoked or no longer available.";
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError("Email delivery failed for {RecordId} with {ErrorType}.", item.Id, ex.GetType().Name);
                error = "Email delivery failed.";
                if (item.AttemptCount < options.MaxRetryCount) retry = options.FailureBackoff;
            }

            await queue.FinishAttemptAsync(item, error, retry, cancellationToken);
            processed = true;
        }

        return processed;
    }
}
