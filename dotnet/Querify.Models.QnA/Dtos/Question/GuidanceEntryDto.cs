using Querify.Models.QnA.Enums;

namespace Querify.Models.QnA.Dtos.Question;

public sealed record GuidanceEntryDto(Guid Id, Guid SpaceId, string Question, string? Answer,
    string[] Tags, string Version, DateTime? UpdatedUtc, string Source, QuestionStatus Status,
    VisibilityScope Visibility, int AnswerCount);
