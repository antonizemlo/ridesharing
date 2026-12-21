namespace Ridesharing.Monolith.Rides.Service.Dto.Request;

// Only provided fields change. Changing the route requires both location ids.
public sealed record UpdateRideRequestDto(
    string? StartLocationId,
    string? DestinationLocationId,
    DateTimeOffset? DepartureAtUtc,
    int? Seats,
    decimal? Price);
