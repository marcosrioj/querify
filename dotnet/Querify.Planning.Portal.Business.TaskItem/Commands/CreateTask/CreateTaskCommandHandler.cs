using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Domain.BusinessRules.TaskItem;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.CreateTask;

internal sealed class CreateTaskCommandHandler(PlanningDbContext db) : IRequestHandler<CreateTaskCommand, Guid>
{
    public async Task<Guid> Handle(CreateTaskCommand request, CancellationToken token)
    {
        var dto = request.Dto;
        ScheduleRules.ValidateText(dto.Title, dto.Description);
        if (await RecordJournal.Existing(db, request.ExternalId, token) is Guid previous) return previous;
        var offsets = ScheduleRules.Offsets(dto.DueDate, dto.Recurrence, dto.RecurrenceInterval,
            dto.RecurrenceCount, dto.RecurrenceUntil, dto.RecurrenceDays);
        Guid? series = dto.Recurrence == "none" ? null : Guid.CreateVersion7();
        var rows = offsets.Take(2).Select(days => NewTask(dto, series, days, request.ExternalId)).ToArray();
        if (series.HasValue)
        {
            foreach (var row in rows) row.OccurrenceDate = row.DueDate;
            rows[0].ScheduleJson = SchedulePattern.Encode(rows[0], dto.RecurrenceInterval,
                dto.RecurrenceCount, dto.RecurrenceUntil, dto.RecurrenceDays);
        }
        db.Records.AddRange(rows);
        await RecordJournal.Save(db, rows[0], request.Source, "create", request.Details, token);
        return rows[0].Id;
    }

    private PlanningRecord NewTask(TaskCreateRequestDto dto, Guid? series, int days, string? externalId)
    {
        var due = dto.DueDate?.AddDays(days);
        if (dto.Deadline?.DayNumber + days > DateOnly.MaxValue.DayNumber)
            throw new ApiErrorException("Check the repeat settings.", 422);
        var deadline = dto.Deadline?.AddDays(days);
        return new PlanningRecord
        {
            Id = Guid.CreateVersion7(), TenantId = db.TenantId, UserId = db.UserId, Kind = "task",
            Title = dto.Title.Trim(), Description = dto.Description, ListId = TaskRules.ListId(dto.ListId),
            ParentId = TaskRules.ParentId(dto.ParentId), Revision = Guid.NewGuid(), SeriesId = series,
            Recurrence = dto.Recurrence, ExternalId = days == 0 ? externalId : null, DueDate = due,
            Deadline = deadline, AgendaDate = TaskRules.AgendaDate(due, deadline),
            CompletedUtc = days == 0 && dto.Completed ? DateTime.UtcNow : null
        };
    }
}
