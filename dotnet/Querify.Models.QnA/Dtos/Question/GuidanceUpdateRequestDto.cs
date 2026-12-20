namespace Querify.Models.QnA.Dtos.Question;

public sealed record GuidanceUpdateRequestDto(string Version, string Question, string? Answer, string[] Tags);
