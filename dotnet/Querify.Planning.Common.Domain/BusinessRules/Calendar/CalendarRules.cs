using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;

namespace Querify.Planning.Common.Domain.BusinessRules.Calendar;

public static class CalendarRules
{
    public static DateOnly StartDate(CalendarCreateRequestDto dto, TimeZoneInfo zone)
    {
        ScheduleRules.ValidateText(dto.Title, dto.Description);
        if (dto.Location?.Length > 1024 ||
            dto.Visibility is not (null or "default" or "public" or "private" or "confidential") ||
            dto.Transparency is not (null or "opaque" or "transparent") ||
            dto.ColorId is not (null or "default" or "1" or "2" or "3" or "4" or "5" or "6" or "7" or "8" or "9" or "10" or "11") ||
            dto.ReminderMode is not (null or "default" or "none" or "custom") ||
            dto.ReminderMode != "custom" && dto.Reminders?.Length > 0 ||
            dto.ReminderMode == "custom" && (dto.Reminders is not { Length: >= 1 and <= 5 } ||
                dto.Reminders.Any(r => r is not { Method: "email" or "popup", Minutes: >= 0 and <= 40320 })))
            throw new ApiErrorException("Check the event settings and reminders.", 422);

        if (dto.DueDate is DateOnly date && date < DateOnly.MaxValue && (dto.EndDate == null || dto.EndDate > date)
            && dto.StartUtc == null && dto.EndUtc == null) return date;
        if (dto.StartUtc is DateTimeOffset start && dto.EndUtc > start && dto.DueDate == null && dto.EndDate == null)
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, zone).Date);
        throw new ApiErrorException("The event must end after it starts.", 422);
    }
}
