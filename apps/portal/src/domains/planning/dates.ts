import { Temporal } from "@js-temporal/polyfill";
import type { Appointment, Entry, EditorDraft, Kind, Task } from "./types";

export const dayNow = (zone: string) =>
  Temporal.Now.plainDateISO(zone).toString();
export const shift = (day: string, days: number) =>
  Temporal.PlainDate.from(day).add({ days }).toString();
export const monday = (day: string) =>
  shift(day, 1 - Temporal.PlainDate.from(day).dayOfWeek);
export const inZone = (iso: string, zone: string) =>
  Temporal.Instant.from(iso).toZonedDateTimeISO(zone);
export const dayOf = (iso: string, zone: string) =>
  inZone(iso, zone).toPlainDate().toString();
export const asInstant = (value: string, zone: string) =>
  Temporal.PlainDateTime.from(value)
    .toZonedDateTime(zone, { disambiguation: "reject" })
    .toInstant()
    .toString();
export const taskDate = (task: Task) =>
  [task.dueDate, task.deadline]
    .filter((x): x is string => Boolean(x))
    .sort()[0];
export function eventDays(item: Appointment, zone: string) {
  return item.startUtc && item.endUtc
    ? [
        dayOf(item.startUtc, zone),
        inZone(item.endUtc, zone)
          .subtract({ nanoseconds: 1 })
          .toPlainDate()
          .toString(),
      ]
    : [item.dueDate!, item.endDate ? shift(item.endDate, -1) : item.dueDate!];
}
export function covers(item: Appointment, day: string, zone: string) {
  const [from, until] = eventDays(item, zone);
  return day >= from && day <= until;
}

export function conflicts(events: Appointment[]) {
  const busy = events
    .filter(
      (event) =>
        event.startUtc && event.endUtc && event.transparency !== "transparent",
    )
    .sort((a, b) => Date.parse(a.startUtc!) - Date.parse(b.startUtc!));
  const ids = new Set<string>();
  let last: Appointment | undefined;
  for (const event of busy) {
    if (last && Date.parse(last.endUtc!) > Date.parse(event.startUtc!)) {
      ids.add(last.id);
      ids.add(event.id);
    }
    if (!last || Date.parse(event.endUtc!) > Date.parse(last.endUtc!))
      last = event;
  }
  return ids;
}

export function displayWhen(entry: Entry, zone: string, language: string) {
  const date = (day: string) =>
    Temporal.PlainDate.from(day).toLocaleString(language, {
      dateStyle: "medium",
    });
  if ("listId" in entry) return taskDate(entry) ? date(taskDate(entry)) : "";
  if (entry.startUtc && entry.endUtc) {
    const formatter = new Intl.DateTimeFormat(language, {
      timeZone: zone,
      dateStyle: "medium",
      timeStyle: "short",
    });
    return formatter.formatRange(
      new Date(entry.startUtc),
      new Date(entry.endUtc),
    );
  }
  return entry.dueDate
    ? date(entry.dueDate) +
        (entry.endDate && shift(entry.endDate, -1) !== entry.dueDate
          ? " – " + date(shift(entry.endDate, -1))
          : "")
    : "";
}

export function newDraft(
  day: string,
  zone: string,
  entry?: Entry,
): EditorDraft {
  const task = entry && "listId" in entry ? entry : undefined;
  const event = entry && !("listId" in entry) ? entry : undefined;
  const eventZone = event?.zone || zone;
  const local = (value: string | null | undefined, fallback: string) =>
    value
      ? inZone(value, eventZone)
          .toPlainDateTime()
          .toString({ smallestUnit: "minute" })
      : (event?.dueDate ?? day) + "T" + fallback;
  return {
    title: entry?.title ?? "",
    description: entry?.description ?? "",
    completed: entry?.completed ?? false,
    dueDate: entry
      ? (entry.dueDate ??
        (event?.startUtc ? dayOf(event.startUtc, eventZone) : ""))
      : day,
    deadline: task?.deadline ?? "",
    parentId: task?.parentId ?? "",
    listId: task?.listId ?? "inbox",
    allDay: !!event?.dueDate,
    endDate: event?.endDate
      ? shift(event.endDate, -1)
      : (event?.dueDate ??
        (event?.endUtc ? eventDays(event, eventZone)[1] : day)),
    start: local(event?.startUtc, "09:00"),
    end: local(event?.endUtc, "10:00"),
    zone: eventZone,
    location: event?.location ?? "",
    visibility: event?.visibility ?? "default",
    transparency: event?.transparency ?? "opaque",
    colorId: event?.colorId ?? "",
    reminderMode: event?.reminderMode ?? "default",
    reminders: event?.reminders ?? [],
    recurrence: "none",
    recurrenceInterval: 1,
    recurrenceUntil: "",
    recurrenceDays: [],
  };
}

export function writeBody(kind: Kind, d: EditorDraft, entry?: Entry) {
  const base = {
    title: d.title.trim(),
    description: d.description,
    etag: entry?.etag,
    ...(!entry && d.recurrence !== "none"
      ? {
          recurrence: d.recurrence,
          recurrenceInterval: d.recurrenceInterval,
          recurrenceCount: d.recurrenceCount,
          recurrenceUntil: d.recurrenceUntil || null,
          recurrenceDays:
            d.recurrence === "weekly" ? d.recurrenceDays : undefined,
        }
      : {}),
  };
  if (kind === "tasks")
    return {
      ...base,
      listId: d.listId,
      parentId: d.parentId || null,
      dueDate: d.dueDate || null,
      deadline: d.deadline || null,
      clearDeadline: !!entry && !d.deadline,
      completed: d.completed,
    };
  const range = d.allDay
    ? { dueDate: d.dueDate, endDate: shift(d.endDate || d.dueDate, 1) }
    : {
        startUtc: asInstant(d.start, d.zone),
        endUtc: asInstant(d.end, d.zone),
      };
  return {
    ...base,
    ...range,
    zone: d.zone,
    location: d.location,
    visibility: d.visibility,
    transparency: d.transparency,
    colorId: d.colorId || null,
    reminderMode: d.reminderMode,
    reminders: d.reminderMode === "custom" ? d.reminders : [],
  };
}

export function defer(entry: Entry, today: string, zone: string) {
  const d = newDraft(today, zone, entry);
  if ("listId" in entry) {
    if (!entry.dueDate && entry.deadline && entry.deadline > today) return null;
    d.dueDate = shift(
      entry.dueDate && entry.dueDate > today ? entry.dueDate : today,
      1,
    );
    return writeBody("tasks", d, entry);
  }
  if (d.allDay) {
    d.dueDate = shift(d.dueDate, 1);
    d.endDate = shift(d.endDate, 1);
  } else {
    const next = (value: string) =>
      Temporal.PlainDateTime.from(value).add({ days: 1 }).toString();
    d.start = next(d.start);
    d.end = next(d.end);
  }
  return writeBody("events", d, entry);
}

export function isUpcomingEvent(
  event: Appointment,
  today: string,
  now: number,
) {
  return (
    !event.completed &&
    (event.endUtc
      ? Date.parse(event.endUtc) > now
      : event.endDate
        ? event.endDate > today
        : (event.dueDate ?? "") >= today)
  );
}
