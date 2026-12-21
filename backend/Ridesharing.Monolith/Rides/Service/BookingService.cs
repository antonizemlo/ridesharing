using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ridesharing.Monolith.Rides.Domain;
using Ridesharing.Monolith.Rides.Infrastructure.Postgres;
using Ridesharing.Monolith.Rides.Service.Dto.Request;
using Ridesharing.Monolith.Rides.Service.Dto.Response;
using Ridesharing.Monolith.Shared.Events;
using Ridesharing.Monolith.Users.Api;

namespace Ridesharing.Monolith.Rides.Service;

// Status changes are conditional UPDATEs, so two concurrent requests can't both succeed (RN-03, TC-06):
// the database, not a stale read, decides whether a booking is still pending and a seat is still free.
public sealed class BookingService(
    RidesDbContext dbContext,
    UsersApi usersApi,
    RidesEventPublisher eventPublisher,
    TimeProvider timeProvider) : IBookingService
{
    private const string OpenBookingPerPassengerIndex = "ux_bookings_open_per_passenger";

    public async Task<BookingResponseDto> RequestAsync(
        Guid userId,
        Guid rideId,
        RequestBookingRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        RideEntity ride;
        BookingEntity booking;

        await using (var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // The shared lock makes a concurrent ride edit or cancellation either finish first (and the request
            // is checked against its result) or wait and then see this request as an open booking (RB-06, RB-07).
            ride = await dbContext.LockRideForShare(rideId)
                .AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw RideNotFound(rideId);

            // D3: a request doesn't take seats yet; it only has to fit the current availability.
            booking = BookingEntity.Request(ride, userId, request.Seats, now);
            dbContext.Bookings.Add(booking);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: OpenBookingPerPassengerIndex
            })
            {
                // D7: one open booking per passenger and ride.
                throw new RidesDomainException(
                    RidesErrorCode.BookingAlreadyExists,
                    "You already have an open booking for this ride.");
            }

            await transaction.CommitAsync(cancellationToken);
        }

        await eventPublisher.PublishAsync(
            new BookingRequestedEvent(
                Guid.NewGuid(), now, booking.Id, ride.Id, booking.PassengerId, ride.DriverId,
                ride.StartLabel, ride.DestinationLabel, ride.DepartureAtUtc, booking.Seats),
            cancellationToken);

        return ToResponse(booking);
    }

    public async Task<RideBookingsResponseDto> GetRideBookingsAsync(
        Guid userId,
        Guid rideId,
        CancellationToken cancellationToken = default)
    {
        var ride = await FindRideAsync(rideId, cancellationToken);
        ride.EnsureIsDriver(userId);

        var bookings = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.RideId == rideId)
            .OrderBy(b => b.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var names = await usersApi.GetUserNamesAsync(bookings.Select(b => b.PassengerId), cancellationToken);

        return new RideBookingsResponseDto(bookings
            .Select(b => new RideBookingResponseDto(
                b.Id,
                names.TryGetValue(b.PassengerId, out var name) ? name : string.Empty,
                b.Seats,
                b.Status.ToString(),
                b.CreatedAtUtc,
                b.UpdatedAtUtc))
            .ToList());
    }

    public async Task<MyBookingsResponseDto> GetMyBookingsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.PassengerId == userId)
            .Join(dbContext.Rides, b => b.RideId, r => r.Id, (b, r) => new { Booking = b, Ride = r })
            .OrderByDescending(x => x.Ride.DepartureAtUtc)
            .ToListAsync(cancellationToken);

        var names = await usersApi.GetUserNamesAsync(rows.Select(x => x.Ride.DriverId), cancellationToken);

        return new MyBookingsResponseDto(rows
            .Select(x => new MyBookingResponseDto(
                x.Booking.Id,
                x.Ride.Id,
                x.Ride.StartLabel,
                x.Ride.DestinationLabel,
                x.Ride.DepartureAtUtc,
                names.TryGetValue(x.Ride.DriverId, out var name) ? name : string.Empty,
                x.Booking.Seats,
                x.Ride.Price,
                x.Booking.Status.ToString(),
                x.Ride.Status.ToString(),
                x.Booking.CreatedAtUtc))
            .ToList());
    }

    public async Task<BookingResponseDto> AcceptAsync(Guid userId, Guid bookingId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var (booking, ride) = await FindBookingWithRideAsync(bookingId, cancellationToken);
        booking.EnsureCanBeDecidedBy(ride, userId, now);

        // RB-04: the booking and the seat count change together or not at all.
        // The ride row is updated (and so locked) first, like in every other operation on this ride.
        await using (var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // RB-02: never more accepted seats than the ride has; also re-checks RB-03 at write time.
            var seatsTaken = await dbContext.Rides
                .Where(r => r.Id == ride.Id &&
                            r.Status == RideStatus.Active &&
                            r.DepartureAtUtc > now &&
                            r.AvailableSeats >= booking.Seats)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(r => r.AvailableSeats, r => r.AvailableSeats - booking.Seats),
                    cancellationToken);

            if (seatsTaken == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                throw await SeatsNotTakenAsync(ride.Id, booking.Seats, now, cancellationToken);
            }

            // Rolled back with the seats if the booking was decided or cancelled meanwhile.
            await ChangePendingStatusAsync(bookingId, BookingStatus.Accepted, now, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        await eventPublisher.PublishAsync(
            new BookingAcceptedEvent(
                Guid.NewGuid(), now, booking.Id, ride.Id, booking.PassengerId, ride.DriverId,
                ride.StartLabel, ride.DestinationLabel, ride.DepartureAtUtc, booking.Seats),
            cancellationToken);

        return await GetBookingAsync(bookingId, cancellationToken);
    }

    public async Task<BookingResponseDto> RejectAsync(Guid userId, Guid bookingId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var (booking, ride) = await FindBookingWithRideAsync(bookingId, cancellationToken);
        booking.EnsureCanBeDecidedBy(ride, userId, now);

        // Pending requests hold no seats (D3), so the ride doesn't change.
        await ChangePendingStatusAsync(bookingId, BookingStatus.Rejected, now, cancellationToken);

        await eventPublisher.PublishAsync(
            new BookingRejectedEvent(
                Guid.NewGuid(), now, booking.Id, ride.Id, booking.PassengerId, ride.DriverId,
                ride.StartLabel, ride.DestinationLabel, ride.DepartureAtUtc, booking.Seats),
            cancellationToken);

        return await GetBookingAsync(bookingId, cancellationToken);
    }

    public async Task<BookingResponseDto> CancelAsync(Guid userId, Guid bookingId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var (current, _) = await FindBookingWithRideAsync(bookingId, cancellationToken);
        BookingEntity booking;
        RideEntity ride;

        await using (var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // Lock the ride, then the booking, and re-read both: the seats to release must match the status
            // the booking really has now (a concurrent accept waits, then finds the booking not pending).
            ride = await dbContext.LockRideForUpdate(current.RideId)
                .AsNoTracking()
                .SingleAsync(cancellationToken);

            booking = await dbContext.LockBookingForUpdate(bookingId)
                .AsNoTracking()
                .SingleAsync(cancellationToken);

            // RF-11, RB-05: only the passenger, only an open booking, only before departure.
            booking.EnsureCanBeCancelledBy(ride, userId, now);

            await dbContext.Bookings
                .Where(b => b.Id == bookingId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(b => b.Status, BookingStatus.CancelledByPassenger)
                        .SetProperty(b => b.UpdatedAtUtc, now),
                    cancellationToken);

            // An accepted booking returns its seats to the ride (RB-04).
            if (booking.Status == BookingStatus.Accepted)
            {
                await dbContext.Rides
                    .Where(r => r.Id == ride.Id)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(r => r.AvailableSeats, r => r.AvailableSeats + booking.Seats),
                        cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        await eventPublisher.PublishAsync(
            new BookingCancelledEvent(
                Guid.NewGuid(), now, booking.Id, ride.Id, booking.PassengerId, ride.DriverId,
                ride.StartLabel, ride.DestinationLabel, ride.DepartureAtUtc, booking.Seats),
            cancellationToken);

        return await GetBookingAsync(bookingId, cancellationToken);
    }

    // Changes the status only if the booking is still pending; otherwise someone decided it meanwhile.
    private async Task ChangePendingStatusAsync(
        Guid bookingId,
        BookingStatus status,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var changed = await dbContext.Bookings
            .Where(b => b.Id == bookingId && b.Status == BookingStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(b => b.Status, status)
                    .SetProperty(b => b.UpdatedAtUtc, now),
                cancellationToken);

        if (changed == 0)
        {
            throw new RidesDomainException(
                RidesErrorCode.BookingNotPending,
                "Only pending bookings can be accepted or rejected.");
        }
    }

    // Explains why the conditional seat update matched no row: the ride closed meanwhile, or seats ran out.
    private async Task<RidesDomainException> SeatsNotTakenAsync(
        Guid rideId,
        int seats,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ride = await FindRideAsync(rideId, cancellationToken);

        try
        {
            ride.EnsureIsOpenForBookings(now);
        }
        catch (RidesDomainException ex)
        {
            return ex;
        }

        return new RidesDomainException(
            RidesErrorCode.NotEnoughSeats,
            $"Only {ride.AvailableSeats} seat(s) are available, {seats} requested.");
    }

    private async Task<RideEntity> FindRideAsync(Guid rideId, CancellationToken cancellationToken)
    {
        return await dbContext.Rides
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == rideId, cancellationToken)
            ?? throw RideNotFound(rideId);
    }

    private async Task<(BookingEntity Booking, RideEntity Ride)> FindBookingWithRideAsync(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var row = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Id == bookingId)
            .Join(dbContext.Rides, b => b.RideId, r => r.Id, (b, r) => new { Booking = b, Ride = r })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw BookingNotFound(bookingId);

        return (row.Booking, row.Ride);
    }

    private async Task<BookingResponseDto> GetBookingAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .SingleAsync(b => b.Id == bookingId, cancellationToken);

        return ToResponse(booking);
    }

    private static BookingResponseDto ToResponse(BookingEntity booking)
    {
        return new BookingResponseDto(
            booking.Id,
            booking.RideId,
            booking.Seats,
            booking.Status.ToString(),
            booking.CreatedAtUtc,
            booking.UpdatedAtUtc);
    }

    private static RidesDomainException RideNotFound(Guid rideId)
    {
        return new RidesDomainException(RidesErrorCode.RideNotFound, $"Ride {rideId} was not found.");
    }

    private static RidesDomainException BookingNotFound(Guid bookingId)
    {
        return new RidesDomainException(RidesErrorCode.BookingNotFound, $"Booking {bookingId} was not found.");
    }
}
