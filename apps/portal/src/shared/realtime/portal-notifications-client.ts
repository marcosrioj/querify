import { RuntimeEnv } from "@/platform/runtime/env";

export function buildPortalNotificationsHubUrl() {
  const baseUrl = new URL(RuntimeEnv.qnaPortalApiUrl, window.location.origin);
  return new URL("/api/qna/hubs/portal-notifications", baseUrl).toString();
}
