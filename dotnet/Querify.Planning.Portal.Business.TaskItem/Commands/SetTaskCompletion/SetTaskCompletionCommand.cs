using MediatR;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.SetTaskCompletion;

internal sealed record SetTaskCompletionCommand(Guid Id, string Etag, bool Completed, string Source, string? Details) : IRequest<bool>;
