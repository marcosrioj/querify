using MediatR;
using Querify.Models.Planning.Dtos.Calendar;

namespace Querify.Planning.Portal.Business.Calendar.Queries.GetEvent;

internal sealed record GetEventQuery(Guid Id) : IRequest<CalendarEventDto>;
