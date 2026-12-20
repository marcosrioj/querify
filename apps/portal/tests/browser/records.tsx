import "@/css/styles.css";
import { createRoot } from "react-dom/client";
import { createMemoryRouter, RouterProvider } from "react-router-dom";
import { AnswerRoutes } from "@/domains/answers/routes";
import { PlanningRoutes } from "@/domains/planning/routes";
import { QuestionRoutes } from "@/domains/questions/routes";
import { AuthContext } from "@/platform/auth/auth-context";
import { PortalTenantProvider } from "@/platform/tenant/tenant-provider";
import { useTenant } from "@/platform/tenant/use-tenant";
import { QueryProvider } from "@/providers/query-provider";
import { ThemeProvider } from "@/providers/theme-provider";
import { PageChromeProvider } from "@/shared/layout/page-chrome-provider";
import { PortalI18nProvider } from "@/shared/lib/i18n-provider";

const path = new URL(location.href).searchParams.get("path")!;
const router = createMemoryRouter(
  [
    {
      path: "/app",
      children: [...PlanningRoutes, ...QuestionRoutes, ...AnswerRoutes],
    },
  ],
  { initialEntries: [path] },
);

function Workspace() {
  const { currentTenantId, tenants, selectTenant } = useTenant();
  if (!currentTenantId) return null;
  return (
    <>
      <button type="button" onClick={() => void selectTenant(tenants[1].id)}>
        Switch workspace
      </button>
      <PageChromeProvider key={currentTenantId}>
        <RouterProvider router={router} />
      </PageChromeProvider>
    </>
  );
}

createRoot(document.getElementById("root")!).render(
  <ThemeProvider>
    <AuthContext.Provider
      value={{
        isConfigured: true,
        status: "ready",
        user: { id: "synthetic-reader" },
        getAccessToken: async () => "synthetic",
        login: async () => {},
        logout: async () => {},
      }}
    >
      <QueryProvider>
        <PortalTenantProvider>
          <PortalI18nProvider>
            <Workspace />
          </PortalI18nProvider>
        </PortalTenantProvider>
      </QueryProvider>
    </AuthContext.Provider>
  </ThemeProvider>,
);
