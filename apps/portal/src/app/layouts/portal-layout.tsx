import { useTenant } from "@/platform/tenant/use-tenant";
import { RuntimeEnv } from "@/platform/runtime/env";
import {
  lazy,
  Suspense,
  type CSSProperties,
  useEffect,
  useRef,
  useState,
} from "react";
import { useIsFetching } from "@tanstack/react-query";
import {
  Outlet,
  useLocation,
  useMatches,
  useNavigation,
} from "react-router-dom";
import { AppRouteHandle } from "@/app/router/route-types";
import { MobileHeader } from "@/domains/shell/mobile-header";
import { PortalFooter } from "@/domains/shell/portal-footer";
import { PortalSidebar } from "@/domains/shell/portal-sidebar";
import { PortalToolbar } from "@/domains/shell/portal-toolbar";
import { useBodyClass } from "@/hooks/use-body-class";
import { useIsMobile } from "@/hooks/use-mobile";
import { cn } from "@/lib/utils";
import { PageChromeProvider } from "@/shared/layout/page-chrome-provider";
import {
  getPageChromeText,
  usePageChrome,
} from "@/shared/layout/page-chrome-context";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";

const PlanningReminders = lazy(() => import("@/domains/planning/reminders"));

const SIDEBAR_COMPACT_STORAGE_KEY = "querify-portal-sidebar-compact";

function getStoredSidebarCompact() {
  if (typeof window === "undefined") {
    return false;
  }

  try {
    return window.localStorage.getItem(SIDEBAR_COMPACT_STORAGE_KEY) === "true";
  } catch {
    return false;
  }
}

function useRouteTitle() {
  return (
    useMatches()
      .map((match) => match.handle as AppRouteHandle | undefined)
      .filter((handle): handle is AppRouteHandle => Boolean(handle?.title))
      .at(-1)?.title ?? RuntimeEnv.appName
  );
}

export function PortalLayout() {
  const { currentTenantId, isOwner } = useTenant();
  return (
    <PageChromeProvider key={`${currentTenantId}:${isOwner}`}>
      <PortalLayoutShell />
      <Suspense fallback={null}>
        <PlanningReminders />
      </Suspense>
    </PageChromeProvider>
  );
}

function PortalLayoutShell() {
  const { t } = usePortalI18n();
  const pageChrome = usePageChrome();
  const routeTitle = useRouteTitle();
  const title = t(getPageChromeText(pageChrome.title) ?? routeTitle);
  const isMobile = useIsMobile();
  const location = useLocation();
  const scrollAreaRef = useRef<HTMLDivElement>(null);
  const [isSidebarCompact, setIsSidebarCompact] = useState(
    getStoredSidebarCompact,
  );

  useBodyClass(`
    [--header-height:var(--portal-header-height)]
    [--sidebar-width:var(--portal-sidebar-width)]
    xl:overflow-hidden
    portal-body-background
  `);

  useEffect(() => {
    window.requestAnimationFrame(() => {
      scrollAreaRef.current?.scrollTo({ top: 0, left: 0 });
    });
  }, [location.pathname]);

  const handleSidebarCompactChange = (nextCompact: boolean) => {
    setIsSidebarCompact(nextCompact);

    try {
      window.localStorage.setItem(
        SIDEBAR_COMPACT_STORAGE_KEY,
        String(nextCompact),
      );
    } catch {
      // Keep the in-memory preference when browser storage is unavailable.
    }
  };

  const layoutStyle = {
    "--sidebar-width": isSidebarCompact
      ? "84px"
      : "var(--portal-sidebar-width)",
  } as CSSProperties;

  return (
    <>
      <title>{`${title} | ${RuntimeEnv.appName}`}</title>

      <div className="flex min-h-screen min-w-0 grow" style={layoutStyle}>
        {!isMobile && (
          <PortalSidebar
            compact={isSidebarCompact}
            onCompactChange={handleSidebarCompactChange}
          />
        )}
        {isMobile && <MobileHeader />}

        <div className="flex min-w-0 grow flex-col pt-[var(--header-height)] transition-[margin,width,max-width] duration-200 xl:ms-[var(--sidebar-width)] xl:w-[calc(100vw-var(--sidebar-width))] xl:max-w-[calc(100vw-var(--sidebar-width))] xl:grow-0 xl:pt-0">
          <div className="portal-elevated relative m-2 mt-0 flex min-w-0 grow flex-col items-stretch overflow-hidden rounded-2xl border border-border/70 bg-background/95 backdrop-blur sm:m-3 sm:mt-0 xl:mt-3">
            <PortalActivityBar />
            <div
              ref={scrollAreaRef}
              data-portal-scroll-area
              className="kt-scrollable-y-auto flex min-w-0 grow flex-col [--kt-scrollbar-width:auto]"
            >
              <main className="min-w-0 grow" role="main">
                <PortalToolbar />
                <Outlet />
              </main>

              <PortalFooter />
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

function PortalActivityBar() {
  const navigation = useNavigation();
  const isFetching = useIsFetching();
  const isBusy = navigation.state !== "idle" || isFetching > 0;

  return (
    <div
      aria-hidden="true"
      className={cn(
        "pointer-events-none absolute inset-x-0 top-0 z-30 h-1 overflow-hidden rounded-t-lg transition-opacity duration-200",
        isBusy ? "opacity-100" : "opacity-0",
      )}
    >
      <div className="h-full w-full animate-pulse bg-linear-to-r from-emerald-500 via-sky-500 to-cyan-500" />
    </div>
  );
}
