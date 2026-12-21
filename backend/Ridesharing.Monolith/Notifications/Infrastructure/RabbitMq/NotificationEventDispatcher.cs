using Ridesharing.Monolith.Notifications.Domain;
using Ridesharing.Monolith.Notifications.Service;
using Ridesharing.Monolith.Notifications.Service.Dto.Request;
using Ridesharing.Monolith.Notifications.Service.Dto.Response;
using Ridesharing.Monolith.Shared.Events;
using Ridesharing.Monolith.Shared.Messaging;

namespace Ridesharing.Monolith.Notifications.Infrastructure.RabbitMq;

// Maps an incoming message (routing key + JSON body) to the matching NotificationService call.
public static class NotificationEventDispatcher
{
    private delegate Task<NotificationResultResponseDto> Handler(
        INotificationService service, byte[] body, CancellationToken cancellationToken);

    private static readonly Dictionary<string, Handler> Handlers = new()
    {
        [BookingRequestedEvent.RoutingKey] = (service, body, ct) =>
        {
            var e = IntegrationEventSerializer.Deserialize<BookingRequestedEvent>(body);
            return service.SendBookingNotificationAsync(new BookingNotificationRequestDto(
                e.EventId, NotificationType.BookingRequested, e.PassengerId, e.DriverId,
                e.StartLabel, e.DestinationLabel, e.DepartureAtUtc, e.Seats), ct);
        },
        [BookingAcceptedEvent.RoutingKey] = (service, body, ct) =>
        {
            var e = IntegrationEventSerializer.Deserialize<BookingAcceptedEvent>(body);
            return service.SendBookingNotificationAsync(new BookingNotificationRequestDto(
                e.EventId, NotificationType.BookingAccepted, e.PassengerId, e.DriverId,
                e.StartLabel, e.DestinationLabel, e.DepartureAtUtc, e.Seats), ct);
        },
        [BookingRejectedEvent.RoutingKey] = (service, body, ct) =>
        {
            var e = IntegrationEventSerializer.Deserialize<BookingRejectedEvent>(body);
            return service.SendBookingNotificationAsync(new BookingNotificationRequestDto(
                e.EventId, NotificationType.BookingRejected, e.PassengerId, e.DriverId,
                e.StartLabel, e.DestinationLabel, e.DepartureAtUtc, e.Seats), ct);
        },
        [BookingCancelledEvent.RoutingKey] = (service, body, ct) =>
        {
            var e = IntegrationEventSerializer.Deserialize<BookingCancelledEvent>(body);
            return service.SendBookingNotificationAsync(new BookingNotificationRequestDto(
                e.EventId, NotificationType.BookingCancelled, e.PassengerId, e.DriverId,
                e.StartLabel, e.DestinationLabel, e.DepartureAtUtc, e.Seats), ct);
        },
        [RideUpdatedEvent.RoutingKey] = (service, body, ct) =>
        {
            var e = IntegrationEventSerializer.Deserialize<RideUpdatedEvent>(body);
            return service.SendRideNotificationAsync(new RideNotificationRequestDto(
                e.EventId, NotificationType.RideUpdated, e.DriverId, e.PassengerIds,
                e.StartLabel, e.DestinationLabel, e.DepartureAtUtc), ct);
        },
        [RideCancelledEvent.RoutingKey] = (service, body, ct) =>
        {
            var e = IntegrationEventSerializer.Deserialize<RideCancelledEvent>(body);
            return service.SendRideNotificationAsync(new RideNotificationRequestDto(
                e.EventId, NotificationType.RideCancelled, e.DriverId, e.PassengerIds,
                e.StartLabel, e.DestinationLabel, e.DepartureAtUtc), ct);
        }
    };

    public static bool CanHandle(string routingKey)
    {
        return Handlers.ContainsKey(routingKey);
    }

    public static Task<NotificationResultResponseDto> DispatchAsync(
        string routingKey,
        byte[] body,
        INotificationService service,
        CancellationToken cancellationToken)
    {
        return Handlers[routingKey](service, body, cancellationToken);
    }
}
