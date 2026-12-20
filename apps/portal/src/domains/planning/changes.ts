const fields = {
  Title: "Title",
  Description: "Details",
  ScheduleJson: "Series",
  OccurrenceDate: "Scheduled date",
  Recurrence: "Repeat",
  DueDate: "Scheduled date",
  CompletedUtc: "Completed",
  ListId: "List",
  ParentId: "Parent task",
  Deadline: "Deadline",
  AgendaDate: "Agenda",
  EndDate: "End",
  StartUtc: "Start",
  EndUtc: "End",
  Zone: "Time zone",
  Location: "Location",
  Visibility: "Visibility",
  Transparency: "Availability",
  ColorId: "Color",
  ReminderMode: "Reminders",
  RemindersJson: "Reminders",
} as const;

const boundary = new RegExp("^(" + Object.keys(fields).join("|") + "): ", "gm");

export function parseChanges(details: string) {
  const matches = [...details.matchAll(boundary)];
  const changes: { label: string; before: string; after: string }[] = [];
  const notes = [details.slice(0, matches[0]?.index)];
  for (const [i, match] of matches.entries()) {
    const text = details
      .slice(match.index, matches[i + 1]?.index)
      .replace(/\n$/, "");
    const value = text.slice(match[0].length);
    const split = value.indexOf(" → ");
    if (split < 0) {
      notes.push(text);
      continue;
    }
    changes.push({
      label: fields[match[1] as keyof typeof fields],
      before: value.slice(0, split),
      after: value.slice(split + 3),
    });
  }
  return { notes: notes.join("\n").trim(), changes };
}
