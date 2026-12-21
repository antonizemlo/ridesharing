namespace Ridesharing.Monolith.Rides.Service.Dto.Request;

// Bound from the query string. Without locations all upcoming rides are listed.
public sealed class SearchRidesRequestDto
{
    public string? StartLocationId { get; init; }

    public string? DestinationLocationId { get; init; }

    // Departure day in Polish local time.
    public DateOnly? Date { get; init; }

    // Overrides the default radius (1 km for addresses, 10 km for cities).
    public double? RadiusKm { get; init; }
}
