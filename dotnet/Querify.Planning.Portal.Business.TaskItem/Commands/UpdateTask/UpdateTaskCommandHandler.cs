using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Domain.BusinessRules.TaskItem;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.UpdateTask;

internal sealed class UpdateTaskCommandHandler(PlanningDbContext db) : IRequestHandler<UpdateTaskCommand, Guid>
{
    public async Task<Guid> Handle(UpdateTaskCommand request, CancellationToken token)
    {
        var dto = request.Dto;
        ScheduleRules.ValidateText(dto.Title, dto.Description);
        var task = await RecordJournal.ForChange(db, request.Id, "task", dto.Etag, token);
        if (task.ListId != TaskRules.ListId(dto.ListId) || dto.ClearDeadline && dto.Deadline != null)
            throw new ApiErrorException("Check the list and deadline.", 422);
        task.Title = dto.Title.Trim();
        task.Description = dto.Description;
        task.DueDate = dto.DueDate;
        task.Deadline = dto.ClearDeadline ? null : dto.Deadline ?? task.Deadline;
        task.AgendaDate = TaskRules.AgendaDate(task.DueDate, task.Deadline);
        task.CompletedUtc = dto.Completed ? task.CompletedUtc ?? DateTime.UtcNow : null;
        await RecordJournal.Save(db, task, request.Source, "update", request.Details, token);
        return task.Id;
    }
}
