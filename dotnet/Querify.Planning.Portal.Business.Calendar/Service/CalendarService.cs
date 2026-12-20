using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Querify.Planning.Portal.Business.Calendar.Queries.ListEvent;
using Querify.Planning.Portal.Business.Calendar.Queries.GetEvent;
using Querify.Planning.Portal.Business.Calendar.Commands.CreateEvent;
using Querify.Planning.Portal.Business.Calendar.Commands.UpdateEvent;
using Querify.Planning.Portal.Business.Calendar.Commands.UpdateEventDescription;
using Querify.Planning.Portal.Business.Calendar.Commands.DeleteEvent;
using Querify.Planning.Portal.Business.Calendar.Commands.SetEventCompletion;

namespace Querify.Planning.Portal.Business.Calendar.Service;

internal sealed class CalendarService(ISender sender) : ICalendarService
{
    public Task<CalendarPageDto> GetAll(CalendarGetAllRequestDto dto, CancellationToken token) =>
        sender.Send(new ListEventQuery(dto), token);

    public Task<CalendarEventDto> GetById(Guid id, CancellationToken token) =>
        sender.Send(new GetEventQuery(id), token);

    public Task<Guid> Create(CalendarCreateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null, string? externalId = null) =>
        sender.Send(new CreateEventCommand(dto, source, details, externalId), token);

    public Task<Guid> Update(Guid id, CalendarUpdateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null) =>
        sender.Send(new UpdateEventCommand(id, dto, source, details), token);

    public Task<Guid> UpdateDescription(Guid id, DescriptionUpdateRequestDto dto, CancellationToken token) =>
        sender.Send(new UpdateEventDescriptionCommand(id, dto), token);

    public Task<bool> Delete(Guid id, string etag, CancellationToken token, string source = "portal", string? details = null) =>
        sender.Send(new DeleteEventCommand(id, etag, source, details), token);

    public Task<bool> SetCompletion(Guid id, string etag, bool completed, CancellationToken token,
        string source = "portal", string? details = null) =>
        sender.Send(new SetEventCompletionCommand(id, etag, completed, source, details), token);
}
