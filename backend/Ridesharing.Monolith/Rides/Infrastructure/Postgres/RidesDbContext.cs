using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Rides.Domain;
using Ridesharing.Monolith.Rides.Infrastructure.Postgres.Tables;

namespace Ridesharing.Monolith.Rides.Infrastructure.Postgres;

public sealed class RidesDbContext(DbContextOptions<RidesDbContext> options) : DbContext(options)
{
    public DbSet<RideEntity> Rides => Set<RideEntity>();

    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("rides");
        modelBuilder.ApplyConfiguration(new RideTableConfiguration());
        modelBuilder.ApplyConfiguration(new BookingTableConfiguration());
    }
}
