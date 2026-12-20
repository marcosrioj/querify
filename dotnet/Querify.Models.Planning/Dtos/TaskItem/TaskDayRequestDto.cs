using System.Text.Json.Serialization;

namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskDayRequestDto(
    string Etag,
    string ListId,
    [property: JsonRequired] DateOnly DueDate,
    [property: JsonRequired] DateOnly NextDate
);
