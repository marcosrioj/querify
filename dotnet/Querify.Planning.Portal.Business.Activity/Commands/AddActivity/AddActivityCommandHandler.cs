using MediatR;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.Activity.Commands.AddActivity;

internal sealed class AddActivityCommandHandler(PlanningDbContext db) : IRequestHandler<AddActivityCommand, Guid>
{
    public async Task<Guid> Handle(AddActivityCommand request, CancellationToken token)
    {
        var activity = new PlanningActivity
        {
            Id = Guid.CreateVersion7(), TenantId = db.TenantId, UserId = db.UserId,
            Title = request.Title, Kind = request.Kind, RecordId = request.RecordId,
            Source = request.Source, Action = request.Action, Details = request.Details,
            ParentId = request.ParentId, Status = request.Status
        };
        db.Activities.Add(activity);
        await db.SaveChangesAsync(token);
        return activity.Id;
    }
}
