import { translateText } from "@/shared/lib/i18n-core";
import { defaultMessages } from "@/shared/lib/i18n/messages";

export class ApiError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = "ApiError";
    this.status = status;
  }
}

const ERROR_MESSAGES: Array<{
  pattern: RegExp;
  message: string;
}> = [
  {
    pattern: /^Check the text field and length\.$/,
    message: "The submitted data is invalid.",
  },
  {
    pattern: /^(invalid_google_client|google_unconfigured|google_reconnect)$/,
    message: "Check the Google client ID and secret.",
  },
  {
    pattern: /^invalid_google_push_origin$/,
    message:
      "Use a public HTTPS base URL without the push route, credentials, query or fragment.",
  },
  {
    pattern: /^google_client_mismatch$/,
    message: "Use the same client ID in both workspaces to copy a connection.",
  },
  {
    pattern: /^mail_subscription_in_use$/,
    message:
      "This subscription is already in use. Create a separate subscription for this workspace.",
  },
  {
    pattern: /^mail_topic_conflict$/,
    message:
      "This mailbox already uses a different topic. Use the same topic in every workspace.",
  },
  {
    pattern: /^openai_provider_required$/,
    message: "Choose a connection for this workspace.",
  },
  {
    pattern: /^mail_push_unconfigured$/,
    message:
      "Save settings, then start or renew notifications to test delivery.",
  },
  {
    pattern: /^(Planning record|Activity|Task list) was not found\.$/,
    message: "The requested record was not found.",
  },
  {
    pattern:
      /^(A task list with this title already exists|The next occurrence is no longer open\. Refresh and try again|This record changed\. Refresh and try again|Remove subtasks before deleting this task)\.$/,
    message: "This change conflicts with the current data.",
  },
  {
    pattern:
      /^(The selected time does not exist in this time zone|The event must end after it starts)\.$/,
    message: "Invalid or ambiguous time.",
  },
  {
    pattern:
      /^(Check the (calendar date range|event settings and reminders|list and deadline|repeat settings|selected occurrence|task date range|title and description)|Enter a note of up to 2000 characters|Enter a valid list title|Invalid page or page size|Parent task was not found in this list|Select a valid (task list|parent task|time zone)|Choose up to 999 occurrences|Edit one occurrence at a time)\.$|^invalid_(mail|openai|chatgpt|google)[a-z_]*$/,
    message: "The submitted data is invalid.",
  },
  {
    pattern: /^(google|chatgpt|openai|mail|gmail)_[a-z_]+$/,
    message: "Request failed.",
  },
  {
    pattern: /^.+ '.+' was not found\.$/,
    message: "The requested record was not found.",
  },
  {
    pattern: /^Current user profile was not found\.$/,
    message: "The requested record was not found.",
  },
  {
    pattern: /^Accepted answer '.+' belongs to a different question\.$/,
    message: "The accepted answer belongs to a different question.",
  },
  {
    pattern: /^User '.+' already belongs to tenant '.+'\.$/,
    message: "This email is already a member of the workspace.",
  },
  {
    pattern:
      /^(Tenant '.+' is not allowed|The selected workspace is not available) for the current user\.$/,
    message: "You do not have access to this workspace.",
  },
  {
    pattern: /^Tenant context is missing from the current request\.$/,
    message: "Select a workspace to continue.",
  },
  {
    pattern: /^External user ID is missing from the current session\.$/,
    message: "Your session expired. Sign in again.",
  },
  {
    pattern: /^HttpContext is missing from the current request\.$/,
    message: "Your session expired. Sign in again.",
  },
  {
    pattern: /^Client key .+\.$/,
    message: "The request is invalid.",
  },
  {
    pattern: /^Missing required header '.+'\.$/,
    message: "The request is invalid.",
  },
  {
    pattern: /^Header '.+' (is required|must be a valid GUID)\.$/,
    message: "The request is invalid.",
  },
  {
    pattern: /^Tenant ID '.+' required\.$/,
    message: "The request is invalid.",
  },
  {
    pattern: /^Time zone is invalid\.$/,
    message: "The submitted data is invalid.",
  },
  {
    pattern: /^Stripe .+\.$/,
    message: "The request is invalid.",
  },
  {
    pattern:
      /^(Billing webhook ingress is not ready|Cors Options Not Found|Missing connection string|Tenant '.+' (has an invalid connection string|has no active .+ connection string)|Current tenant connection for .+ was not found)\.?/,
    message: "The service is unavailable right now.",
  },
];

function messageFor(payload: unknown) {
  if (typeof payload !== "object" || !payload) return;
  if ("errors" in payload) return "The submitted data is invalid.";

  const message =
    "MessageError" in payload
      ? payload.MessageError
      : "messageError" in payload
        ? payload.messageError
        : undefined;
  if (typeof message !== "string") return;
  const key = message.trim();
  const mapped = ERROR_MESSAGES.find(({ pattern }) => pattern.test(key));
  if (mapped) return mapped.message;
  // Only catalogued messages are suitable for display. Never expose unknown
  // backend text, stack traces, identifiers or provider responses.
  if (Object.hasOwn(defaultMessages, key)) return key;
}

export function isAbortError(error: unknown) {
  if (error instanceof DOMException && error.name === "AbortError") {
    return true;
  }

  return (
    error instanceof Error &&
    (error.name === "AbortError" ||
      error.name === "CanceledError" ||
      error.message === "canceled")
  );
}

export function toErrorMessage(
  error: unknown,
  fallbackMessage = translateText("Request failed."),
) {
  if (error instanceof ApiError) return translateText(error.message);
  if (error instanceof Error && Object.hasOwn(defaultMessages, error.message)) {
    return translateText(error.message);
  }
  return fallbackMessage;
}

export async function toApiError(
  response: Response,
  fallback: string,
): Promise<ApiError> {
  const payload: unknown = await response.json().catch(() => undefined);
  return new ApiError(messageFor(payload) ?? fallback, response.status);
}
