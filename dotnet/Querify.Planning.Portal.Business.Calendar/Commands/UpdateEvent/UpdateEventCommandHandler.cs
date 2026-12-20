using System.Text.Json;
using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.Calendar.Commands.UpdateEvent;

internal sealed class UpdateEventCommandHandler(PlanningDbContext db, IEventReminderQueue reminders) : IRequestHandler<UpdateEventCommand, Guid>
{
    public async Task<Guid> Handle(UpdateEventCommand request, CancellationToken token)
    {
        var dto = request.Dto;
        var zone = ScheduleRules.Zone(dto.Zone);
        var record = await RecordJournal.ForChange(db, request.Id, "event", dto.Etag, token);
        if (dto.Recurrence != "none" && dto.Recurrence != record.Recurrence)
            throw new ApiErrorException("Edit one occurrence at a time.", 422);
        record.AgendaDate = CalendarRules.StartDate(new CalendarCreateRequestDto(dto.Title, dto.Description,
            dto.Zone, dto.DueDate, dto.EndDate, dto.StartUtc, dto.EndUtc, Location: dto.Location,
            Visibility: dto.Visibility, Transparency: dto.Transparency, ColorId: dto.ColorId,
            ReminderMode: dto.ReminderMode, Reminders: dto.Reminders), zone);
        record.Title = dto.Title.Trim();
        record.Description = dto.Description;
        record.Zone = zone.Id;
        record.DueDate = dto.DueDate;
        record.EndDate = dto.EndDate ?? dto.DueDate?.AddDays(1);
        record.StartUtc = dto.StartUtc?.UtcDateTime;
        record.EndUtc = dto.EndUtc?.UtcDateTime;
        record.Location = dto.Location ?? record.Location;
        record.Visibility = dto.Visibility ?? record.Visibility;
        record.Transparency = dto.Transparency ?? record.Transparency;
        record.ColorId = dto.ColorId == "default" ? null : dto.ColorId ?? record.ColorId;
        if (dto.ReminderMode != null)
        {
            record.ReminderMode = dto.ReminderMode;
            record.RemindersJson = JsonSerializer.Serialize(dto.Reminders ?? []);
        }
        await reminders.Save(db, () => RecordJournal.Save(db, record, request.Source, "update", request.Details, token), token);
        return record.Id;
    }
}
