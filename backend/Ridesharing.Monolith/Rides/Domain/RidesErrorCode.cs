namespace Ridesharing.Monolith.Rides.Domain;

// Stable error codes returned to clients (ProblemDetails "code") and used in tests.
public enum RidesErrorCode
{
    // 400
    InvalidDeparture,
    InvalidSeats,
    InvalidPrice,
    InvalidLocation,

    // 403 (RF-15)
    Forbidden,

    // 404
    RideNotFound,
    BookingNotFound,

    // 409
    RideNotActive,
    RideDeparted,
    OwnRide,
    NotEnoughSeats,
    BookingAlreadyExists,
    BookingNotPending,
    BookingNotCancellable,
    RideHasBookings,

    // Someone else changed the same ride meanwhile; the client should reload and retry.
    ConcurrentUpdate
}
