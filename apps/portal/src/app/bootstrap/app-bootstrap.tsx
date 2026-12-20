import { RouterProvider } from "react-router-dom";
import { AppRouter } from "@/app/router/router";
import { PortalAuthProvider } from "@/platform/auth/auth-provider";
import { useAuth } from "@/platform/auth/use-auth";
import { PortalTenantProvider } from "@/platform/tenant/tenant-provider";
import { QueryProvider } from "@/providers/query-provider";
import { ThemeProvider } from "@/providers/theme-provider";
import { ToastProvider } from "@/providers/toast-provider";
import { AppErrorBoundary } from "@/platform/telemetry/error-boundary";
import { PortalI18nProvider } from "@/shared/lib/i18n-provider";
import { PortalNotificationsProvider } from "@/shared/realtime/portal-notifications-provider";

export function AppBootstrap() {
  return (
    <AppErrorBoundary>
      <ThemeProvider>
        <PortalAuthProvider>
          <AccountPortal />
        </PortalAuthProvider>
      </ThemeProvider>
    </AppErrorBoundary>
  );
}

function AccountPortal() {
  const { user } = useAuth();
  // A different subject gets a fresh query cache, notification inbox and workspace selection.
  return (
    <QueryProvider key={user?.id}>
      <PortalTenantProvider>
        <PortalNotificationsProvider>
          <PortalI18nProvider>
            <ToastProvider />
            <RouterProvider router={AppRouter} />
          </PortalI18nProvider>
        </PortalNotificationsProvider>
      </PortalTenantProvider>
    </QueryProvider>
  );
}
