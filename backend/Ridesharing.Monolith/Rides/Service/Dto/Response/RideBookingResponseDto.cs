namespace Ridesharing.Monolith.Rides.Service.Dto.Response;

// Driver's view of requests and bookings in own ride; the passenger is shown by name only (RN-06).
public sealed record RideBookingResponseDto(
    Guid Id,
    string PassengerName,
    int Seats,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record RideBookingsResponseDto(IReadOnlyList<RideBookingResponseDto> Bookings);
