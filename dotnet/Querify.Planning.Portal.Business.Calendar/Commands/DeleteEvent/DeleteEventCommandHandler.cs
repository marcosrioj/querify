using MediatR;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.Calendar.Commands.DeleteEvent;

internal sealed class DeleteEventCommandHandler(PlanningDbContext db, IEventReminderQueue reminders) : IRequestHandler<DeleteEventCommand, bool>
{
    public async Task<bool> Handle(DeleteEventCommand request, CancellationToken token)
    {
        var record = await RecordJournal.ForChange(db, request.Id, "event", request.Etag, token);
        record.IsDeleted = true;
        await reminders.Save(db, () => RecordJournal.Save(db, record, request.Source, "delete", request.Details, token), token);
        return true;
    }
}
