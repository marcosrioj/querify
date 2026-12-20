using System.Text.Json;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Domain.Entities;

namespace Querify.Planning.Portal.Business.Calendar;

internal static class EventView
{
    public static IQueryable<CalendarEventDto> Select(IQueryable<PlanningRecord> records) =>
        records.Select(r => new CalendarEventDto(r.Id.ToString(), r.Revision.ToString(), r.Title, r.Description,
            r.DueDate, r.EndDate, r.StartUtc, r.EndUtc, r.SeriesId != null, false, r.Location, r.Zone,
            r.Visibility, r.Transparency, r.ColorId, r.ReminderMode, Reminders(r.RemindersJson),
            r.SeriesId.HasValue ? r.SeriesId.Value.ToString() : null, null, null, 0, r.CompletedUtc != null, r.Recurrence));

    private static CalendarReminderDto[] Reminders(string json) =>
        JsonSerializer.Deserialize<CalendarReminderDto[]>(json) ?? [];

    internal static DateTime StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        while (zone.IsInvalidTime(start)) start = start.AddMinutes(1);
        return TimeZoneInfo.ConvertTimeToUtc(start, zone);
    }
}
