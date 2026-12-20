using MediatR;
using Querify.Models.Planning.Dtos.Calendar;

namespace Querify.Planning.Portal.Business.Calendar.Commands.UpdateEvent;

internal sealed record UpdateEventCommand(Guid Id, CalendarUpdateRequestDto Dto, string Source, string? Details) : IRequest<Guid>;
