import test from "node:test";
import assert from "node:assert/strict";
import {
  asInstant,
  conflicts,
  covers,
  dayOf,
  defer,
  eventDays,
  isUpcomingEvent,
  monday,
  newDraft,
  shift,
  taskDate,
  writeBody,
} from "../src/domains/planning/dates";
import {
  startOfDay,
  upcomingReminders,
} from "../src/domains/planning/reminder-times";
import { parseChanges } from "../src/domains/planning/changes";
import type { Appointment, Task } from "../src/domains/planning/types";

const day = "2026-03-07";
const zone = "America/New_York";
const task: Task = {
  id: "task",
  listId: "inbox",
  etag: "revision",
  title: "Review",
  description: "",
  completed: false,
  dueDate: "2026-03-01",
  deadline: "2026-03-04",
  updatedUtc: "2026-02-12T00:00:00Z",
};
const event: Appointment = {
  id: "event",
  etag: "revision",
  title: "Lunch",
  description: "",
  completed: false,
  dueDate: null,
  endDate: null,
  startUtc: "2026-03-07T17:00:00Z",
  endUtc: "2026-03-07T18:00:00Z",
  zone,
  visibility: "default",
  transparency: "opaque",
  reminderMode: "default",
  reminders: [],
};

test("Task grouping uses the earlier date and deferral preserves a separate deadline", () => {
  assert.equal(taskDate(task), task.dueDate);
  assert.equal(taskDate({ ...task, dueDate: null }), task.deadline);
  assert.equal(taskDate({ ...task, dueDate: day }), task.deadline);
  assert.equal(defer(task, day, zone)?.dueDate, "2026-03-08");
  assert.equal(
    defer({ ...task, dueDate: null, deadline: "2026-04-01" }, day, zone),
    null,
  );
  assert.equal(
    defer({ ...task, dueDate: "2026-04-01" }, day, zone)?.dueDate,
    "2026-04-02",
  );
  const edited = writeBody(
    "tasks",
    { ...newDraft(day, zone, task), deadline: "" },
    task,
  );
  assert.equal("clearDeadline" in edited && edited.clearDeadline, true);
  assert.equal(edited.etag, task.etag);
});

test("Date boundaries follow the selected time zone. Weeks start on Monday", () => {
  assert.equal(dayOf("2026-03-08T01:00:00Z", zone), day);
  assert.equal(monday(day), "2026-03-02");
  assert.equal(shift("2027-01-01", -1), "2026-12-31");
  assert.throws(() => asInstant("2026-03-08T02:15", zone));
  assert.throws(() => asInstant("2026-11-01T01:15", zone));
  const moved = defer(event, day, "UTC");
  assert.equal(
    moved && "startUtc" in moved && moved.startUtc,
    "2026-03-08T16:00:00Z",
  );
});

test("All-day API end dates are exclusive and the editor displays the last included day", () => {
  const allDay = {
    ...event,
    dueDate: day,
    endDate: "2026-03-09",
    startUtc: null,
    endUtc: null,
  };
  const draft = newDraft(day, zone, allDay);
  assert.equal(draft.endDate, "2026-03-08");
  assert.deepEqual(eventDays(allDay, zone), [day, draft.endDate]);
  assert.equal(covers(allDay, draft.endDate, zone), true);
  assert.equal(covers(allDay, allDay.endDate, zone), false);
  assert.equal(isUpcomingEvent(allDay, allDay.endDate, Date.now()), false);
  const body = writeBody("events", draft, allDay);
  assert.equal("endDate" in body && body.endDate, allDay.endDate);
  assert.equal(
    isUpcomingEvent({ ...allDay, completed: true }, day, Date.now()),
    false,
  );
});

test("Busy overlaps are flagged before search. Adjacent and free events do not conflict", () => {
  const clash = { ...event, id: "second", startUtc: "2026-03-07T17:59:00Z" };
  const adjacent = {
    ...event,
    id: "third",
    startUtc: event.endUtc,
    endUtc: "2026-03-07T19:00:00Z",
  };
  const free = { ...event, id: "free", transparency: "transparent" };
  assert.deepEqual(
    conflicts([adjacent, clash, event, free]),
    new Set(["event", "second"]),
  );
});

test("Editing a single occurrence never submits creation rules", () => {
  const draft = {
    ...newDraft(day, zone, event),
    recurrence: "weekly",
    recurrenceCount: 3,
    recurrenceDays: ["SA"],
  };
  assert.equal(writeBody("events", draft).recurrence, "weekly");
  assert.equal("recurrence" in writeBody("events", draft, event), false);
});

test("An open session receives only explicit upcoming pop-ups, once for each time and event", () => {
  const start = Date.parse(event.startUtc!);
  const alarm = {
    ...event,
    reminderMode: "custom",
    reminders: [
      { method: "email", minutes: 2 },
      { method: "popup", minutes: 0 },
      { method: "popup", minutes: 15 },
      { method: "popup", minutes: 15 },
      { method: "popup", minutes: 60 },
    ],
  };
  const entries = [
    alarm,
    { ...alarm, id: "done", completed: true },
    { ...alarm, id: "none", reminderMode: "none" },
  ];
  assert.deepEqual(
    upcomingReminders(entries, zone, start - 900000).map(({ at }) => at),
    [start - 900000, start],
  );
  assert.deepEqual(upcomingReminders(entries, zone, start + 1), []);
});

test("All-day reminders use local midnight even when the next day is only 23 hours away", () => {
  const stamp = Date.parse("2026-03-08T05:00:00Z");
  const allDay = {
    ...event,
    startUtc: null,
    endUtc: null,
    dueDate: "2026-03-08",
    reminderMode: "custom",
    reminders: [{ method: "popup", minutes: 10 }],
  };
  assert.equal(startOfDay("2026-03-09", zone), stamp + 23 * 3600000);
  assert.equal(
    upcomingReminders([allDay], "UTC", stamp - 600000)[0].at,
    stamp - 600000,
  );
});

test("An activity comparison keeps notes, multiline fields and later arrows intact", () => {
  assert.deepEqual(
    parseChanges("A note\nDescription: A\nB → C → D\nTitle: E → F"),
    {
      notes: "A note",
      changes: [
        { label: "Details", before: "A\nB", after: "C → D" },
        { label: "Title", before: "E", after: "F" },
      ],
    },
  );
  assert.deepEqual(parseChanges("Unrelated: value → data"), {
    notes: "Unrelated: value → data",
    changes: [],
  });
});
