namespace Ridesharing.Monolith.Notifications.Service.Dto.Response;

// AlreadySentCount: recipients skipped because this event was already emailed to them (redelivery).
// MissingRecipientIds: users that no longer exist or have no email; they are skipped, not retried.
public sealed record NotificationResultResponseDto(
    int SentCount,
    int AlreadySentCount,
    IReadOnlyList<Guid> MissingRecipientIds);
