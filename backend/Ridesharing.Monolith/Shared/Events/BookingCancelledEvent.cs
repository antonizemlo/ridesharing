namespace Ridesharing.Monolith.Shared.Events;

// The passenger cancelled their booking and the seats returned to the pool; the driver is notified.
public sealed record BookingCancelledEvent(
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
    public static string RoutingKey => "bookings.cancelled";
}
