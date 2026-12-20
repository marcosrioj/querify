namespace Querify.Models.QnA.Dtos.Question;

public sealed record GuidanceCreateRequestDto(Guid SpaceId, string Question, string? Answer, string[] Tags);
