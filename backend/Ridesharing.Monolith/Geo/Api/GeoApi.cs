using Ridesharing.Monolith.Geo.Service;
using Ridesharing.Monolith.Geo.Service.Dto.Request;
using Ridesharing.Monolith.Geo.Service.Repositories;

namespace Ridesharing.Monolith.Geo.Api;

public sealed record GeoPoint(double Latitude, double Longitude);

public sealed record GeoRoute(
    Guid Id,
    string StartAddress,
    string EndAddress,
    GeoPoint StartPoint,
    GeoPoint EndPoint,
    IReadOnlyList<GeoPoint> RoutePoints,
    double DistanceMeters,
    double DurationSeconds);

// Public module facade for inter-module communication (no Service DTOs exposed).
public sealed class GeoApi(
    IGeoService geoService,
    ILocationRepository locationRepository)
{
    // Resolves start/end locations by ID, calculates the road route via OSRM, and saves it to PostGIS.
    public async Task<Guid> SaveRouteAsync(string startLocationId, string endLocationId)
    {
        var request = new SaveRouteRequestDto(startLocationId, endLocationId);
        var response = await geoService.SaveRouteAsync(request);
        return response.Id;
    }

    // Returns the saved route (addresses, points, distance, duration) or null when it doesn't exist.
    public async Task<GeoRoute?> GetRouteAsync(Guid routeId)
    {
        var route = await geoService.GetRouteByIdAsync(new GetRouteByIdRequestDto(routeId));

        if (route is null)
        {
            return null;
        }

        return new GeoRoute(
            route.Id,
            route.StartAddress,
            route.EndAddress,
            new GeoPoint(route.StartPoint.Latitude, route.StartPoint.Longitude),
            new GeoPoint(route.EndPoint.Latitude, route.EndPoint.Longitude),
            route.RoutePoints.Select(p => new GeoPoint(p.Latitude, p.Longitude)).ToList(),
            route.DistanceMeters,
            route.DurationSeconds);
    }

    // Resolves coordinates for both location IDs from Meilisearch and returns matching route IDs within radiusKilometers.
    public async Task<IReadOnlyList<Guid>> FindRoutesNearbyAsync(
        string startLocationId,
        string endLocationId,
        double radiusKilometers = 1)
    {
        var startLocation = await locationRepository.FindByIdAsync(startLocationId)
            ?? throw new KeyNotFoundException($"Start location '{startLocationId}' was not found.");

        var endLocation = await locationRepository.FindByIdAsync(endLocationId)
            ?? throw new KeyNotFoundException($"End location '{endLocationId}' was not found.");

        var request = new FindNearbyRoutesRequestDto(
            new GeoPointDto(startLocation.Geo.Lat, startLocation.Geo.Lng),
            new GeoPointDto(endLocation.Geo.Lat, endLocation.Geo.Lng),
            radiusKilometers);

        var response = await geoService.FindNearbyRoutesAsync(request);

        return response.Routes
            .Select(r => r.Id)
            .ToList();
    }
}
