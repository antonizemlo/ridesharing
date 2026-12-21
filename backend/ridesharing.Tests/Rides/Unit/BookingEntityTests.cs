using Ridesharing.Monolith.Rides.Domain;
using static Ridesharing.Tests.Rides.Unit.RidesTestData;

namespace Ridesharing.Tests.Rides.Unit;

public sealed class BookingEntityTests
{
    private static readonly Guid DriverId = Guid.NewGuid();
    private static readonly Guid PassengerId = Guid.NewGuid();

    [Fact]
    [Trait("Requirement", "RF-08")]
    public void Request_CreatesPendingBookingWithoutTakingSeats()
    {
        var ride = Ride(DriverId, seats: 3);

        var booking = BookingEntity.Request(ride, PassengerId, 2, Now);

        Assert.NotEqual(Guid.Empty, booking.Id);
        Assert.Equal(ride.Id, booking.RideId);
        Assert.Equal(PassengerId, booking.PassengerId);
        Assert.Equal(2, booking.Seats);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal(Now, booking.CreatedAtUtc);
        Assert.Equal(Now, booking.UpdatedAtUtc);
        Assert.Equal(3, ride.AvailableSeats);
    }

    [Fact]
    [Trait("Requirement", "RB-03")]
    public void Request_ValidatesTheRide()
    {
        AssertFails(RidesErrorCode.OwnRide, () => BookingEntity.Request(Ride(DriverId), DriverId, 1, Now));
        AssertFails(RidesErrorCode.RideNotActive, () => BookingEntity.Request(CancelledRide(DriverId), PassengerId, 1, Now));
        AssertFails(RidesErrorCode.NotEnoughSeats, () => BookingEntity.Request(Ride(DriverId, seats: 1), PassengerId, 2, Now));
    }

    [Fact]
    [Trait("Requirement", "RF-09")]
    public void EnsureCanBeDecidedBy_AllowsDriverOnPendingBooking()
    {
        var ride = Ride(DriverId);

        Booking(ride, PassengerId, BookingStatus.Pending).EnsureCanBeDecidedBy(ride, DriverId, Now);
    }

    [Fact]
    [Trait("Requirement", "RF-15")]
    public void EnsureCanBeDecidedBy_RejectsPassengerAndOtherUsers()
    {
        var ride = Ride(DriverId);
        var booking = Booking(ride, PassengerId, BookingStatus.Pending);

        AssertFails(RidesErrorCode.Forbidden, () => booking.EnsureCanBeDecidedBy(ride, PassengerId, Now));
        AssertFails(RidesErrorCode.Forbidden, () => booking.EnsureCanBeDecidedBy(ride, Guid.NewGuid(), Now));
    }

    [Theory]
    [InlineData(BookingStatus.Accepted)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.CancelledByPassenger)]
    [InlineData(BookingStatus.CancelledByDriver)]
    public void EnsureCanBeDecidedBy_RejectsBookingThatIsNotPending(BookingStatus status)
    {
        var ride = Ride(DriverId);

        AssertFails(RidesErrorCode.BookingNotPending, () =>
            Booking(ride, PassengerId, status).EnsureCanBeDecidedBy(ride, DriverId, Now));
    }

    [Fact]
    [Trait("Requirement", "RB-03")]
    public void EnsureCanBeDecidedBy_RejectsCancelledOrDepartedRide()
    {
        var ride = Ride(DriverId);
        var booking = Booking(ride, PassengerId, BookingStatus.Pending);

        AssertFails(RidesErrorCode.RideDeparted, () => booking.EnsureCanBeDecidedBy(ride, DriverId, Departure));

        ride.Cancel(Now);
        AssertFails(RidesErrorCode.RideNotActive, () => booking.EnsureCanBeDecidedBy(ride, DriverId, Now));
    }

    [Theory]
    [Trait("Requirement", "RF-11")]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Accepted)]
    public void EnsureCanBeCancelledBy_AllowsPassengerOnOpenBookingBeforeDeparture(BookingStatus status)
    {
        var ride = Ride(DriverId);

        Booking(ride, PassengerId, status).EnsureCanBeCancelledBy(ride, PassengerId, Departure.AddSeconds(-1));
    }

    [Fact]
    [Trait("Requirement", "RF-15")]
    public void EnsureCanBeCancelledBy_RejectsDriverAndOtherUsers()
    {
        var ride = Ride(DriverId);
        var booking = Booking(ride, PassengerId, BookingStatus.Accepted);

        AssertFails(RidesErrorCode.Forbidden, () => booking.EnsureCanBeCancelledBy(ride, DriverId, Now));
        AssertFails(RidesErrorCode.Forbidden, () => booking.EnsureCanBeCancelledBy(ride, Guid.NewGuid(), Now));
    }

    [Theory]
    [Trait("Requirement", "RB-05")]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.CancelledByPassenger)]
    [InlineData(BookingStatus.CancelledByDriver)]
    public void EnsureCanBeCancelledBy_RejectsClosedBooking(BookingStatus status)
    {
        var ride = Ride(DriverId);

        AssertFails(RidesErrorCode.BookingNotCancellable, () =>
            Booking(ride, PassengerId, status).EnsureCanBeCancelledBy(ride, PassengerId, Now));
    }

    [Fact]
    [Trait("Requirement", "RF-11")]
    public void EnsureCanBeCancelledBy_RejectsAfterDeparture()
    {
        var ride = Ride(DriverId);

        AssertFails(RidesErrorCode.RideDeparted, () =>
            Booking(ride, PassengerId, BookingStatus.Accepted).EnsureCanBeCancelledBy(ride, PassengerId, Departure));
    }

    [Theory]
    [Trait("Requirement", "RB-07")]
    [InlineData(BookingStatus.Pending, true)]
    [InlineData(BookingStatus.Accepted, true)]
    [InlineData(BookingStatus.Rejected, false)]
    [InlineData(BookingStatus.CancelledByPassenger, false)]
    [InlineData(BookingStatus.CancelledByDriver, false)]
    public void IsOpen_OnlyForPendingAndAccepted(BookingStatus status, bool expected)
    {
        Assert.Equal(expected, status.IsOpen());
    }
}
