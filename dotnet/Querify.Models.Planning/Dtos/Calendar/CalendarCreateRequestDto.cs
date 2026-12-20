namespace Querify.Models.Planning.Dtos.Calendar;

public sealed record CalendarCreateRequestDto(
    string Title,
    string Description,
    string Zone,
    DateOnly? DueDate = null,
    DateOnly? EndDate = null,
    DateTimeOffset? StartUtc = null,
    DateTimeOffset? EndUtc = null,
    string Recurrence = "none",
    string? Location = null,
    string? Visibility = null,
    string? Transparency = null,
    string? ColorId = null,
    string? ReminderMode = null,
    CalendarReminderDto[]? Reminders = null,
    int? RecurrenceInterval = null,
    int? RecurrenceCount = null,
    DateOnly? RecurrenceUntil = null,
    string[]? RecurrenceDays = null
);
