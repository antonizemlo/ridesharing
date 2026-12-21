namespace Ridesharing.Monolith.Notifications.Infrastructure.RabbitMq;

public sealed class RabbitMqNotificationsOptions
{
    public const string SectionName = "Notifications:RabbitMq";

    public string QueueName { get; set; } = "notifications.email";

    // Failed messages wait here for RetryDelaySeconds, then return to QueueName.
    public string RetryQueueName { get; set; } = "notifications.email.retry";

    // Messages that can't be processed (unknown type, invalid JSON, MaxAttempts reached).
    public string DeadLetterQueueName { get; set; } = "notifications.email.dlq";

    public int RetryDelaySeconds { get; set; } = 30;

    public int MaxAttempts { get; set; } = 5;

    public ushort PrefetchCount { get; set; } = 10;

    public int ReconnectDelaySeconds { get; set; } = 10;
}
