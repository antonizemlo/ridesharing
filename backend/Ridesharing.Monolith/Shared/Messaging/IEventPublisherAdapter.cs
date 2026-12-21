using Ridesharing.Monolith.Shared.Events;

namespace Ridesharing.Monolith.Shared.Messaging;

public interface IEventPublisherAdapter
{
    // Publish after the related state change is committed to the database.
    Task PublishAsync<TEvent>(
        TEvent integrationEvent,
        CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;
}
