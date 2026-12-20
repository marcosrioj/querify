import {
  sourceUploadStatusPresentation,
  type BadgeVariant,
} from "@/shared/constants/enum-ui";
import {
  PORTAL_NOTIFICATION_TYPES,
  type PortalNotificationEnvelope,
  isSourceUploadStatusPayload,
} from "@/shared/realtime/portal-notification-types";
import { translateText } from "@/shared/lib/i18n-core";

export type PortalNotificationPresentation = {
  title: string;
  badgeLabel: string;
  badgeVariant: BadgeVariant;
  resourceLabel: string;
  href?: string;
};

type PortalNotificationPresenter = (
  notification: PortalNotificationEnvelope,
) => PortalNotificationPresentation | undefined;

function toTitleCase(value: string) {
  return value
    .replace(/[-_.]+/g, " ")
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .trim()
    .split(/\s+/)
    .filter(Boolean)
    .map((part) => `${part.charAt(0).toUpperCase()}${part.slice(1)}`)
    .join(" ");
}

function getKnownResourceHref(resourceKind: string, resourceId: string) {
  if (!resourceId) {
    return undefined;
  }

  switch (resourceKind.toLowerCase()) {
    case "activity":
      return `/app/activity/${resourceId}`;
    case "answer":
      return `/app/answers/${resourceId}`;
    case "question":
      return `/app/questions/${resourceId}`;
    case "source":
      return `/app/sources/${resourceId}`;
    case "space":
      return `/app/spaces/${resourceId}`;
    default:
      return undefined;
  }
}

function presentSourceUploadStatusChanged(
  notification: PortalNotificationEnvelope,
) {
  if (!isSourceUploadStatusPayload(notification.payload)) return;
  const { label: statusLabel, badgeVariant } =
    sourceUploadStatusPresentation[notification.payload.uploadStatus];

  return {
    title: translateText("Source upload {status}", {
      status: translateText(statusLabel).toLowerCase(),
    }),
    badgeLabel: translateText(statusLabel),
    badgeVariant,
    resourceLabel: translateText("Source"),
    href: getKnownResourceHref(
      notification.resourceKind,
      notification.resourceId,
    ),
  } satisfies PortalNotificationPresentation;
}

const portalNotificationPresenters: Record<
  string,
  PortalNotificationPresenter
> = {
  [PORTAL_NOTIFICATION_TYPES.SOURCE_UPLOAD_STATUS_CHANGED]:
    presentSourceUploadStatusChanged,
};

export function presentPortalNotification(
  notification: PortalNotificationEnvelope,
): PortalNotificationPresentation {
  const presentation =
    portalNotificationPresenters[notification.type]?.(notification);
  if (presentation) return presentation;

  const resourceLabel = toTitleCase(notification.resourceKind || "resource");
  const moduleLabel = toTitleCase(notification.module || "portal");

  return {
    title: translateText("{resource} notification", {
      resource: resourceLabel,
    }),
    badgeLabel: moduleLabel,
    badgeVariant: "outline",
    resourceLabel,
    href: getKnownResourceHref(
      notification.resourceKind,
      notification.resourceId,
    ),
  };
}
