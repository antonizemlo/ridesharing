namespace Ridesharing.Monolith.Rides.Service.Dto.Response;

// Passenger's view of own booking with its ride (RF-10).
public sealed record MyBookingResponseDto(
    Guid Id,
    Guid RideId,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc,
    string DriverName,
    int Seats,
    decimal Price,
    string Status,
    string RideStatus,
    DateTimeOffset CreatedAtUtc);

public sealed record MyBookingsResponseDto(IReadOnlyList<MyBookingResponseDto> Bookings);
