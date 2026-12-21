namespace Ridesharing.Monolith.Notifications.Service.Dto.Response;

// MissingRecipientIds: users that no longer exist or have no email; they are skipped, not retried.
public sealed record NotificationResultResponseDto(
    int SentCount,
    IReadOnlyList<Guid> MissingRecipientIds);
