using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Abstractions;

public interface ITaskItemService
{
    Task<TaskPageDto> GetAll(TaskGetAllRequestDto dto, CancellationToken token);
    Task<TaskItemDto> GetById(Guid id, CancellationToken token);
    Task<Guid> Create(TaskCreateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null, string? externalId = null);
    Task<Guid> Update(Guid id, TaskUpdateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null);
    Task<Guid> UpdateDescription(Guid id, DescriptionUpdateRequestDto dto, CancellationToken token);
    Task<bool> Delete(Guid id, string etag, CancellationToken token, string source = "portal", string? details = null);
    Task<bool> SetCompletion(Guid id, string etag, bool completed, CancellationToken token,
        string source = "portal", string? details = null);
    Task<bool> CompleteDay(Guid id, TaskDayRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null);
    Task<Guid> CreateList(string title, CancellationToken token);
}
