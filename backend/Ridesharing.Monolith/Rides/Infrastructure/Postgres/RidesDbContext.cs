using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Rides.Domain;
using Ridesharing.Monolith.Rides.Infrastructure.Postgres.Tables;

namespace Ridesharing.Monolith.Rides.Infrastructure.Postgres;

public sealed class RidesDbContext(DbContextOptions<RidesDbContext> options) : DbContext(options)
{
    public DbSet<RideEntity> Rides => Set<RideEntity>();

    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();

    // Row locks for use inside a transaction. Every operation locks the ride row before its bookings,
    // so concurrent operations on one ride wait for each other instead of deadlocking.
    // xmin is a system column that SELECT * doesn't return; the Version concurrency token needs it.

    // Exclusive: changing the ride or its seats.
    public IQueryable<RideEntity> LockRideForUpdate(Guid rideId)
    {
        return Rides.FromSql($"SELECT *, xmin FROM rides.rides WHERE id = {rideId} FOR UPDATE");
    }

    // Shared: adding a booking request; waits for ride changes and blocks them until the request is saved.
    public IQueryable<RideEntity> LockRideForShare(Guid rideId)
    {
        return Rides.FromSql($"SELECT *, xmin FROM rides.rides WHERE id = {rideId} FOR SHARE");
    }

    public IQueryable<BookingEntity> LockBookingForUpdate(Guid bookingId)
    {
        return Bookings.FromSql($"SELECT * FROM rides.bookings WHERE id = {bookingId} FOR UPDATE");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("rides");
        modelBuilder.ApplyConfiguration(new RideTableConfiguration());
        modelBuilder.ApplyConfiguration(new BookingTableConfiguration());
    }
}
