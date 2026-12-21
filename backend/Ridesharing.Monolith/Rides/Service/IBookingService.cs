using Ridesharing.Monolith.Rides.Service.Dto.Request;
using Ridesharing.Monolith.Rides.Service.Dto.Response;

namespace Ridesharing.Monolith.Rides.Service;

// userId is the authenticated caller (from the access token), never taken from the request body.
public interface IBookingService
{
    Task<BookingResponseDto> RequestAsync(Guid userId, Guid rideId, RequestBookingRequestDto request, CancellationToken cancellationToken = default);

    Task<RideBookingsResponseDto> GetRideBookingsAsync(Guid userId, Guid rideId, CancellationToken cancellationToken = default);

    Task<MyBookingsResponseDto> GetMyBookingsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<BookingResponseDto> AcceptAsync(Guid userId, Guid bookingId, CancellationToken cancellationToken = default);

    Task<BookingResponseDto> RejectAsync(Guid userId, Guid bookingId, CancellationToken cancellationToken = default);

    Task<BookingResponseDto> CancelAsync(Guid userId, Guid bookingId, CancellationToken cancellationToken = default);
}
