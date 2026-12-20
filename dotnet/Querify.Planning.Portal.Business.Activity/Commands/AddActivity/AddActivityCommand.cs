using MediatR;

namespace Querify.Planning.Portal.Business.Activity.Commands.AddActivity;

internal sealed record AddActivityCommand(Guid? RecordId, string Kind, string Title, string Source, string Action, string Details, Guid? ParentId, string Status) : IRequest<Guid>;
