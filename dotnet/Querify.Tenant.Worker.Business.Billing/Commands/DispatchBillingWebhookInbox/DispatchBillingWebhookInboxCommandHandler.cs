using MediatR;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Abstractions;
using Querify.Tenant.Worker.Business.Billing.Models;
using Querify.Tenant.Worker.Business.Billing.Services;

namespace Querify.Tenant.Worker.Business.Billing.Commands.DispatchBillingWebhookInbox;

public sealed class DispatchBillingWebhookInboxCommandHandler(
    TenantDbContext db,
    BillingStateService state,
    ITenantEntitlementSynchronizer entitlements)
    : IRequestHandler<DispatchBillingWebhookInboxCommand>
{
    public async Task Handle(DispatchBillingWebhookInboxCommand command, CancellationToken cancellationToken)
    {
        var billingEvent = StripeWebhookEventMapper.Map(command.WorkItem);
        if (billingEvent.Kind == BillingWebhookEventKind.Unknown) return;

        var tenantId = await state.ResolveRequiredTenantIdAsync(billingEvent, cancellationToken);
        await state.UpsertCustomerAsync(billingEvent, tenantId, cancellationToken);
        var subscription = await state.UpsertTenantSubscriptionAsync(billingEvent, tenantId, cancellationToken);
        await state.UpsertProviderSubscriptionAsync(billingEvent, tenantId, subscription.Id, cancellationToken);

        if (billingEvent.Kind is BillingWebhookEventKind.InvoicePaid or BillingWebhookEventKind.InvoicePaymentFailed)
        {
            var invoice = await state.UpsertInvoiceAsync(billingEvent, tenantId, subscription.Id, cancellationToken);
            await state.UpsertPaymentAsync(billingEvent, tenantId, invoice?.Id, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await entitlements.SynchronizeAsync(tenantId, cancellationToken);
    }
}
