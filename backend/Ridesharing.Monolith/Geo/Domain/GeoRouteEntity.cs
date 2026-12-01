using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Ridesharing.Monolith.Geo.Domain;

public sealed class GeoRouteEntity
{
    // WGS 84 (SRID 4326) geometry factory matching PostGIS geography columns.
    private static readonly GeometryFactory GeometryFactory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public Guid Id { get; private set; }
    public string StartAddress { get; private set; } = string.Empty;
    public string EndAddress { get; private set; } = string.Empty;
    public Point StartPoint { get; private set; } = null!;
    public Point EndPoint { get; private set; } = null!;
    public LineString Route { get; private set; } = null!;
    public double DistanceMeters { get; private set; }
    public double DurationSeconds { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private GeoRouteEntity()
    {
    }

    public static GeoRouteEntity Create(
        double startLatitude,
        double startLongitude,
        double endLatitude,
        double endLongitude,
        IReadOnlyList<(double Latitude, double Longitude)> routePoints,
        double distanceMeters,
        double durationSeconds,
        string startAddress = "",
        string endAddress = "")
    {
        if (routePoints is null || routePoints.Count < 2)
        {
            throw new ArgumentException("Route must contain at least 2 points.", nameof(routePoints));
        }

        if (distanceMeters < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceMeters), distanceMeters, "Distance cannot be negative.");
        }

        if (durationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds), durationSeconds, "Duration cannot be negative.");
        }

        var startPoint = CreatePoint(startLatitude, startLongitude);
        var endPoint = CreatePoint(endLatitude, endLongitude);

        // NetTopologySuite uses (X = Longitude, Y = Latitude) coordinate order.
        var coordinates = routePoints
            .Select(p =>
            {
                ValidateCoordinates(p.Latitude, p.Longitude);
                return new Coordinate(p.Longitude, p.Latitude);
            })
            .ToArray();

        return new GeoRouteEntity
        {
            Id = Guid.NewGuid(),
            StartAddress = startAddress ?? string.Empty,
            EndAddress = endAddress ?? string.Empty,
            StartPoint = startPoint,
            EndPoint = endPoint,
            Route = GeometryFactory.CreateLineString(coordinates),
            DistanceMeters = distanceMeters,
            DurationSeconds = durationSeconds,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    public void SetAddresses(string startAddress, string endAddress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(endAddress);

        StartAddress = startAddress;
        EndAddress = endAddress;
    }

    public static Point CreatePoint(double latitude, double longitude)
    {
        ValidateCoordinates(latitude, longitude);
        return GeometryFactory.CreatePoint(new Coordinate(longitude, latitude));
    }

    private static void ValidateCoordinates(double latitude, double longitude)
    {
        if (latitude is < -90 or > 90)
        {
            throw new ArgumentOutOfRangeException(nameof(latitude), latitude, "Latitude must be between -90 and 90.");
        }

        if (longitude is < -180 or > 180)
        {
            throw new ArgumentOutOfRangeException(nameof(longitude), longitude, "Longitude must be between -180 and 180.");
        }
    }
}
