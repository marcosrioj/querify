import { Temporal } from "@js-temporal/polyfill";
import type { Appointment } from "./types";

export function startOfDay(day: string, zone: string) {
  return Temporal.PlainDate.from(day).toZonedDateTime(zone).epochMilliseconds;
}

export function upcomingReminders(
  events: Appointment[],
  zone: string,
  since: number,
) {
  const schedule = new Map<
    string,
    { key: string; at: number; event: Appointment }
  >();
  for (const event of events) {
    if (event.completed || event.reminderMode !== "custom") continue;
    const start = event.startUtc
      ? Date.parse(event.startUtc)
      : event.dueDate && startOfDay(event.dueDate, event.zone || zone);
    if (typeof start !== "number" || !Number.isFinite(start)) continue;
    for (const reminder of event.reminders) {
      if (reminder.method !== "popup") continue;
      const at = start - reminder.minutes * 60_000;
      if (at < since) continue;
      const key = event.id + ":" + at;
      schedule.set(key, { key, at, event });
    }
  }
  return [...schedule.values()].sort((a, b) => a.at - b.at);
}
