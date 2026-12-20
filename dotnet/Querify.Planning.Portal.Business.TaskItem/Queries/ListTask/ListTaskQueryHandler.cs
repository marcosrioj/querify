using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Domain.BusinessRules.TaskItem;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;

namespace Querify.Planning.Portal.Business.TaskItem.Queries.ListTask;

internal sealed class ListTaskQueryHandler(PlanningDbContext db, ScheduleWindow window) : IRequestHandler<ListTaskQuery, TaskPageDto>
{
    public async Task<TaskPageDto> Handle(ListTaskQuery request, CancellationToken token)
    {
        var dto = request.Dto;
        var offset = ScheduleRules.Offset(dto.Offset, dto.Page, dto.PageSize);
        var today = dto.Today ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (today.DayNumber > DateOnly.MaxValue.DayNumber - 7 || dto.To <= dto.From)
            throw new ApiErrorException("Check the task date range.", 422);
        var week = today.AddDays(7);
        var from = dto.From ?? today;
        var to = dto.To ?? from.AddDays(Math.Min(62, DateOnly.MaxValue.DayNumber - from.DayNumber));
        await window.Ensure("task", from, to, token, dto.SeriesId);
        var tasks = db.Records.AsNoTracking().Where(r => r.Kind == "task");
        if (!string.IsNullOrWhiteSpace(dto.ListId))
        {
            var list = TaskRules.ListId(dto.ListId);
            tasks = tasks.Where(r => r.ListId == list);
        }
        var summary = await tasks.GroupBy(r => r.UserId).Select(g => new TaskSummaryDto(
            g.Count(r => r.AgendaDate == today),
            g.Count(r => r.AgendaDate == today && r.CompletedUtc != null),
            g.Count(r => r.AgendaDate < today && r.CompletedUtc == null),
            g.Count(r => r.AgendaDate > today && r.AgendaDate <= week && r.CompletedUtc == null)))
            .FirstOrDefaultAsync(token) ?? new TaskSummaryDto(0, 0, 0, 0);
        var lists = await db.Lists.AsNoTracking().OrderBy(l => l.Title)
            .Select(l => new TaskListDto(l.Id.ToString(), l.Title)).ToArrayAsync(token);

        var filtered = Filter(tasks, dto, today, week);
        var total = await filtered.CountAsync(token);
        var sorted = dto.Sort switch
        {
            "title" => filtered.OrderBy(r => r.Title),
            "deadline" => filtered.OrderBy(r => r.Deadline == null).ThenBy(r => r.Deadline),
            "updated" => filtered.OrderByDescending(r => r.UpdatedDate),
            _ => filtered.OrderBy(r => r.AgendaDate == null).ThenBy(r => r.AgendaDate)
        };
        var page = sorted.ThenBy(r => r.Id).Skip(offset).Take(dto.PageSize);
        var rows = await TaskView.Select(page, db).ToArrayAsync(token);
        return new TaskPageDto([new TaskListDto("inbox", "Inbox"), .. lists], rows, total, summary);
    }

    private static IQueryable<PlanningRecord> Filter(IQueryable<PlanningRecord> tasks, TaskGetAllRequestDto dto,
        DateOnly today, DateOnly week)
    {
        if (dto.Completed is bool completed) tasks = tasks.Where(r => (r.CompletedUtc != null) == completed);
        if (dto.From != null) tasks = tasks.Where(r => r.DueDate >= dto.From);
        if (dto.To != null) tasks = tasks.Where(r => r.DueDate < dto.To);
        if (dto.SeriesId != null) tasks = tasks.Where(r => r.SeriesId == dto.SeriesId);
        if (dto.ParentId != null) tasks = tasks.Where(r => r.ParentId == dto.ParentId);
        if (!string.IsNullOrWhiteSpace(dto.Search))
        {
            var search = dto.Search.Trim().ToLowerInvariant();
            tasks = tasks.Where(r => r.Title.ToLower().Contains(search) || r.Description.ToLower().Contains(search));
        }
        return dto.Period switch
        {
            "today" => tasks.Where(r => r.AgendaDate == today),
            "overdue" => tasks.Where(r => r.AgendaDate < today),
            "today-overdue" => tasks.Where(r => r.AgendaDate <= today),
            "next" => tasks.Where(r => r.AgendaDate > today && r.AgendaDate <= week),
            "future" => tasks.Where(r => r.AgendaDate > today),
            "deadline" => tasks.Where(r => r.Deadline != null),
            "undated" => tasks.Where(r => r.AgendaDate == null),
            "scheduled" => tasks.Where(r => r.DueDate != null),
            _ => tasks
        };
    }
}
