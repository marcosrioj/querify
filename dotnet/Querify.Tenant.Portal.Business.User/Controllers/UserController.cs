using Querify.Models.User.Dtos.User;
using Querify.Tenant.Portal.Business.User.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Querify.Common.Infrastructure.Core.Middleware;

namespace Querify.Tenant.Portal.Business.User.Controllers;

[Authorize]
[AccountScoped]
[ApiController]
[Route("api/user")]
public class UserController(IUserProfileService userProfileService) : ControllerBase
{
    [HttpGet("user-profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UserProfile(CancellationToken token)
    {
        var result = await userProfileService.GetUserProfile(token);
        return Ok(result);
    }

    [HttpPut("user-profile")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> UserProfile([FromBody] UserProfileUpdateRequestDto dto, CancellationToken token)
    {
        var result = await userProfileService.UpdateUserProfile(dto, token);
        return Ok(result);
    }
}
