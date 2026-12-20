namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskItemDto(
    string Id,
    string Etag,
    string ListId,
    string Title,
    string Description,
    DateOnly? DueDate,
    bool Completed,
    bool ReadOnly,
    string? ParentId,
    DateOnly? Deadline,
    string? WebLink,
    DateTimeOffset? UpdatedUtc,
    DateTimeOffset? CompletedUtc,
    TaskLinkDto[] Links,
    string? SeriesId,
    string Recurrence,
    DateOnly? NextDate
);
