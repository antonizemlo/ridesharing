using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Geo.Api;
using Ridesharing.Monolith.Rides.Domain;
using Ridesharing.Monolith.Rides.Infrastructure.Postgres;
using Ridesharing.Monolith.Rides.Service.Dto.Request;
using Ridesharing.Monolith.Rides.Service.Dto.Response;
using Ridesharing.Monolith.Shared.Events;
using Ridesharing.Monolith.Users.Api;

namespace Ridesharing.Monolith.Rides.Service;

public sealed class RideService(
    RidesDbContext dbContext,
    GeoApi geoApi,
    UsersApi usersApi,
    RidesEventPublisher eventPublisher,
    TimeProvider timeProvider) : IRideService
{
    // Search radius around the searched locations: an address is precise, a city covers its area.
    private const double AddressRadiusKm = 1;
    private const double CityRadiusKm = 10;
    private const string CityLocationPrefix = "place_";

    private const int MaxSearchResults = 100;

    private static readonly TimeZoneInfo WarsawTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public async Task<RideDetailsResponseDto> PublishAsync(
        Guid userId,
        PublishRideRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();

        // Validate first so an invalid offer doesn't leave an orphaned route in the Geo module.
        RideEntity.EnsureValidOffer(request.DepartureAtUtc, request.Seats, request.Price, now);

        var route = await SaveRouteAsync(request.StartLocationId, request.DestinationLocationId);
        var ride = RideEntity.Create(userId, route, request.DepartureAtUtc, request.Seats, request.Price, now);

        dbContext.Rides.Add(ride);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await ToDetailsAsync(ride, cancellationToken);
    }

    public async Task<RidesListResponseDto> SearchAsync(
        SearchRidesRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();

        // RF-05: only active rides that haven't departed, ordered by departure.
        var query = dbContext.Rides
            .AsNoTracking()
            .Where(r => r.Status == RideStatus.Active && r.DepartureAtUtc > now);

        var hasStart = !string.IsNullOrWhiteSpace(request.StartLocationId);
        var hasDestination = !string.IsNullOrWhiteSpace(request.DestinationLocationId);

        if (hasStart != hasDestination)
        {
            throw new RidesDomainException(
                RidesErrorCode.InvalidLocation,
                "Provide both start and destination locations, or neither.");
        }

        // RF-06: rides whose route passes near both searched points, pickup before drop-off.
        if (hasStart && hasDestination)
        {
            var radiusKm = request.RadiusKm ?? DefaultRadiusKm(request.StartLocationId!, request.DestinationLocationId!);

            if (radiusKm <= 0)
            {
                throw new RidesDomainException(RidesErrorCode.InvalidLocation, "Search radius must be greater than zero.");
            }

            var routeIds = await FindRoutesNearbyAsync(request.StartLocationId!, request.DestinationLocationId!, radiusKm);
            query = query.Where(r => routeIds.Contains(r.GeoRouteId));
        }

        if (request.Date is not null)
        {
            var (fromUtc, toUtc) = ToUtcDayRange(request.Date.Value);
            query = query.Where(r => r.DepartureAtUtc >= fromUtc && r.DepartureAtUtc < toUtc);
        }

        var rides = await query
            .OrderBy(r => r.DepartureAtUtc)
            .Take(MaxSearchResults)
            .ToListAsync(cancellationToken);

        var driverNames = await usersApi.GetUserNamesAsync(rides.Select(r => r.DriverId), cancellationToken);

        return new RidesListResponseDto(rides
            .Select(r => new RideSummaryResponseDto(
                r.Id,
                r.StartLabel,
                r.DestinationLabel,
                r.DepartureAtUtc,
                r.AvailableSeats,
                r.Price,
                NameOf(driverNames, r.DriverId)))
            .ToList());
    }

    public async Task<RideDetailsResponseDto> GetDetailsAsync(Guid rideId, CancellationToken cancellationToken = default)
    {
        var ride = await dbContext.Rides
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == rideId, cancellationToken)
            ?? throw RideNotFound(rideId);

        return await ToDetailsAsync(ride, cancellationToken);
    }

    public async Task<MyRidesResponseDto> GetMyRidesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // RF-12: own rides with occupied seats; the newest departures first.
        var rides = await dbContext.Rides
            .AsNoTracking()
            .Where(r => r.DriverId == userId)
            .OrderByDescending(r => r.DepartureAtUtc)
            .Select(r => new MyRideResponseDto(
                r.Id,
                r.StartLabel,
                r.DestinationLabel,
                r.DepartureAtUtc,
                r.TotalSeats,
                r.TotalSeats - r.AvailableSeats,
                dbContext.Bookings.Count(b => b.RideId == r.Id && b.Status == BookingStatus.Pending),
                r.Price,
                r.Status.ToString()))
            .ToListAsync(cancellationToken);

        return new MyRidesResponseDto(rides);
    }

    public async Task<RideDetailsResponseDto> UpdateAsync(
        Guid userId,
        Guid rideId,
        UpdateRideRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        RideEntity ride;
        IReadOnlyList<Guid> passengerIds;

        await using (var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // RB-06: the lock keeps new booking requests out until the change is saved,
            // so the open-bookings check below can't be outdated.
            ride = await FindRideForUpdateAsync(rideId, cancellationToken);
            ride.EnsureIsDriver(userId);

            passengerIds = await GetOpenBookingPassengerIdsAsync(rideId, cancellationToken);
            var changesRoute = request.StartLocationId is not null || request.DestinationLocationId is not null;

            if (changesRoute &&
                (string.IsNullOrWhiteSpace(request.StartLocationId) || string.IsNullOrWhiteSpace(request.DestinationLocationId)))
            {
                throw new RidesDomainException(
                    RidesErrorCode.InvalidLocation,
                    "Changing the route requires both start and destination locations.");
            }

            // Check RB-06 and value ranges before saving a new route in the Geo module.
            ride.EnsureCanUpdate(changesRoute, request.DepartureAtUtc, request.Seats, passengerIds.Count > 0, now);
            RideEntity.EnsureValidOffer(
                request.DepartureAtUtc ?? ride.DepartureAtUtc,
                request.Seats ?? ride.TotalSeats,
                request.Price ?? ride.Price,
                now);

            var route = changesRoute
                ? await SaveRouteAsync(request.StartLocationId!, request.DestinationLocationId!)
                : null;

            ride.Update(route, request.DepartureAtUtc, request.Seats, request.Price, passengerIds.Count > 0, now);
            await SaveRideAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // With open bookings only the price can change; passengers are told about it.
        if (passengerIds.Count > 0)
        {
            await eventPublisher.PublishAsync(
                new RideUpdatedEvent(
                    Guid.NewGuid(), now, ride.Id, ride.DriverId, passengerIds,
                    ride.StartLabel, ride.DestinationLabel, ride.DepartureAtUtc),
                cancellationToken);
        }

        return await ToDetailsAsync(ride, cancellationToken);
    }

    public async Task CancelAsync(Guid userId, Guid rideId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        RideEntity ride;
        IReadOnlyList<Guid> passengerIds;

        // RB-07: the ride and all its open bookings are cancelled together.
        await using (var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // The lock makes concurrent requests and accepts wait, then fail on the cancelled ride.
            ride = await FindRideForUpdateAsync(rideId, cancellationToken);
            ride.EnsureIsDriver(userId);
            ride.Cancel(now);
            await SaveRideAsync(cancellationToken);

            passengerIds = await GetOpenBookingPassengerIdsAsync(rideId, cancellationToken);

            await dbContext.Bookings
                .Where(b => b.RideId == rideId &&
                            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Accepted))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(b => b.Status, BookingStatus.CancelledByDriver)
                        .SetProperty(b => b.UpdatedAtUtc, now),
                    cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        if (passengerIds.Count > 0)
        {
            await eventPublisher.PublishAsync(
                new RideCancelledEvent(
                    Guid.NewGuid(), now, ride.Id, ride.DriverId, passengerIds,
                    ride.StartLabel, ride.DestinationLabel, ride.DepartureAtUtc),
                cancellationToken);
        }
    }

    private async Task<RideEntity> FindRideForUpdateAsync(Guid rideId, CancellationToken cancellationToken)
    {
        return await dbContext.LockRideForUpdate(rideId).SingleOrDefaultAsync(cancellationToken)
            ?? throw RideNotFound(rideId);
    }

    private async Task<IReadOnlyList<Guid>> GetOpenBookingPassengerIdsAsync(Guid rideId, CancellationToken cancellationToken)
    {
        return await dbContext.Bookings
            .Where(b => b.RideId == rideId &&
                        (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Accepted))
            .Select(b => b.PassengerId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    // xmin concurrency token: a booking accepted meanwhile makes this save fail instead of overwriting seats.
    private async Task SaveRideAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new RidesDomainException(
                RidesErrorCode.ConcurrentUpdate,
                "The ride was changed by someone else. Reload it and try again.");
        }
    }

    private async Task<RideRoute> SaveRouteAsync(string startLocationId, string destinationLocationId)
    {
        try
        {
            var routeId = await geoApi.SaveRouteAsync(startLocationId, destinationLocationId);
            var route = await geoApi.GetRouteAsync(routeId)
                ?? throw new InvalidOperationException($"Route {routeId} was saved but can't be read.");

            return new RideRoute(routeId, startLocationId, destinationLocationId, route.StartAddress, route.EndAddress);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException)
        {
            throw new RidesDomainException(RidesErrorCode.InvalidLocation, ex.Message);
        }
    }

    private async Task<IReadOnlyList<Guid>> FindRoutesNearbyAsync(string startLocationId, string destinationLocationId, double radiusKm)
    {
        try
        {
            return await geoApi.FindRoutesNearbyAsync(startLocationId, destinationLocationId, radiusKm);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException)
        {
            throw new RidesDomainException(RidesErrorCode.InvalidLocation, ex.Message);
        }
    }

    private static double DefaultRadiusKm(string startLocationId, string destinationLocationId)
    {
        var anyCity = startLocationId.StartsWith(CityLocationPrefix, StringComparison.Ordinal) ||
                      destinationLocationId.StartsWith(CityLocationPrefix, StringComparison.Ordinal);

        return anyCity ? CityRadiusKm : AddressRadiusKm;
    }

    // A calendar day in Polish local time, as a UTC range [from, to).
    private static (DateTimeOffset FromUtc, DateTimeOffset ToUtc) ToUtcDayRange(DateOnly date)
    {
        var startLocal = date.ToDateTime(TimeOnly.MinValue);
        var endLocal = date.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return (
            new DateTimeOffset(startLocal, WarsawTimeZone.GetUtcOffset(startLocal)).ToUniversalTime(),
            new DateTimeOffset(endLocal, WarsawTimeZone.GetUtcOffset(endLocal)).ToUniversalTime());
    }

    private async Task<RideDetailsResponseDto> ToDetailsAsync(RideEntity ride, CancellationToken cancellationToken)
    {
        var names = await usersApi.GetUserNamesAsync([ride.DriverId], cancellationToken);

        return new RideDetailsResponseDto(
            ride.Id,
            ride.DriverId,
            NameOf(names, ride.DriverId),
            ride.GeoRouteId,
            ride.StartLocationId,
            ride.DestinationLocationId,
            ride.StartLabel,
            ride.DestinationLabel,
            ride.DepartureAtUtc,
            ride.TotalSeats,
            ride.AvailableSeats,
            ride.Price,
            ride.Status.ToString());
    }

    // A deleted user has no name; the ride is still shown.
    private static string NameOf(IReadOnlyDictionary<Guid, string> names, Guid userId)
    {
        return names.TryGetValue(userId, out var name) ? name : string.Empty;
    }

    private static RidesDomainException RideNotFound(Guid rideId)
    {
        return new RidesDomainException(RidesErrorCode.RideNotFound, $"Ride {rideId} was not found.");
    }
}
