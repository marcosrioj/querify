using Querify.Common.Infrastructure.Core.Middleware;
using Querify.Models.Planning.Dtos.TaskItem;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Portal.Business.Calendar.Abstractions;

namespace Querify.Planning.Portal.Business.Calendar.Controllers;

[Authorize]
[ApiController]
[WorkspaceRequired]
[Route("api/planning/events")]
public sealed class CalendarController(ICalendarService service) : ControllerBase
{
    [HttpGet]
    public Task<CalendarPageDto> GetAll([FromQuery] CalendarGetAllRequestDto dto, CancellationToken token) =>
        service.GetAll(dto, token);

    [HttpGet("{id:guid}")]
    public Task<CalendarEventDto> GetById(Guid id, CancellationToken token) =>
        service.GetById(id, token);

    [HttpPost]
    [ProducesResponseType(typeof(Guid), 201)]
    public async Task<IActionResult> Create(CalendarCreateRequestDto dto, CancellationToken token) =>
        StatusCode(201, await service.Create(dto, token));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(Guid), 200)]
    public Task<Guid> Update(Guid id, CalendarUpdateRequestDto dto, CancellationToken token) =>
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
}
