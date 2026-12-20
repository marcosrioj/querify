using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.DeleteTask;

internal sealed class DeleteTaskCommandHandler(PlanningDbContext db) : IRequestHandler<DeleteTaskCommand, bool>
{
    public async Task<bool> Handle(DeleteTaskCommand request, CancellationToken token)
    {
        var record = await RecordJournal.ForChange(db, request.Id, "task", request.Etag, token);
        if (await db.Records.AnyAsync(r => r.ParentId == request.Id, token))
            throw new ApiErrorException("Remove subtasks before deleting this task.", 409);
        record.IsDeleted = true;
        await RecordJournal.Save(db, record, request.Source, "delete", request.Details, token);
        return true;
    }
}
