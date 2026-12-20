using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.UpdateTaskDescription;

internal sealed class UpdateTaskDescriptionCommandHandler(PlanningDbContext db)
    : IRequestHandler<UpdateTaskDescriptionCommand, Guid>
{
    public async Task<Guid> Handle(UpdateTaskDescriptionCommand request, CancellationToken token)
    {
        var record = await RecordJournal.ForChange(db, request.Id, "task", request.Dto.Etag, token);
        var description = request.Dto.Description;
        ScheduleRules.ValidateText(record.Title, description);
        if (description.Contains('\0'))
            throw new ApiErrorException("Check the title and description.", 422);
        if (record.Description == description) return record.Id;

        record.Description = description;
        await RecordJournal.Save(db, record, "portal", "update", null, token);
        return record.Id;
    }
}
