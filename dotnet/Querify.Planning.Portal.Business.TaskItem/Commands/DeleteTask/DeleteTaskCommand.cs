using MediatR;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.DeleteTask;

internal sealed record DeleteTaskCommand(Guid Id, string Etag, string Source, string? Details) : IRequest<bool>;
