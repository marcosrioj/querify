using Querify.Models.Common.Dtos;
using Querify.Models.Tenant.Dtos.Billing;
using Querify.Tenant.Portal.Business.Billing.Abstractions;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingInvoices;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingPayments;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingSubscription;
using Querify.Tenant.Portal.Business.Billing.Queries.GetBillingSummary;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using MediatR;

namespace Querify.Tenant.Portal.Business.Billing.Service;

public sealed class BillingPortalService(
    IMediator mediator,
    ITenantPortalAccessService tenantPortalAccessService)
    : IBillingPortalService
{
    public async Task<TenantBillingSummaryDto> GetSummary(CancellationToken cancellationToken)
    {
        var tenantId = await tenantPortalAccessService.EnsureOwnerAccessAsync(cancellationToken);
        return await mediator.Send(new GetBillingSummaryQuery(), cancellationToken) ??
               new TenantBillingSummaryDto { TenantId = tenantId };
    }

    public async Task<TenantSubscriptionDetailDto> GetSubscription(
        CancellationToken cancellationToken)
    {
        var tenantId = await tenantPortalAccessService.EnsureOwnerAccessAsync(cancellationToken);
        return await mediator.Send(new GetBillingSubscriptionQuery(), cancellationToken) ??
               new TenantSubscriptionDetailDto { TenantId = tenantId };
    }

    public async Task<PagedResultDto<BillingInvoiceDto>> GetInvoices(
        BillingInvoiceGetAllRequestDto requestDto,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requestDto);

        await tenantPortalAccessService.EnsureOwnerAccessAsync(cancellationToken);
        return await mediator.Send(
            new GetBillingInvoicesQuery { Request = requestDto },
            cancellationToken);
    }

    public async Task<PagedResultDto<BillingPaymentDto>> GetPayments(
        BillingPaymentGetAllRequestDto requestDto,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requestDto);

        await tenantPortalAccessService.EnsureOwnerAccessAsync(cancellationToken);
        return await mediator.Send(
            new GetBillingPaymentsQuery { Request = requestDto },
            cancellationToken);
    }
}
