import { useCallback } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  completeSourceUpload,
  createSource,
  createSourceUploadIntent,
  deleteSource,
  generateSourceSpace,
  getSource,
  getSourceDownloadUrl,
  inspectSourceExternalUrl,
  listSourceGenerationRuns,
  listSources,
  updateSource,
} from "@/domains/sources/api";
import {
  createQnaDomainKeys,
  keepPreviousQnaTenantData,
  qnaTenantKey,
} from "@/domains/qna/query-keys";
import { useAuth } from "@/platform/auth/use-auth";
import { useTenant } from "@/platform/tenant/use-tenant";
import {
  PORTAL_NOTIFICATION_TYPES,
  type SourceUploadStatusChangedNotificationPayload,
  type PortalNotificationEnvelope,
  isSourceUploadStatusPayload,
} from "@/shared/realtime/portal-notification-types";
import { usePortalNotifications } from "@/shared/realtime/use-portal-notifications";
import { translateText } from "@/shared/lib/i18n-core";
import type {
  SourceCreateRequestDto,
  SourceDetailDto,
  SourceExternalUrlInspectionRequestDto,
  SourceGenerateSpaceRequestDto,
  SourceUploadCompleteRequestDto,
  SourceUploadIntentRequestDto,
  SourceUpdateRequestDto,
} from "@/domains/sources/types";

export const sourceKeys = createQnaDomainKeys("sources");

export function useSourceList(params: {
  page: number;
  pageSize: number;
  sorting?: string;
  searchText?: string;
  enabled?: boolean;
  staleTime?: number;
  gcTime?: number;
  refetchOnMount?: boolean | "always";
}) {
  const { getAccessToken, status } = useAuth();
  const { currentTenantId } = useTenant();
  const {
    enabled = true,
    gcTime,
    refetchOnMount,
    staleTime,
    ...requestParams
  } = params;

  return useQuery({
    queryKey: sourceKeys.list(currentTenantId, requestParams),
    queryFn: ({ signal }) =>
      listSources(getAccessToken, currentTenantId, requestParams, signal),
    enabled: enabled && status === "ready" && Boolean(currentTenantId),
    placeholderData: keepPreviousQnaTenantData(currentTenantId),
    gcTime,
    refetchOnMount,
    staleTime,
  });
}

export function useSource(id: string | undefined) {
  const { getAccessToken, status } = useAuth();
  const { currentTenantId } = useTenant();

  return useQuery({
    queryKey: sourceKeys.detail(currentTenantId, id ?? "unknown"),
    queryFn: ({ signal }) =>
      getSource(getAccessToken, currentTenantId, id ?? "", signal),
    enabled: status === "ready" && Boolean(currentTenantId) && Boolean(id),
  });
}

function useInvalidateQna() {
  const queryClient = useQueryClient();
  const { currentTenantId } = useTenant();

  return async () => {
    await queryClient.invalidateQueries({
      queryKey: qnaTenantKey(currentTenantId),
    });
  };
}

export function useCreateSource() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...sourceKeys.all(currentTenantId), "create"],
    mutationFn: (body: SourceCreateRequestDto) =>
      createSource(getAccessToken, currentTenantId, body),
    onSuccess: async () => {
      toast.success(translateText("Source created."));
      await invalidateQna();
    },
  });
}

export function useUpdateSource(id: string) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...sourceKeys.all(currentTenantId), "update", id],
    mutationFn: (body: SourceUpdateRequestDto) =>
      updateSource(getAccessToken, currentTenantId, id, body),
    onSuccess: async () => {
      toast.success(translateText("Source updated."));
      await invalidateQna();
    },
  });
}

export function useDeleteSource() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...sourceKeys.all(currentTenantId), "delete"],
    mutationFn: (id: string) =>
      deleteSource(getAccessToken, currentTenantId, id),
    onSuccess: async () => {
      toast.success(translateText("Source deleted."));
      await invalidateQna();
    },
  });
}

export function useCreateSourceUploadIntent() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();

  return useMutation({
    mutationKey: [...sourceKeys.all(currentTenantId), "upload-intent"],
    mutationFn: (body: SourceUploadIntentRequestDto) =>
      createSourceUploadIntent(getAccessToken, currentTenantId, body),
  });
}

export function useInspectSourceExternalUrl() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();

  return useCallback(
    (body: SourceExternalUrlInspectionRequestDto, signal?: AbortSignal) =>
      inspectSourceExternalUrl(getAccessToken, currentTenantId, body, signal),
    [currentTenantId, getAccessToken],
  );
}

export function useCompleteSourceUpload() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey: [...sourceKeys.all(currentTenantId), "upload-complete"],
    mutationFn: ({
      body,
      id,
    }: {
      id: string;
      body: SourceUploadCompleteRequestDto;
    }) => completeSourceUpload(getAccessToken, currentTenantId, id, body),
    onSuccess: async () => {
      toast.success(translateText("Source upload submitted."));
      await queryClient.invalidateQueries({
        queryKey: qnaTenantKey(currentTenantId),
      });
    },
  });
}

export function useSourceUploadStatusNotifications(id?: string) {
  const queryClient = useQueryClient();
  const { currentTenantId } = useTenant();

  const handleNotification = useCallback(
    ({
      tenantId,
      resourceKind,
      resourceId,
      payload,
    }: PortalNotificationEnvelope<SourceUploadStatusChangedNotificationPayload>) => {
      if (
        !currentTenantId ||
        tenantId !== currentTenantId ||
        resourceKind !== "source" ||
        (id && id !== resourceId) ||
        !isSourceUploadStatusPayload(payload)
      ) {
        return;
      }

      queryClient.setQueryData<SourceDetailDto>(
        sourceKeys.detail(tenantId, resourceId),
        (current) =>
          current && {
            ...current,
            uploadStatus: payload.uploadStatus,
            storageKey: payload.storageKey,
            checksum: payload.checksum ?? current.checksum,
          },
      );
      void queryClient.invalidateQueries({
        queryKey: sourceKeys.all(tenantId),
      });
    },
    [currentTenantId, id, queryClient],
  );

  usePortalNotifications<SourceUploadStatusChangedNotificationPayload>(
    PORTAL_NOTIFICATION_TYPES.SOURCE_UPLOAD_STATUS_CHANGED,
    handleNotification,
  );
}

export function useSourceDownloadUrl(id: string | undefined, enabled = false) {
  const { getAccessToken, status } = useAuth();
  const { currentTenantId } = useTenant();

  return useQuery({
    queryKey: [
      ...sourceKeys.detail(currentTenantId, id ?? "unknown"),
      "download-url",
    ],
    queryFn: ({ signal }) =>
      getSourceDownloadUrl(getAccessToken, currentTenantId, id ?? "", signal),
    enabled:
      enabled && status === "ready" && Boolean(currentTenantId) && Boolean(id),
  });
}

export function useSourceGenerationRuns(id: string | undefined) {
  const { getAccessToken, status } = useAuth();
  const { currentTenantId } = useTenant();

  return useQuery({
    queryKey: [
      ...sourceKeys.detail(currentTenantId, id ?? "unknown"),
      "generation-runs",
    ],
    queryFn: ({ signal }) =>
      listSourceGenerationRuns(
        getAccessToken,
        currentTenantId,
        id ?? "",
        { page: 1, pageSize: 20 },
        signal,
      ),
    enabled: status === "ready" && Boolean(currentTenantId) && Boolean(id),
  });
}

export function useGenerateSourceSpace(id: string | undefined) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey: [
      ...sourceKeys.detail(currentTenantId, id ?? "unknown"),
      "generate-space",
    ],
    mutationFn: (body: SourceGenerateSpaceRequestDto) =>
      generateSourceSpace(getAccessToken, currentTenantId, id ?? "", body),
    onSuccess: async () => {
      toast.success(translateText("Source generation started."));
      await Promise.all([
        queryClient.invalidateQueries({
          queryKey: sourceKeys.detail(currentTenantId, id ?? "unknown"),
        }),
        queryClient.invalidateQueries({
          queryKey: qnaTenantKey(currentTenantId),
        }),
      ]);
    },
  });
}
