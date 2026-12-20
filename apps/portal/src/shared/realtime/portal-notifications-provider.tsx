import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import type { PropsWithChildren } from "react";
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { useAuth } from "@/platform/auth/use-auth";
import { useTenant } from "@/platform/tenant/use-tenant";
import { captureException } from "@/platform/telemetry/logger";
import { buildPortalNotificationsHubUrl } from "@/shared/realtime/portal-notifications-client";
import {
  PortalNotificationsContext,
  PortalNotificationsInboxContext,
  type PortalNotificationHandler,
  type PortalNotificationInboxItem,
} from "@/shared/realtime/portal-notifications-context";
import type { PortalNotificationEnvelope } from "@/shared/realtime/portal-notification-types";

const RECONNECT_DELAYS_MS = [0, 2000, 5000, 10000, 30000];
const NOTIFICATION_INBOX_LIMIT = 50;

export function PortalNotificationsProvider({ children }: PropsWithChildren) {
  const { getAccessToken, status } = useAuth();
  const { tenants } = useTenant();
  const handlersRef = useRef(new Set<PortalNotificationHandler>());
  const [inbox, setNotifications] = useState<PortalNotificationInboxItem[]>([]);
  const authorized = useMemo(
    () => new Set(tenants.map(({ id }) => id)),
    [tenants],
  );
  const notifications = useMemo(
    () =>
      inbox.filter(({ notification }) => authorized.has(notification.tenantId)),
    [inbox, authorized],
  );

  const subscribe = useCallback((handler: PortalNotificationHandler) => {
    handlersRef.current.add(handler);
    return () => {
      handlersRef.current.delete(handler);
    };
  }, []);

  const markNotificationRead = useCallback((id: string) => {
    const readAtUtc = new Date().toISOString();
    setNotifications((current) =>
      current.map((item) =>
        item.id === id && !item.readAtUtc ? { ...item, readAtUtc } : item,
      ),
    );
  }, []);

  const markAllNotificationsRead = useCallback(() => {
    const readAtUtc = new Date().toISOString();
    setNotifications((current) =>
      current.map((item) => (item.readAtUtc ? item : { ...item, readAtUtc })),
    );
  }, []);

  const clearNotifications = useCallback(() => {
    setNotifications([]);
  }, []);

  const authorizedRef = useRef(authorized);
  useEffect(() => {
    authorizedRef.current = authorized;
  }, [authorized]);

  const enabled = status === "ready" && authorized.size > 0;
  useEffect(() => {
    if (!enabled) return;
    const receive = (notification: PortalNotificationEnvelope) => {
      const id = notification.notificationId;
      if (!id || !authorizedRef.current.has(notification.tenantId)) return;

      const receivedAtUtc = new Date().toISOString();
      setNotifications((current) => {
        if (current.some((item) => item.id === id)) return current;
        return [{ id, notification, receivedAtUtc }, ...current].slice(
          0,
          NOTIFICATION_INBOX_LIMIT,
        );
      });

      for (const handler of handlersRef.current) handler(notification);
    };

    const connection = new HubConnectionBuilder()
      .withUrl(buildPortalNotificationsHubUrl(), {
        accessTokenFactory: getAccessToken,
      })
      .withAutomaticReconnect(RECONNECT_DELAYS_MS)
      .configureLogging(LogLevel.None)
      .build();

    connection.on("portalNotification", receive);
    let disposed = false;
    void connection.start().catch((error) => {
      if (!disposed) captureException(error);
    });
    return () => {
      disposed = true;
      connection.off("portalNotification");
      void connection.stop();
    };
  }, [enabled, getAccessToken]);

  const value = useMemo(() => ({ subscribe }), [subscribe]);

  const unreadCount = useMemo(
    () => notifications.filter((item) => !item.readAtUtc).length,
    [notifications],
  );

  const inboxValue = useMemo(
    () => ({
      notifications,
      unreadCount,
      markNotificationRead,
      markAllNotificationsRead,
      clearNotifications,
    }),
    [
      clearNotifications,
      markAllNotificationsRead,
      markNotificationRead,
      notifications,
      unreadCount,
    ],
  );

  return (
    <PortalNotificationsContext.Provider value={value}>
      <PortalNotificationsInboxContext.Provider value={inboxValue}>
        {children}
      </PortalNotificationsInboxContext.Provider>
    </PortalNotificationsContext.Provider>
  );
}
