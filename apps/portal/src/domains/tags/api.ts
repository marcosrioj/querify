import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import { toPagedQuery } from '@/shared/lib/pagination';
import type { PagedResultDto } from '@/shared/types/api';
import type { TagCreateRequestDto, TagDto, TagUpdateRequestDto } from '@/domains/tags/types';

export function listTags(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  {
    page,
    pageSize,
    sorting,
    searchText,
  }: {
    page: number;
    pageSize: number;
    sorting?: string;
    searchText?: string;
  },
  signal?: AbortSignal,
) {
  return portalRequest<PagedResultDto<TagDto>>({
    service: 'qna',
    path: '/api/qna/tag',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: toPagedQuery(page, pageSize, sorting, {
      SearchText: searchText,
    }),
    signal,
  });
}

export function getTag(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  signal?: AbortSignal,
) {
  return portalRequest<TagDto>({
    service: 'qna',
    path: `/api/qna/tag/${id}`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    signal,
  });
}

export function createTag(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: TagCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: '/api/qna/tag',
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function updateTag(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: TagUpdateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/tag/${id}`,
    method: 'PUT',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function deleteTag(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
) {
  return portalRequest<void>({
    service: 'qna',
    path: `/api/qna/tag/${id}`,
    method: 'DELETE',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}
