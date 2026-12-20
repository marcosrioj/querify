using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Tenant.Dtos.Billing;
using Querify.Models.Tenant.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.Portal.Business.Billing.Queries.GetBillingSummary;

public sealed class GetBillingSummaryQueryHandler(TenantDbContext dbContext, ISessionService sessionService)
    : IRequestHandler<GetBillingSummaryQuery, TenantBillingSummaryDto?>
{
    public async Task<TenantBillingSummaryDto?> Handle(
        GetBillingSummaryQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = sessionService.GetTenantId();
        var tenantExists = await dbContext.Tenants
            .AsNoTracking()
            .AnyAsync(entry => entry.Id == tenantId, cancellationToken);
        if (!tenantExists)
        {
            return null;
        }

        var subscription = await dbContext.TenantSubscriptions
            .AsNoTracking()
            .Where(entry => entry.TenantId == tenantId)
            .Select(entry => new
            {
                entry.PlanCode,
                entry.DefaultProvider,
                entry.Status,
                entry.TrialEndsAtUtc,
                entry.CurrentPeriodStartUtc,
                entry.CurrentPeriodEndUtc,
                entry.GraceUntilUtc
            })
            .FirstOrDefaultAsync(cancellationToken);

        var entitlement = await dbContext.TenantEntitlementSnapshots
            .AsNoTracking()
            .Where(entry => entry.TenantId == tenantId)
            .Select(entry => new TenantEntitlementSnapshotDto
            {
                Id = entry.Id,
                TenantId = entry.TenantId,
                PlanCode = entry.PlanCode,
                SubscriptionStatus = entry.SubscriptionStatus,
                IsActive = entry.IsActive,
                IsInGracePeriod = entry.IsInGracePeriod,
                EffectiveUntilUtc = entry.EffectiveUntilUtc,
                FeatureJson = entry.FeatureJson,
                UpdatedAtUtc = entry.UpdatedDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        var lastInvoice = await dbContext.BillingInvoices
            .AsNoTracking()
            .Where(entry => entry.TenantId == tenantId)
            .OrderByDescending(entry => entry.PaidAtUtc ?? entry.UpdatedDate ?? entry.CreatedDate)
            .Select(invoice => new BillingInvoiceDto
            {
                Id = invoice.Id,
                TenantId = invoice.TenantId,
                TenantSubscriptionId = invoice.TenantSubscriptionId,
                Provider = invoice.Provider,
                ExternalInvoiceId = invoice.ExternalInvoiceId,
                AmountMinor = invoice.AmountMinor,
                Currency = invoice.Currency,
                DueDateUtc = invoice.DueDateUtc,
                PaidAtUtc = invoice.PaidAtUtc,
                Status = invoice.Status,
                HostedUrl = invoice.HostedUrl,
                PdfUrl = invoice.PdfUrl,
                CreatedDateUtc = invoice.CreatedDate,
                UpdatedDateUtc = invoice.UpdatedDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        var lastPayment = await dbContext.BillingPayments
            .AsNoTracking()
            .Where(entry => entry.TenantId == tenantId)
            .OrderByDescending(entry => entry.PaidAtUtc ?? entry.UpdatedDate ?? entry.CreatedDate)
            .Select(payment => new BillingPaymentDto
            {
                Id = payment.Id,
                TenantId = payment.TenantId,
                BillingInvoiceId = payment.BillingInvoiceId,
                Provider = payment.Provider,
                ExternalPaymentId = payment.ExternalPaymentId,
                Method = payment.Method,
                AmountMinor = payment.AmountMinor,
                Currency = payment.Currency,
                Status = payment.Status,
                FailureCode = payment.FailureCode,
                FailureMessage = payment.FailureMessage,
                PaidAtUtc = payment.PaidAtUtc,
                CreatedDateUtc = payment.CreatedDate,
                UpdatedDateUtc = payment.UpdatedDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new TenantBillingSummaryDto
        {
            TenantId = tenantId,
            CurrentPlanCode = subscription?.PlanCode,
            DefaultProvider = subscription?.DefaultProvider ?? BillingProviderType.Unknown,
            SubscriptionStatus = subscription?.Status ?? TenantSubscriptionStatus.Unknown,
            TrialEndsAtUtc = subscription?.TrialEndsAtUtc,
            CurrentPeriodStartUtc = subscription?.CurrentPeriodStartUtc,
            CurrentPeriodEndUtc = subscription?.CurrentPeriodEndUtc,
            GraceUntilUtc = subscription?.GraceUntilUtc,
            LastInvoice = lastInvoice,
            LastPayment = lastPayment,
            Entitlement = entitlement
        };
    }
}
