using Ridesharing.Monolith.Rides.Api;
using Ridesharing.Monolith.Rides.Domain;

namespace Ridesharing.Tests.Rides.Unit;

// The mobile app relies on these codes and statuses; changing one is a breaking API change.
public sealed class RidesErrorMappingTests
{
    [Theory]
    [InlineData(RidesErrorCode.InvalidDeparture, 400, "INVALID_DEPARTURE")]
    [InlineData(RidesErrorCode.InvalidSeats, 400, "INVALID_SEATS")]
    [InlineData(RidesErrorCode.InvalidPrice, 400, "INVALID_PRICE")]
    [InlineData(RidesErrorCode.InvalidLocation, 400, "INVALID_LOCATION")]
    [InlineData(RidesErrorCode.Forbidden, 403, "FORBIDDEN")]
    [InlineData(RidesErrorCode.RideNotFound, 404, "RIDE_NOT_FOUND")]
    [InlineData(RidesErrorCode.BookingNotFound, 404, "BOOKING_NOT_FOUND")]
    [InlineData(RidesErrorCode.RideNotActive, 409, "RIDE_NOT_ACTIVE")]
    [InlineData(RidesErrorCode.RideDeparted, 409, "RIDE_DEPARTED")]
    [InlineData(RidesErrorCode.OwnRide, 409, "OWN_RIDE")]
    [InlineData(RidesErrorCode.NotEnoughSeats, 409, "NOT_ENOUGH_SEATS")]
    [InlineData(RidesErrorCode.BookingAlreadyExists, 409, "BOOKING_ALREADY_EXISTS")]
    [InlineData(RidesErrorCode.BookingNotPending, 409, "BOOKING_NOT_PENDING")]
    [InlineData(RidesErrorCode.BookingNotCancellable, 409, "BOOKING_NOT_CANCELLABLE")]
    [InlineData(RidesErrorCode.RideHasBookings, 409, "RIDE_HAS_BOOKINGS")]
    [InlineData(RidesErrorCode.ConcurrentUpdate, 409, "CONCURRENT_UPDATE")]
    public void MapsErrorCodeToStatusAndStableCode(RidesErrorCode code, int expectedStatus, string expectedCode)
    {
        Assert.Equal(expectedStatus, RidesExceptionFilterAttribute.ToStatusCode(code));
        Assert.Equal(expectedCode, RidesExceptionFilterAttribute.ToCode(code));
    }

    [Fact]
    public void EveryErrorCodeIsCoveredAbove()
    {
        // Fails when a new code is added without deciding its status and adding it to the theory.
        Assert.Equal(16, Enum.GetValues<RidesErrorCode>().Length);
    }
}
