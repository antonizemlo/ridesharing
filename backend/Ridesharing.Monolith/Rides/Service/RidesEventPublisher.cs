using Ridesharing.Monolith.Shared.Events;
using Ridesharing.Monolith.Shared.Messaging;

namespace Ridesharing.Monolith.Rides.Service;

// Publishes after the database change is committed. Without an outbox a failed publish only loses
// the notification, so it is logged instead of failing a request whose change is already saved.
public sealed class RidesEventPublisher(
    IEventPublisherAdapter publisher,
    ILogger<RidesEventPublisher> logger)
{
    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        try
        {
            await publisher.PublishAsync(integrationEvent, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "Failed to publish {EventType} with id {EventId}; the notification is lost.",
                TEvent.RoutingKey,
                integrationEvent.EventId);
        }
    }
}
