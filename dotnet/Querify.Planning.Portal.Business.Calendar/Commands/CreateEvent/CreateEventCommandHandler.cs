using System.Text.Json;
using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.Calendar.Commands.CreateEvent;

internal sealed class CreateEventCommandHandler(PlanningDbContext db, IEventReminderQueue reminders) : IRequestHandler<CreateEventCommand, Guid>
{
    public async Task<Guid> Handle(CreateEventCommand request, CancellationToken token)
    {
        var dto = request.Dto;
        var zone = ScheduleRules.Zone(dto.Zone);
        var first = CalendarRules.StartDate(dto, zone);
        if (await RecordJournal.Existing(db, request.ExternalId, token) is Guid previous) return previous;
        var offsets = ScheduleRules.Offsets(first, dto.Recurrence, dto.RecurrenceInterval, dto.RecurrenceCount,
            dto.RecurrenceUntil, dto.RecurrenceDays);
        Guid? series = dto.Recurrence == "none" ? null : Guid.CreateVersion7();
        var rows = offsets.Take(2).Select(days => NewEvent(dto, zone, series, days, request.ExternalId)).ToArray();
        if (series.HasValue)
        {
            foreach (var row in rows) row.OccurrenceDate = row.AgendaDate;
            rows[0].ScheduleJson = SchedulePattern.Encode(rows[0], dto.RecurrenceInterval,
                dto.RecurrenceCount, dto.RecurrenceUntil, dto.RecurrenceDays);
        }
        db.Records.AddRange(rows);
        await reminders.Save(db, () => RecordJournal.Save(db, rows[0], request.Source, "create", request.Details, token), token);
        return rows[0].Id;
    }

    private PlanningRecord NewEvent(CalendarCreateRequestDto dto, TimeZoneInfo zone, Guid? series, int days, string? externalId)
    {
        var start = dto.StartUtc is { } instant ? ScheduleRules.Shift(instant.UtcDateTime, days, zone) : (DateTime?)null;
        var endDate = dto.EndDate ?? dto.DueDate?.AddDays(1);
        if (endDate?.DayNumber + days > DateOnly.MaxValue.DayNumber)
            throw new ApiErrorException("Check the repeat settings.", 422);
        return new PlanningRecord
        {
            Id = Guid.CreateVersion7(), TenantId = db.TenantId, UserId = db.UserId, Kind = "event",
            Revision = Guid.NewGuid(), Title = dto.Title.Trim(), Description = dto.Description,
            SeriesId = series, Recurrence = dto.Recurrence, ExternalId = days == 0 ? externalId : null,
            StartUtc = start, EndUtc = start + (dto.EndUtc - dto.StartUtc), Zone = zone.Id,
            DueDate = dto.DueDate?.AddDays(days), EndDate = endDate?.AddDays(days),
            AgendaDate = CalendarRules.StartDate(dto, zone).AddDays(days), Location = dto.Location ?? "",
            Visibility = dto.Visibility ?? "default", Transparency = dto.Transparency ?? "opaque",
            ColorId = dto.ColorId == "default" ? null : dto.ColorId, ReminderMode = dto.ReminderMode ?? "default",
            RemindersJson = JsonSerializer.Serialize(dto.Reminders ?? [])
        };
    }
}
