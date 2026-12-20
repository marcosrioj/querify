namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskUpdateRequestDto(
    string Etag,
    string ListId,
    string Title,
    string Description,
    DateOnly? DueDate,
    bool Completed,
    DateOnly? Deadline = null,
    bool ClearDeadline = false
);
