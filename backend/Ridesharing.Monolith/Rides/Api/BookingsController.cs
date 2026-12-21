using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ridesharing.Monolith.Rides.Service;
using Ridesharing.Monolith.Rides.Service.Dto.Request;
using Ridesharing.Monolith.Rides.Service.Dto.Response;

namespace Ridesharing.Monolith.Rides.Api;

[ApiController]
[Authorize]
[RidesExceptionFilter]
[Route("api/bookings")]
public sealed class BookingsController(
    IBookingService bookingService) : ControllerBase
{
    /// <summary>
    /// Sends a booking request to the driver (RF-08). Seats are taken only when the driver accepts.
    /// </summary>
    [HttpPost("/api/rides/{rideId:guid}/bookings")]
    [ProducesResponseType(typeof(BookingResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        Guid rideId,
        [FromBody] RequestBookingRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        var booking = await bookingService.RequestAsync(userId, rideId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, booking);
    }

    /// <summary>
    /// Lists requests and bookings in the current user's ride (driver only).
    /// </summary>
    [HttpGet("/api/rides/{rideId:guid}/bookings")]
    [ProducesResponseType(typeof(RideBookingsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRideBookings(Guid rideId, CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await bookingService.GetRideBookingsAsync(userId, rideId, cancellationToken));
    }

    /// <summary>
    /// Lists the current user's bookings with their statuses (RF-10).
    /// </summary>
    [HttpGet("me")]
    [ProducesResponseType(typeof(MyBookingsResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await bookingService.GetMyBookingsAsync(userId, cancellationToken));
    }

    /// <summary>
    /// Accepts a pending request and takes its seats (driver only, RB-02, RB-04).
    /// </summary>
    [HttpPost("{id:guid}/accept")]
    [ProducesResponseType(typeof(BookingResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Accept(Guid id, CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await bookingService.AcceptAsync(userId, id, cancellationToken));
    }

    /// <summary>
    /// Rejects a pending request (driver only).
    /// </summary>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(typeof(BookingResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await bookingService.RejectAsync(userId, id, cancellationToken));
    }

    /// <summary>
    /// Cancels the current user's request or booking before departure; accepted seats are released (RF-11, RB-05).
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(BookingResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        if (!CurrentUser.TryGetId(User, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await bookingService.CancelAsync(userId, id, cancellationToken));
    }
}
