using Ridesharing.Monolith.Notifications.Domain;

namespace Ridesharing.Monolith.Notifications.Service.Dto.Request;

public sealed record RideNotificationRequestDto(
    Guid EventId,
    NotificationType Type,
    Guid DriverId,
    IReadOnlyList<Guid> PassengerIds,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc);
