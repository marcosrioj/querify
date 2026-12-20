using MediatR;
using Querify.Models.QnA.Dtos.Question;

namespace Querify.QnA.Portal.Business.Question.Queries.GetGuidance;

public sealed record GetGuidanceQuery(Guid? Id = null, string? Search = null, string? Tag = null,
    bool Unanswered = false, int Offset = 0, int Limit = 10, Guid? SpaceId = null) : IRequest<GuidancePageDto>;
