using MediatR;

namespace Querify.Planning.Portal.Business.Calendar.Commands.DeleteEvent;

internal sealed record DeleteEventCommand(Guid Id, string Etag, string Source, string? Details) : IRequest<bool>;
