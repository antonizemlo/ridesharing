using Ridesharing.Monolith.Rides.Domain;

namespace Ridesharing.Tests.Rides.Unit;

internal static class RidesTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Departure = Now.AddDays(1);

    public static RideRoute Route(string suffix = "1")
    {
        return new RideRoute(Guid.NewGuid(), $"addr_start{suffix}", $"addr_end{suffix}", $"Start {suffix}", $"End {suffix}");
    }

    public static RideEntity Ride(Guid? driverId = null, int seats = 3, decimal price = 20m)
    {
        return RideEntity.Create(driverId ?? Guid.NewGuid(), Route(), Departure, seats, price, Now);
    }

    public static RideEntity CancelledRide(Guid? driverId = null)
    {
        var ride = Ride(driverId);
        ride.Cancel(Now);
        return ride;
    }

    // Status changes after the request happen in the database (conditional updates), not in the entity.
    public static BookingEntity Booking(RideEntity ride, Guid passengerId, BookingStatus status, int seats = 1)
    {
        var booking = BookingEntity.Request(ride, passengerId, seats, Now);
        typeof(BookingEntity).GetProperty(nameof(BookingEntity.Status))!.SetValue(booking, status);
        return booking;
    }

    public static void AssertFails(RidesErrorCode expected, Action action)
    {
        var exception = Assert.Throws<RidesDomainException>(action);
        Assert.Equal(expected, exception.Code);
    }
}
