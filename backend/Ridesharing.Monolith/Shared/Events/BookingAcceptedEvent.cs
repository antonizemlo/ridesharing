namespace Ridesharing.Monolith.Shared.Events;

// The booking was accepted (by the driver or automatically); the passenger is notified.
public sealed record BookingAcceptedEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid RideId,
    Guid PassengerId,
    Guid DriverId,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc,
    int Seats) : IIntegrationEvent
{
    public static string RoutingKey => "bookings.accepted";
}
