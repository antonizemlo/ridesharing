namespace Ridesharing.Monolith.Rides.Service.Dto.Request;

// Location ids come from GET /api/geo/places or /api/geo/addresses.
public sealed record PublishRideRequestDto(
    string StartLocationId,
    string DestinationLocationId,
    DateTimeOffset DepartureAtUtc,
    int Seats,
    decimal Price);
