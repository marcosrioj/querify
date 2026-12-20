import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import { toPagedQuery } from '@/shared/lib/pagination';
import type { PagedResultDto } from '@/shared/types/api';
import type { ActivityDto } from '@/domains/activity/types';

export function listActivity(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  {
    page,
    pageSize,
    sorting,
    searchText,
    spaceId,
    questionId,
    answerId,
    kind,
    actorKind,
  }: {
    page: number;
    pageSize: number;
    sorting?: string;
    searchText?: string;
    spaceId?: string;
    questionId?: string;
    answerId?: string;
    kind?: number;
    actorKind?: number;
  },
  signal?: AbortSignal,
) {
  return portalRequest<PagedResultDto<ActivityDto>>({
    service: 'qna',
    path: '/api/qna/activity',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: toPagedQuery(page, pageSize, sorting, {
      SearchText: searchText,
      SpaceId: spaceId,
      QuestionId: questionId,
      AnswerId: answerId,
      Kind: kind,
      ActorKind: actorKind,
    }),
    signal,
  });
}

export function getActivity(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  signal?: AbortSignal,
) {
  return portalRequest<ActivityDto>({
    service: 'qna',
    path: `/api/qna/activity/${id}`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    signal,
  });
}
