using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.TaskItem;

internal static class TaskView
{
    public static IQueryable<TaskItemDto> Select(IQueryable<PlanningRecord> records, PlanningDbContext db) =>
        records.Select(r => new TaskItemDto(r.Id.ToString(), r.Revision.ToString(),
            r.ListId.HasValue ? r.ListId.Value.ToString() : "inbox", r.Title, r.Description, r.DueDate,
            r.CompletedUtc != null, false, r.ParentId.HasValue ? r.ParentId.Value.ToString() : null,
            r.Deadline, null, r.UpdatedDate, r.CompletedUtc, Array.Empty<TaskLinkDto>(),
            r.SeriesId.HasValue ? r.SeriesId.Value.ToString() : null, r.Recurrence,
            r.SeriesId == null ? null : db.Records.Where(next =>
                    next.SeriesId == r.SeriesId && next.DueDate > r.DueDate && next.Kind == "task")
                .OrderBy(next => next.DueDate).Select(next => next.CompletedUtc == null ? next.DueDate : null)
                .FirstOrDefault()));
}
