using MediatR;

namespace Querify.Planning.Portal.Business.Calendar.Commands.SetEventCompletion;

internal sealed record SetEventCompletionCommand(Guid Id, string Etag, bool Completed, string Source, string? Details) : IRequest<bool>;
