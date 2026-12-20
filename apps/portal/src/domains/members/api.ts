import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import type { AddTenantMemberRequestDto, TenantUserDto } from '@/domains/members/types';

export function getTenantUsers(getAccessToken: GetAccessToken, tenantId?: string) {
  return portalRequest<TenantUserDto[]>({
    service: 'tenant',
    path: `/api/tenant/tenant-users/get-all`,
    query: { tenantId: requireTenantId(tenantId) },
    getAccessToken,
  });
}

export function addTenantMember(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: AddTenantMemberRequestDto,
) {
  return portalRequest<string>({
    service: 'tenant',
    path: '/api/tenant/tenant-users/add-tenant-member',
    method: 'POST',
    getAccessToken,
    body: {
      ...body,
      tenantId: requireTenantId(tenantId),
    },
  });
}

export function deleteTenantUser(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
) {
  return portalRequest<void>({
    service: 'tenant',
    path: `/api/tenant/tenant-users/${id}`,
    query: { tenantId: requireTenantId(tenantId) },
    method: 'DELETE',
    getAccessToken,
  });
}
