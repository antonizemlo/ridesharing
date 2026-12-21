namespace Ridesharing.Monolith.Notifications.Domain;

// Record of an email already sent for an event to a recipient; makes redelivered events idempotent.
public sealed class SentNotificationEntity
{
    public Guid EventId { get; set; }

    public Guid RecipientId { get; set; }

    public NotificationType Type { get; set; }

    public DateTimeOffset SentAtUtc { get; set; }
}
