import { useState } from "react";
import { Link, useLocation, useNavigate } from "react-router-dom";
import {
  CalendarCheck2,
  Check,
  ClockArrowUp,
  Pencil,
  RotateCcw,
  Trash2,
} from "lucide-react";
import { toast } from "sonner";
import { useModuleWrite } from "@/domains/modules/query-keys";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  ActionButton,
  Badge,
  Button,
  Checkbox,
  ConfirmAction,
  Input,
  SearchSelect,
} from "@/shared/ui";
import { dayNow, defer, displayWhen } from "./dates";
import { CreateDialog } from "./editor";
import { EventColour } from "./event-fields";
import type { Entry, ListItem } from "./types";

export function Capture({
  lists,
  today,
  listId,
}: {
  lists: ListItem[];
  today?: string;
  listId?: string;
}) {
  const { t } = usePortalI18n();
  const [title, setTitle] = useState("");
  const [list, setList] = useState(listId || "inbox");
  const write = useModuleWrite("planning");
  const [adding, setAdding] = useState(false);
  const submit = () => {
    if (!title.trim() || write.isPending) return;
    write.mutate(
      {
        method: "POST",
        path: adding ? "/lists" : "/tasks",
        body: adding
          ? { title: title.trim() }
          : {
              title: title.trim(),
              description: "",
              listId: list,
              dueDate: today ?? null,
              completed: false,
            },
      },
      {
        onSuccess: (id) => {
          if (adding && typeof id === "string") {
            setList(id);
            setAdding(false);
          }
          setTitle("");
          toast.success(t("Saved"));
        },
      },
    );
  };
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        submit();
      }}
      className="grid min-w-0 gap-2 sm:grid-cols-[minmax(0,1fr)_minmax(0,11rem)_auto]"
    >
      <Input
        value={title}
        readOnly={write.isPending}
        maxLength={255}
        placeholder={t(adding ? "New list" : "New task")}
        aria-label={t(adding ? "New list" : "New task")}
        onChange={(e) => setTitle(e.target.value)}
      />
      {!adding ? (
        <SearchSelect
          aria-label={t("List")}
          value={list}
          onValueChange={(v) => {
            if (v === "new") setAdding(true);
            else setList(v);
          }}
          options={[
            ...lists.map((l) => ({
              value: l.id,
              label: l.id === "inbox" ? t("Inbox") : l.title,
            })),
            { value: "new", label: "+ " + t("New list") },
          ]}
        />
      ) : (
        <Button
          variant="outline"
          type="button"
          onClick={() => setAdding(false)}
        >
          {t("Cancel")}
        </Button>
      )}
      <Button type="submit" disabled={!title.trim() || write.isPending}>
        {t(write.isPending ? "Pending" : "Create")}
      </Button>
    </form>
  );
}

export function EntryActions({
  entry,
  detail = false,
}: {
  entry: Entry;
  detail?: boolean;
}) {
  const { t, language } = usePortalI18n();
  const zone = usePortalTimeZone();
  const navigate = useNavigate();
  const location = useLocation();
  const write = useModuleWrite("planning");
  if (entry.readOnly) return null;
  const task = "listId" in entry ? entry : null;
  const path = (task ? "/tasks/" : "/events/") + entry.id;
  const label = entry.completed ? "Reopen" : "Complete";
  const today = dayNow(zone);
  const identity = entry.title + " · " + displayWhen(entry, zone, language);
  const update = () => {
    try {
      const body = defer(entry, today, zone);
      if (body)
        write.mutate(
          { method: "PUT", path, body },
          { onSuccess: () => toast.success(t("Saved")) },
        );
    } catch {
      toast.error(t("Invalid or ambiguous time."));
    }
  };
  const disabled = write.isPending;
  const { etag } = entry;
  return (
    <>
      <ActionButton
        className="!w-auto"
        disabled={disabled}
        title={t(label)}
        aria-label={t(label) + " · " + entry.title}
        onClick={() =>
          write.mutate({
            method: "PATCH",
            path: path + "/completion",
            body: { etag, completed: !entry.completed },
          })
        }
      >
        {entry.completed ? <RotateCcw /> : <Check />}
        {detail && t(label)}
      </ActionButton>
      {task?.dueDate && task.nextDate && !task.completed && (
        <ConfirmAction
          title="Complete this day"
          confirmLabel="Complete"
          variant="primary"
          description={
            <span>
              {task.title} · {task.dueDate} → {task.nextDate}
            </span>
          }
          isPending={disabled}
          trigger={
            <ActionButton
              className="!w-auto"
              title={t("Complete this day")}
              aria-label={t("Complete this day")}
            >
              <CalendarCheck2 />
              {detail && t("Complete this day")}
            </ActionButton>
          }
          onConfirm={() =>
            write.mutateAsync({
              method: "POST",
              path: path + "/complete-day",
              body: {
                etag,
                dueDate: task.dueDate,
                nextDate: task.nextDate,
                listId: task.listId,
              },
            })
          }
        />
      )}
      <ActionButton asChild className="!w-auto">
        <Link
          to={"/app/planning" + path + "/edit"}
          state={{ from: location.pathname + location.search }}
          aria-label={t("Edit") + " · " + entry.title}
        >
          <Pencil />
          {t("Edit")}
        </Link>
      </ActionButton>
      {!entry.completed &&
        !(task && !task.dueDate && task.deadline && task.deadline > today) && (
          <ActionButton
            className="!w-auto"
            title={t("Defer one day")}
            aria-label={t("Defer one day")}
            onClick={update}
            disabled={disabled}
          >
            <ClockArrowUp />
            {detail && t("Defer one day")}
          </ActionButton>
        )}
      {task && (
        <CreateDialog
          kind="events"
          label="Block time"
          seed={{ title: task.title }}
          small
        />
      )}
      <ConfirmAction
        title="Delete"
        description={
          <span className="break-all">
            {identity}
            {entry.seriesId ? " · " + t("One occurrence") : ""}
          </span>
        }
        confirmLabel="Delete"
        isPending={disabled}
        trigger={
          <ActionButton
            tone="danger"
            aria-label={t("Delete") + " · " + entry.title}
            title={t("Delete")}
          >
            <Trash2 />
            {detail && t("Delete")}
          </ActionButton>
        }
        onConfirm={async () => {
          await write.mutateAsync({ method: "DELETE", path, query: { etag } });
          if (detail)
            navigate(task ? "/app/planning/tasks" : "/app/planning/events", {
              replace: true,
            });
        }}
      />
    </>
  );
}

export function Row({
  entry,
  selected,
  toggle,
  conflict,
  compact = false,
}: {
  entry: Entry;
  selected?: boolean;
  toggle?: () => void;
  conflict?: boolean;
  compact?: boolean;
}) {
  const { t, language } = usePortalI18n();
  const zone = usePortalTimeZone();
  const location = useLocation();
  const task = "listId" in entry;
  const date = displayWhen(entry, zone, language);
  return (
    <div className="flex min-w-0 flex-wrap items-center justify-between gap-3 py-3">
      <div className="flex min-w-0 flex-1 basis-48 items-center gap-3">
        {toggle && (
          <Checkbox
            aria-label={t("Select row") + " · " + entry.title}
            checked={!!selected}
            onCheckedChange={toggle}
          />
        )}
        {!task && entry.colorId && <EventColour id={entry.colorId} />}
        <div className="min-w-0 space-y-1">
          <Link
            className="font-medium text-foreground hover:text-primary hover:underline [overflow-wrap:anywhere]"
            to={"/app/planning/" + (task ? "tasks/" : "events/") + entry.id}
            state={{ from: location.pathname + location.search }}
          >
            {entry.title}
          </Link>
          <div className="flex flex-wrap items-center gap-2 text-xs text-muted-foreground [overflow-wrap:anywhere]">
            {task ? (
              <>
                {entry.dueDate && (
                  <span>
                    {t("Scheduled date")} · {entry.dueDate}
                  </span>
                )}
                {entry.deadline && (
                  <span>
                    {t("Deadline")} · {entry.deadline}
                  </span>
                )}
                {!date && t("Not scheduled")}
              </>
            ) : (
              <>
                <span>{date}</span>
                {entry.location && <span>{entry.location}</span>}
              </>
            )}
            {entry.seriesId && (
              <Badge appearance="outline">{t("Series")}</Badge>
            )}
            {entry.completed && (
              <Badge variant="success" appearance="outline">
                {t("Completed")}
              </Badge>
            )}
            {conflict && (
              <Badge variant="warning" appearance="outline">
                {t("Conflict")}
              </Badge>
            )}
          </div>
        </div>
      </div>
      {!compact && (
        <div className="flex min-w-0 flex-wrap gap-1">
          <EntryActions entry={entry} />
        </div>
      )}
    </div>
  );
}
