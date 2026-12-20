import { useClampedPage } from "@/shared/lib/use-clamped-page";
import { useState } from "react";
import { Link, useLocation, useNavigate, useParams } from "react-router-dom";
import { useModuleQuery, useModuleWrite } from "@/domains/modules/query-keys";
import { QueryState } from "@/domains/modules/controls";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import {
  DetailLayout,
  PageHeader,
  PageSurface,
} from "@/shared/layout/page-layouts";
import {
  ActionPanel,
  Badge,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  ChildListPagination,
} from "@/shared/ui";
import { FormattedText } from "@/shared/ui/formatted-text";
import { displayWhen, eventDays } from "./dates";
import { Activity } from "./history";
import { CreateDialog, Editor } from "./editor";
import { Row, EntryActions } from "./rows";
import { useTasks } from "./hooks";
import type { Entry, Task } from "./types";

function TaskListLink({ task }: { task: Task }) {
  const { t } = usePortalI18n();
  const lists = useTasks({ pageSize: 1 }, task.listId !== "inbox");
  const name =
    task.listId === "inbox"
      ? t("Inbox")
      : lists.data?.lists.find((item) => item.id === task.listId)?.title;
  return (
    <Link
      className="text-primary"
      to={
        "/app/planning/tasks?status=all&listId=" +
        encodeURIComponent(task.listId)
      }
    >
      {t("List")} · {name || t("Tasks")}
    </Link>
  );
}

function Subtasks({ task }: { task: Task }) {
  const { t } = usePortalI18n();
  const [page, setPage] = useState(1);
  const [size, setSize] = useState(5);
  const children = useTasks({ parentId: task.id, page, pageSize: size });
  useClampedPage({ page, pageSize: size, setPage }, children.data?.totalCount);
  const { data } = children;
  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("Subtasks")}</CardTitle>
        <CreateDialog
          kind="tasks"
          seed={{ listId: task.listId, parentId: task.id }}
          small
        />
      </CardHeader>
      <CardContent>
        {!data ? (
          <QueryState query={children} />
        ) : (
          <>
            {data.tasks.map((child) => (
              <Row entry={child} key={child.id} compact />
            ))}
            {!data.tasks.length && (
              <span className="text-sm text-muted-foreground">
                {t("No results found.")}
              </span>
            )}
            <ChildListPagination
              page={page}
              pageSize={size}
              totalCount={data.totalCount}
              onPageChange={setPage}
              onPageSizeChange={(n) => {
                setPage(1);
                setSize(n);
              }}
            />
          </>
        )}
      </CardContent>
    </Card>
  );
}

export function RecordPage() {
  const { id } = useParams();
  const { t, language } = usePortalI18n();
  const zone = usePortalTimeZone();
  const location = useLocation();
  const navigate = useNavigate();
  const kind = location.pathname.includes("/tasks/") ? "tasks" : "events";
  const edit = location.pathname.endsWith("/edit");
  const query = useModuleQuery<Entry>(
    "planning",
    "/" + kind + "/" + encodeURIComponent(id!),
  );
  const { data: entry } = query;
  const description = useModuleWrite("planning", "always");
  const back = location.state?.from?.startsWith("/app/planning/")
    ? location.state.from
    : "/app/planning/" + kind;
  const header = (
    <PageHeader
      title={
        entry ? <span>{entry.title}</span> : kind === "tasks" ? "Task" : "Event"
      }
      backTo={back}
    />
  );
  if (!entry)
    return (
      <PageSurface>
        {header}
        <QueryState query={query} />
      </PageSurface>
    );
  if (edit && !entry.readOnly)
    return (
      <PageSurface className="space-y-4">
        {header}
        <Card className="max-w-3xl">
          <CardContent className="p-5">
            <Editor
              key={id}
              kind={kind}
              entry={entry}
              close={() =>
                location.state?.from
                  ? navigate(-1)
                  : navigate(back, { replace: true })
              }
            />
          </CardContent>
        </Card>
      </PageSurface>
    );
  const task = "listId" in entry;
  const day = task ? entry.dueDate : eventDays(entry, zone)[0];
  const calendar = "/app/planning/events?date=" + day;
  return (
    <DetailLayout
      header={header}
      sidebar={
        <Card>
          <CardHeader>
            <CardTitle>{t("Overview")}</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-3 text-sm [overflow-wrap:anywhere]">
            <Badge variant={entry.completed ? "success" : "info"}>
              {t(entry.completed ? "Completed" : "Open")}
            </Badge>
            {task ? (
              <>
                <TaskListLink task={entry} />
                <span>
                  {t("Scheduled date")} · {entry.dueDate || t("Not scheduled")}
                </span>
                <span>
                  {t("Deadline")} · {entry.deadline || t("Not set")}
                </span>
                {entry.parentId && (
                  <Link
                    className="text-primary"
                    to={"/app/planning/tasks/" + entry.parentId}
                  >
                    {t("Parent task")}
                  </Link>
                )}
              </>
            ) : (
              <>
                <span>
                  {displayWhen(entry, zone, language)} · {zone}
                </span>
                <span>
                  {t("Location")} · {entry.location || t("Not set")}
                </span>
                <span>
                  {t("Availability")} ·{" "}
                  {t(
                    entry.transparency === "transparent" ? "Available" : "Busy",
                  )}
                </span>
                <span>
                  {t("Visibility")} ·{" "}
                  {t(
                    entry.visibility === "public"
                      ? "Public"
                      : entry.visibility === "private"
                        ? "Private"
                        : "Default",
                  )}
                </span>
                <span>
                  {t("Reminders")} ·{" "}
                  {entry.reminders?.length
                    ? entry.reminders
                        .map(
                          (r) =>
                            t(
                              r.method === "popup" ? "Notifications" : "Email",
                            ) +
                            " " +
                            r.minutes +
                            " min",
                        )
                        .join(", ")
                    : t(entry.reminderMode === "none" ? "None" : "Default")}
                </span>
                <Button variant="outline" asChild>
                  <Link to={calendar + "&view=day"}>{t("Day")}</Link>
                </Button>
              </>
            )}
            {entry.seriesId && (
              <Button asChild variant="outline">
                <Link
                  to={
                    (task ? "/app/planning/tasks?status=all" : calendar) +
                    "&seriesId=" +
                    entry.seriesId
                  }
                >
                  {t("Series")} · {entry.recurrence}
                </Link>
              </Button>
            )}
          </CardContent>
        </Card>
      }
    >
      <ActionPanel layout="bar">
        <EntryActions entry={entry} detail />
      </ActionPanel>
      <Card>
        <CardHeader>
          <CardTitle>{t("Details")}</CardTitle>
        </CardHeader>
        <CardContent className="min-w-0 text-sm leading-6">
          {entry.description ? (
            <FormattedText
              key={kind + entry.id}
              text={entry.description}
              onSave={
                entry.readOnly
                  ? undefined
                  : async (next) => {
                      await description.mutateAsync({
                        method: "PATCH",
                        path:
                          "/" +
                          kind +
                          "/" +
                          encodeURIComponent(entry.id) +
                          "/description",
                        body: { etag: entry.etag, description: next },
                      });
                    }
              }
            />
          ) : (
            t("Not provided")
          )}
        </CardContent>
      </Card>
      {task && !entry.parentId && <Subtasks key={id} task={entry} />}
      <Activity key={"activity-" + id} recordId={id} />
    </DetailLayout>
  );
}
