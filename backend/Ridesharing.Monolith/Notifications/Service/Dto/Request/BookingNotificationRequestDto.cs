using Ridesharing.Monolith.Notifications.Domain;

namespace Ridesharing.Monolith.Notifications.Service.Dto.Request;

public sealed record BookingNotificationRequestDto(
    Guid EventId,
    NotificationType Type,
    Guid PassengerId,
    Guid DriverId,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc,
    int Seats);
