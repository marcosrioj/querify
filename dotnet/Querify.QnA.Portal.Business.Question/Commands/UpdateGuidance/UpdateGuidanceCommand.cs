using MediatR;
using Querify.Models.QnA.Dtos.Question;

namespace Querify.QnA.Portal.Business.Question.Commands.UpdateGuidance;

public sealed record UpdateGuidanceCommand(Guid Id, GuidanceUpdateRequestDto Entry) : IRequest<bool>;
