namespace Ridesharing.Monolith.Shared.Events;

// The driver rejected the booking request; the passenger is notified.
public sealed record BookingRejectedEvent(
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
    public static string RoutingKey => "bookings.rejected";
}
