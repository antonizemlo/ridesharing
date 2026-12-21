namespace Ridesharing.Monolith.Shared.Events;

// The driver changed ride details; passengers with an active booking are notified.
// PassengerIds is filled by the publisher so consumers don't need to query bookings.
public sealed record RideUpdatedEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid RideId,
    Guid DriverId,
    IReadOnlyList<Guid> PassengerIds,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc) : IIntegrationEvent
{
    public static string RoutingKey => "rides.updated";
}
