using MediatR;
using Querify.Models.Planning.Dtos.Calendar;

namespace Querify.Planning.Portal.Business.Calendar.Commands.CreateEvent;

internal sealed record CreateEventCommand(CalendarCreateRequestDto Dto, string Source, string? Details, string? ExternalId) : IRequest<Guid>;
