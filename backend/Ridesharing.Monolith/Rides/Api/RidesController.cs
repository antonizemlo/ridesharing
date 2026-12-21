using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ridesharing.Monolith.Rides.Service;
using Ridesharing.Monolith.Rides.Service.Dto.Request;
using Ridesharing.Monolith.Rides.Service.Dto.Response;

namespace Ridesharing.Monolith.Rides.Api;

[ApiController]
[Authorize]
[RidesExceptionFilter]
[Route("api/rides")]
public sealed class RidesController(
    IRideService rideService) : ControllerBase
{
    /// <summary>
    /// Publishes a new ride offer of the current user (RF-04).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(RideDetailsResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Publish(
        [FromBody] PublishRideRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var ride = await rideService.PublishAsync(userId, request, cancellationToken);
        return CreatedAtAction(nameof(GetDetails), new { id = ride.Id }, ride);
    }

    /// <summary>
    /// Searches upcoming rides near the given start and destination (RF-05, RF-06).
    /// The default radius is 1 km for addresses and 10 km when either location is a city.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RidesListResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Search(
        [FromQuery] SearchRidesRequestDto request,
        CancellationToken cancellationToken)
    {
        return Ok(await rideService.SearchAsync(request, cancellationToken));
    }

    /// <summary>
    /// Returns ride details (RF-07).
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RideDetailsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await rideService.GetDetailsAsync(id, cancellationToken));
    }

    /// <summary>
    /// Lists rides published by the current user with occupied seats and pending requests (RF-12).
    /// </summary>
    [HttpGet("me")]
    [ProducesResponseType(typeof(MyRidesResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await rideService.GetMyRidesAsync(userId, cancellationToken));
    }

    /// <summary>
    /// Changes the ride (RF-10). Once the ride has bookings only the price can change (RB-06).
    /// </summary>
    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(RideDetailsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateRideRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await rideService.UpdateAsync(userId, id, request, cancellationToken));
    }

    /// <summary>
    /// Cancels the ride together with all its open bookings (RF-11, RB-07).
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        await rideService.CancelAsync(userId, id, cancellationToken);
        return NoContent();
    }
}
