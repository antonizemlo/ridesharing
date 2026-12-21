using Ridesharing.Monolith.Rides.Domain;
using static Ridesharing.Tests.Rides.Unit.RidesTestData;

namespace Ridesharing.Tests.Rides.Unit;

public sealed class RideEntityTests
{
    private static readonly Guid DriverId = Guid.NewGuid();
    private static readonly Guid PassengerId = Guid.NewGuid();

    [Fact]
    [Trait("Requirement", "RF-04")]
    public void Create_PublishesActiveRideWithAllSeatsAvailable()
    {
        var route = Route();
        var departure = new DateTimeOffset(2026, 12, 22, 14, 30, 0, TimeSpan.FromHours(1));

        var ride = RideEntity.Create(DriverId, route, departure, 4, 25.50m, Now);

        Assert.NotEqual(Guid.Empty, ride.Id);
        Assert.Equal(DriverId, ride.DriverId);
        Assert.Equal(route.GeoRouteId, ride.GeoRouteId);
        Assert.Equal(route.StartLocationId, ride.StartLocationId);
        Assert.Equal(route.DestinationLocationId, ride.DestinationLocationId);
        Assert.Equal(route.StartLabel, ride.StartLabel);
        Assert.Equal(route.DestinationLabel, ride.DestinationLabel);
        Assert.Equal(4, ride.TotalSeats);
        Assert.Equal(4, ride.AvailableSeats);
        Assert.Equal(25.50m, ride.Price);
        Assert.Equal(RideStatus.Active, ride.Status);
        Assert.Equal(Now, ride.CreatedAtUtc);

        // Stored as UTC (timestamptz); the instant is unchanged.
        Assert.Equal(TimeSpan.Zero, ride.DepartureAtUtc.Offset);
        Assert.Equal(departure, ride.DepartureAtUtc);
    }

    [Theory]
    [Trait("Requirement", "RB-01")]
    [InlineData(0, 3, 10, RidesErrorCode.InvalidDeparture)]
    [InlineData(-60, 3, 10, RidesErrorCode.InvalidDeparture)]
    [InlineData(60, 0, 10, RidesErrorCode.InvalidSeats)]
    [InlineData(60, -1, 10, RidesErrorCode.InvalidSeats)]
    [InlineData(60, RideEntity.MaxSeats + 1, 10, RidesErrorCode.InvalidSeats)]
    [InlineData(60, 3, -0.01, RidesErrorCode.InvalidPrice)]
    public void Create_RejectsInvalidOffer(int departureInMinutes, int seats, double price, RidesErrorCode expected)
    {
        AssertFails(expected, () =>
            RideEntity.Create(DriverId, Route(), Now.AddMinutes(departureInMinutes), seats, (decimal)price, Now));
    }

    [Theory]
    [Trait("Requirement", "RB-01")]
    [InlineData(1, 0)]
    [InlineData(RideEntity.MaxSeats, 0)]
    [InlineData(1, 999.99)]
    public void Create_AcceptsBoundaryValues(int seats, double price)
    {
        var ride = RideEntity.Create(DriverId, Route(), Now.AddMinutes(1), seats, (decimal)price, Now);

        Assert.Equal(seats, ride.AvailableSeats);
    }

    [Fact]
    [Trait("Requirement", "RF-15")]
    public void EnsureIsDriver_RejectsOtherUser()
    {
        var ride = Ride(DriverId);

        ride.EnsureIsDriver(DriverId);
        AssertFails(RidesErrorCode.Forbidden, () => ride.EnsureIsDriver(PassengerId));
    }

    [Fact]
    [Trait("Requirement", "RB-03")]
    public void EnsureCanBeRequestedBy_AllowsOtherUserWithinAvailableSeats()
    {
        var ride = Ride(DriverId, seats: 3);

        ride.EnsureCanBeRequestedBy(PassengerId, 3, Now);
    }

    [Fact]
    [Trait("Requirement", "RB-03")]
    public void EnsureCanBeRequestedBy_RejectsOwnRide()
    {
        AssertFails(RidesErrorCode.OwnRide, () => Ride(DriverId).EnsureCanBeRequestedBy(DriverId, 1, Now));
    }

    [Fact]
    [Trait("Requirement", "RB-03")]
    public void EnsureCanBeRequestedBy_RejectsCancelledRide()
    {
        AssertFails(RidesErrorCode.RideNotActive, () => CancelledRide(DriverId).EnsureCanBeRequestedBy(PassengerId, 1, Now));
    }

    [Theory]
    [Trait("Requirement", "RB-03")]
    [InlineData(0)]
    [InlineData(1)]
    public void EnsureCanBeRequestedBy_RejectsDepartedRide(int minutesAfterDeparture)
    {
        var ride = Ride(DriverId);

        AssertFails(RidesErrorCode.RideDeparted, () =>
            ride.EnsureCanBeRequestedBy(PassengerId, 1, Departure.AddMinutes(minutesAfterDeparture)));
    }

    [Theory]
    [Trait("Requirement", "RB-02")]
    [InlineData(0, RidesErrorCode.InvalidSeats)]
    [InlineData(4, RidesErrorCode.NotEnoughSeats)]
    public void EnsureCanBeRequestedBy_RejectsInvalidSeatCount(int seats, RidesErrorCode expected)
    {
        var ride = Ride(DriverId, seats: 3);

        AssertFails(expected, () => ride.EnsureCanBeRequestedBy(PassengerId, seats, Now));
    }

    [Fact]
    [Trait("Requirement", "RF-10")]
    public void Update_WithoutBookings_ChangesEverythingAndResetsAvailableSeats()
    {
        var ride = Ride(DriverId, seats: 3, price: 20m);
        var route = Route("2");
        var departure = Departure.AddHours(2);

        ride.Update(route, departure, 5, 30m, hasOpenBookings: false, Now);

        Assert.Equal(route.GeoRouteId, ride.GeoRouteId);
        Assert.Equal("Start 2", ride.StartLabel);
        Assert.Equal("End 2", ride.DestinationLabel);
        Assert.Equal(departure, ride.DepartureAtUtc);
        Assert.Equal(5, ride.TotalSeats);
        Assert.Equal(5, ride.AvailableSeats);
        Assert.Equal(30m, ride.Price);
    }

    [Fact]
    [Trait("Requirement", "RF-10")]
    public void Update_WithNothingSet_KeepsRide()
    {
        var ride = Ride(DriverId, seats: 3, price: 20m);
        var routeId = ride.GeoRouteId;

        ride.Update(null, null, null, null, hasOpenBookings: false, Now);

        Assert.Equal(routeId, ride.GeoRouteId);
        Assert.Equal(Departure, ride.DepartureAtUtc);
        Assert.Equal(3, ride.TotalSeats);
        Assert.Equal(20m, ride.Price);
    }

    [Fact]
    [Trait("Requirement", "RB-06")]
    public void Update_WithBookings_AllowsPriceChange()
    {
        var ride = Ride(DriverId, price: 20m);

        ride.Update(null, null, null, 15m, hasOpenBookings: true, Now);

        Assert.Equal(15m, ride.Price);
    }

    [Fact]
    [Trait("Requirement", "RB-06")]
    public void Update_WithBookings_AllowsUnchangedValues()
    {
        var ride = Ride(DriverId, seats: 3);

        // Same instant in another offset and the same seat count change nothing.
        ride.Update(null, Departure.ToOffset(TimeSpan.FromHours(1)), 3, null, hasOpenBookings: true, Now);

        Assert.Equal(3, ride.AvailableSeats);
    }

    public static TheoryData<RideRoute?, int?, int?> LockedChanges => new()
    {
        { Route("2"), null, null },
        { null, 60, null },
        { null, null, 4 }
    };

    [Theory]
    [Trait("Requirement", "RB-06")]
    [MemberData(nameof(LockedChanges))]
    public void Update_WithBookings_RejectsRouteDepartureAndSeatChanges(RideRoute? route, int? departureShiftMinutes, int? seats)
    {
        var ride = Ride(DriverId, seats: 3);
        DateTimeOffset? departure = departureShiftMinutes is null ? null : Departure.AddMinutes(departureShiftMinutes.Value);

        AssertFails(RidesErrorCode.RideHasBookings, () =>
            ride.Update(route, departure, seats, null, hasOpenBookings: true, Now));

        Assert.Equal(3, ride.TotalSeats);
        Assert.Equal(Departure, ride.DepartureAtUtc);
    }

    [Fact]
    [Trait("Requirement", "RB-01")]
    public void Update_RejectsInvalidValues()
    {
        var ride = Ride(DriverId);

        AssertFails(RidesErrorCode.InvalidDeparture, () => ride.Update(null, Now, null, null, false, Now));
        AssertFails(RidesErrorCode.InvalidSeats, () => ride.Update(null, null, 0, null, false, Now));
        AssertFails(RidesErrorCode.InvalidPrice, () => ride.Update(null, null, null, -1m, false, Now));
    }

    [Fact]
    public void Update_RejectsCancelledOrDepartedRide()
    {
        AssertFails(RidesErrorCode.RideNotActive, () =>
            CancelledRide(DriverId).Update(null, null, null, 10m, false, Now));
        AssertFails(RidesErrorCode.RideDeparted, () =>
            Ride(DriverId).Update(null, null, null, 10m, false, Departure));
    }

    [Fact]
    [Trait("Requirement", "RF-11")]
    public void Cancel_MarksRideCancelled_OnlyOnceAndBeforeDeparture()
    {
        var ride = Ride(DriverId);

        ride.Cancel(Now);

        Assert.Equal(RideStatus.Cancelled, ride.Status);
        AssertFails(RidesErrorCode.RideNotActive, () => ride.Cancel(Now));
        AssertFails(RidesErrorCode.RideDeparted, () => Ride(DriverId).Cancel(Departure));
    }
}
