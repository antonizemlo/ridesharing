using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ridesharing.Monolith.Rides.Domain;

namespace Ridesharing.Monolith.Rides.Infrastructure.Postgres.Tables;

public sealed class BookingTableConfiguration : IEntityTypeConfiguration<BookingEntity>
{
    public void Configure(EntityTypeBuilder<BookingEntity> builder)
    {
        builder.ToTable("bookings", table =>
        {
            table.HasCheckConstraint("ck_bookings_seats", "seats >= 1");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id");

        builder.Property(x => x.RideId)
            .HasColumnName("ride_id");

        builder.Property(x => x.PassengerId)
            .HasColumnName("passenger_id");

        builder.Property(x => x.Seats)
            .HasColumnName("seats");

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc");

        builder.Property(x => x.UpdatedAtUtc)
            .HasColumnName("updated_at_utc");

        builder.HasOne<RideEntity>()
            .WithMany()
            .HasForeignKey(x => x.RideId)
            .OnDelete(DeleteBehavior.Restrict);

        // One open (pending or accepted) booking per passenger and ride.
        builder.HasIndex(x => new { x.RideId, x.PassengerId })
            .IsUnique()
            .HasFilter("status IN ('Pending', 'Accepted')")
            .HasDatabaseName("ux_bookings_open_per_passenger");

        // "My bookings" (RF-10).
        builder.HasIndex(x => x.PassengerId);
    }
}
