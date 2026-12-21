namespace Ridesharing.Monolith.Shared.Events;

// The driver cancelled the ride and its active bookings were cancelled (RB-07); affected passengers are notified.
// PassengerIds is filled by the publisher so consumers don't need to query bookings.
public sealed record RideCancelledEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid RideId,
    Guid DriverId,
    IReadOnlyList<Guid> PassengerIds,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc) : IIntegrationEvent
{
    public static string RoutingKey => "rides.cancelled";
}
