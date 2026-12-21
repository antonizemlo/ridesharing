namespace Ridesharing.Monolith.Shared.Events;

// Contract for events published between modules over the message bus.
public interface IIntegrationEvent
{
    // Unique per event occurrence; consumers use it to detect duplicate deliveries.
    Guid EventId { get; }

    DateTimeOffset OccurredAtUtc { get; }

    // Topic routing key, e.g. "bookings.accepted"; consumers bind queues to patterns like "bookings.*".
    static abstract string RoutingKey { get; }
}
