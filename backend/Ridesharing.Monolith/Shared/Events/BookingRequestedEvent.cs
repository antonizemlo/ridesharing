namespace Ridesharing.Monolith.Shared.Events;

// A passenger requested seats in a ride; the driver is notified.
public sealed record BookingRequestedEvent(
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
    public static string RoutingKey => "bookings.requested";
}
