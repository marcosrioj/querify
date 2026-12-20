import {
  type SourceUploadStatus,
  sourceUploadStatusLabels,
} from "../constants/backend-enums";

export const PORTAL_NOTIFICATION_TYPES = {
  SOURCE_UPLOAD_STATUS_CHANGED: "qna.source-upload.status-changed.v1",
} as const;

export type PortalNotificationEnvelope<TPayload = unknown> = {
  notificationId: string;
  occurredAtUtc: string;
  type: string;
  module: string;
  tenantId: string;
  resourceKind: string;
  resourceId: string;
  version: number;
  payload: TPayload;
};

export type SourceUploadStatusChangedNotificationPayload = {
  uploadStatus: SourceUploadStatus;
  storageKey?: string | null;
  checksum?: string | null;
  reason?: string | null;
};

export function isSourceUploadStatusPayload(
  value: unknown,
): value is SourceUploadStatusChangedNotificationPayload {
  return (
    value !== null &&
    typeof value === "object" &&
    "uploadStatus" in value &&
    typeof value.uploadStatus === "number" &&
    value.uploadStatus in sourceUploadStatusLabels &&
    (!("storageKey" in value) ||
      value.storageKey == null ||
      typeof value.storageKey === "string") &&
    (!("checksum" in value) ||
      value.checksum == null ||
      typeof value.checksum === "string")
  );
}
