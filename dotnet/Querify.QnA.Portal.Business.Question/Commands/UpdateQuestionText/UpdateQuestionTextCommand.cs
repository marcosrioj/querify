using MediatR;
using Querify.Models.QnA.Dtos.Question;

namespace Querify.QnA.Portal.Business.Question.Commands.UpdateQuestionText;

public sealed record UpdateQuestionTextCommand(Guid Id, QuestionTextUpdateRequestDto Dto) : IRequest<Guid>;
