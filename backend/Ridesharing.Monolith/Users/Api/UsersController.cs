using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ridesharing.Monolith.Users.Service;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Api;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(
    IUserService userService) : ControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType(
        typeof(UserResponseDto),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMe()
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        var user = await userService.GetByIdAsync(userId);

        if (user is null)
        {
            return NotFound();
        }

        return Ok(user);
    }
}