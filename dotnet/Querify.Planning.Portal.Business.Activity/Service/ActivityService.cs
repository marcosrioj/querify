using MediatR;
using Querify.Models.Planning.Dtos.Activity;
using Querify.Planning.Portal.Business.Activity.Abstractions;
using Querify.Planning.Portal.Business.Activity.Queries.ListActivity;
using Querify.Planning.Portal.Business.Activity.Commands.AddActivity;
using Querify.Planning.Portal.Business.Activity.Commands.AddNote;

namespace Querify.Planning.Portal.Business.Activity.Service;

internal sealed class ActivityService(ISender sender) : IActivityService
{
    public Task<ActivityPageDto> GetAll(ActivityGetAllRequestDto dto, CancellationToken token) =>
        sender.Send(new ListActivityQuery(dto), token);

    public Task<Guid> Add(Guid? recordId, string kind, string title, string source, string action, string details,
        CancellationToken token, Guid? parentId = null, string status = "success") =>
        sender.Send(new AddActivityCommand(recordId, kind, title, source, action, details, parentId, status), token);

    public Task<Guid> AddNote(Guid id, string details, CancellationToken token) =>
        sender.Send(new AddNoteCommand(id, details), token);
}
