using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.Planning.Common.Domain.BusinessRules.TaskItem;

public static class TaskRules
{
    public static Guid? ListId(string id) => id == "inbox" ? null :
        Guid.TryParse(id, out var value) && value != Guid.Empty
            ? value : throw new ApiErrorException("Select a valid task list.", 422);

    public static Guid? ParentId(string? id) => id == null ? null :
        Guid.TryParse(id, out var value) && value != Guid.Empty
            ? value : throw new ApiErrorException("Select a valid parent task.", 422);

    public static DateOnly? AgendaDate(DateOnly? due, DateOnly? deadline) =>
        due == null || deadline < due ? deadline : due;
}
