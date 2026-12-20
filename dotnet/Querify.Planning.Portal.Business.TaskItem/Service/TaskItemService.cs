using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Queries.ListTask;
using Querify.Planning.Portal.Business.TaskItem.Queries.GetTask;
using Querify.Planning.Portal.Business.TaskItem.Commands.CreateTask;
using Querify.Planning.Portal.Business.TaskItem.Commands.UpdateTask;
using Querify.Planning.Portal.Business.TaskItem.Commands.UpdateTaskDescription;
using Querify.Planning.Portal.Business.TaskItem.Commands.DeleteTask;
using Querify.Planning.Portal.Business.TaskItem.Commands.SetTaskCompletion;
using Querify.Planning.Portal.Business.TaskItem.Commands.CompleteTaskDay;
using Querify.Planning.Portal.Business.TaskItem.Commands.CreateTaskList;

namespace Querify.Planning.Portal.Business.TaskItem.Service;

internal sealed class TaskItemService(ISender sender) : ITaskItemService
{
    public Task<TaskPageDto> GetAll(TaskGetAllRequestDto dto, CancellationToken token) =>
        sender.Send(new ListTaskQuery(dto), token);

    public Task<TaskItemDto> GetById(Guid id, CancellationToken token) =>
        sender.Send(new GetTaskQuery(id), token);

    public Task<Guid> Create(TaskCreateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null, string? externalId = null) =>
        sender.Send(new CreateTaskCommand(dto, source, details, externalId), token);

    public Task<Guid> Update(Guid id, TaskUpdateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null) =>
        sender.Send(new UpdateTaskCommand(id, dto, source, details), token);

    public Task<Guid> UpdateDescription(Guid id, DescriptionUpdateRequestDto dto, CancellationToken token) =>
        sender.Send(new UpdateTaskDescriptionCommand(id, dto), token);

    public Task<bool> Delete(Guid id, string etag, CancellationToken token, string source = "portal", string? details = null) =>
        sender.Send(new DeleteTaskCommand(id, etag, source, details), token);

    public Task<bool> SetCompletion(Guid id, string etag, bool completed, CancellationToken token,
        string source = "portal", string? details = null) =>
        sender.Send(new SetTaskCompletionCommand(id, etag, completed, source, details), token);

    public Task<bool> CompleteDay(Guid id, TaskDayRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null) =>
        sender.Send(new CompleteTaskDayCommand(id, dto, source, details), token);

    public Task<Guid> CreateList(string title, CancellationToken token) =>
        sender.Send(new CreateTaskListCommand(title), token);
}
