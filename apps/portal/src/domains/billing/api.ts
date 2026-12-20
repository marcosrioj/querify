import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import type { PagedResultDto } from '@/shared/types/api';
import type {
  BillingInvoiceDto,
  BillingListRequest,
  BillingPaymentDto,
  TenantBillingSummaryDto,
  TenantSubscriptionDetailDto,
} from '@/domains/billing/types';

function resolveTenantHeader(tenantId?: string) {
  return requireTenantId(tenantId);
}

export function getBillingSummary(getAccessToken: GetAccessToken, tenantId?: string) {
  const resolvedTenantId = resolveTenantHeader(tenantId);

  return portalRequest<TenantBillingSummaryDto>({
    service: 'tenant',
    path: '/api/tenant/billing/summary',
    getAccessToken,
    tenantId: resolvedTenantId,
  });
}

export function getBillingSubscription(getAccessToken: GetAccessToken, tenantId?: string) {
  const resolvedTenantId = resolveTenantHeader(tenantId);

  return portalRequest<TenantSubscriptionDetailDto>({
    service: 'tenant',
    path: '/api/tenant/billing/subscription',
    getAccessToken,
    tenantId: resolvedTenantId,
  });
}

export function getBillingInvoices(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  requestDto: BillingListRequest,
) {
  const resolvedTenantId = resolveTenantHeader(tenantId);

  return portalRequest<PagedResultDto<BillingInvoiceDto>>({
    service: 'tenant',
    path: '/api/tenant/billing/invoices',
    getAccessToken,
    tenantId: resolvedTenantId,
    query: requestDto,
  });
}

export function getBillingPayments(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  requestDto: BillingListRequest,
) {
  const resolvedTenantId = resolveTenantHeader(tenantId);

  return portalRequest<PagedResultDto<BillingPaymentDto>>({
    service: 'tenant',
    path: '/api/tenant/billing/payments',
    getAccessToken,
    tenantId: resolvedTenantId,
    query: requestDto,
  });
}
