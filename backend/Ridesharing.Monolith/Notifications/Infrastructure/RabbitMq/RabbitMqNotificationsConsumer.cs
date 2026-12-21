using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Ridesharing.Monolith.Notifications.Service;
using Ridesharing.Monolith.Shared.Messaging.RabbitMq;

namespace Ridesharing.Monolith.Notifications.Infrastructure.RabbitMq;

// Consumes ride and booking events and sends notification emails.
//
// Topology:
//   ridesharing.events (topic) --bookings.*, rides.*--> notifications.email
//   notifications.email --nack--> notifications.email.retry --TTL--> notifications.email
//   unknown type / invalid JSON / MaxAttempts reached --> notifications.email.dlq
public sealed class RabbitMqNotificationsConsumer(
    IServiceProvider serviceProvider,
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> messagingOptions,
    IOptions<RabbitMqNotificationsOptions> options,
    ILogger<RabbitMqNotificationsConsumer> logger) : BackgroundService
{
    private static readonly string[] BindingKeys = ["bookings.*", "rides.*"];

    private readonly string _exchangeName = messagingOptions.Value.ExchangeName;
    private readonly RabbitMqNotificationsOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let the host finish starting; resolving IConnection blocks until RabbitMQ answers.
        await Task.Yield();

        // A broker outage must not stop the API (RN-08), so keep retrying instead of crashing the host.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Notifications consumer failed to start; retrying in {DelaySeconds} s.",
                    _options.ReconnectDelaySeconds);

                await Task.Delay(TimeSpan.FromSeconds(_options.ReconnectDelaySeconds), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var connection = serviceProvider.GetRequiredService<IConnection>();
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await DeclareTopologyAsync(channel, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: _options.PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) => HandleMessageAsync(channel, args, stoppingToken);

        await channel.BasicConsumeAsync(_options.QueueName, autoAck: false, consumer, stoppingToken);

        logger.LogInformation("Notifications consumer listening on queue {QueueName}.", _options.QueueName);

        // The connection is auto-recovering, so the consumer survives broker restarts.
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            _exchangeName, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        // Rejected messages go to the retry queue via the default exchange.
        await channel.QueueDeclareAsync(
            _options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = _options.RetryQueueName
            },
            cancellationToken: cancellationToken);

        // Expired retry messages go back to the main queue.
        await channel.QueueDeclareAsync(
            _options.RetryQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = _options.RetryDelaySeconds * 1000,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = _options.QueueName
            },
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            _options.DeadLetterQueueName, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);

        foreach (var bindingKey in BindingKeys)
        {
            await channel.QueueBindAsync(_options.QueueName, _exchangeName, bindingKey, cancellationToken: cancellationToken);
        }
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken stoppingToken)
    {
        var (failedAttempts, originalRoutingKey) = ReadDeathHistory(args.BasicProperties);

        // After a retry the delivery routing key is the retry target queue, so the event type is taken from
        // the "type" property set by the publisher, then from the original routing key recorded in x-death.
        var routingKey = !string.IsNullOrWhiteSpace(args.BasicProperties.Type)
            ? args.BasicProperties.Type
            : originalRoutingKey ?? args.RoutingKey;

        var messageId = args.BasicProperties.MessageId;
        var body = args.Body.ToArray();

        if (!NotificationEventDispatcher.CanHandle(routingKey))
        {
            logger.LogError("Unknown event type {EventType} (message {MessageId}); moving to dead-letter queue.", routingKey, messageId);
            await MoveToDeadLetterQueueAsync(channel, args, body, stoppingToken);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

            await NotificationEventDispatcher.DispatchAsync(routingKey, body, notificationService, stoppingToken);
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: leave the message unacked so the broker redelivers it.
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Invalid {EventType} payload (message {MessageId}); moving to dead-letter queue.", routingKey, messageId);
            await MoveToDeadLetterQueueAsync(channel, args, body, stoppingToken);
        }
        catch (Exception ex)
        {
            var attempt = failedAttempts + 1;

            if (attempt >= _options.MaxAttempts)
            {
                logger.LogError(
                    ex,
                    "Processing {EventType} (message {MessageId}) failed {Attempt} times; moving to dead-letter queue.",
                    routingKey, messageId, attempt);

                await MoveToDeadLetterQueueAsync(channel, args, body, stoppingToken);
                return;
            }

            logger.LogWarning(
                ex,
                "Processing {EventType} (message {MessageId}) failed (attempt {Attempt}/{MaxAttempts}); retrying in {DelaySeconds} s.",
                routingKey, messageId, attempt, _options.MaxAttempts, _options.RetryDelaySeconds);

            await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, stoppingToken);
        }
    }

    private async Task MoveToDeadLetterQueueAsync(
        IChannel channel, BasicDeliverEventArgs args, byte[] body, CancellationToken cancellationToken)
    {
        // Keep original properties (message id, type, x-death history) for later inspection.
        var properties = new BasicProperties(args.BasicProperties);

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: _options.DeadLetterQueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken);
    }

    // RabbitMQ records each dead-lettering in the x-death header: how many times the message was rejected
    // from the main queue and the routing key it was originally published with.
    private (int FailedAttempts, string? OriginalRoutingKey) ReadDeathHistory(IReadOnlyBasicProperties properties)
    {
        if (properties.Headers is null ||
            !properties.Headers.TryGetValue("x-death", out var xDeath) ||
            xDeath is not IEnumerable<object> deaths)
        {
            return (0, null);
        }

        foreach (var death in deaths.OfType<IDictionary<string, object?>>())
        {
            if (!death.TryGetValue("queue", out var queue) ||
                queue is not byte[] queueBytes ||
                Encoding.UTF8.GetString(queueBytes) != _options.QueueName)
            {
                continue;
            }

            var count = death.TryGetValue("count", out var rawCount) && rawCount is not null
                ? Convert.ToInt32(rawCount)
                : 0;

            var originalRoutingKey = death.TryGetValue("routing-keys", out var rawKeys) &&
                                     rawKeys is IEnumerable<object> keys &&
                                     keys.FirstOrDefault() is byte[] firstKey
                ? Encoding.UTF8.GetString(firstKey)
                : null;

            return (count, originalRoutingKey);
        }

        return (0, null);
    }
}
