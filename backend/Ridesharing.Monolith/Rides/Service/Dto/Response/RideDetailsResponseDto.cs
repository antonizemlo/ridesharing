namespace Ridesharing.Monolith.Rides.Service.Dto.Response;

// Driver is shown by first name only (RN-06).
public sealed record RideDetailsResponseDto(
    Guid Id,
    Guid DriverId,
    string DriverName,
    Guid GeoRouteId,
    string StartLocationId,
    string DestinationLocationId,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc,
    int TotalSeats,
    int AvailableSeats,
    decimal Price,
    string Status);
