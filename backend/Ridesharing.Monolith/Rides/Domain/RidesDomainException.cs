namespace Ridesharing.Monolith.Rides.Domain;

// Thrown when a business rule is violated; the API maps Code to an HTTP status.
public sealed class RidesDomainException(RidesErrorCode code, string message) : Exception(message)
{
    public RidesErrorCode Code { get; } = code;
}
