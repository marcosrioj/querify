using MediatR;
using Querify.Models.Planning.Dtos.Calendar;

namespace Querify.Planning.Portal.Business.Calendar.Queries.ListEvent;

internal sealed record ListEventQuery(CalendarGetAllRequestDto Dto) : IRequest<CalendarPageDto>;
