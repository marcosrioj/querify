using MediatR;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.SetTaskCompletion;

internal sealed class SetTaskCompletionCommandHandler(PlanningDbContext db) : IRequestHandler<SetTaskCompletionCommand, bool>
{
    public async Task<bool> Handle(SetTaskCompletionCommand request, CancellationToken token)
    {
        var record = await RecordJournal.ForChange(db, request.Id, "task", request.Etag, token);
        record.CompletedUtc = request.Completed ? record.CompletedUtc ?? DateTime.UtcNow : null;
        await RecordJournal.Save(db, record, request.Source, request.Completed ? "complete" : "reopen", request.Details, token);
        return true;
    }
}
