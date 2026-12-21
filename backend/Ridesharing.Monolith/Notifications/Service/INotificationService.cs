using Ridesharing.Monolith.Notifications.Service.Dto.Request;
using Ridesharing.Monolith.Notifications.Service.Dto.Response;

namespace Ridesharing.Monolith.Notifications.Service;

public interface INotificationService
{
    Task<NotificationResultResponseDto> SendBookingNotificationAsync(
        BookingNotificationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<NotificationResultResponseDto> SendRideNotificationAsync(
        RideNotificationRequestDto request,
        CancellationToken cancellationToken = default);
}
