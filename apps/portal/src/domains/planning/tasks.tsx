import { useClampedPage } from "@/shared/lib/use-clamped-page";
import { useState } from "react";
import { toast } from "sonner";
import { Link, useLocation } from "react-router-dom";
import { useBatchWrite } from "@/domains/modules/query-keys";
import { Choice, QueryState } from "@/domains/modules/controls";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { ListLayout, PageHeader } from "@/shared/layout/page-layouts";
import { EmptyState } from "@/shared/ui/placeholder-state";
import {
  Button,
  Card,
  CardContent,
  ConfirmAction,
  Input,
  ListFilterSearch,
  ListFilterDisclosure,
  ListFilterToolbar,
  ListFilterField,
  ListResultSummary,
  SearchSelect,
} from "@/shared/ui";
import { PaginationControls } from "@/shared/ui/pagination-controls";
import { useListState, useTasks } from "./hooks";
import { shift } from "./dates";
import { CreateDialog } from "./editor";
import { Capture, Row } from "./rows";
import type { Task } from "./types";

function exclusiveEnd(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return value;
  try {
    return shift(value, 1);
  } catch {
    return value;
  }
}

const periods = {
  all: "All dates",
  today: "Today",
  overdue: "Past due",
  next: "Next 7 days",
  future: "Future",
  deadline: "Deadline",
  undated: "Not scheduled",
  scheduled: "Scheduled date",
};
const statuses = { all: "All statuses", open: "Open", done: "Completed" };

function Batch({ tasks, clear }: { tasks: Task[]; clear: () => void }) {
  const { t } = usePortalI18n();
  const [action, setAction] = useState("complete");
  const [date, setDate] = useState("");
  const write = useBatchWrite("planning");
  const changed = tasks.filter((item) =>
    action === "reschedule"
      ? (item.dueDate ?? "") !== date
      : item.completed !== (action === "complete"),
  );
  const commit = async () => {
    await write.mutateAsync(
      changed.map((item) =>
        action === "reschedule"
          ? {
              method: "PUT",
              path: "/tasks/" + item.id,
              body: { ...item, dueDate: date || null },
            }
          : {
              method: "PATCH",
              path: "/tasks/" + item.id + "/completion",
              body: { etag: item.etag, completed: action === "complete" },
            },
      ),
    );
    clear();
    toast.success(t("Saved"));
  };
  return (
    <div className="flex min-w-0 flex-wrap items-center gap-2 rounded-md bg-muted/40 p-3 text-sm">
      <strong>
        {t("Selected")} · {tasks.length}/25
      </strong>
      <div className="min-w-0">
        <Choice
          label="Actions"
          value={action}
          onChange={setAction}
          options={{
            complete: "Complete",
            reopen: "Reopen",
            reschedule: "Scheduled date",
          }}
        />
      </div>
      {action === "reschedule" && (
        <Input
          type="date"
          className="w-auto"
          aria-label={t("Scheduled date")}
          value={date}
          onChange={(e) => setDate(e.target.value)}
        />
      )}
      <ConfirmAction
        title="Review changes"
        confirmLabel="Save"
        variant="primary"
        isPending={write.isPending}
        trigger={
          <Button disabled={!changed.length}>{t("Review changes")}</Button>
        }
        description={
          <span className="block max-h-[45vh] overflow-auto break-all">
            {t(
              action === "complete"
                ? "Complete"
                : action === "reopen"
                  ? "Reopen"
                  : "Scheduled date",
            )}{" "}
            {action === "reschedule" && (date || t("Not scheduled"))}
            {changed.map((task) => (
              <span className="block" key={task.id}>
                {task.title} · {task.dueDate}
              </span>
            ))}
          </span>
        }
        onConfirm={commit}
      />
      <Button variant="ghost" onClick={clear}>
        {t("Clear selection")}
      </Button>
    </div>
  );
}

function TaskRows({ tasks }: { tasks: Task[] }) {
  const { t } = usePortalI18n();
  const [selected, set] = useState<string[]>([]);
  const keyOf = (task: Task) => task.id + ":" + task.etag;
  const picked = tasks.filter((item) => selected.includes(keyOf(item)));
  return (
    <>
      <div className="flex flex-wrap items-center gap-3">
        <Button
          variant="ghost"
          size="sm"
          onClick={() =>
            set(
              tasks
                .filter((item) => !item.readOnly)
                .slice(0, 25)
                .map(keyOf),
            )
          }
        >
          {t("Select all")} (25)
        </Button>
        {picked.length > 0 && <Batch tasks={picked} clear={() => set([])} />}
      </div>
      <div className="divide-y">
        {tasks.map((task) => (
          <Row
            key={task.id}
            entry={task}
            selected={picked.includes(task)}
            toggle={
              task.readOnly
                ? undefined
                : () =>
                    set(
                      picked.includes(task)
                        ? selected.filter((k) => k !== keyOf(task))
                        : [...picked.map(keyOf), keyOf(task)].slice(0, 25),
                    )
            }
          />
        ))}
      </div>
    </>
  );
}

export function Tasks() {
  const { t } = usePortalI18n();
  const location = useLocation();
  const inbox = location.pathname.endsWith("/inbox");
  const { value, update, search, setSearch, filter, paging } = useListState();
  const listId = inbox ? "inbox" : value("listId");
  const period = value("period", "all"),
    sort = value("sort", "date"),
    status = value("status", "open");
  const seriesId = value("seriesId"),
    from = value("from"),
    to = value("to");
  const { page, pageSize } = paging;
  const query = useTasks({
    page,
    pageSize,
    listId,
    search: filter,
    period: period === "all" ? undefined : period,
    completed: status === "all" ? undefined : status === "done",
    sort,
    seriesId,
    from,
    to: exclusiveEnd(to),
  });
  const { data } = query;
  useClampedPage(
    { page, pageSize, setPage: paging.onPageChange },
    data?.totalCount,
  );
  const count = [
    !inbox && listId,
    period !== "all",
    sort !== "date",
    status !== "open",
    seriesId,
    from,
    to,
  ].filter(Boolean).length;
  const clear = () => update({}, true);
  const title = inbox ? "Inbox" : "Tasks";
  return (
    <ListLayout
      header={
        <PageHeader
          title={title}
          actions={
            <CreateDialog kind="tasks" seed={{ listId: listId || "inbox" }} />
          }
        />
      }
      filters={
        <ListFilterDisclosure
          activeFilterCount={count}
          isLoading={query.isFetching}
          search={
            <ListFilterSearch
              value={search}
              onChange={setSearch}
              placeholder="Search..."
              activeFilterCount={count + Number(!!search)}
              onClear={clear}
              isLoading={query.isFetching}
            />
          }
        >
          <ListFilterToolbar
            className="sm:grid-cols-2 xl:grid-cols-3"
            isLoading={query.isFetching}
          >
            {!inbox && (
              <ListFilterField label="List">
                <SearchSelect
                  aria-label={t("List")}
                  value={listId}
                  placeholder="All lists"
                  allowClear
                  onValueChange={(v) => update({ listId: v })}
                  options={(data?.lists ?? []).map((l) => ({
                    value: l.id,
                    label: l.id === "inbox" ? t("Inbox") : l.title,
                  }))}
                />
              </ListFilterField>
            )}
            <ListFilterField label="Status">
              <Choice
                label="Status"
                options={statuses}
                value={status}
                onChange={(v) => update({ status: v })}
              />
            </ListFilterField>
            <ListFilterField label="Date">
              <Choice
                label="Date"
                options={periods}
                value={period}
                onChange={(v) => update({ period: v })}
              />
            </ListFilterField>
            <ListFilterField label="Sort">
              <Choice
                label="Sort"
                options={{
                  date: "Date",
                  deadline: "Deadline",
                  title: "Title A-Z",
                  updated: "Last update",
                }}
                value={sort}
                onChange={(v) => update({ sort: v })}
              />
            </ListFilterField>
            <ListFilterField label="Start">
              <Input
                type="date"
                aria-label={t("Start")}
                value={from}
                onChange={(e) => update({ from: e.target.value })}
              />
            </ListFilterField>
            <ListFilterField label="End">
              <Input
                type="date"
                aria-label={t("End")}
                value={to}
                onChange={(e) => update({ to: e.target.value })}
              />
            </ListFilterField>
          </ListFilterToolbar>
        </ListFilterDisclosure>
      }
    >
      {!data ? (
        <QueryState query={query} />
      ) : (
        <Card>
          <CardContent className="min-w-0 space-y-4 p-4">
            <Capture
              key={"list-" + listId}
              lists={data.lists}
              listId={listId}
            />
            <ListResultSummary
              items={[
                { label: title, value: data.totalCount, tone: "primary" },
                {
                  label: "Status",
                  value: t(statuses[status as keyof typeof statuses] ?? "Open"),
                },
                {
                  label: "Date",
                  value: t(
                    periods[period as keyof typeof periods] ?? "All dates",
                  ),
                },
                ...(seriesId ? [{ label: "Series", value: t("Active") }] : []),
              ]}
            />
            {data.tasks.length ? (
              <TaskRows key={location.search + filter} tasks={data.tasks} />
            ) : (
              <>
                <EmptyState title="No results found." description="Tasks" />
                {status !== "done" && (
                  <Button
                    variant="outline"
                    onClick={() =>
                      update({
                        status: "done",
                        period: "all",
                        from: "",
                        to: "",
                      })
                    }
                  >
                    {t("Completed")}
                  </Button>
                )}
                <Button asChild variant="ghost">
                  <Link to="/app/planning/tasks?period=scheduled">
                    {t("Scheduled date")}
                  </Link>
                </Button>
              </>
            )}
            <PaginationControls
              {...paging}
              totalCount={data.totalCount}
              isFetching={query.isFetching}
              pageSizeOptions={[5, 10, 25, 50, 100]}
            />
          </CardContent>
        </Card>
      )}
    </ListLayout>
  );
}
