using MediatR;
using Querify.Models.QnA.Dtos.Question;

namespace Querify.QnA.Portal.Business.Question.Commands.CreateGuidance;

public sealed record CreateGuidanceCommand(GuidanceCreateRequestDto Entry) : IRequest<Guid>;
