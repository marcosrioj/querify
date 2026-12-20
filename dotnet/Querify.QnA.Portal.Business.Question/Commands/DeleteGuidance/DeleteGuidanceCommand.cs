using MediatR;

namespace Querify.QnA.Portal.Business.Question.Commands.DeleteGuidance;

public sealed record DeleteGuidanceCommand(Guid Id, string Version) : IRequest<bool>;
