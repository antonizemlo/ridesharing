namespace Ridesharing.Monolith.Notifications.Domain;

// Who is notified about which change (RF-14).
public static class NotificationRecipientRules
{
    // The driver learns about requests and cancellations; the passenger learns about the driver's decision.
    public static Guid ForBooking(NotificationType type, Guid passengerId, Guid driverId)
    {
        return type switch
        {
            NotificationType.BookingRequested or NotificationType.BookingCancelled => driverId,
            NotificationType.BookingAccepted or NotificationType.BookingRejected => passengerId,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a booking notification.")
        };
    }

    // Ride changes concern every passenger with an active booking, never the driver who made the change.
    public static IReadOnlyList<Guid> ForRide(NotificationType type, IReadOnlyList<Guid> passengerIds, Guid driverId)
    {
        if (type is not (NotificationType.RideUpdated or NotificationType.RideCancelled))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Not a ride notification.");
        }

        return passengerIds
            .Where(id => id != driverId)
            .Distinct()
            .ToList();
    }
}
