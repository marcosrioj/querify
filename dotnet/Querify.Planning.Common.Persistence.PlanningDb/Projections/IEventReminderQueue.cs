using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Common.Persistence.PlanningDb.Projections;

public interface IEventReminderQueue
{
    Task Save(PlanningDbContext db, Func<Task> save, CancellationToken token);
}
