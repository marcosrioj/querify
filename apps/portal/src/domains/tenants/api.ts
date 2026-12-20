import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import type { TenantCreateOrUpdateRequestDto } from '@/domains/tenants/types';

export function getTenantClientKey(getAccessToken: GetAccessToken, tenantId?: string) {
  return portalRequest<string | null | undefined>({
    service: 'tenant',
    path: `/api/tenant/tenants/get-client-key`,
    query: { tenantId: requireTenantId(tenantId) },
    getAccessToken,
  }).then((clientKey) => clientKey ?? null);
}

export function generateTenantClientKey(getAccessToken: GetAccessToken, tenantId?: string) {
  return portalRequest<string>({
    service: 'tenant',
    path: `/api/tenant/tenants/generate-new-client-key`,
    query: { tenantId: requireTenantId(tenantId) },
    method: 'POST',
    getAccessToken,
  });
}

export function createOrUpdateTenant(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: TenantCreateOrUpdateRequestDto,
) {
  return portalRequest<boolean>({
    service: 'tenant',
    path: '/api/tenant/tenants/create-or-update',
    method: 'POST',
    getAccessToken,
    body: {
      ...body,
      tenantId,
    },
  });
}
