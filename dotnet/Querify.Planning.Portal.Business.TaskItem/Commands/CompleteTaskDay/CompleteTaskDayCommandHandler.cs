using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.BusinessRules.TaskItem;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.CompleteTaskDay;

internal sealed class CompleteTaskDayCommandHandler(PlanningDbContext db) : IRequestHandler<CompleteTaskDayCommand, bool>
{
    public async Task<bool> Handle(CompleteTaskDayCommand request, CancellationToken token)
    {
        var dto = request.Dto;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token);
        var task = await RecordJournal.ForChange(db, request.Id, "task", dto.Etag, token);
        if (task.SeriesId == null || task.CompletedUtc != null || task.DueDate != dto.DueDate ||
            TaskRules.ListId(dto.ListId) != task.ListId || dto.NextDate <= dto.DueDate)
            throw new ApiErrorException("Check the selected occurrence.", 409);

        var next = await db.Records.AsNoTracking()
            .Where(r => r.SeriesId == task.SeriesId && r.DueDate > dto.DueDate && r.Kind == "task")
            .OrderBy(r => r.DueDate).Select(r => new { r.DueDate, r.CompletedUtc }).FirstOrDefaultAsync(token);
        if (next == null || next.DueDate != dto.NextDate || next.CompletedUtc != null)
            throw new ApiErrorException("The next occurrence is no longer open. Refresh and try again.", 409);
        task.CompletedUtc = DateTime.UtcNow;
        await RecordJournal.Save(db, task, request.Source, "complete-day", request.Details, token);
        await transaction.CommitAsync(token);
        return true;
    }
}
