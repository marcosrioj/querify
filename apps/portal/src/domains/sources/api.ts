import type { GetAccessToken } from "@/platform/auth/types";
import { portalRequest, requireTenantId } from "@/platform/api/http-client";
import { resolveObjectStorageUrl } from "@/platform/runtime/system-urls";
import { toPagedQuery } from "@/shared/lib/pagination";
import type { PagedResultDto } from "@/shared/types/api";
import type {
  SourceCreateRequestDto,
  SourceDownloadUrlDto,
  SourceGenerateSpaceRequestDto,
  SourceGenerationRunSummaryDto,
  SourceDetailDto,
  SourceDto,
  SourceExternalUrlInspectionDto,
  SourceExternalUrlInspectionRequestDto,
  SourceUpdateRequestDto,
  SourceUploadCompleteRequestDto,
  SourceUploadIntentRequestDto,
  SourceUploadIntentResponseDto,
} from "@/domains/sources/types";

export function listSources(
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
  return portalRequest<PagedResultDto<SourceDto>>({
    service: "qna",
    path: "/api/qna/source",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: toPagedQuery(page, pageSize, sorting, {
      SearchText: searchText,
    }),
    signal,
  });
}

export function getSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  signal?: AbortSignal,
) {
  return portalRequest<SourceDetailDto>({
    service: "qna",
    path: `/api/qna/source/${id}`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    signal,
  });
}

export function createSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: SourceCreateRequestDto,
) {
  return portalRequest<string>({
    service: "qna",
    path: "/api/qna/source",
    method: "POST",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function updateSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: SourceUpdateRequestDto,
) {
  return portalRequest<string>({
    service: "qna",
    path: `/api/qna/source/${id}`,
    method: "PUT",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function deleteSource(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
) {
  return portalRequest<void>({
    service: "qna",
    path: `/api/qna/source/${id}`,
    method: "DELETE",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
  });
}

export function createSourceUploadIntent(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: SourceUploadIntentRequestDto,
) {
  return portalRequest<SourceUploadIntentResponseDto>({
    service: "qna",
    path: "/api/qna/source/upload-intent",
    method: "POST",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  }).then((response) => ({
    ...response,
    uploadUrl: resolveObjectStorageUrl(response.uploadUrl),
  }));
}

export function inspectSourceExternalUrl(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  body: SourceExternalUrlInspectionRequestDto,
  signal?: AbortSignal,
) {
  return portalRequest<SourceExternalUrlInspectionDto>({
    service: "qna",
    path: "/api/qna/source/external-url-inspection",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: { locator: body.locator },
    signal,
  });
}

export function completeSourceUpload(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: SourceUploadCompleteRequestDto,
) {
  return portalRequest<string>({
    service: "qna",
    path: `/api/qna/source/${id}/upload-complete`,
    method: "POST",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function getSourceDownloadUrl(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  signal?: AbortSignal,
) {
  return portalRequest<SourceDownloadUrlDto>({
    service: "qna",
    path: `/api/qna/source/${id}/download-url`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    signal,
  }).then((response) => ({
    ...response,
    url: resolveObjectStorageUrl(response.url),
  }));
}

export function generateSourceSpace(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  body: SourceGenerateSpaceRequestDto,
) {
  return portalRequest<string>({
    service: "qna",
    path: `/api/qna/source/${id}/generate-space`,
    method: "POST",
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    body,
  });
}

export function listSourceGenerationRuns(
  getAccessToken: GetAccessToken,
  tenantId: string | undefined,
  id: string,
  {
    page,
    pageSize,
  }: {
    page: number;
    pageSize: number;
  },
  signal?: AbortSignal,
) {
  return portalRequest<PagedResultDto<SourceGenerationRunSummaryDto>>({
    service: "qna",
    path: `/api/qna/source/${id}/generation-runs`,
    getAccessToken,
    tenantId: requireTenantId(tenantId),
    query: toPagedQuery(page, pageSize),
    signal,
  });
}
