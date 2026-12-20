using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Enums;
using Querify.Common.EntityFramework.Tenant.Extensions;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Worker.Business.Billing.Commands.ProcessBillingWebhookInboxBatch;
using Querify.Tenant.Worker.Business.Billing.Options;
using Querify.Tenant.Worker.Test.IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Querify.Tenant.Worker.Test.IntegrationTests.Tests.Billing;

public class ProcessBillingWebhookInboxBatchCommandHandlerTests
{
    private static BillingProcessingOptions DefaultOptions => new()
    {
        Enabled = true,
        BatchSize = 10,
        LeaseDurationSeconds = 120,
        FailureBackoffSeconds = 60,
        MaxRetryCount = 3
    };

    private static ProcessBillingWebhookInboxBatchCommandHandler CreateHandler(
        Querify.Common.EntityFramework.Tenant.TenantDbContext dbContext,
        FakeMediator mediator,
        BillingProcessingOptions? options = null)
    {
        var monitor = new TestOptionsMonitor<BillingProcessingOptions>(options ?? DefaultOptions);
        var logger = NullLogger<ProcessBillingWebhookInboxBatchCommandHandler>.Instance;
        return new ProcessBillingWebhookInboxBatchCommandHandler(dbContext, mediator, monitor, logger);
    }

    private static async Task<BillingWebhookInbox> SeedPendingItemAsync(
        Querify.Common.EntityFramework.Tenant.TenantDbContext dbContext,
        int attemptCount = 0,
        DateTime? nextAttemptDateUtc = null,
        DateTime? lockedUntilDateUtc = null)
    {
        var item = new BillingWebhookInbox
        {
            Provider = BillingProviderType.Stripe,
            SignatureValid = true,
            ExternalEventId = $"evt_test_{Guid.NewGuid():N}",
            EventType = "invoice.paid",
            PayloadJson = """{"id":"evt_1","type":"invoice.paid"}""",
            Status = ControlPlaneMessageStatus.Pending,
            AttemptCount = attemptCount,
            NextAttemptDateUtc = nextAttemptDateUtc,
            LockedUntilDateUtc = lockedUntilDateUtc
        };
        dbContext.BillingWebhookInboxes.Add(item);
        await dbContext.SaveChangesAsync();
        return item;
    }

    [Fact]
    public async Task PendingItem_MediatorSucceeds_MarkedCompletedAndReturnsOne()
    {
        using var context = TestContext.Create();
        var seeded = await SeedPendingItemAsync(context.DbContext);

        var mediator = new FakeMediator();
        var handler = CreateHandler(context.DbContext, mediator);

        var processedAny = await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        Assert.True(processedAny);
        Assert.Equal(1, mediator.SendCallCount);

        var item = await context.DbContext.BillingWebhookInboxes
            .AsNoTracking()
            .SingleAsync(e => e.Id == seeded.Id);
        Assert.Equal(ControlPlaneMessageStatus.Completed, item.Status);
        Assert.NotNull(item.ProcessedDateUtc);
        Assert.Null(item.LastError);
        Assert.Null(item.LockedUntilDateUtc);
        Assert.Null(item.ProcessingToken);
    }

    [Fact]
    public async Task PendingItem_MediatorThrows_MarkedPendingWithRetryScheduled()
    {
        using var context = TestContext.Create();
        var seeded = await SeedPendingItemAsync(context.DbContext);

        var mediator = new FakeMediator();
        mediator.EnqueueException(new InvalidOperationException("transient error"));
        var handler = CreateHandler(context.DbContext, mediator);

        var processedAny = await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        Assert.True(processedAny);

        var item = await context.DbContext.BillingWebhookInboxes
            .AsNoTracking()
            .SingleAsync(e => e.Id == seeded.Id);
        Assert.Equal(ControlPlaneMessageStatus.Pending, item.Status);
        Assert.NotNull(item.NextAttemptDateUtc);
        Assert.Equal("Billing event processing failed.", item.LastError);
        Assert.Null(item.ProcessedDateUtc);
        Assert.Equal(1, item.AttemptCount);
    }

    [Fact]
    public async Task PendingItem_MaxRetryExceeded_MarkedFailed()
    {
        using var context = TestContext.Create();
        var options = new BillingProcessingOptions
        {
            Enabled = true,
            BatchSize = DefaultOptions.BatchSize,
            LeaseDurationSeconds = DefaultOptions.LeaseDurationSeconds,
            FailureBackoffSeconds = DefaultOptions.FailureBackoffSeconds,
            MaxRetryCount = 3
        };
        var seeded = await SeedPendingItemAsync(context.DbContext, attemptCount: 2);

        var mediator = new FakeMediator();
        mediator.EnqueueException(new InvalidOperationException("permanent error"));
        var handler = CreateHandler(context.DbContext, mediator, options);

        await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        var item = await context.DbContext.BillingWebhookInboxes
            .AsNoTracking()
            .SingleAsync(e => e.Id == seeded.Id);
        Assert.Equal(ControlPlaneMessageStatus.Failed, item.Status);
        Assert.Equal("Billing event processing failed.", item.LastError);
        Assert.Null(item.ProcessedDateUtc);
        Assert.Equal(3, item.AttemptCount);
    }

    [Fact]
    public async Task LockedItem_LeaseActive_NotClaimedAndReturnsZero()
    {
        using var context = TestContext.Create();
        await SeedPendingItemAsync(
            context.DbContext,
            lockedUntilDateUtc: DateTime.UtcNow.AddHours(1));

        var mediator = new FakeMediator();
        var handler = CreateHandler(context.DbContext, mediator);

        var processedAny = await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        Assert.False(processedAny);
        Assert.Equal(0, mediator.SendCallCount);
    }

    [Fact]
    public async Task StaleWorkerCannotCompleteAnItemAfterAnotherClaim()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var oldClaim = await SeedPendingItemAsync(db, attemptCount: 1, lockedUntilDateUtc: DateTime.UtcNow.AddMinutes(-1));
        oldClaim.Status = ControlPlaneMessageStatus.Processing;
        oldClaim.ProcessingToken = Guid.NewGuid();
        await db.SaveChangesAsync();

        var queue = db.BillingWebhookInboxes;
        await using var claims = queue.ClaimBatchAsync(x => x.ReceivedDateUtc, 1, TimeSpan.FromMinutes(1), default)
            .GetAsyncEnumerator();
        Assert.True(await claims.MoveNextAsync());
        var newClaim = claims.Current;
        Assert.NotEqual(oldClaim.ProcessingToken, newClaim.ProcessingToken);
        Assert.Equal(2, newClaim.AttemptCount);
        Assert.Equal(0, await queue.FinishAttemptAsync(oldClaim, null, null, default));
        Assert.Equal(1, await queue.FinishAttemptAsync(newClaim, null, null, default));
        Assert.Equal(ControlPlaneMessageStatus.Completed, (await queue.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task ItemScheduledFuture_NextAttemptNotElapsed_NotClaimedAndReturnsZero()
    {
        using var context = TestContext.Create();
        await SeedPendingItemAsync(
            context.DbContext,
            nextAttemptDateUtc: DateTime.UtcNow.AddHours(1));

        var mediator = new FakeMediator();
        var handler = CreateHandler(context.DbContext, mediator);

        var processedAny = await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        Assert.False(processedAny);
    }

    [Fact]
    public async Task EmptyInbox_ReturnsZero()
    {
        using var context = TestContext.Create();

        var mediator = new FakeMediator();
        var handler = CreateHandler(context.DbContext, mediator);

        var processedAny = await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        Assert.False(processedAny);
        Assert.Equal(0, mediator.SendCallCount);
    }

    [Fact]
    public async Task BatchSize_LimitsItemsClaimed()
    {
        using var context = TestContext.Create();
        for (var i = 0; i < 5; i++)
        {
            await SeedPendingItemAsync(context.DbContext);
        }

        var options = new BillingProcessingOptions
        {
            Enabled = true,
            BatchSize = 2,
            LeaseDurationSeconds = DefaultOptions.LeaseDurationSeconds,
            FailureBackoffSeconds = DefaultOptions.FailureBackoffSeconds,
            MaxRetryCount = DefaultOptions.MaxRetryCount
        };
        var mediator = new FakeMediator();
        var handler = CreateHandler(context.DbContext, mediator, options);

        var processedAny = await handler.Handle(new ProcessBillingWebhookInboxBatchCommand(), CancellationToken.None);

        Assert.True(processedAny);
        Assert.Equal(2, mediator.SendCallCount);
    }
}
