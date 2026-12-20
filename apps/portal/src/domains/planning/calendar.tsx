import { isUpcomingEvent } from "./dates";
import { useState } from "react";
import { ChevronLeft, ChevronRight, Copy } from "lucide-react";
import { toast } from "sonner";
import { Choice, QueryState } from "@/domains/modules/controls";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { ListLayout, PageHeader } from "@/shared/layout/page-layouts";
import {
  Button,
  Card,
  CardContent,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
  Input,
  ListFilterDisclosure,
  ListFilterField,
  ListFilterSearch,
  ListFilterToolbar,
  ListResultSummary,
  Textarea,
} from "@/shared/ui";
import { EmptyState } from "@/shared/ui/placeholder-state";
import { PaginationControls } from "@/shared/ui/pagination-controls";
import { clampPage } from "@/shared/lib/pagination";
import { conflicts, covers, dayNow, displayWhen, monday, shift } from "./dates";
import { useEvents, useListState } from "./hooks";
import { CreateDialog } from "./editor";
import { Row } from "./rows";
import type { Appointment } from "./types";

function CalendarRows({
  events,
  overlaps,
  from,
  days,
  paging,
}: {
  events: Appointment[];
  overlaps: Set<string>;
  from: string;
  days: number;
  paging: ReturnType<typeof useListState>["paging"];
}) {
  const { t, language } = usePortalI18n();
  const zone = usePortalTimeZone();
  const [selected, set] = useState<string[]>([]);
  const key = (entry: Appointment) => entry.id + ":" + entry.etag;
  const picked = events.filter((e) => selected.includes(key(e)));
  const agenda = [
    zone,
    ...picked.map((e) => displayWhen(e, zone, language) + " · " + e.title),
  ].join("\n");
  const { pageSize } = paging;
  const page = clampPage(paging.page, events.length, pageSize);
  const visible = events.slice((page - 1) * pageSize, page * pageSize);
  return (
    <Card>
      <CardContent className="min-w-0 space-y-4 p-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <ListResultSummary
            items={[
              { label: "Events", value: events.length, tone: "primary" },
              { label: "Time zone", value: zone },
            ]}
          />
          <div className="flex flex-wrap items-center gap-2">
            <Button
              variant="ghost"
              onClick={() => set(picked.length ? [] : events.map(key))}
            >
              {t(picked.length ? "Clear selection" : "Select all")}
            </Button>
            <Dialog>
              <DialogTrigger asChild>
                <Button variant="outline" disabled={!picked.length}>
                  <Copy />
                  {t("Agenda")} ({picked.length})
                </Button>
              </DialogTrigger>
              <DialogContent>
                <DialogHeader>
                  <DialogTitle>{t("Agenda")}</DialogTitle>
                </DialogHeader>
                <Textarea
                  aria-label={t("Agenda")}
                  readOnly
                  rows={10}
                  value={agenda}
                />
                <Button
                  onClick={async () => {
                    try {
                      await navigator.clipboard.writeText(agenda);
                      toast.success(t("Copied"));
                    } catch {
                      toast.error(t("Request failed."));
                    }
                  }}
                >
                  {t("Copy")}
                </Button>
              </DialogContent>
            </Dialog>
          </div>
        </div>
        {!events.length && (
          <EmptyState title="No results found." description="Events" />
        )}
        {Array.from({ length: days }, (_, i) => shift(from, i)).map((day) => {
          const entries = visible.filter((e) => covers(e, day, zone));
          return entries.length ? (
            <section key={day}>
              <h3 className="rounded-md bg-muted px-3 py-2 text-sm font-semibold">
                {new Intl.DateTimeFormat(language, {
                  dateStyle: "full",
                  timeZone: "UTC",
                }).format(new Date(day + "T12:00Z"))}
              </h3>
              <div className="divide-y">
                {entries.map((e) => (
                  <Row
                    entry={e}
                    key={e.id}
                    selected={picked.includes(e)}
                    conflict={overlaps.has(e.id)}
                    toggle={() =>
                      set(
                        picked.includes(e)
                          ? selected.filter((id) => id !== key(e))
                          : [...selected, key(e)],
                      )
                    }
                  />
                ))}
              </div>
            </section>
          ) : null;
        })}
        <PaginationControls
          {...paging}
          page={page}
          totalCount={events.length}
          pageSizeOptions={[5, 10, 25, 50, 100]}
        />
      </CardContent>
    </Card>
  );
}

export function Calendar() {
  const { t } = usePortalI18n();
  const zone = usePortalTimeZone();
  const today = dayNow(zone);
  const { value, update, search, setSearch, paging } = useListState();
  const view = value("view", "list");
  const date = value("date", today);
  let from = today;
  try {
    from =
      view === "upcoming"
        ? today
        : view === "week"
          ? monday(date)
          : shift(date, 0);
  } catch {
    /* Invalid bookmark */
  }
  const days = view === "day" ? 1 : view === "week" ? 7 : 30;
  const status = value("status", "all"),
    type = value("type", "all"),
    seriesId = value("seriesId");
  const query = useEvents(from, days);
  const { data } = query;
  const now = Date.now();
  const filtered = data?.filter(
    (e) =>
      (view === "upcoming"
        ? isUpcomingEvent(e, today, now)
        : status === "all" || e.completed === (status === "done")) &&
      (type === "all" ||
        (type === "series"
          ? !!e.seriesId
          : type === "day"
            ? !!e.dueDate
            : !!e.startUtc)) &&
      (!seriesId || e.seriesId === seriesId) &&
      [e.title, e.location, e.description]
        .join(" ")
        .toLocaleLowerCase()
        .includes(search.trim().toLocaleLowerCase()),
  );
  const count = [status !== "all", type !== "all", seriesId].filter(
    Boolean,
  ).length;
  return (
    <ListLayout
      header={
        <PageHeader
          title="Calendar"
          actions={
            <CreateDialog
              kind="events"
              seed={{
                dueDate: from,
                endDate: from,
                start: from + "T09:00",
                end: from + "T10:00",
              }}
            />
          }
        />
      }
      filters={
        <div className="space-y-3">
          <div className="grid min-w-0 items-center gap-2 md:grid-cols-[minmax(0,1fr)_auto_auto]">
            <Choice
              label="Calendar"
              value={view}
              options={{
                day: "Day",
                week: "Week",
                list: "30 days",
                upcoming: "Upcoming",
              }}
              onChange={(v) =>
                update({
                  view: v,
                  status: "all",
                  date: view === "upcoming" ? "" : date,
                })
              }
            />
            {view !== "upcoming" && (
              <>
                <div className="flex min-w-0 gap-1">
                  <Button
                    variant="outline"
                    aria-label={t("Previous page")}
                    onClick={() => update({ date: shift(from, -days) })}
                  >
                    <ChevronLeft className="rtl:rotate-180" />
                  </Button>
                  <Input
                    aria-label={t("Date")}
                    type="date"
                    className="min-w-0 flex-1"
                    value={date}
                    onChange={(e) => update({ date: e.target.value })}
                  />
                  <Button
                    variant="outline"
                    aria-label={t("Next page")}
                    onClick={() => update({ date: shift(from, days) })}
                  >
                    <ChevronRight className="rtl:rotate-180" />
                  </Button>
                </div>
                <Button
                  variant="outline"
                  onClick={() => update({ date: today })}
                >
                  {t("Today")}
                </Button>
              </>
            )}
          </div>
          <ListFilterDisclosure
            activeFilterCount={count}
            isLoading={query.isFetching}
            search={
              <ListFilterSearch
                placeholder="Search..."
                value={search}
                onChange={setSearch}
                activeFilterCount={count + Number(!!search)}
                onClear={() => update({ view, date }, true)}
                isLoading={query.isFetching}
              />
            }
          >
            <ListFilterToolbar className="sm:grid-cols-2">
              <ListFilterField label="Type">
                <Choice
                  label="Type"
                  value={type}
                  options={{
                    all: "All modes",
                    day: "All day",
                    timed: "Time",
                    series: "Series",
                  }}
                  onChange={(type) => update({ type })}
                />
              </ListFilterField>
              {view !== "upcoming" && (
                <ListFilterField label="Status">
                  <Choice
                    label="Status"
                    value={status}
                    options={{
                      all: "All statuses",
                      open: "Open",
                      done: "Completed",
                    }}
                    onChange={(status) => update({ status })}
                  />
                </ListFilterField>
              )}
            </ListFilterToolbar>
          </ListFilterDisclosure>
        </div>
      }
    >
      {filtered && data ? (
        <CalendarRows
          events={filtered}
          from={from}
          days={days}
          overlaps={conflicts(data)}
          paging={paging}
          key={JSON.stringify([from, view, search, status, type, seriesId])}
        />
      ) : (
        <QueryState query={query} />
      )}
    </ListLayout>
  );
}
