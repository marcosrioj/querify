using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;

namespace Querify.Planning.Portal.Business.Calendar.Queries.ListEvent;

internal sealed class ListEventQueryHandler(PlanningDbContext db, ScheduleWindow window) : IRequestHandler<ListEventQuery, CalendarPageDto>
{
    public async Task<CalendarPageDto> Handle(ListEventQuery request, CancellationToken token)
    {
        var dto = request.Dto;
        var offset = ScheduleRules.Offset(dto.Offset, dto.Page, dto.PageSize);
        var zone = ScheduleRules.Zone(dto.Zone);
        var from = dto.From ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone));
        if (dto.Days is < 1 or > 366 || from.DayNumber + dto.Days > DateOnly.MaxValue.DayNumber)
            throw new ApiErrorException("Check the calendar date range.", 422);
        var to = from.AddDays(dto.Days);
        var start = EventView.StartOfDay(from, zone);
        var end = EventView.StartOfDay(to, zone);
        await window.Ensure("event", from, to, token, dto.SeriesId, dto.WithReminders);
        var query = db.Records.AsNoTracking().Where(r => r.Kind == "event" &&
            ((r.StartUtc < end && r.EndUtc > start) || (r.DueDate < to && r.EndDate > from)));
        if (dto.WithReminders)
            query = query.Where(r => r.CompletedUtc == null && r.ReminderMode == "custom" && r.RemindersJson != "[]");
        if (dto.SeriesId is Guid id) query = query.Where(r => r.SeriesId == id);
        if (!string.IsNullOrWhiteSpace(dto.Search))
        {
            var search = dto.Search.Trim().ToLowerInvariant();
            query = query.Where(r => r.Title.ToLower().Contains(search) ||
                r.Description.ToLower().Contains(search) || r.Location.ToLower().Contains(search));
        }
        var total = await query.CountAsync(token);
        var records = query.OrderBy(r => r.AgendaDate).ThenBy(r => r.StartUtc != null).ThenBy(r => r.StartUtc)
            .ThenBy(r => r.Id).Skip(offset).Take(dto.PageSize);
        return new CalendarPageDto(await EventView.Select(records).ToArrayAsync(token), total);
    }
}
