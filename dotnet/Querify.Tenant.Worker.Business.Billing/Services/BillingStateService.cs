using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Worker.Business.Billing.Models;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Querify.Tenant.Worker.Business.Billing.Services;

public sealed class BillingStateService(TenantDbContext dbContext)
{
    public async Task<Guid> ResolveRequiredTenantIdAsync(BillingWebhookEvent billingEvent, CancellationToken token)
    {
        // Stripe metadata can omit the tenant. Every existing provider binding must agree on its owner.
        var owners = await dbContext.BillingCustomers
            .Where(c => c.Provider == billingEvent.Provider && c.ExternalCustomerId == billingEvent.ExternalCustomerId)
            .Select(c => c.TenantId)
            .Union(dbContext.BillingProviderSubscriptions
                .Where(s => s.Provider == billingEvent.Provider &&
                            s.ExternalSubscriptionId == billingEvent.ExternalSubscriptionId)
                .Select(s => s.TenantId))
            .Union(dbContext.BillingInvoices
                .Where(i => i.Provider == billingEvent.Provider && i.ExternalInvoiceId == billingEvent.ExternalInvoiceId)
                .Select(i => i.TenantId))
            .Union(dbContext.BillingPayments
                .Where(p => p.Provider == billingEvent.Provider && p.ExternalPaymentId == billingEvent.ExternalPaymentId)
                .Select(p => p.TenantId))
            .ToListAsync(token);

        if (billingEvent.TenantId is { } tenantId && !owners.Contains(tenantId)) owners.Add(tenantId);
        if (owners.Count > 1)
            throw new ApiErrorException("Conflicting tenant assignments on billing event.", (int)HttpStatusCode.Conflict);
        if (owners.Count == 0 || !await dbContext.Tenants.AnyAsync(t => t.Id == owners[0] && !t.IsDeleted, token))
            throw new ApiErrorException("No billing tenant found.", (int)HttpStatusCode.NotFound);

        return owners[0];
    }

    public async Task<BillingCustomer?> UpsertCustomerAsync(
        BillingWebhookEvent billingEvent,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(billingEvent.ExternalCustomerId))
        {
            return null;
        }

        var customer = await dbContext.BillingCustomers
            .FirstOrDefaultAsync(
                entry =>
                    entry.TenantId == tenantId && entry.Provider == billingEvent.Provider &&
                    entry.ExternalCustomerId == billingEvent.ExternalCustomerId,
                cancellationToken);

        if (customer is null)
        {
            customer = new BillingCustomer
            {
                TenantId = tenantId,
                Provider = billingEvent.Provider,
                ExternalCustomerId = billingEvent.ExternalCustomerId
            };

            await dbContext.BillingCustomers.AddAsync(customer, cancellationToken);
        }

        if (ShouldApplyEvent(customer.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc))
        {
            customer.Email = FirstNonEmpty(billingEvent.CustomerEmail, customer.Email);
            customer.CountryCode = FirstNonEmpty(billingEvent.CountryCode, customer.CountryCode);
            customer.LastEventCreatedAtUtc = MaxDate(customer.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc);
        }
        else
        {
            customer.Email ??= billingEvent.CustomerEmail;
            customer.CountryCode ??= billingEvent.CountryCode;
        }

        return customer;
    }

    public async Task<TenantSubscription> UpsertTenantSubscriptionAsync(
        BillingWebhookEvent billingEvent,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var subscription = await dbContext.TenantSubscriptions
            .FirstOrDefaultAsync(entry => entry.TenantId == tenantId, cancellationToken);

        if (subscription is null)
        {
            subscription = new TenantSubscription
            {
                TenantId = tenantId
            };

            await dbContext.TenantSubscriptions.AddAsync(subscription, cancellationToken);
        }

        subscription.DefaultProvider = billingEvent.Provider;

        if (ShouldApplyEvent(subscription.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc))
        {
            subscription.PlanCode = FirstNonEmpty(billingEvent.PlanCode, subscription.PlanCode);
            subscription.BillingInterval = billingEvent.BillingInterval != BillingIntervalType.Unknown
                ? billingEvent.BillingInterval
                : subscription.BillingInterval;
            subscription.Status = billingEvent.SubscriptionStatus != TenantSubscriptionStatus.Unknown
                ? billingEvent.SubscriptionStatus
                : subscription.Status;
            subscription.Currency = FirstNonEmpty(billingEvent.Currency, subscription.Currency);
            subscription.CountryCode = FirstNonEmpty(billingEvent.CountryCode, subscription.CountryCode);
            subscription.TrialEndsAtUtc = CoalesceDate(billingEvent.TrialEndsAtUtc, subscription.TrialEndsAtUtc);
            subscription.CurrentPeriodStartUtc = CoalesceDate(
                billingEvent.CurrentPeriodStartUtc,
                subscription.CurrentPeriodStartUtc);
            subscription.CurrentPeriodEndUtc = CoalesceDate(
                billingEvent.CurrentPeriodEndUtc,
                subscription.CurrentPeriodEndUtc);
            subscription.CancelAtPeriodEnd = billingEvent.CancelAtPeriodEnd;
            subscription.CancelledAtUtc = CoalesceDate(billingEvent.CancelledAtUtc, subscription.CancelledAtUtc);
            subscription.GraceUntilUtc = ResolveGraceUntilUtc(subscription, billingEvent);
            subscription.LastEventCreatedAtUtc = MaxDate(
                subscription.LastEventCreatedAtUtc,
                billingEvent.EventCreatedAtUtc);
        }
        else
        {
            subscription.PlanCode ??= billingEvent.PlanCode;
            subscription.Currency ??= billingEvent.Currency;
            subscription.CountryCode ??= billingEvent.CountryCode;
        }

        return subscription;
    }

    public async Task<BillingProviderSubscription?> UpsertProviderSubscriptionAsync(
        BillingWebhookEvent billingEvent,
        Guid tenantId,
        Guid tenantSubscriptionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(billingEvent.ExternalSubscriptionId))
        {
            return null;
        }

        var providerSubscription = await dbContext.BillingProviderSubscriptions
            .FirstOrDefaultAsync(
                entry =>
                    entry.TenantId == tenantId && entry.Provider == billingEvent.Provider &&
                    entry.ExternalSubscriptionId == billingEvent.ExternalSubscriptionId,
                cancellationToken);

        if (providerSubscription is null)
        {
            providerSubscription = new BillingProviderSubscription
            {
                TenantId = tenantId,
                TenantSubscriptionId = tenantSubscriptionId,
                Provider = billingEvent.Provider,
                ExternalSubscriptionId = billingEvent.ExternalSubscriptionId
            };

            await dbContext.BillingProviderSubscriptions.AddAsync(providerSubscription, cancellationToken);
        }

        providerSubscription.TenantSubscriptionId = tenantSubscriptionId;

        if (ShouldApplyEvent(providerSubscription.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc))
        {
            providerSubscription.ExternalPriceId = FirstNonEmpty(
                billingEvent.ExternalPriceId,
                providerSubscription.ExternalPriceId);
            providerSubscription.ExternalProductId = FirstNonEmpty(
                billingEvent.ExternalProductId,
                providerSubscription.ExternalProductId);
            providerSubscription.Status = billingEvent.SubscriptionStatus != TenantSubscriptionStatus.Unknown
                ? billingEvent.SubscriptionStatus
                : providerSubscription.Status;
            providerSubscription.CurrentPeriodStartUtc = CoalesceDate(
                billingEvent.CurrentPeriodStartUtc,
                providerSubscription.CurrentPeriodStartUtc);
            providerSubscription.CurrentPeriodEndUtc = CoalesceDate(
                billingEvent.CurrentPeriodEndUtc,
                providerSubscription.CurrentPeriodEndUtc);
            providerSubscription.TrialEndsAtUtc = CoalesceDate(
                billingEvent.TrialEndsAtUtc,
                providerSubscription.TrialEndsAtUtc);
            providerSubscription.CancelAtPeriodEnd = billingEvent.CancelAtPeriodEnd;
            providerSubscription.CancelledAtUtc = CoalesceDate(
                billingEvent.CancelledAtUtc,
                providerSubscription.CancelledAtUtc);
            providerSubscription.LastEventCreatedAtUtc = MaxDate(
                providerSubscription.LastEventCreatedAtUtc,
                billingEvent.EventCreatedAtUtc);
        }
        else
        {
            providerSubscription.ExternalPriceId ??= billingEvent.ExternalPriceId;
            providerSubscription.ExternalProductId ??= billingEvent.ExternalProductId;
        }

        return providerSubscription;
    }

    public async Task<BillingInvoice?> UpsertInvoiceAsync(
        BillingWebhookEvent billingEvent,
        Guid tenantId,
        Guid? tenantSubscriptionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(billingEvent.ExternalInvoiceId))
        {
            return null;
        }

        var invoice = await dbContext.BillingInvoices
            .FirstOrDefaultAsync(
                entry =>
                    entry.TenantId == tenantId && entry.Provider == billingEvent.Provider &&
                    entry.ExternalInvoiceId == billingEvent.ExternalInvoiceId,
                cancellationToken);

        if (invoice is null)
        {
            invoice = new BillingInvoice
            {
                TenantId = tenantId,
                Provider = billingEvent.Provider,
                ExternalInvoiceId = billingEvent.ExternalInvoiceId
            };

            await dbContext.BillingInvoices.AddAsync(invoice, cancellationToken);
        }

        invoice.TenantSubscriptionId = tenantSubscriptionId ?? invoice.TenantSubscriptionId;

        if (ShouldApplyEvent(invoice.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc))
        {
            invoice.AmountMinor = billingEvent.AmountMinor ?? invoice.AmountMinor;
            invoice.Currency = FirstNonEmpty(billingEvent.Currency, invoice.Currency) ?? string.Empty;
            invoice.DueDateUtc = CoalesceDate(billingEvent.DueDateUtc, invoice.DueDateUtc);
            invoice.PaidAtUtc = CoalesceDate(billingEvent.PaidAtUtc, invoice.PaidAtUtc);
            invoice.Status = billingEvent.InvoiceStatus != BillingInvoiceStatus.Unknown
                ? billingEvent.InvoiceStatus
                : invoice.Status;
            invoice.HostedUrl = FirstNonEmpty(billingEvent.HostedInvoiceUrl, invoice.HostedUrl);
            invoice.PdfUrl = FirstNonEmpty(billingEvent.PdfUrl, invoice.PdfUrl);
            invoice.LastEventCreatedAtUtc = MaxDate(invoice.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc);
        }
        else if (string.IsNullOrWhiteSpace(invoice.Currency))
        {
            invoice.Currency = billingEvent.Currency ?? invoice.Currency;
        }

        return invoice;
    }

    public async Task<BillingPayment?> UpsertPaymentAsync(
        BillingWebhookEvent billingEvent,
        Guid tenantId,
        Guid? billingInvoiceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(billingEvent.ExternalPaymentId))
        {
            return null;
        }

        var payment = await dbContext.BillingPayments
            .FirstOrDefaultAsync(
                entry =>
                    entry.TenantId == tenantId && entry.Provider == billingEvent.Provider &&
                    entry.ExternalPaymentId == billingEvent.ExternalPaymentId,
                cancellationToken);

        if (payment is null)
        {
            payment = new BillingPayment
            {
                TenantId = tenantId,
                BillingInvoiceId = billingInvoiceId,
                Provider = billingEvent.Provider,
                ExternalPaymentId = billingEvent.ExternalPaymentId
            };

            await dbContext.BillingPayments.AddAsync(payment, cancellationToken);
        }

        payment.BillingInvoiceId = billingInvoiceId ?? payment.BillingInvoiceId;

        if (ShouldApplyEvent(payment.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc))
        {
            payment.Method = FirstNonEmpty(billingEvent.PaymentMethod, payment.Method);
            payment.AmountMinor = billingEvent.AmountMinor ?? payment.AmountMinor;
            payment.Currency = FirstNonEmpty(billingEvent.Currency, payment.Currency) ?? string.Empty;
            payment.Status = billingEvent.PaymentStatus != BillingPaymentStatus.Unknown
                ? billingEvent.PaymentStatus
                : payment.Status;
            payment.FailureCode = FirstNonEmpty(billingEvent.FailureCode, payment.FailureCode);
            payment.FailureMessage = FirstNonEmpty(billingEvent.FailureMessage, payment.FailureMessage);
            payment.PaidAtUtc = CoalesceDate(billingEvent.PaidAtUtc, payment.PaidAtUtc);
            payment.LastEventCreatedAtUtc = MaxDate(payment.LastEventCreatedAtUtc, billingEvent.EventCreatedAtUtc);
        }
        else if (string.IsNullOrWhiteSpace(payment.Currency))
        {
            payment.Currency = billingEvent.Currency ?? payment.Currency;
        }

        return payment;
    }

    private static bool ShouldApplyEvent(DateTime? currentEventCreatedAtUtc, DateTime? incomingEventCreatedAtUtc)
    {
        if (!currentEventCreatedAtUtc.HasValue || !incomingEventCreatedAtUtc.HasValue)
        {
            return true;
        }

        return incomingEventCreatedAtUtc.Value >= currentEventCreatedAtUtc.Value;
    }

    private static DateTime? ResolveGraceUntilUtc(TenantSubscription subscription, BillingWebhookEvent billingEvent)
    {
        return billingEvent.SubscriptionStatus switch
        {
            TenantSubscriptionStatus.PastDue => billingEvent.CurrentPeriodEndUtc ??
                                                billingEvent.DueDateUtc ??
                                                subscription.GraceUntilUtc,
            TenantSubscriptionStatus.Unpaid => billingEvent.CurrentPeriodEndUtc ??
                                               billingEvent.DueDateUtc ??
                                               subscription.GraceUntilUtc,
            TenantSubscriptionStatus.Active => null,
            TenantSubscriptionStatus.Trialing => null,
            _ => subscription.GraceUntilUtc
        };
    }

    private static string? FirstNonEmpty(string? first, string? fallback)
    {
        return !string.IsNullOrWhiteSpace(first) ? first : fallback;
    }

    private static DateTime? CoalesceDate(DateTime? first, DateTime? fallback)
    {
        return first ?? fallback;
    }

    private static DateTime? MaxDate(DateTime? left, DateTime? right)
    {
        if (!left.HasValue)
        {
            return right;
        }

        if (!right.HasValue)
        {
            return left;
        }

        return left.Value >= right.Value ? left : right;
    }
}
