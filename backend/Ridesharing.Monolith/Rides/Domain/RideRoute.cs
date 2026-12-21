namespace Ridesharing.Monolith.Rides.Domain;

// Route of a ride as saved by the Geo module.
public sealed record RideRoute(
    Guid GeoRouteId,
    string StartLocationId,
    string DestinationLocationId,
    string StartLabel,
    string DestinationLabel);
