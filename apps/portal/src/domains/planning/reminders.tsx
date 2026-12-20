import { useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { Bell, X } from "lucide-react";
import { useModule } from "@/domains/modules/query-keys";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { Button } from "@/shared/ui";
import { displayWhen, dayNow, shift } from "./dates";
import { useEvents } from "./hooks";
import { startOfDay, upcomingReminders } from "./reminder-times";

export default function PlanningReminders() {
  const { enabled } = useModule("planning");
  return enabled ? <Reminders /> : null;
}

function Reminders() {
  const { t, language } = usePortalI18n();
  const zone = usePortalTimeZone();
  const [since] = useState(() => Date.now());
  const [now, setNow] = useState(since);
  const [dismissed, setDismissed] = useState<string[]>([]);
  const today = dayNow(zone);
  // Include the farthest permitted notice (four weeks), plus time-zone boundaries.
  const { data } = useEvents(shift(today, -2), 33, true);
  const schedule = useMemo(
    () => upcomingReminders(data ?? [], zone, since),
    [data, zone, since],
  );
  const active = schedule.filter(
    ({ key, at }) => at <= now && !dismissed.includes(key),
  );
  const midnight = startOfDay(shift(today, 1), zone);
  const next = schedule.find(({ at }) => at > now)?.at ?? midnight;
  const wakeAt = Math.min(next, midnight);
  useEffect(() => {
    const wake = () => setNow(Date.now());
    const timer = window.setTimeout(wake, Math.max(0, wakeAt - Date.now() + 1));
    document.addEventListener("visibilitychange", wake);
    return () => {
      window.clearTimeout(timer);
      document.removeEventListener("visibilitychange", wake);
    };
  }, [wakeAt]);

  if (!active.length) return null;
  return (
    <section
      role="status"
      aria-label={t("Reminders")}
      className="fixed end-3 bottom-3 z-50 max-h-[50dvh] w-[min(22rem,calc(100vw-1.5rem))] divide-y overflow-auto rounded-xl border bg-popover text-popover-foreground shadow-lg"
    >
      {active.map(({ key, event }) => {
        const dismiss = () => setDismissed((previous) => [...previous, key]);
        return (
          <div key={key} className="flex items-center gap-3 p-3">
            <Bell className="size-5 shrink-0 text-primary" aria-hidden="true" />
            <Link
              onClick={dismiss}
              to={"/app/planning/events/" + encodeURIComponent(event.id)}
              className="min-w-0 grow rounded-md text-sm wrap-anywhere hover:underline focus-visible:ring-2"
            >
              <strong>{event.title}</strong>
              <span className="block text-muted-foreground">
                {displayWhen(event, zone, language)}
              </span>
            </Link>
            <Button
              variant="ghost"
              size="icon"
              onClick={dismiss}
              aria-label={t("Dismiss") + " · " + event.title}
            >
              <X aria-hidden="true" />
            </Button>
          </div>
        );
      })}
    </section>
  );
}
