import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import type { TenantCreateRequestDto, TenantUpdateRequestDto } from '@/domains/tenants/types';

export function getTenantClientKey(getAccessToken: GetAccessToken, tenantId?: string) {
  return portalRequest<string | null | undefined>({
    service: 'tenant',
    path: `/api/tenant/tenants/get-client-key`,
    tenantId: requireTenantId(tenantId),
    getAccessToken,
  }).then((clientKey) => clientKey ?? null);
}

export function generateTenantClientKey(getAccessToken: GetAccessToken, tenantId?: string) {
  return portalRequest<string>({
    service: 'tenant',
    path: `/api/tenant/tenants/generate-new-client-key`,
    tenantId: requireTenantId(tenantId),
    method: 'POST',
    getAccessToken,
  });
}

export function createTenant(
  getAccessToken: GetAccessToken,
  { name, edition }: TenantCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'tenant',
    path: '/api/tenant/tenants/create',
    method: 'POST',
    getAccessToken,
    body: { name, edition },
  });
}

export function updateTenant(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  { name, edition }: TenantUpdateRequestDto,
) {
  return portalRequest<boolean>({
    service: 'tenant',
    path: '/api/tenant/tenants/update',
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body: { name, edition },
  });
}
