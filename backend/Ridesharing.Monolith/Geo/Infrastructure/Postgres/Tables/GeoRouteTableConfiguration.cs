using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ridesharing.Monolith.Geo.Domain;

namespace Ridesharing.Monolith.Geo.Infrastructure.Postgres.Tables;

public sealed class GeoRouteTableConfiguration : IEntityTypeConfiguration<GeoRouteEntity>
{
    public void Configure(EntityTypeBuilder<GeoRouteEntity> builder)
    {
        builder.ToTable("geo_routes");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id");

        builder.Property(x => x.StartAddress)
            .HasColumnName("start_address")
            .IsRequired();

        builder.Property(x => x.EndAddress)
            .HasColumnName("end_address")
            .IsRequired();

        // Use PostGIS geography types (SRID 4326) so distance queries operate accurately in meters.
        builder.Property(x => x.StartPoint)
            .HasColumnName("start_point")
            .HasColumnType("geography(Point, 4326)")
            .IsRequired();

        builder.Property(x => x.EndPoint)
            .HasColumnName("end_point")
            .HasColumnType("geography(Point, 4326)")
            .IsRequired();

        builder.Property(x => x.Route)
            .HasColumnName("route")
            .HasColumnType("geography(LineString, 4326)")
            .IsRequired();

        builder.Property(x => x.DistanceMeters)
            .HasColumnName("distance_meters")
            .IsRequired();

        builder.Property(x => x.DurationSeconds)
            .HasColumnName("duration_seconds")
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        // GiST spatial index accelerates ST_DWithin proximity lookups on route geometries.
        builder.HasIndex(x => x.Route)
            .HasMethod("gist");
    }
}
