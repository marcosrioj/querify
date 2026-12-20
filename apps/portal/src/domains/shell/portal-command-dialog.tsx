import { useTenant } from "@/platform/tenant/use-tenant";
import { getNavigationGroups } from "@/shared/constants/navigation";
import { Command, Search } from "lucide-react";
import { lazy, Suspense, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  Button,
  Dialog,
  Input,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/shared/ui";

const PlanningMatches = lazy(() => import("@/domains/planning/search"));

export function PortalCommandDialog({
  variant = "toolbar",
}: {
  variant?: "toolbar" | "icon" | "sidebar";
}) {
  const { isOwner } = useTenant();
  const shortcuts = getNavigationGroups(isOwner).flatMap((group) =>
    group.items.flatMap((item) => item.children ?? [item]),
  );
  const [open, setOpen] = useState(false);
  const { t } = usePortalI18n();
  const [text, setText] = useState("");
  const term = text.trim().toLocaleLowerCase();
  function toggle(next: boolean) {
    if (!next) setText("");
    setOpen(next);
  }
  useEffect(() => {
    if (variant !== "toolbar") return;
    function shortcut(e: KeyboardEvent) {
      if (!(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== "k") return;
      e.preventDefault();
      setOpen(true);
    }
    window.addEventListener("keydown", shortcut);
    return () => window.removeEventListener("keydown", shortcut);
  }, [variant]);

  return (
    <>
      {variant === "toolbar" ? (
        <Button
          variant="outline"
          className="hidden min-w-[180px] justify-start text-muted-foreground xl:flex"
          onClick={() => setOpen(true)}
        >
          <Search className="size-4" />
          {t("Search portal")}
        </Button>
      ) : null}

      {variant === "icon" ? (
        <Button
          variant="ghost"
          mode="icon"
          className="hover:bg-background hover:[&_svg]:text-primary"
          aria-label={t("Search portal")}
          onClick={() => setOpen(true)}
        >
          <Search className="size-4" />
        </Button>
      ) : null}

      {variant === "sidebar" ? (
        <Button
          variant="outline"
          className="w-full justify-start text-muted-foreground"
          onClick={() => setOpen(true)}
        >
          <Search className="size-4" />
          {t("Search portal")}
          <span className="ms-auto text-xs text-muted-foreground">⌘ K</span>
        </Button>
      ) : null}

      <Dialog open={open} onOpenChange={toggle}>
        <DialogContent className="max-h-[90dvh] overflow-auto sm:max-w-xl">
          <DialogHeader>
            <DialogTitle>{t("Portal command search")}</DialogTitle>
            <DialogDescription>
              {t("Tasks and events")} · {t("Modules")}
            </DialogDescription>
          </DialogHeader>
          <Input
            aria-label={t("Search portal")}
            placeholder={t("Search...")}
            value={text}
            onChange={(e) => setText(e.target.value)}
          />
          <div className="space-y-3">
            {term.length > 1 && (
              <Suspense fallback={<span>{t("Searching results...")}</span>}>
                <PlanningMatches text={term} close={() => toggle(false)} />
              </Suspense>
            )}
            <div className="grid gap-1 sm:grid-cols-2">
              {shortcuts
                .filter((shortcut) =>
                  t(shortcut.label).toLocaleLowerCase().includes(term),
                )
                .map((shortcut) => (
                  <Button
                    asChild
                    variant="ghost"
                    className="justify-start rounded-xl"
                    key={shortcut.path}
                    onClick={() => toggle(false)}
                  >
                    <Link to={shortcut.path}>
                      <Command className="size-4" />
                      {t(shortcut.label)}
                    </Link>
                  </Button>
                ))}
            </div>
          </div>
        </DialogContent>
      </Dialog>
    </>
  );
}
