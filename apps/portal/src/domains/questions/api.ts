import type { GetAccessToken } from '@/platform/auth/types';
import { portalRequest, requireTenantId } from '@/platform/api/http-client';
import { toPagedQuery } from '@/shared/lib/pagination';
import type { PagedResultDto } from '@/shared/types/api';
import type {
  QuestionCreateRequestDto,
  QuestionDetailDto,
  QuestionDto,
  QuestionSourceLinkCreateRequestDto,
  QuestionTagCreateRequestDto,
  QuestionUpdateRequestDto,
} from '@/domains/questions/types';

export function listQuestions(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  {
    page,
    pageSize,
    sorting,
    searchText,
    spaceId,
    sourceId,
    tagId,
    acceptedAnswerId,
    parentAnswerId,
    hasParentAnswer,
    status,
    visibility,
    spaceSlug,
    includeAnswers,
    includeTags,
    includeSources,
    includeActivity,
  }: {
    page: number;
    pageSize: number;
    sorting?: string;
    searchText?: string;
    spaceId?: string;
    sourceId?: string;
    tagId?: string;
    acceptedAnswerId?: string;
    parentAnswerId?: string;
    hasParentAnswer?: boolean;
    status?: number;
    visibility?: number;
    spaceSlug?: string;
    includeAnswers?: boolean;
    includeTags?: boolean;
    includeSources?: boolean;
    includeActivity?: boolean;
  },
  signal?: AbortSignal,
) {
  return portalRequest<PagedResultDto<QuestionDto>>({
    service: 'qna',
    path: '/api/qna/question',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: toPagedQuery(page, pageSize, sorting, {
      SearchText: searchText,
      SpaceId: spaceId,
      SourceId: sourceId,
      TagId: tagId,
      AcceptedAnswerId: acceptedAnswerId,
      ParentAnswerId: parentAnswerId,
      HasParentAnswer: hasParentAnswer,
      Status: status,
      Visibility: visibility,
      SpaceSlug: spaceSlug,
      IncludeAnswers: includeAnswers,
      IncludeTags: includeTags,
      IncludeSources: includeSources,
      IncludeActivity: includeActivity,
    }),
    signal,
  });
}

export function getQuestion(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  signal?: AbortSignal,
) {
  return portalRequest<QuestionDetailDto>({
    service: 'qna',
    path: `/api/qna/question/${id}`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    signal,
  });
}

export function createQuestion(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: QuestionCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: '/api/qna/question',
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function updateQuestion(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: QuestionUpdateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/question/${id}`,
    method: 'PUT',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function deleteQuestion(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
) {
  return portalRequest<void>({
    service: 'qna',
    path: `/api/qna/question/${id}`,
    method: 'DELETE',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}

export function addQuestionTag(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: QuestionTagCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/question/${id}/tag`,
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function removeQuestionTag(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  tagId: string,
) {
  return portalRequest<void>({
    service: 'qna',
    path: `/api/qna/question/${id}/tag/${tagId}`,
    method: 'DELETE',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}

export function addQuestionSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: QuestionSourceLinkCreateRequestDto,
) {
  return portalRequest<string>({
    service: 'qna',
    path: `/api/qna/question/${id}/source`,
    method: 'POST',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function removeQuestionSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  sourceLinkId: string,
) {
  return portalRequest<void>({
    service: 'qna',
    path: `/api/qna/question/${id}/source/${sourceLinkId}`,
    method: 'DELETE',
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}
