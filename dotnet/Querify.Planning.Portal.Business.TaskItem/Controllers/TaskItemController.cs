using Querify.Common.Infrastructure.Core.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;

namespace Querify.Planning.Portal.Business.TaskItem.Controllers;

[Authorize]
[ApiController]
[WorkspaceRequired]
[Route("api/planning/tasks")]
public sealed class TaskItemController(ITaskItemService service) : ControllerBase
{
    [HttpGet]
    public Task<TaskPageDto> GetAll([FromQuery] TaskGetAllRequestDto dto, CancellationToken token) =>
        service.GetAll(dto, token);

    [HttpGet("{id:guid}")]
    public Task<TaskItemDto> GetById(Guid id, CancellationToken token) =>
        service.GetById(id, token);

    [HttpPost]
    [ProducesResponseType(typeof(Guid), 201)]
    public async Task<IActionResult> Create(TaskCreateRequestDto dto, CancellationToken token) =>
        StatusCode(201, await service.Create(dto, token));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(Guid), 200)]
    public Task<Guid> Update(Guid id, TaskUpdateRequestDto dto, CancellationToken token) =>
        service.Update(id, dto, token);

    [HttpPatch("{id:guid}/description")]
    [ProducesResponseType(typeof(Guid), 200)]
    public Task<Guid> UpdateDescription(Guid id, DescriptionUpdateRequestDto dto, CancellationToken token) =>
        service.UpdateDescription(id, dto, token);

    [HttpPatch("{id:guid}/completion")]
    [ProducesResponseType(typeof(bool), 200)]
    public Task<bool> SetCompletion(Guid id, CompletionRequestDto dto, CancellationToken token) =>
        service.SetCompletion(id, dto.Etag, dto.Completed, token);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] string etag, CancellationToken token)
    {
        await service.Delete(id, etag, token);
        return NoContent();
    }

    [HttpPost("{id:guid}/complete-day")]
    [ProducesResponseType(typeof(bool), 200)]
    public Task<bool> CompleteDay(Guid id, TaskDayRequestDto dto, CancellationToken token) =>
        service.CompleteDay(id, dto, token);

    [HttpPost("/api/planning/lists")]
    [ProducesResponseType(typeof(Guid), 201)]
    public async Task<IActionResult> CreateList(CreateListRequestDto dto, CancellationToken token) =>
        StatusCode(201, await service.CreateList(dto.Title, token));
}
