using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ridesharing.Monolith.Geo.Infrastructure.Postgres;
using Ridesharing.Monolith.Rides.Domain;
using Ridesharing.Monolith.Rides.Infrastructure.Postgres;
using Ridesharing.Monolith.Users.Api;

namespace Ridesharing.Tests.Rides.Integration;

public sealed class RidesIntegrationTests(RidesIntegrationTestFixture fixture) : IClassFixture<RidesIntegrationTestFixture>
{
    // Seeded Podlaskie data (see AppHost1/data); the route East -> West runs across Białystok.
    private const string BialystokEastId = "addr_n1519295287";      // ul. Henryka Sienkiewicza 81/3
    private const string BialystokWestId = "addr_n277179479";       // ul. Wiatrakowa 5
    private const string PickupNearEastId = "addr_n2279690410";     // ul. Henryka Sienkiewicza 81/9, ~80 m from start
    private const string DropoffNearWestId = "addr_n277719303";     // ul. Narewska 11, ~400 m from end
    private const string SuwalkiStartId = "addr_n935791805";
    private const string SuwalkiEndId = "addr_n935799639";

    private static readonly TimeZoneInfo WarsawTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    private async Task<Guid> PublishRideAsync(RidesTestUser driver, int seats = 3, DateTimeOffset? departure = null)
    {
        var response = await fixture.PostAsync("/api/rides", driver, new
        {
            startLocationId = BialystokEastId,
            destinationLocationId = BialystokWestId,
            departureAtUtc = departure ?? DateTimeOffset.UtcNow.AddDays(1),
            seats,
            price = 12.50m
        });

        Assert.Equal(HttpStatusCode.Created, response.Status);
        return response.Body.GetProperty("id").GetGuid();
    }

    private async Task<Guid> RequestBookingAsync(Guid rideId, RidesTestUser passenger, int seats = 1)
    {
        var response = await fixture.PostAsync($"/api/rides/{rideId}/bookings", passenger, new { seats });

        Assert.Equal(HttpStatusCode.Created, response.Status);
        Assert.Equal("Pending", response.Body.GetProperty("status").GetString());
        return response.Body.GetProperty("id").GetGuid();
    }

    private async Task<int> AvailableSeatsAsync(Guid rideId)
    {
        return (await fixture.GetAsync($"/api/rides/{rideId}")).Body.GetProperty("availableSeats").GetInt32();
    }

    private async Task<string> BookingStatusAsync(Guid bookingId)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RidesDbContext>();
        return (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId)).Status.ToString();
    }

    private static bool HasRide(JsonElement list, Guid rideId)
    {
        return list.GetProperty("rides").EnumerateArray().Any(r => r.GetProperty("id").GetGuid() == rideId);
    }

    private static Func<JsonElement, bool> ForRide(Guid rideId) => e => e.GetProperty("rideId").GetGuid() == rideId;

    [Fact]
    [Trait("Requirement", "RF-04")]
    [Trait("Requirement", "RF-07")]
    public async Task TC_R_01_PublishRide_ReturnsDetailsWithRouteLabelsAndDriverName()
    {
        var driver = await fixture.RegisterUserAsync("Dorota");

        var rideId = await PublishRideAsync(driver, seats: 4);
        var details = await fixture.GetAsync($"/api/rides/{rideId}");

        Assert.Equal(HttpStatusCode.OK, details.Status);
        Assert.Equal("Dorota", details.Body.GetProperty("driverName").GetString());
        Assert.Contains("Sienkiewicza", details.Body.GetProperty("startLabel").GetString());
        Assert.Contains("Wiatrakowa", details.Body.GetProperty("destinationLabel").GetString());
        Assert.Equal(4, details.Body.GetProperty("availableSeats").GetInt32());
        Assert.Equal("Active", details.Body.GetProperty("status").GetString());

        // RN-06: other users see only the driver's name, never contact details.
        Assert.DoesNotContain(driver.Email, details.Body.GetRawText());
    }

    [Fact]
    [Trait("Requirement", "RB-01")]
    public async Task TC_R_02_InvalidOffer_IsRejected_WithoutSavingARoute()
    {
        var driver = await fixture.RegisterUserAsync("Damian");
        var routesBefore = await CountGeoRoutesAsync();

        var noSeats = await fixture.PostAsync("/api/rides", driver, new
        {
            startLocationId = BialystokEastId, destinationLocationId = BialystokWestId,
            departureAtUtc = DateTimeOffset.UtcNow.AddDays(1), seats = 0, price = 10m
        });
        var past = await fixture.PostAsync("/api/rides", driver, new
        {
            startLocationId = BialystokEastId, destinationLocationId = BialystokWestId,
            departureAtUtc = DateTimeOffset.UtcNow.AddMinutes(-5), seats = 2, price = 10m
        });
        var unknownLocation = await fixture.PostAsync("/api/rides", driver, new
        {
            startLocationId = "addr_does_not_exist", destinationLocationId = BialystokWestId,
            departureAtUtc = DateTimeOffset.UtcNow.AddDays(1), seats = 2, price = 10m
        });

        Assert.Equal((HttpStatusCode.BadRequest, "INVALID_SEATS"), (noSeats.Status, noSeats.Code));
        Assert.Equal((HttpStatusCode.BadRequest, "INVALID_DEPARTURE"), (past.Status, past.Code));
        Assert.Equal((HttpStatusCode.BadRequest, "INVALID_LOCATION"), (unknownLocation.Status, unknownLocation.Code));
        Assert.Equal(routesBefore, await CountGeoRoutesAsync());
    }

    [Fact]
    [Trait("Requirement", "RF-05")]
    [Trait("Requirement", "RF-06")]
    public async Task TC_R_03_Search_FindsRidePassingNearBothAddresses_InTravelDirectionOnly()
    {
        var driver = await fixture.RegisterUserAsync("Szymon");
        var rideId = await PublishRideAsync(driver);
        var otherRegionDriver = await fixture.RegisterUserAsync("Sara");
        var otherRide = await fixture.PostAsync("/api/rides", otherRegionDriver, new
        {
            startLocationId = SuwalkiStartId, destinationLocationId = SuwalkiEndId,
            departureAtUtc = DateTimeOffset.UtcNow.AddDays(1), seats = 2, price = 5m
        });
        var otherRideId = otherRide.Body.GetProperty("id").GetGuid();

        var nearby = await fixture.GetAsync(
            $"/api/rides?startLocationId={PickupNearEastId}&destinationLocationId={DropoffNearWestId}");
        var reversed = await fixture.GetAsync(
            $"/api/rides?startLocationId={DropoffNearWestId}&destinationLocationId={PickupNearEastId}");

        Assert.Equal(HttpStatusCode.OK, nearby.Status);
        Assert.True(HasRide(nearby.Body, rideId));
        Assert.False(HasRide(nearby.Body, otherRideId));
        Assert.Equal("Szymon", nearby.Body.GetProperty("rides").EnumerateArray()
            .Single(r => r.GetProperty("id").GetGuid() == rideId).GetProperty("driverName").GetString());
        Assert.False(HasRide(reversed.Body, rideId));
    }

    [Fact]
    [Trait("Requirement", "RF-06")]
    public async Task TC_R_04_SearchByCity_UsesWiderRadius()
    {
        var driver = await fixture.RegisterUserAsync("Celina");
        var rideId = await PublishRideAsync(driver);
        var places = await fixture.GetAsync("/api/geo/places?label=Bia%C5%82ystok");
        var bialystokId = places.Body.GetProperty("items").EnumerateArray()
            .First(p => p.GetProperty("label").GetString()!.StartsWith("Białystok", StringComparison.Ordinal))
            .GetProperty("id").GetString();

        // The city point is a few km from the route: outside the 1 km address radius, inside the 10 km city one.
        var byCity = await fixture.GetAsync($"/api/rides?startLocationId={bialystokId}&destinationLocationId={DropoffNearWestId}");
        var byCityNarrow = await fixture.GetAsync(
            $"/api/rides?startLocationId={bialystokId}&destinationLocationId={DropoffNearWestId}&radiusKm=0.01");

        Assert.True(HasRide(byCity.Body, rideId));
        Assert.False(HasRide(byCityNarrow.Body, rideId));
    }

    [Fact]
    [Trait("Requirement", "RF-05")]
    public async Task TC_R_05_SearchByDate_UsesPolishCalendarDay_AndOrdersByDeparture()
    {
        var driver = await fixture.RegisterUserAsync("Daria");
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, WarsawTimeZone).DateTime).AddDays(3);

        // 00:30 in Warsaw is still the previous day in UTC; both rides must match the Polish calendar day.
        var lateLocal = day.ToDateTime(new TimeOnly(23, 30));
        var lateDeparture = new DateTimeOffset(lateLocal, WarsawTimeZone.GetUtcOffset(lateLocal));
        var earlyLocal = day.ToDateTime(new TimeOnly(0, 30));
        var earlyDeparture = new DateTimeOffset(earlyLocal, WarsawTimeZone.GetUtcOffset(earlyLocal));

        var lateRide = await PublishRideAsync(driver, departure: lateDeparture);
        var earlyRide = await PublishRideAsync(driver, departure: earlyDeparture);

        var sameDay = await fixture.GetAsync($"/api/rides?date={day:yyyy-MM-dd}");
        var nextDay = await fixture.GetAsync($"/api/rides?date={day.AddDays(1):yyyy-MM-dd}");
        var previousDay = await fixture.GetAsync($"/api/rides?date={day.AddDays(-1):yyyy-MM-dd}");

        Assert.True(HasRide(sameDay.Body, lateRide));
        Assert.True(HasRide(sameDay.Body, earlyRide));
        Assert.False(HasRide(nextDay.Body, lateRide));
        Assert.False(HasRide(previousDay.Body, earlyRide));

        var departures = sameDay.Body.GetProperty("rides").EnumerateArray()
            .Select(r => r.GetProperty("departureAtUtc").GetDateTimeOffset()).ToList();
        Assert.Equal(departures.Order(), departures);
    }

    [Fact]
    [Trait("Requirement", "RF-08")]
    [Trait("Requirement", "RF-09")]
    [Trait("Requirement", "RF-14")]
    public async Task TC_R_06_RequestAndAccept_TakesSeats_PublishesEvents_AndEmailsPassenger()
    {
        var driver = await fixture.RegisterUserAsync("Kamil");
        var passenger = await fixture.RegisterUserAsync("Paulina");
        var rideId = await PublishRideAsync(driver, seats: 3);

        var bookingId = await RequestBookingAsync(rideId, passenger, seats: 2);

        // D3: a request doesn't take seats; the driver sees it with the passenger's name.
        Assert.Equal(3, await AvailableSeatsAsync(rideId));
        var requested = await fixture.WaitForEventAsync("bookings.requested", ForRide(rideId));
        Assert.Equal(bookingId, requested.GetProperty("bookingId").GetGuid());
        Assert.Equal(driver.Id, requested.GetProperty("driverId").GetGuid());
        Assert.Equal(passenger.Id, requested.GetProperty("passengerId").GetGuid());

        var rideBookings = await fixture.GetAsync($"/api/rides/{rideId}/bookings", driver);
        var listed = Assert.Single(rideBookings.Body.GetProperty("bookings").EnumerateArray());
        Assert.Equal("Paulina", listed.GetProperty("passengerName").GetString());
        Assert.Equal("Pending", listed.GetProperty("status").GetString());

        var myRides = await fixture.GetAsync("/api/rides/me", driver);
        var myRide = myRides.Body.GetProperty("rides").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == rideId);
        Assert.Equal(1, myRide.GetProperty("pendingRequests").GetInt32());
        Assert.Equal(0, myRide.GetProperty("occupiedSeats").GetInt32());

        var accepted = await fixture.PostAsync($"/api/bookings/{bookingId}/accept", driver);

        Assert.Equal(HttpStatusCode.OK, accepted.Status);
        Assert.Equal("Accepted", accepted.Body.GetProperty("status").GetString());
        Assert.Equal(1, await AvailableSeatsAsync(rideId));

        var acceptedEvent = await fixture.WaitForEventAsync("bookings.accepted", ForRide(rideId));
        Assert.Equal(2, acceptedEvent.GetProperty("seats").GetInt32());

        var mine = await fixture.GetAsync("/api/bookings/me", passenger);
        var myBooking = Assert.Single(mine.Body.GetProperty("bookings").EnumerateArray());
        Assert.Equal("Accepted", myBooking.GetProperty("status").GetString());
        Assert.Equal("Kamil", myBooking.GetProperty("driverName").GetString());

        // End to end with the notifications module (PT2026AMRS-15).
        await RidesIntegrationTestFixture.WaitUntilAsync(
            async () => (await fixture.GetSubjectsSentToAsync(passenger.Email)).Any(s => s.Contains("Rezerwacja potwierdzona")),
            TimeSpan.FromSeconds(20),
            "the booking accepted email");
        Assert.Contains(await fixture.GetSubjectsSentToAsync(driver.Email), s => s.Contains("Nowa prośba o rezerwację"));
    }

    [Fact]
    [Trait("Requirement", "RB-02")]
    [Trait("Requirement", "RB-03")]
    public async Task TC_R_07_Request_RejectsOwnRide_TooManySeats_AndSecondOpenRequest()
    {
        var driver = await fixture.RegisterUserAsync("Robert");
        var passenger = await fixture.RegisterUserAsync("Renata");
        var rideId = await PublishRideAsync(driver, seats: 2);

        var own = await fixture.PostAsync($"/api/rides/{rideId}/bookings", driver, new { seats = 1 });
        var tooMany = await fixture.PostAsync($"/api/rides/{rideId}/bookings", passenger, new { seats = 3 });
        await RequestBookingAsync(rideId, passenger);
        var second = await fixture.PostAsync($"/api/rides/{rideId}/bookings", passenger, new { seats = 1 });
        var unknownRide = await fixture.PostAsync($"/api/rides/{Guid.NewGuid()}/bookings", passenger, new { seats = 1 });

        Assert.Equal((HttpStatusCode.Conflict, "OWN_RIDE"), (own.Status, own.Code));
        Assert.Equal((HttpStatusCode.Conflict, "NOT_ENOUGH_SEATS"), (tooMany.Status, tooMany.Code));
        Assert.Equal((HttpStatusCode.Conflict, "BOOKING_ALREADY_EXISTS"), (second.Status, second.Code));
        Assert.Equal((HttpStatusCode.NotFound, "RIDE_NOT_FOUND"), (unknownRide.Status, unknownRide.Code));
    }

    [Fact]
    [Trait("Requirement", "RN-03")]
    [Trait("Requirement", "RB-02")]
    public async Task TC_R_08_TC06_ConcurrentAccepts_NeverOverbook()
    {
        var driver = await fixture.RegisterUserAsync("Wiktor");
        var rideId = await PublishRideAsync(driver, seats: 3);
        var bookingIds = new List<Guid>();

        for (var i = 0; i < 10; i++)
        {
            bookingIds.Add(await RequestBookingAsync(rideId, await fixture.RegisterUserAsync($"Pasazer{i}")));
        }

        var results = await Task.WhenAll(bookingIds.Select(id => fixture.PostAsync($"/api/bookings/{id}/accept", driver)));

        Assert.Equal(3, results.Count(r => r.Status == HttpStatusCode.OK));
        Assert.All(results.Where(r => r.Status != HttpStatusCode.OK), r => Assert.Equal("NOT_ENOUGH_SEATS", r.Code));
        Assert.Equal(0, await AvailableSeatsAsync(rideId));

        // Losers stay pending (their transaction was rolled back) and exactly 3 accepted events are sent.
        var statuses = await Task.WhenAll(bookingIds.Select(BookingStatusAsync));
        Assert.Equal(3, statuses.Count(s => s == "Accepted"));
        Assert.Equal(7, statuses.Count(s => s == "Pending"));
        await fixture.WaitForEventAsync("bookings.accepted", ForRide(rideId));
        await RidesIntegrationTestFixture.WaitUntilAsync(
            () => Task.FromResult(fixture.EventsFor("bookings.accepted", ForRide(rideId)).Count == 3),
            TimeSpan.FromSeconds(10),
            "three accepted events");
    }

    [Fact]
    [Trait("Requirement", "RF-15")]
    public async Task TC_R_09_TC09_OnlyOwnersCanManageRidesAndBookings()
    {
        var driver = await fixture.RegisterUserAsync("Olga");
        var passenger = await fixture.RegisterUserAsync("Oskar");
        var stranger = await fixture.RegisterUserAsync("Ignacy");
        var rideId = await PublishRideAsync(driver);
        var bookingId = await RequestBookingAsync(rideId, passenger);

        var forbidden = new[]
        {
            await fixture.PatchAsync($"/api/rides/{rideId}", stranger, new { price = 1m }),
            await fixture.PostAsync($"/api/rides/{rideId}/cancel", stranger),
            await fixture.GetAsync($"/api/rides/{rideId}/bookings", stranger),
            await fixture.GetAsync($"/api/rides/{rideId}/bookings", passenger),
            await fixture.PostAsync($"/api/bookings/{bookingId}/accept", stranger),
            await fixture.PostAsync($"/api/bookings/{bookingId}/accept", passenger),
            await fixture.PostAsync($"/api/bookings/{bookingId}/reject", stranger),
            await fixture.PostAsync($"/api/bookings/{bookingId}/cancel", stranger),
            await fixture.PostAsync($"/api/bookings/{bookingId}/cancel", driver)
        };

        Assert.All(forbidden, r => Assert.Equal((HttpStatusCode.Forbidden, "FORBIDDEN"), (r.Status, r.Code)));
        Assert.Equal("Pending", await BookingStatusAsync(bookingId));
        Assert.Equal(12.50m, (await fixture.GetAsync($"/api/rides/{rideId}")).Body.GetProperty("price").GetDecimal());

        var anonymous = new[]
        {
            await fixture.PostAsync("/api/rides", body: new { seats = 1 }),
            await fixture.GetAsync("/api/rides/me"),
            await fixture.GetAsync("/api/bookings/me"),
            await fixture.PostAsync($"/api/rides/{rideId}/bookings", body: new { seats = 1 }),
            await fixture.PostAsync($"/api/bookings/{bookingId}/accept")
        };

        Assert.All(anonymous, r => Assert.Equal(HttpStatusCode.Unauthorized, r.Status));

        // Unknown ids are 404, not 403.
        var unknown = await fixture.PostAsync($"/api/bookings/{Guid.NewGuid()}/accept", driver);
        Assert.Equal((HttpStatusCode.NotFound, "BOOKING_NOT_FOUND"), (unknown.Status, unknown.Code));
    }

    [Fact]
    [Trait("Requirement", "RF-11")]
    [Trait("Requirement", "RB-05")]
    public async Task TC_R_10_PassengerCancelsAcceptedBooking_ReleasesSeats_OnlyOnce()
    {
        var driver = await fixture.RegisterUserAsync("Celestyn");
        var passenger = await fixture.RegisterUserAsync("Cecylia");
        var rideId = await PublishRideAsync(driver, seats: 2);
        var bookingId = await RequestBookingAsync(rideId, passenger, seats: 2);
        await fixture.PostAsync($"/api/bookings/{bookingId}/accept", driver);
        Assert.Equal(0, await AvailableSeatsAsync(rideId));

        var cancelled = await fixture.PostAsync($"/api/bookings/{bookingId}/cancel", passenger);
        var again = await fixture.PostAsync($"/api/bookings/{bookingId}/cancel", passenger);

        Assert.Equal("CancelledByPassenger", cancelled.Body.GetProperty("status").GetString());
        Assert.Equal(2, await AvailableSeatsAsync(rideId));
        Assert.Equal((HttpStatusCode.Conflict, "BOOKING_NOT_CANCELLABLE"), (again.Status, again.Code));

        var cancelledEvent = await fixture.WaitForEventAsync("bookings.cancelled", ForRide(rideId));
        Assert.Equal(bookingId, cancelledEvent.GetProperty("bookingId").GetGuid());
        Assert.Single(fixture.EventsFor("bookings.cancelled", ForRide(rideId)));
    }

    [Fact]
    [Trait("Requirement", "RF-09")]
    public async Task TC_R_11_RejectedRequest_HoldsNoSeats_AndPassengerCanRequestAgain()
    {
        var driver = await fixture.RegisterUserAsync("Rafał");
        var passenger = await fixture.RegisterUserAsync("Roksana");
        var rideId = await PublishRideAsync(driver, seats: 2);
        var bookingId = await RequestBookingAsync(rideId, passenger);

        var rejected = await fixture.PostAsync($"/api/bookings/{bookingId}/reject", driver);
        var acceptAfterReject = await fixture.PostAsync($"/api/bookings/{bookingId}/accept", driver);
        var cancelAfterReject = await fixture.PostAsync($"/api/bookings/{bookingId}/cancel", passenger);

        Assert.Equal("Rejected", rejected.Body.GetProperty("status").GetString());
        Assert.Equal((HttpStatusCode.Conflict, "BOOKING_NOT_PENDING"), (acceptAfterReject.Status, acceptAfterReject.Code));
        Assert.Equal((HttpStatusCode.Conflict, "BOOKING_NOT_CANCELLABLE"), (cancelAfterReject.Status, cancelAfterReject.Code));
        Assert.Equal(2, await AvailableSeatsAsync(rideId));
        await fixture.WaitForEventAsync("bookings.rejected", ForRide(rideId));

        await RequestBookingAsync(rideId, passenger);
    }

    [Fact]
    [Trait("Requirement", "RB-06")]
    public async Task TC_R_12_RideWithBookings_OnlyPriceCanChange_AndPassengersAreNotified()
    {
        var driver = await fixture.RegisterUserAsync("Edward");
        var passenger = await fixture.RegisterUserAsync("Ewa");
        var rideId = await PublishRideAsync(driver, seats: 3);

        var seatsBeforeBooking = await fixture.PatchAsync($"/api/rides/{rideId}", driver, new { seats = 4 });
        Assert.Equal(4, seatsBeforeBooking.Body.GetProperty("availableSeats").GetInt32());
        Assert.Empty(fixture.EventsFor("rides.updated", ForRide(rideId)));

        await RequestBookingAsync(rideId, passenger);

        var seats = await fixture.PatchAsync($"/api/rides/{rideId}", driver, new { seats = 2 });
        var departure = await fixture.PatchAsync($"/api/rides/{rideId}", driver, new { departureAtUtc = DateTimeOffset.UtcNow.AddDays(2) });
        var route = await fixture.PatchAsync($"/api/rides/{rideId}", driver,
            new { startLocationId = BialystokWestId, destinationLocationId = BialystokEastId });
        var price = await fixture.PatchAsync($"/api/rides/{rideId}", driver, new { price = 9.99m });

        Assert.All(new[] { seats, departure, route }, r =>
            Assert.Equal((HttpStatusCode.Conflict, "RIDE_HAS_BOOKINGS"), (r.Status, r.Code)));
        Assert.Equal(HttpStatusCode.OK, price.Status);
        Assert.Equal(9.99m, price.Body.GetProperty("price").GetDecimal());
        Assert.Equal(4, price.Body.GetProperty("totalSeats").GetInt32());

        var updated = await fixture.WaitForEventAsync("rides.updated", ForRide(rideId));
        Assert.Equal([passenger.Id], updated.GetProperty("passengerIds").EnumerateArray().Select(x => x.GetGuid()));
    }

    [Fact]
    [Trait("Requirement", "RB-07")]
    [Trait("Requirement", "RF-11")]
    public async Task TC_R_13_DriverCancelsRide_CancelsOpenBookings_AndNotifiesTheirPassengers()
    {
        var driver = await fixture.RegisterUserAsync("Zenon");
        var accepted = await fixture.RegisterUserAsync("Zofia");
        var pending = await fixture.RegisterUserAsync("Zuzanna");
        var rejected = await fixture.RegisterUserAsync("Zbigniew");
        var rideId = await PublishRideAsync(driver, seats: 4);

        var acceptedBooking = await RequestBookingAsync(rideId, accepted);
        await fixture.PostAsync($"/api/bookings/{acceptedBooking}/accept", driver);
        var pendingBooking = await RequestBookingAsync(rideId, pending);
        var rejectedBooking = await RequestBookingAsync(rideId, rejected);
        await fixture.PostAsync($"/api/bookings/{rejectedBooking}/reject", driver);

        var cancelled = await fixture.PostAsync($"/api/rides/{rideId}/cancel", driver);

        Assert.Equal(HttpStatusCode.NoContent, cancelled.Status);
        Assert.Equal("Cancelled", (await fixture.GetAsync($"/api/rides/{rideId}")).Body.GetProperty("status").GetString());
        Assert.Equal("CancelledByDriver", await BookingStatusAsync(acceptedBooking));
        Assert.Equal("CancelledByDriver", await BookingStatusAsync(pendingBooking));
        Assert.Equal("Rejected", await BookingStatusAsync(rejectedBooking));

        var rideCancelled = await fixture.WaitForEventAsync("rides.cancelled", ForRide(rideId));
        Assert.Equal(
            new[] { accepted.Id, pending.Id }.Order(),
            rideCancelled.GetProperty("passengerIds").EnumerateArray().Select(x => x.GetGuid()).Order());

        var again = await fixture.PostAsync($"/api/rides/{rideId}/cancel", driver);
        var request = await fixture.PostAsync($"/api/rides/{rideId}/bookings", await fixture.RegisterUserAsync("Late"), new { seats = 1 });
        var search = await fixture.GetAsync("/api/rides");

        Assert.Equal((HttpStatusCode.Conflict, "RIDE_NOT_ACTIVE"), (again.Status, again.Code));
        Assert.Equal((HttpStatusCode.Conflict, "RIDE_NOT_ACTIVE"), (request.Status, request.Code));
        Assert.False(HasRide(search.Body, rideId));
    }

    [Fact]
    [Trait("Requirement", "RN-03")]
    [Trait("Requirement", "RB-07")]
    public async Task TC_R_14_AcceptsRacingWithRideCancellation_LeaveNoOpenBookings()
    {
        var driver = await fixture.RegisterUserAsync("Teodor");
        var passengers = new List<RidesTestUser>();

        for (var i = 0; i < 6; i++)
        {
            passengers.Add(await fixture.RegisterUserAsync($"Wyscig{i}"));
        }

        for (var round = 0; round < 5; round++)
        {
            var rideId = await PublishRideAsync(driver, seats: 8);
            var bookingIds = new List<Guid>();

            foreach (var passenger in passengers)
            {
                bookingIds.Add(await RequestBookingAsync(rideId, passenger));
            }

            var late = await fixture.RegisterUserAsync("Spozniony");
            var operations = bookingIds.Select(id => fixture.PostAsync($"/api/bookings/{id}/accept", driver)).ToList();
            operations.Insert(3, fixture.PostAsync($"/api/rides/{rideId}/cancel", driver));
            operations.Add(fixture.PostAsync($"/api/bookings/{bookingIds[0]}/cancel", passengers[0]));
            operations.Add(fixture.PostAsync($"/api/rides/{rideId}/bookings", late, new { seats = 1 }));

            // SendAsync fails on any 5xx, e.g. a deadlock between the operations.
            await Task.WhenAll(operations);

            var statuses = await Task.WhenAll(bookingIds.Select(BookingStatusAsync));
            Assert.DoesNotContain(statuses, s => s is "Pending" or "Accepted");

            await using var scope = fixture.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RidesDbContext>();
            Assert.False(await db.Bookings.AnyAsync(b => b.RideId == rideId &&
                (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Accepted)));
        }
    }

    [Fact]
    public async Task TC_R_15_UsersApi_GetUserNames_ReturnsNamesOfExistingUsersOnly()
    {
        var first = await fixture.RegisterUserAsync("Ula");
        var second = await fixture.RegisterUserAsync("Urszula");
        var missing = Guid.NewGuid();

        await using var scope = fixture.CreateScope();
        var usersApi = scope.ServiceProvider.GetRequiredService<UsersApi>();

        var names = await usersApi.GetUserNamesAsync([first.Id, second.Id, first.Id, missing]);
        var none = await usersApi.GetUserNamesAsync([]);

        Assert.Equal(2, names.Count);
        Assert.Equal("Ula", names[first.Id]);
        Assert.Equal("Urszula", names[second.Id]);
        Assert.False(names.ContainsKey(missing));
        Assert.Empty(none);
    }

    private async Task<int> CountGeoRoutesAsync()
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GeoDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM geo.geo_routes").SingleAsync();
    }
}
