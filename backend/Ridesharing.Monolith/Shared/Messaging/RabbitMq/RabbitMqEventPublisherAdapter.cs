using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Ridesharing.Monolith.Shared.Events;

namespace Ridesharing.Monolith.Shared.Messaging.RabbitMq;

public sealed class RabbitMqEventPublisherAdapter(
    IConnection connection,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqEventPublisherAdapter> logger) : IEventPublisherAdapter
{
    private readonly RabbitMqOptions _options = options.Value;

    public async Task PublishAsync<TEvent>(
        TEvent integrationEvent,
        CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        // Channels are not thread-safe, so each publish uses its own short-lived channel.
        // Publisher confirmations make BasicPublishAsync wait until the broker has stored the message.
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);

        // Declaring is idempotent; it guarantees the exchange exists before the first consumer starts.
        await channel.ExchangeDeclareAsync(
            exchange: _options.ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = integrationEvent.EventId.ToString(),
            Type = TEvent.RoutingKey,
            Timestamp = new AmqpTimestamp(integrationEvent.OccurredAtUtc.ToUnixTimeSeconds())
        };

        await channel.BasicPublishAsync(
            exchange: _options.ExchangeName,
            routingKey: TEvent.RoutingKey,
            mandatory: false,
            basicProperties: properties,
            body: IntegrationEventSerializer.Serialize(integrationEvent),
            cancellationToken: cancellationToken);

        // Log identifiers only; event payloads may contain personal data (RN-06, RN-07).
        logger.LogInformation(
            "Published integration event {EventType} with id {EventId}.",
            TEvent.RoutingKey,
            integrationEvent.EventId);
    }
}
