namespace Ridesharing.Monolith.Rides.Service.Dto.Response;

// Driver's view of own ride (RF-12).
public sealed record MyRideResponseDto(
    Guid Id,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc,
    int TotalSeats,
    int OccupiedSeats,
    int PendingRequests,
    decimal Price,
    string Status);

public sealed record MyRidesResponseDto(IReadOnlyList<MyRideResponseDto> Rides);
