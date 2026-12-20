using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingInvoices;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingPayments;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingSubscription;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingSummary;
using Querify.Tenant.Portal.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.Billing;

public class BillingCommandQueryTests
{
    [Fact]
    public async Task GetBillingSummary_TenantWithActiveSubscription_ReturnsSummary()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(context.DbContext,
            id: context.SessionService.GetTenantId(), userId: context.SessionService.GetUserId());

        var now = DateTime.UtcNow;
        context.DbContext.TenantSubscriptions.Add(new TenantSubscription
        {
            TenantId = tenant.Id,
            PlanCode = "pro-monthly",
            Status = TenantSubscriptionStatus.Active,
            DefaultProvider = BillingProviderType.Stripe,
            CurrentPeriodStartUtc = now.AddDays(-15),
            CurrentPeriodEndUtc = now.AddDays(15)
        });

        context.DbContext.TenantEntitlementSnapshots.Add(new TenantEntitlementSnapshot
        {
            TenantId = tenant.Id,
            PlanCode = "pro-monthly",
            SubscriptionStatus = TenantSubscriptionStatus.Active,
            IsActive = true
        });

        context.DbContext.BillingInvoices.Add(new BillingInvoice
        {
            TenantId = tenant.Id,
            Provider = BillingProviderType.Stripe,
            ExternalInvoiceId = $"in_summary_{Guid.NewGuid():N}",
            AmountMinor = 2999,
            Currency = "usd",
            Status = BillingInvoiceStatus.Paid,
            PaidAtUtc = now.AddDays(-1)
        });

        context.DbContext.BillingPayments.Add(new BillingPayment
        {
            TenantId = tenant.Id,
            Provider = BillingProviderType.Stripe,
            ExternalPaymentId = $"pay_summary_{Guid.NewGuid():N}",
            AmountMinor = 2999,
            Currency = "usd",
            Status = BillingPaymentStatus.Succeeded,
            PaidAtUtc = now.AddDays(-1)
        });

        await context.DbContext.SaveChangesAsync();

        var handler = new GetBillingSummaryQueryHandler(context.DbContext, context.SessionService);
        var result = await handler.Handle(
            new GetBillingSummaryQuery(),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(tenant.Id, result!.TenantId);
        Assert.Equal("pro-monthly", result.CurrentPlanCode);
        Assert.Equal(TenantSubscriptionStatus.Active, result.SubscriptionStatus);
        Assert.NotNull(result.LastInvoice);
        Assert.NotNull(result.LastPayment);
        Assert.NotNull(result.Entitlement);
        Assert.True(result.Entitlement!.IsActive);
    }

    [Fact]
    public async Task GetBillingSubscription_ReturnsProviderSubscriptions()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(context.DbContext,
            id: context.SessionService.GetTenantId(), userId: context.SessionService.GetUserId());

        var subscriptionId = Guid.NewGuid();
        context.DbContext.TenantSubscriptions.Add(new TenantSubscription
        {
            Id = subscriptionId,
            TenantId = tenant.Id,
            PlanCode = "starter-yearly",
            BillingInterval = BillingIntervalType.Year,
            Status = TenantSubscriptionStatus.Trialing,
            DefaultProvider = BillingProviderType.Stripe
        });

        context.DbContext.BillingProviderSubscriptions.Add(new BillingProviderSubscription
        {
            TenantId = tenant.Id,
            TenantSubscriptionId = subscriptionId,
            Provider = BillingProviderType.Stripe,
            ExternalSubscriptionId = $"sub_{Guid.NewGuid():N}",
            Status = TenantSubscriptionStatus.Trialing
        });

        await context.DbContext.SaveChangesAsync();

        var handler = new GetBillingSubscriptionQueryHandler(context.DbContext, context.SessionService);
        var result = await handler.Handle(
            new GetBillingSubscriptionQuery(),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("starter-yearly", result!.PlanCode);
        Assert.Equal(BillingIntervalType.Year, result.BillingInterval);
        Assert.Single(result.ProviderSubscriptions);
        Assert.Equal(BillingProviderType.Stripe, result.ProviderSubscriptions[0].Provider);
    }

    [Fact]
    public async Task GetBillingInvoices_ReturnsOnlyCurrentTenantItems()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(context.DbContext,
            id: context.SessionService.GetTenantId(), userId: context.SessionService.GetUserId());
        var otherTenant = await TestDataFactory.SeedTenantAsync(context.DbContext, userId: Guid.NewGuid());

        context.DbContext.BillingInvoices.Add(new BillingInvoice
        {
            TenantId = tenant.Id,
            Provider = BillingProviderType.Stripe,
            ExternalInvoiceId = $"in_portal_{Guid.NewGuid():N}",
            AmountMinor = 1200,
            Currency = "usd",
            Status = BillingInvoiceStatus.Paid
        });
        context.DbContext.BillingInvoices.Add(new BillingInvoice
        {
            TenantId = otherTenant.Id,
            Provider = BillingProviderType.Stripe,
            ExternalInvoiceId = $"in_other_{Guid.NewGuid():N}",
            AmountMinor = 1800,
            Currency = "usd",
            Status = BillingInvoiceStatus.Open
        });

        await context.DbContext.SaveChangesAsync();

        var handler = new GetBillingInvoicesQueryHandler(context.DbContext, context.SessionService);
        var result = await handler.Handle(
            new GetBillingInvoicesQuery
            {
                Request = new Models.Tenant.Dtos.Billing.BillingInvoiceGetAllRequestDto
                {
                    MaxResultCount = 50
                }
            },
            CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal(tenant.Id, result.Items[0].TenantId);
    }

    [Fact]
    public async Task GetBillingPayments_ReturnsOnlyCurrentTenantItems()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(context.DbContext,
            id: context.SessionService.GetTenantId(), userId: context.SessionService.GetUserId());
        var otherTenant = await TestDataFactory.SeedTenantAsync(context.DbContext, userId: Guid.NewGuid());

        context.DbContext.BillingPayments.Add(new BillingPayment
        {
            TenantId = tenant.Id,
            Provider = BillingProviderType.Stripe,
            ExternalPaymentId = $"pay_portal_{Guid.NewGuid():N}",
            AmountMinor = 4500,
            Currency = "usd",
            Status = BillingPaymentStatus.Succeeded
        });
        context.DbContext.BillingPayments.Add(new BillingPayment
        {
            TenantId = otherTenant.Id,
            Provider = BillingProviderType.Stripe,
            ExternalPaymentId = $"pay_other_{Guid.NewGuid():N}",
            AmountMinor = 5200,
            Currency = "usd",
            Status = BillingPaymentStatus.Pending
        });

        await context.DbContext.SaveChangesAsync();

        var handler = new GetBillingPaymentsQueryHandler(context.DbContext, context.SessionService);
        var result = await handler.Handle(
            new GetBillingPaymentsQuery
            {
                Request = new Models.Tenant.Dtos.Billing.BillingPaymentGetAllRequestDto
                {
                    MaxResultCount = 50
                }
            },
            CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal(tenant.Id, result.Items[0].TenantId);
    }
}
