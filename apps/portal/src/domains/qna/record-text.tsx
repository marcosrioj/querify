import { useMutation, useQueryClient } from "@tanstack/react-query";
import { answerFormSchema } from "@/domains/answers/schemas";
import { questionFormSchema } from "@/domains/questions/schemas";
import { spaceFormSchema } from "@/domains/spaces/schemas";
import { portalRequest, requireTenantId } from "@/platform/api/http-client";
import { useAuth } from "@/platform/auth/use-auth";
import { useTenant } from "@/platform/tenant/use-tenant";
import { ApiError } from "@/platform/api/api-error";
import { translateText } from "@/shared/lib/i18n-core";
import { FormattedText } from "@/shared/ui/formatted-text";
import { qnaTenantKey } from "./query-keys";

type TextTarget =
  | { kind: "space"; field: "summary" }
  | { kind: "question"; field: "summary" | "contextNote" }
  | { kind: "answer"; field: "body" | "contextNote" };

export function RecordText({
  kind,
  field,
  id,
  text,
}: TextTarget & { id: string; text: string }) {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const client = useQueryClient();
  const key = qnaTenantKey(currentTenantId);
  const schema =
    kind === "question"
      ? questionFormSchema.shape[field]
      : kind === "answer"
        ? answerFormSchema.shape[field]
        : spaceFormSchema.shape.summary;
  const write = useMutation({
    mutationKey: [...key, kind, id, field],
    gcTime: 0,
    // Never queue an inline change for replay in a later session.
    networkMode: "always",
    mutationFn: (next: string) =>
      portalRequest<string>({
        service: "qna",
        path: `/api/qna/${kind}/${encodeURIComponent(id)}/text`,
        method: "PATCH",
        getAccessToken,
        tenantId: requireTenantId(currentTenantId),
        body: { field, original: text, text: next },
      }),
    onSettled: () => client.invalidateQueries({ queryKey: key }),
  });
  return (
    <FormattedText
      key={[currentTenantId, kind, id, field].join("/")}
      text={text}
      onSave={async (next) => {
        const limit = schema.unwrap().maxLength;
        if (limit != null && next.length > limit) {
          throw new ApiError(
            translateText("Use up to {count} characters.", { count: limit }),
            422,
          );
        }
        await write.mutateAsync(next);
      }}
    />
  );
}
