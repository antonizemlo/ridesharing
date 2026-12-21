namespace Ridesharing.Monolith.Rides.Domain;

public sealed class BookingEntity
{
    public Guid Id { get; private set; }
    public Guid RideId { get; private set; }
    public Guid PassengerId { get; private set; }
    public int Seats { get; private set; }
    public BookingStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private BookingEntity()
    {
    }

    // The ride validates the request (RB-02, RB-03) before the booking is created.
    public static BookingEntity Request(RideEntity ride, Guid passengerId, int seats, DateTimeOffset now)
    {
        ride.EnsureCanBeRequestedBy(passengerId, seats, now);

        return new BookingEntity
        {
            Id = Guid.NewGuid(),
            RideId = ride.Id,
            PassengerId = passengerId,
            Seats = seats,
            Status = BookingStatus.Pending,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public bool IsPassenger(Guid userId)
    {
        return PassengerId == userId;
    }

    // Seat availability is checked again atomically in the database when the status change is saved.
    public void EnsureCanBeDecidedBy(RideEntity ride, Guid userId, DateTimeOffset now)
    {
        ride.EnsureIsDriver(userId);
        ride.EnsureIsOpenForBookings(now);

        if (Status != BookingStatus.Pending)
        {
            throw new RidesDomainException(RidesErrorCode.BookingNotPending, "Only pending bookings can be accepted or rejected.");
        }
    }

    // RF-11: only the passenger, only an open booking (RB-05), only before departure.
    public void EnsureCanBeCancelledBy(RideEntity ride, Guid userId, DateTimeOffset now)
    {
        if (!IsPassenger(userId))
        {
            throw new RidesDomainException(RidesErrorCode.Forbidden, "Only the passenger can cancel this booking.");
        }

        if (!Status.IsOpen())
        {
            throw new RidesDomainException(RidesErrorCode.BookingNotCancellable, "The booking is already closed.");
        }

        if (ride.HasDeparted(now))
        {
            throw new RidesDomainException(RidesErrorCode.RideDeparted, "The ride has already departed.");
        }
    }
}
