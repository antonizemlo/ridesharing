using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using NetTopologySuite.Geometries;
using Ridesharing.Monolith.Geo.Domain;
using Ridesharing.Monolith.Geo.Infrastructure.Postgres.Tables;

namespace Ridesharing.Monolith.Geo.Infrastructure.Postgres;

public sealed class GeoDbContext(DbContextOptions<GeoDbContext> options) : DbContext(options)
{
    public DbSet<GeoRouteEntity> GeoRoutes => Set<GeoRouteEntity>();

    // EF Core stub translated to PostGIS ST_LineLocatePoint; returns 0.0..1.0 position along the route.
    public static double LineLocatePoint(LineString line, Point point)
    {
        throw new NotSupportedException("This method is intended for use in EF Core LINQ queries only.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("geo");
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.ApplyConfiguration(new GeoRouteTableConfiguration());

        // Map LineLocatePoint -> ST_LineLocatePoint(geometry(line), @point) since route is stored as geography.
        var lineLocatePointMethod = typeof(GeoDbContext)
            .GetMethod(nameof(LineLocatePoint), [typeof(LineString), typeof(Point)])!;

        var dbFunction = modelBuilder.HasDbFunction(lineLocatePointMethod);
        dbFunction.HasParameter("point").HasStoreType("geometry");
        dbFunction.HasTranslation(args =>
        {
            var lineAsGeometry = new SqlFunctionExpression(
                "geometry",
                [args[0]],
                nullable: true,
                argumentsPropagateNullability: [true],
                typeof(Geometry),
                typeMapping: args[1].TypeMapping);

            return new SqlFunctionExpression(
                "ST_LineLocatePoint",
                [lineAsGeometry, args[1]],
                nullable: true,
                argumentsPropagateNullability: [true, true],
                typeof(double),
                typeMapping: null);
        });
    }
}
