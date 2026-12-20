using Querify.Models.Tenant.Dtos.Billing;
using MediatR;

namespace Querify.Tenant.Portal.Business.Billing.Queries.GetBillingSummary;

public sealed class GetBillingSummaryQuery : IRequest<TenantBillingSummaryDto?>;
