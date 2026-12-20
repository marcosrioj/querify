namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskCreateRequestDto(
    string ListId,
    string Title,
    string Description,
    DateOnly? DueDate,
    bool Completed,
    string? ParentId = null,
    DateOnly? Deadline = null,
    string Recurrence = "none",
    int? RecurrenceInterval = null,
    int? RecurrenceCount = null,
    DateOnly? RecurrenceUntil = null,
    string[]? RecurrenceDays = null
);
