import { MessageSquareText, MoveRight } from "lucide-react";
import { Navigate, useSearchParams } from "react-router-dom";
import { useAuth } from "@/platform/auth/use-auth";
import { portalReturnPath } from "@/platform/auth/return-path";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { LanguageSelectorControl } from "@/shared/ui/language-selector-control";
import { Alert, AlertDescription, Button } from "@/shared/ui";

export function LoginPage() {
  const { isConfigured, status, error, login, returnPath } = useAuth();
  const { language, setLanguage, t } = usePortalI18n();
  const [searchParams] = useSearchParams();
  const nextPath = portalReturnPath(returnPath ?? searchParams.get("next"));

  if (status === "ready") {
    return <Navigate to={nextPath} replace />;
  }

  return (
    <div className="space-y-5">
      <div className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="inline-flex min-w-0 items-center gap-2.5">
            <span className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary text-primary-foreground shadow-[0_14px_30px_-14px_rgba(16,185,129,0.8)]">
              <MessageSquareText className="size-4" />
            </span>
            <span className="truncate text-sm font-semibold text-mono">
              Querify
            </span>
          </div>
          <LanguageSelectorControl
            language={language}
            onLanguageChange={setLanguage}
            ariaLabel={`${t("Language")}: ${language}`}
          />
        </div>

        <div className="space-y-2">
          <h2 className="text-3xl font-semibold text-mono">{t("Sign in")}</h2>
          <p className="text-sm leading-6 text-muted-foreground lg:hidden">
            {t("Manage your Querify workspace")}
          </p>
        </div>
      </div>

      {error ? (
        <Alert variant="destructive">
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      ) : null}

      <Button
        className="h-12 w-full"
        disabled={!isConfigured || status === "booting"}
        onClick={() => void login(nextPath)}
      >
        {t("Continue with Auth0")}
        <MoveRight className="size-4" />
      </Button>
    </div>
  );
}
