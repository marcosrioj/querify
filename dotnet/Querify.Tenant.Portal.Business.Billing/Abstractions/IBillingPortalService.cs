using Querify.Models.Common.Dtos;
using Querify.Models.Tenant.Dtos.Billing;

namespace Querify.Tenant.Portal.Business.Billing.Abstractions;

public interface IBillingPortalService
{
    Task<TenantBillingSummaryDto> GetSummary(CancellationToken cancellationToken);
    Task<TenantSubscriptionDetailDto> GetSubscription(CancellationToken cancellationToken);
    Task<PagedResultDto<BillingInvoiceDto>> GetInvoices(
        BillingInvoiceGetAllRequestDto requestDto,
        CancellationToken cancellationToken);
    Task<PagedResultDto<BillingPaymentDto>> GetPayments(
        BillingPaymentGetAllRequestDto requestDto,
        CancellationToken cancellationToken);
}
