using Querify.Common.Infrastructure.Core.Middleware;
using Querify.Models.Tenant.Dtos.Tenant;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Querify.Tenant.Portal.Business.Tenant.Controllers;

[Authorize]
[ApiController]
[Route("api/tenant/tenants")]
public class TenantController(ITenantService tenantService) : ControllerBase
{
    [AccountScoped]
    [HttpGet("get-all")]
    [ProducesResponseType(typeof(List<TenantSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken token)
    {
        var result = await tenantService.GetAll(token);
        return Ok(result);
    }

    [AccountScoped]
    [HttpPost("create")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] TenantPortalCreateRequestDto dto, CancellationToken token)
    {
        var id = await tenantService.Create(dto, token);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPost("update")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update([FromBody] TenantPortalUpdateRequestDto dto, CancellationToken token)
    {
        var result = await tenantService.Update(dto, token);
        return Ok(result);
    }

    [HttpGet("get-client-key")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetClientKey(CancellationToken token)
    {
        var result = await tenantService.GetClientKey(token);
        return Ok(result);
    }

    [HttpPost("generate-new-client-key")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateNewClientKey(CancellationToken token)
    {
        var result = await tenantService.GenerateNewClientKey(token);
        return Ok(result);
    }
}
