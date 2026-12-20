using MediatR;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.Calendar.Commands.SetEventCompletion;

internal sealed class SetEventCompletionCommandHandler(PlanningDbContext db, IEventReminderQueue reminders) : IRequestHandler<SetEventCompletionCommand, bool>
{
    public async Task<bool> Handle(SetEventCompletionCommand request, CancellationToken token)
    {
        var record = await RecordJournal.ForChange(db, request.Id, "event", request.Etag, token);
        record.CompletedUtc = request.Completed ? record.CompletedUtc ?? DateTime.UtcNow : null;
        await reminders.Save(db, () => RecordJournal.Save(db, record, request.Source, request.Completed ? "complete" : "reopen", request.Details, token), token);
        return true;
    }
}
