import { Link, Navigate, Outlet, useLocation } from "react-router-dom";
import { useTenant } from "@/platform/tenant/use-tenant";
import { ErrorState } from "@/shared/ui/placeholder-state";
import { Button } from "@/shared/ui";
import { useAuth } from "@/platform/auth/use-auth";
import { translateText } from "@/shared/lib/i18n-core";

export function RequirePortalAuth() {
  const { status } = useAuth();
  const location = useLocation();
  const { accessError } = useTenant();

  if (status === "booting") {
    return (
      <div className="flex min-h-screen items-center justify-center bg-muted">
        <div className="rounded-2xl border border-border bg-background px-6 py-4 text-sm text-muted-foreground shadow-sm">
          {translateText("Preparing your tenant workspace...")}
        </div>
      </div>
    );
  }

  if (status !== "ready") {
    return (
      <Navigate
        to={`/login?next=${encodeURIComponent(location.pathname)}`}
        replace
      />
    );
  }

  if (accessError) {
    return (
      <main className="flex min-h-screen items-center justify-center bg-muted p-4">
        <div className="w-full max-w-md space-y-4 text-center">
          <ErrorState
            title="Sign in"
            error={accessError}
            retry={() => window.location.reload()}
          />
          <Button asChild variant="outline">
            <Link to="/logout">{translateText("Sign out")}</Link>
          </Button>
        </div>
      </main>
    );
  }

  return <Outlet />;
}
