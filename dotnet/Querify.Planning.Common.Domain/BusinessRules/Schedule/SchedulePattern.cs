using System.Text.Json;
using Querify.Planning.Common.Domain.BusinessRules.TaskItem;
using Querify.Planning.Common.Domain.Entities;

namespace Querify.Planning.Common.Domain.BusinessRules.Schedule;

// Keep the original schedule immutable even when the user edits or removes the first occurrence.
public sealed record SchedulePattern(PlanningRecord Original, int? Interval, int? Count, DateOnly? Until, string[]? Days)
{
    public static string Encode(PlanningRecord original, int? interval, int? count, DateOnly? until, string[]? days) =>
        JsonSerializer.Serialize(new SchedulePattern(original, interval, count, until, days));

    public IEnumerable<DateOnly> Dates(DateOnly from, DateOnly to)
    {
        var first = Original.OccurrenceDate!.Value;
        // Include meetings already in progress and dates across the international date line.
        var overlap = Original.Kind == "task" ? 0 :
            (Original.EndDate?.DayNumber - Original.DueDate?.DayNumber - 1) ??
            (Original.EndUtc - Original.StartUtc)?.Days + 2 ?? 0;
        from = from.AddDays(-Math.Clamp(overlap, 0, Math.Min(366, from.DayNumber)));
        if (Original.StartUtc != null) to = to.AddDays(Math.Min(2, DateOnly.MaxValue.DayNumber - to.DayNumber));
        var offsets = ScheduleRules.Offsets(first, Original.Recurrence, Interval, Count, Until, Days, from);
        foreach (var offset in offsets)
        {
            var day = first.AddDays(offset);
            if (day >= to && Original.Kind != "task") yield break;
            if (Original.Deadline?.DayNumber + offset > DateOnly.MaxValue.DayNumber ||
                Original.EndDate?.DayNumber + offset > DateOnly.MaxValue.DayNumber ||
                Original.EndUtc?.Ticks / TimeSpan.TicksPerDay + offset >= DateOnly.MaxValue.DayNumber)
                yield break;
            yield return day;
            // Keep the next scheduled task available to verify a single day's completion.
            if (day >= to) yield break;
        }
    }

    public PlanningRecord AtDate(DateOnly day)
    {
        var offset = day.DayNumber - Original.OccurrenceDate!.Value.DayNumber;
        var zone = ScheduleRules.Zone(Original.Zone);
        var start = Original.StartUtc is DateTime utc ? ScheduleRules.Shift(utc, offset, zone) : (DateTime?)null;
        var due = Original.DueDate?.AddDays(offset);
        var deadline = Original.Deadline?.AddDays(offset);
        return new PlanningRecord
        {
            Id = Guid.CreateVersion7(), Revision = Guid.NewGuid(), TenantId = Original.TenantId, UserId = Original.UserId,
            Title = Original.Title, Description = Original.Description, Kind = Original.Kind,
            SeriesId = Original.SeriesId, OccurrenceDate = day, Recurrence = Original.Recurrence,
            ParentId = Original.ParentId, ListId = Original.ListId, Deadline = deadline, DueDate = due,
            AgendaDate = Original.Kind == "task" ? TaskRules.AgendaDate(due, deadline) : day,
            StartUtc = start, EndUtc = start + (Original.EndUtc - Original.StartUtc),
            EndDate = Original.EndDate?.AddDays(offset), Zone = zone.Id, Location = Original.Location,
            Visibility = Original.Visibility, Transparency = Original.Transparency, ColorId = Original.ColorId,
            ReminderMode = Original.ReminderMode, RemindersJson = Original.RemindersJson
        };
    }
}
