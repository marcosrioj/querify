using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Services;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Worker.Business.Billing.Commands.DispatchBillingWebhookInbox;
using Querify.Tenant.Worker.Business.Billing.Services;
using Querify.Tenant.Worker.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.Tenant.Worker.Test.IntegrationTests.Tests.Billing;

public sealed class DispatchBillingWebhookInboxCommandHandlerTests
{
    [Fact]
    public async Task InvoiceAndRetriesUseExistingBindingAndDoNotDuplicateFinancialRecords()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenantId = await SeedCustomerAsync(db);
        var handler = CreateHandler(db);
        await handler.Handle(new(Invoice()), default);
        db.ChangeTracker.Clear();
        await handler.Handle(new(Invoice()), default);

        Assert.Equal(tenantId, (await db.BillingProviderSubscriptions.SingleAsync()).TenantId);
        Assert.Equal(tenantId, (await db.TenantSubscriptions.SingleAsync()).TenantId);
        var invoice = await db.BillingInvoices.SingleAsync();
        Assert.Equal(tenantId, invoice.TenantId);
        Assert.Equal(BillingInvoiceStatus.Paid, invoice.Status);
        var payment = await db.BillingPayments.SingleAsync();
        Assert.Equal(invoice.Id, payment.BillingInvoiceId);
        Assert.Equal(tenantId, payment.TenantId);
        var snapshot = await db.TenantEntitlementSnapshots.SingleAsync();
        Assert.Equal(tenantId, snapshot.TenantId);
        Assert.True(snapshot.IsActive);
    }

    [Fact]
    public async Task ConflictingTenantMetadataCannotReassignCustomer()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenantId = await SeedCustomerAsync(db);
        var invoice = Invoice();
        invoice.TenantId = TestContext.AddMember(db).TenantId;
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<ApiErrorException>(() => CreateHandler(db).Handle(new(invoice), default));
        Assert.Equal(409, error.ErrorCode);
        Assert.Equal(tenantId, (await db.BillingCustomers.AsNoTracking().SingleAsync()).TenantId);
        Assert.False(await db.TenantSubscriptions.AnyAsync());
        Assert.False(await db.TenantEntitlementSnapshots.AnyAsync());
    }

    [Theory]
    [InlineData("unsigned")]
    [InlineData("wrong-id")]
    [InlineData("wrong-type")]
    public async Task RejectsUntrustedInboxRowsBeforeApplyingAnyChange(string reason)
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var invoice = Invoice();
        invoice.TenantId = await SeedCustomerAsync(db);
        if (reason == "unsigned") invoice.SignatureValid = false;
        if (reason == "wrong-id") invoice.ExternalEventId = "other";
        if (reason == "wrong-type") invoice.EventType = "invoice.payment_failed";

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateHandler(db).Handle(new(invoice), default));
        Assert.False(await db.BillingInvoices.AnyAsync());
        Assert.False(await db.TenantSubscriptions.AnyAsync());
    }

    private static DispatchBillingWebhookInboxCommandHandler CreateHandler(TenantDbContext db) =>
        new(db, new BillingStateService(db), new TenantEntitlementSynchronizer(db));

    private static async Task<Guid> SeedCustomerAsync(TenantDbContext db)
    {
        var owner = TestContext.AddMember(db);
        db.BillingCustomers.Add(new BillingCustomer
        {
            TenantId = owner.TenantId, Provider = BillingProviderType.Stripe, ExternalCustomerId = "cus_1"
        });
        await db.SaveChangesAsync();
        return owner.TenantId;
    }

    private static BillingWebhookInbox Invoice() => new()
    {
        ExternalEventId = "evt_1", EventType = "invoice.paid",
        Provider = BillingProviderType.Stripe, SignatureValid = true,
        PayloadJson = """
            {
                "id": "evt_1", "type": "invoice.paid", "data": {
                    "object": {
                        "id": "in_1", "customer": "cus_1", "subscription": "sub_1",
                        "payment_intent": "pi_1", "currency": "usd", "amount_paid": 1000
                    }
                }
            }
            """
    };
}
