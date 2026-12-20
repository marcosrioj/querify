using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;

namespace Querify.Planning.Portal.Business.TaskItem.Queries.GetTask;

internal sealed class GetTaskQueryHandler(PlanningDbContext db, ScheduleWindow window) : IRequestHandler<GetTaskQuery, TaskItemDto>
{
    public async Task<TaskItemDto> Handle(GetTaskQuery request, CancellationToken token)
    {
        var query = TaskView.Select(db.Records.AsNoTracking().Where(r => r.Kind == "task" && r.Id == request.Id), db);
        var task = await query.FirstOrDefaultAsync(token) ?? throw new ApiErrorException("Planning record was not found.", 404);
        if (task.SeriesId != null && task.NextDate == null && task.DueDate is DateOnly day && day < DateOnly.MaxValue)
        {
            await window.Ensure("task", day, day.AddDays(1), token, Guid.Parse(task.SeriesId));
            return await query.FirstOrDefaultAsync(token) ?? throw new ApiErrorException("Planning record was not found.", 404);
        }
        return task;
    }
}
