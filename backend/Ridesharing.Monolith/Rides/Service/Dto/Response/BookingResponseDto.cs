namespace Ridesharing.Monolith.Rides.Service.Dto.Response;

public sealed record BookingResponseDto(
    Guid Id,
    Guid RideId,
    int Seats,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
