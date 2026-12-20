using Querify.Models.Tenant.Dtos.TenantUser;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Querify.Tenant.Portal.Business.Tenant.Controllers;

[Authorize]
[ApiController]
[Route("api/tenant/tenant-users")]
public class TenantUserController(ITenantUserService tenantUserService) : ControllerBase
{
    [HttpGet("get-all")]
    [ProducesResponseType(typeof(List<TenantUserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken token)
    {
        var result = await tenantUserService.GetAll(token);
        return Ok(result);
    }

    [HttpPost("add-tenant-member")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddTenantMember([FromBody] AddTenantMemberRequestDto dto, CancellationToken token)
    {
        var result = await tenantUserService.AddTenantMember(dto, token);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await tenantUserService.Delete(id, token);
        return NoContent();
    }
}
