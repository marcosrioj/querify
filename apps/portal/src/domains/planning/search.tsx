import { Link } from "react-router-dom";
import { useModuleQuery } from "@/domains/modules/query-keys";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { Button, Skeleton } from "@/shared/ui";
import { useDebounced, useTasks } from "./hooks";
import { dayNow, displayWhen } from "./dates";
import type { CalendarPage } from "./types";

export default function PlanningMatches({
  text,
  close,
}: {
  text: string;
  close: () => void;
}) {
  const zone = usePortalTimeZone();
  const { t, language } = usePortalI18n();
  const search = useDebounced(text);
  const tasks = useTasks({ search, pageSize: 5 });
  const events = useModuleQuery<CalendarPage>("planning", "/events", {
    search,
    pageSize: 5,
    from: dayNow(zone),
    days: 30,
    zone,
  });
  if (tasks.isLoading || events.isLoading) return <Skeleton className="h-16" />;
  const matches = [
    ...(tasks.data?.tasks ?? []),
    ...(events.data?.events ?? []),
  ];
  return (
    <div className="divide-y">
      {matches.map((item) => (
        <Button
          key={item.id}
          variant="ghost"
          asChild
          className="w-full justify-start"
          onClick={close}
        >
          <Link
            to={
              "/app/planning/" +
              ("listId" in item ? "tasks" : "events") +
              "/" +
              item.id
            }
          >
            <span className="truncate">{item.title}</span>
            <span className="text-xs text-muted-foreground">
              {displayWhen(item, zone, language)}
            </span>
          </Link>
        </Button>
      ))}
      {!matches.length && (
        <p className="text-sm text-muted-foreground">
          {t("No results found.")}
        </p>
      )}
    </div>
  );
}
