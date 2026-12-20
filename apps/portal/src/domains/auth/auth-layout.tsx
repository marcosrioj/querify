import { MessageSquareText } from "lucide-react";
import { portalModules } from "@/shared/constants/navigation";
import { Link, Outlet } from "react-router-dom";
import { RuntimeEnv } from "@/platform/runtime/env";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { Card, CardContent } from "@/shared/ui";

export function AuthLayout() {
  const { t } = usePortalI18n();

  return (
    <>
      <title>{`${t("Sign in")} | ${RuntimeEnv.appName}`}</title>

      <div className="portal-body-background grid grow lg:grid-cols-[minmax(0,0.88fr)_minmax(0,1.12fr)]">
        <div className="order-2 flex min-w-0 items-center justify-center p-4 sm:p-8 lg:order-1 lg:p-10">
          <Card className="w-full max-w-[440px] min-w-0">
            <CardContent className="p-6 lg:p-8">
              <Outlet />
            </CardContent>
          </Card>
        </div>

        <div className="order-1 m-5 hidden overflow-hidden rounded-lg border border-border/70 bg-background shadow-[0_28px_80px_-48px_rgba(24,24,27,0.55)] lg:flex">
          <div className="flex w-full flex-col justify-between gap-8 bg-linear-to-b from-background to-muted/40 p-8 lg:p-12">
            <Link
              to="/login"
              className="inline-flex w-fit items-center gap-2.5"
              aria-label={t("Querify Portal")}
            >
              <span className="flex size-10 items-center justify-center rounded-lg bg-primary text-primary-foreground shadow-[0_14px_30px_-14px_rgba(16,185,129,0.8)]">
                <MessageSquareText className="size-5" />
              </span>
              <span className="text-xl font-semibold text-mono">Querify</span>
            </Link>

            <section className="space-y-5">
              <h1 className="text-2xl font-semibold text-mono">
                {t("Manage your Querify workspace")}
              </h1>
              <ul className="space-y-3">
                {portalModules.map(
                  ({ key, label, icon: Icon, description }) => (
                    <li
                      key={key}
                      className="flex items-center gap-4 rounded-lg border border-border/70 bg-background/90 p-4"
                    >
                      <span className="flex size-10 items-center justify-center rounded-md bg-primary/10 text-primary">
                        <Icon className="size-5" aria-hidden />
                      </span>
                      <div>
                        <p className="font-semibold text-mono">{t(label)}</p>
                        <p className="text-sm text-muted-foreground">
                          {t(description)}
                        </p>
                      </div>
                    </li>
                  ),
                )}
              </ul>
            </section>
          </div>
        </div>
      </div>
    </>
  );
}
