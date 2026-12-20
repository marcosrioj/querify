using MediatR;
using Querify.Models.QnA.Dtos.Answer;

namespace Querify.QnA.Portal.Business.Answer.Commands.UpdateAnswerText;

public sealed record UpdateAnswerTextCommand(Guid Id, AnswerTextUpdateRequestDto Dto) : IRequest<Guid>;
