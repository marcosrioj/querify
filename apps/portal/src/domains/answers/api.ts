import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import { toPagedQuery } from '@/shared/lib/pagination';
import type { PagedResultDto } from '@/shared/types/api';
import type {
  AnswerCreateRequestDto,
  AnswerDto,
  AnswerSourceLinkCreateRequestDto,
  AnswerUpdateRequestDto,
} from '@/domains/answers/types';

export function listAnswers(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  {
    page,
    pageSize,
    sorting,
    searchText,
    spaceId,
    sourceId,
    questionId,
    status,
    visibility,
    isAccepted,
  }: {
    page: number;
    pageSize: number;
    sorting?: string;
    searchText?: string;
    spaceId?: string;
    sourceId?: string;
    questionId?: string;
    status?: number;
    visibility?: number;
    isAccepted?: boolean;
  },
  signal?: AbortSignal,
) {
  return portalRequest<PagedResultDto<AnswerDto>>({
    service: 'qna',
    path: '/api/qna/answer',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: toPagedQuery(page, pageSize, sorting, {
      SearchText: searchText,
      SpaceId: spaceId,
      SourceId: sourceId,
      QuestionId: questionId,
      Status: status,
      Visibility: visibility,
      IsAccepted: isAccepted,
    }),
    signal,
  });
}

export function getAnswer(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  signal?: AbortSignal,
) {
  return portalRequest<AnswerDto>({
    service: 'qna',
    path: `/api/qna/answer/${id}`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    signal,
  });
}

export function createAnswer(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: AnswerCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: '/api/qna/answer',
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function updateAnswer(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: AnswerUpdateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/answer/${id}`,
    method: 'PUT',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function archiveAnswer(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/answer/${id}/archive`,
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}

export function deleteAnswer(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
) {
  return portalRequest<void>({
    service: 'qna',
    path: `/api/qna/answer/${id}`,
    method: 'DELETE',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}

export function addAnswerSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: AnswerSourceLinkCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/answer/${id}/source`,
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function removeAnswerSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  sourceLinkId: string,
) {
  return portalRequest<void>({
    service: 'qna',
    path: `/api/qna/answer/${id}/source/${sourceLinkId}`,
    method: 'DELETE',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}
