using MediatR;

namespace Querify.Planning.Portal.Business.Activity.Commands.AddNote;

internal sealed record AddNoteCommand(Guid Id, string Details) : IRequest<Guid>;
