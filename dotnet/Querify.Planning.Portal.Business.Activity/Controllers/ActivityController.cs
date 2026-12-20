using Querify.Common.Infrastructure.Core.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Querify.Models.Planning.Dtos.Activity;
using Querify.Planning.Portal.Business.Activity.Abstractions;

namespace Querify.Planning.Portal.Business.Activity.Controllers;

[Authorize]
[ApiController]
[WorkspaceRequired]
[Route("api/planning/activity")]
public sealed class ActivityController(IActivityService service) : ControllerBase
{
    [HttpGet]
    public Task<ActivityPageDto> GetAll([FromQuery] ActivityGetAllRequestDto dto, CancellationToken token) =>
        service.GetAll(dto, token);

    [HttpPost("{id:guid}/notes")]
    [ProducesResponseType(typeof(Guid), 201)]
    public async Task<IActionResult> AddNote(Guid id, AddNoteRequestDto dto, CancellationToken token) =>
        StatusCode(201, await service.AddNote(id, dto.Details, token));
}
