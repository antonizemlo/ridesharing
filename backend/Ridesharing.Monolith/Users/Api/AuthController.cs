using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ridesharing.Monolith.Users.Service;
using Ridesharing.Monolith.Users.Service.Dto.Request;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Api;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(
        typeof(RegisterResponseDto),
        StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequestDto request)
    {
        try
        {
            var result = await authService.RegisterAsync(request);

            return StatusCode(
                StatusCodes.Status201Created,
                result);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new
            {
                message = exception.Message
            });
        }
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(
        typeof(LoginResponseDto),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request)
    {
        var result = await authService.LoginAsync(request);

        if (result is null)
        {
            return Unauthorized(new
            {
                message = "Invalid credentials."
            });
        }

        return Ok(result);
    }
}