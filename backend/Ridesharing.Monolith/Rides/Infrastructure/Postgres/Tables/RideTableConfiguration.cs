using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ridesharing.Monolith.Rides.Domain;

namespace Ridesharing.Monolith.Rides.Infrastructure.Postgres.Tables;

public sealed class RideTableConfiguration : IEntityTypeConfiguration<RideEntity>
{
    public void Configure(EntityTypeBuilder<RideEntity> builder)
    {
        builder.ToTable("rides", table =>
        {
            // Last line of defence against overbooking (RB-02, RN-03) and invalid offers (RB-01).
            table.HasCheckConstraint("ck_rides_available_seats", "available_seats >= 0 AND available_seats <= total_seats");
            table.HasCheckConstraint("ck_rides_total_seats", "total_seats >= 1");
            table.HasCheckConstraint("ck_rides_price", "price >= 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id");

        builder.Property(x => x.DriverId)
            .HasColumnName("driver_id");

        builder.Property(x => x.GeoRouteId)
            .HasColumnName("geo_route_id");

        builder.Property(x => x.StartLocationId)
            .HasColumnName("start_location_id")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.DestinationLocationId)
            .HasColumnName("destination_location_id")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.StartLabel)
            .HasColumnName("start_label")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.DestinationLabel)
            .HasColumnName("destination_label")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.DepartureAtUtc)
            .HasColumnName("departure_at_utc");

        builder.Property(x => x.TotalSeats)
            .HasColumnName("total_seats");

        builder.Property(x => x.AvailableSeats)
            .HasColumnName("available_seats");

        builder.Property(x => x.Price)
            .HasColumnName("price")
            .HasPrecision(10, 2);

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc");

        // PostgreSQL xmin as optimistic concurrency token: an edit based on stale data
        // (e.g. a booking was accepted meanwhile) fails instead of overwriting seat counts.
        builder.Property<uint>("Version")
            .IsRowVersion();

        // Listing and search: active rides ordered by departure (RF-05, RN-01).
        builder.HasIndex(x => new { x.Status, x.DepartureAtUtc });
        builder.HasIndex(x => x.GeoRouteId);
        builder.HasIndex(x => x.DriverId);
    }
}
