namespace Querify.Models.Planning.Dtos.Activity;

public sealed record ActivityDto(
    Guid Id, Guid? RecordId, string Kind, string Title, string Source, string Action, string Details,
    DateTime CreatedUtc, Guid UserId, Guid? ParentId, string Status);
