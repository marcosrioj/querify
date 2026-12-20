import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  addQuestionSource,
  addQuestionTag,
  createQuestion,
  deleteQuestion,
  getQuestion,
  listQuestions,
  removeQuestionSource,
  removeQuestionTag,
  updateQuestion,
} from "@/domains/questions/api";
import {
  createQnaDomainKeys,
  keepPreviousQnaTenantData,
  qnaTenantKey,
} from "@/domains/qna/query-keys";
import { useAuth } from "@/platform/auth/use-auth";
import { useTenant } from "@/platform/tenant/use-tenant";
import {
  QuestionStatus,
  VisibilityScope,
} from "@/shared/constants/backend-enums";
import { translateText } from "@/shared/lib/i18n-core";
import type {
  QuestionCreateRequestDto,
  QuestionDto,
  QuestionSourceLinkCreateRequestDto,
  QuestionTagCreateRequestDto,
  QuestionUpdateRequestDto,
} from "@/domains/questions/types";

export const questionKeys = createQnaDomainKeys("questions");

export function useQuestionList(params: {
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
    queryKey: questionKeys.list(currentTenantId, requestParams),
    queryFn: ({ signal }) =>
      listQuestions(getAccessToken, currentTenantId, requestParams, signal),
    enabled: enabled && status === "ready" && Boolean(currentTenantId),
    placeholderData: keepPreviousQnaTenantData(currentTenantId),
    gcTime,
    refetchOnMount,
    staleTime,
  });
}

export function useQuestion(id: string | undefined) {
  const { getAccessToken, status } = useAuth();
  const { currentTenantId } = useTenant();

  return useQuery({
    queryKey: questionKeys.detail(currentTenantId, id ?? "unknown"),
    queryFn: ({ signal }) =>
      getQuestion(getAccessToken, currentTenantId, id ?? "", signal),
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

export function useCreateQuestion() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "create"],
    mutationFn: (body: QuestionCreateRequestDto) =>
      createQuestion(getAccessToken, currentTenantId, body),
    onSuccess: async () => {
      toast.success(translateText("Question created."));
      await invalidateQna();
    },
  });
}

export function useUpdateQuestion(id: string) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "update", id],
    mutationFn: (body: QuestionUpdateRequestDto) =>
      updateQuestion(getAccessToken, currentTenantId, id, body),
    onSuccess: async () => {
      toast.success(translateText("Question updated."));
      await invalidateQna();
    },
  });
}

export function useUpdateQuestionStatus() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "workflow", "status"],
    mutationFn: ({
      question,
      status,
      visibility,
    }: {
      question: QuestionDto;
      status: QuestionStatus;
      visibility?: VisibilityScope;
    }) =>
      updateQuestion(getAccessToken, currentTenantId, question.id, {
        title: question.title,
        summary: question.summary ?? undefined,
        contextNote: question.contextNote ?? undefined,
        status,
        visibility:
          visibility ??
          (status === QuestionStatus.Active
            ? question.visibility
            : VisibilityScope.Internal),
        originChannel: question.originChannel,
        sort: question.sort,
        acceptedAnswerId: question.acceptedAnswerId ?? null,
      }),
    onSuccess: async () => {
      toast.success(translateText("Question status updated."));
      await invalidateQna();
    },
  });
}

export function useDeleteQuestion() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "delete"],
    mutationFn: (id: string) =>
      deleteQuestion(getAccessToken, currentTenantId, id),
    onSuccess: async () => {
      toast.success(translateText("Question deleted."));
      await invalidateQna();
    },
  });
}

export function useAddQuestionTag(id: string) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "tag", id, "add"],
    mutationFn: (body: QuestionTagCreateRequestDto) =>
      addQuestionTag(getAccessToken, currentTenantId, id, body),
    onSuccess: async () => {
      toast.success(translateText("Question tag added."));
      await invalidateQna();
    },
  });
}

export function useRemoveQuestionTag(id: string) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "tag", id, "remove"],
    mutationFn: (tagId: string) =>
      removeQuestionTag(getAccessToken, currentTenantId, id, tagId),
    onSuccess: async () => {
      toast.success(translateText("Question tag removed."));
      await invalidateQna();
    },
  });
}

export function useAddQuestionSource(id: string) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "source", id, "add"],
    mutationFn: (body: QuestionSourceLinkCreateRequestDto) =>
      addQuestionSource(getAccessToken, currentTenantId, id, body),
    onSuccess: async () => {
      toast.success(translateText("Question source added."));
      await invalidateQna();
    },
  });
}

export function useRemoveQuestionSource(id: string) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const invalidateQna = useInvalidateQna();

  return useMutation({
    mutationKey: [...questionKeys.all(currentTenantId), "source", id, "remove"],
    mutationFn: (sourceLinkId: string) =>
      removeQuestionSource(getAccessToken, currentTenantId, id, sourceLinkId),
    onSuccess: async () => {
      toast.success(translateText("Question source removed."));
      await invalidateQna();
    },
  });
}
