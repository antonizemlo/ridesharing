namespace Ridesharing.Monolith.Rides.Domain;

public enum BookingStatus
{
    // Requested by the passenger, waiting for the driver; holds no seats yet.
    Pending,

    // Accepted by the driver; its seats are taken from the ride.
    Accepted,

    Rejected,
    CancelledByPassenger,

    // Set for open bookings when the driver cancels the ride (RB-07).
    CancelledByDriver
}

public static class BookingStatusExtensions
{
    // Open bookings are the ones a passenger still counts on; they lock ride details (RB-06).
    public static bool IsOpen(this BookingStatus status)
    {
        return status is BookingStatus.Pending or BookingStatus.Accepted;
    }
}
