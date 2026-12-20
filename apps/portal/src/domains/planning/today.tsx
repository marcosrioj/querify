import { useClampedPage } from "@/shared/lib/use-clamped-page";
import { useState } from "react";
import { Link } from "react-router-dom";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { PageHeader, PageSurface } from "@/shared/layout/page-layouts";
import { QueryState } from "@/domains/modules/controls";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import {
  Badge,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Progress,
} from "@/shared/ui";
import { ChildListPagination } from "@/shared/ui";
import { useEvents, useTasks } from "./hooks";
import { Capture, Row } from "./rows";
import { CreateDialog } from "./editor";
import { covers, dayNow, shift } from "./dates";
import { isUpcomingEvent } from "./dates";

export function Today() {
  const { t, language } = usePortalI18n();
  const zone = usePortalTimeZone();
  const today = dayNow(zone);
  const [day, setDay] = useState(today);
  const [page, setPage] = useState(1);
  const [size, setSize] = useState(10);
  const [agendaPage, setAgendaPage] = useState(1);
  const [agendaSize, setAgendaSize] = useState(5);
  const tasks = useTasks({
    period: "today-overdue",
    completed: false,
    page,
    pageSize: size,
  });
  const future = useTasks({ period: "future", completed: false, pageSize: 3 });
  const events = useEvents(today);
  useClampedPage({ page, pageSize: size, setPage }, tasks.data?.totalCount);
  const summary = tasks.data?.summary;
  const now = Date.now();
  const upcoming =
    events.data?.filter((e) => isUpcomingEvent(e, today, now)) ?? [];
  useClampedPage(
    { page: agendaPage, pageSize: agendaSize, setPage: setAgendaPage },
    events.data ? upcoming.length : undefined,
  );
  const formatter = new Intl.DateTimeFormat(language, {
    weekday: "short",
    day: "numeric",
    timeZone: "UTC",
  });
  return (
    <PageSurface className="space-y-5">
      <PageHeader
        title="Today"
        description={today + " · " + zone}
        actions={
          <>
            <CreateDialog kind="tasks" seed={{ dueDate: today }} />
            <CreateDialog kind="events" />
          </>
        }
      />
      {summary && (
        <section className="grid min-w-0 gap-3 sm:grid-cols-3">
          {[
            {
              period: "today",
              title: "Today",
              value: summary.today - summary.done,
            },
            { period: "overdue", title: "Past due", value: summary.overdue },
            { period: "next", title: "Next 7 days", value: summary.next },
          ].map((m) => (
            <Link
              key={m.period}
              to={"/app/planning/tasks?period=" + m.period}
              className="flex flex-col gap-2 rounded-xl border bg-card p-4 text-sm shadow-xs hover:border-primary"
            >
              <span className="flex flex-wrap items-center justify-between gap-2">
                {t(m.title)}
                <strong className="text-xl">{m.value}</strong>
              </span>
              {m.period === "today" && summary.today > 0 && (
                <>
                  <Progress value={(100 * summary.done) / summary.today} />
                  <span className="text-xs text-muted-foreground">
                    {t("Completed")} · {summary.done}/{summary.today}
                  </span>
                </>
              )}
            </Link>
          ))}
        </section>
      )}
      <div className="grid min-w-0 gap-5 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        <div className="min-w-0 space-y-4">
          {!tasks.data ? (
            <QueryState query={tasks} />
          ) : (
            <Card>
              <CardHeader>
                <CardTitle>
                  {t("Today")} · {t("Past due")}
                </CardTitle>
              </CardHeader>
              <CardContent className="space-y-3">
                <Capture lists={tasks.data.lists} today={today} />
                <div className="divide-y">
                  {tasks.data.tasks.map((e) => (
                    <Row entry={e} key={e.id} />
                  ))}
                </div>
                {!tasks.data.totalCount && (
                  <p className="text-sm text-muted-foreground">
                    {t("No results found.")}
                  </p>
                )}
                <ChildListPagination
                  page={page}
                  pageSize={size}
                  totalCount={tasks.data.totalCount}
                  onPageChange={setPage}
                  onPageSizeChange={(n) => {
                    setSize(n);
                    setPage(1);
                  }}
                />
              </CardContent>
            </Card>
          )}
          {!future.data ? (
            <QueryState query={future} />
          ) : (
            <Card>
              <CardHeader>
                <CardTitle>{t("Future")}</CardTitle>
                <Button variant="outline" asChild>
                  <Link to="/app/planning/tasks?period=future">
                    {t("Tasks")}
                  </Link>
                </Button>
              </CardHeader>
              <CardContent className="divide-y">
                {future.data.tasks.map((e) => (
                  <Row key={e.id} entry={e} compact />
                ))}
                {!future.data.totalCount && (
                  <p className="text-sm text-muted-foreground">
                    {t("No results found.")}
                  </p>
                )}
              </CardContent>
            </Card>
          )}
        </div>
        {!events.data ? (
          <QueryState query={events} />
        ) : (
          <div className="min-w-0 space-y-4">
            <Card>
              <CardHeader>
                <CardTitle>{t("Calendar")}</CardTitle>
                <Button variant="outline" asChild>
                  <Link to={"/app/planning/events?view=day&date=" + day}>
                    {day}
                  </Link>
                </Button>
              </CardHeader>
              <CardContent>
                <div className="grid grid-cols-7 gap-1">
                  {Array.from({ length: 7 }, (_, i) => shift(today, i)).map(
                    (d) => {
                      const count = events.data.filter((e) =>
                        covers(e, d, zone),
                      ).length;
                      return (
                        <button
                          key={d}
                          onClick={() => setDay(d)}
                          aria-pressed={d === day}
                          aria-label={d + " · " + count + " " + t("Events")}
                          className="flex min-h-14 flex-col items-center justify-center rounded-lg border text-xs aria-pressed:border-primary aria-pressed:bg-primary/10"
                        >
                          {formatter
                            .formatToParts(new Date(d + "T12:00Z"))
                            .filter((p) => ["day", "weekday"].includes(p.type))
                            .map((p) => (
                              <span
                                className="max-w-full truncate"
                                key={p.type}
                              >
                                {p.value}
                              </span>
                            ))}
                          <span className="h-3 text-primary">
                            {"•".repeat(Math.min(count, 3))}
                          </span>
                        </button>
                      );
                    },
                  )}
                </div>
                {events.data
                  .filter((e) => covers(e, day, zone))
                  .map((e) => (
                    <Row entry={e} key={e.id} />
                  ))}
                {!events.data.some((e) => covers(e, day, zone)) && (
                  <p className="mt-3 text-sm text-muted-foreground">
                    {t("No results found.")}
                  </p>
                )}
              </CardContent>
            </Card>
            <Card>
              <CardHeader>
                <CardTitle>
                  {t("Upcoming")} <Badge>{upcoming.length}</Badge>
                </CardTitle>
                <Button variant="outline" asChild>
                  <Link to="/app/planning/events?view=upcoming">
                    {t("30 days")}
                  </Link>
                </Button>
              </CardHeader>
              <CardContent className="divide-y">
                {upcoming
                  .slice((agendaPage - 1) * agendaSize, agendaPage * agendaSize)
                  .map((e) => (
                    <Row entry={e} key={e.id} compact />
                  ))}
                {!upcoming.length && (
                  <p className="text-sm text-muted-foreground">
                    {t("No results found.")}
                  </p>
                )}
                <ChildListPagination
                  page={agendaPage}
                  pageSize={agendaSize}
                  totalCount={upcoming.length}
                  onPageChange={setAgendaPage}
                  onPageSizeChange={(n) => {
                    setAgendaSize(n);
                    setAgendaPage(1);
                  }}
                />
              </CardContent>
            </Card>
          </div>
        )}
      </div>
    </PageSurface>
  );
}
