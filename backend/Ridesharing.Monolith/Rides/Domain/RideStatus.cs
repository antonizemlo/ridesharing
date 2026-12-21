namespace Ridesharing.Monolith.Rides.Domain;

// A ride is "departed" when DepartureAtUtc has passed; that is derived from time, not stored.
public enum RideStatus
{
    Active,
    Cancelled
}
