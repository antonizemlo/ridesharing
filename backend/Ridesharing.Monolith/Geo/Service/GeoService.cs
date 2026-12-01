using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Ridesharing.Monolith.Geo.Domain;
using Ridesharing.Monolith.Geo.Infrastructure.Postgres;
using Ridesharing.Monolith.Geo.Service.Adapters;
using Ridesharing.Monolith.Geo.Service.Dto.Request;
using Ridesharing.Monolith.Geo.Service.Dto.Response;
using Ridesharing.Monolith.Geo.Service.Repositories;

namespace Ridesharing.Monolith.Geo.Service;

public sealed class GeoService(
    GeoDbContext dbContext,
    IRouteCalculatorAdapter routeCalculatorAdapter,
    ILocationRepository locationRepository) : IGeoService
{
    public async Task<CalculatedRouteResponseDto> CalculateRouteAsync(CalculateRouteRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.StartPoint);
        ArgumentNullException.ThrowIfNull(request.EndPoint);

        var route = await routeCalculatorAdapter.CalculateRouteAsync(
            request.StartPoint.Latitude,
            request.StartPoint.Longitude,
            request.EndPoint.Latitude,
            request.EndPoint.Longitude);

        return new CalculatedRouteResponseDto(
            ToPointDto(route.StartPoint),
            ToPointDto(route.EndPoint),
            ToPointDtos(route.Route),
            route.DistanceMeters,
            route.DurationSeconds);
    }

    public async Task<SavedRouteResponseDto> SaveRouteAsync(SaveRouteRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.StartLocationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.EndLocationId);

        // Resolve start and end coordinates + labels from Meilisearch by document ID.
        var startLocation = await locationRepository.FindByIdAsync(request.StartLocationId)
            ?? throw new KeyNotFoundException($"Start location '{request.StartLocationId}' was not found.");

        var endLocation = await locationRepository.FindByIdAsync(request.EndLocationId)
            ?? throw new KeyNotFoundException($"End location '{request.EndLocationId}' was not found.");

        // Compute the full road polyline via OSRM, attach addresses, then persist in PostGIS.
        var route = await routeCalculatorAdapter.CalculateRouteAsync(
            startLocation.Geo.Lat,
            startLocation.Geo.Lng,
            endLocation.Geo.Lat,
            endLocation.Geo.Lng);

        route.SetAddresses(startLocation.Label, endLocation.Label);

        dbContext.GeoRoutes.Add(route);
        await dbContext.SaveChangesAsync();

        return new SavedRouteResponseDto(
            route.Id,
            route.StartAddress,
            route.EndAddress,
            ToPointDto(route.StartPoint),
            ToPointDto(route.EndPoint),
            ToPointDtos(route.Route),
            route.DistanceMeters,
            route.DurationSeconds,
            route.CreatedAtUtc);
    }

    public async Task<NearbyRoutesResponseDto> FindNearbyRoutesAsync(FindNearbyRoutesRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.StartPoint);
        ArgumentNullException.ThrowIfNull(request.EndPoint);

        if (request.RadiusKilometers <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                request.RadiusKilometers,
                "Search radius must be greater than zero.");
        }

        var searchStartPoint = GeoRouteEntity.CreatePoint(request.StartPoint.Latitude, request.StartPoint.Longitude);
        var searchEndPoint = GeoRouteEntity.CreatePoint(request.EndPoint.Latitude, request.EndPoint.Longitude);
        var radiusMeters = request.RadiusKilometers * 1000;

        // Filter in PostGIS: both points within radius AND pickup appears before dropoff along the route.
        var routeDtos = await dbContext.GeoRoutes
            .AsNoTracking()
            .Where(r =>
                r.Route.IsWithinDistance(searchStartPoint, radiusMeters)
                && r.Route.IsWithinDistance(searchEndPoint, radiusMeters)
                && GeoDbContext.LineLocatePoint(r.Route, searchStartPoint)
                   < GeoDbContext.LineLocatePoint(r.Route, searchEndPoint))
            .OrderBy(r => r.Route.Distance(searchStartPoint) + r.Route.Distance(searchEndPoint))
            .Select(r => new GeoRouteResponseDto(
                r.Id,
                r.StartAddress,
                r.EndAddress,
                ToPointDto(r.StartPoint),
                ToPointDto(r.EndPoint),
                ToPointDtos(r.Route),
                r.DistanceMeters,
                r.DurationSeconds,
                r.CreatedAtUtc,
                GeoDbContext.LineLocatePoint(r.Route, searchStartPoint),
                GeoDbContext.LineLocatePoint(r.Route, searchEndPoint)))
            .ToListAsync();

        return new NearbyRoutesResponseDto(routeDtos);
    }

    public async Task<SearchLocationsResponseDto> SearchLocationsAsync(SearchLocationsRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var locations = await locationRepository.FindByLabelAsync(request.Label, request.Type);

        var suggestions = locations
            .Select(location => new LocationSuggestionDto(location.Id, location.Label))
            .ToList();

        return new SearchLocationsResponseDto(suggestions);
    }

    public async Task<RouteDetailsResponseDto?> GetRouteByIdAsync(GetRouteByIdRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await dbContext.GeoRoutes
            .AsNoTracking()
            .Where(r => r.Id == request.Id)
            .Select(r => new RouteDetailsResponseDto(
                r.Id,
                r.StartAddress,
                r.EndAddress,
                ToPointDto(r.StartPoint),
                ToPointDto(r.EndPoint),
                ToPointDtos(r.Route),
                r.DistanceMeters,
                r.DurationSeconds,
                r.CreatedAtUtc))
            .SingleOrDefaultAsync();
    }

    private static GeoPointDto ToPointDto(Point point)
    {
        return new GeoPointDto(point.Y, point.X);
    }

    private static List<GeoPointDto> ToPointDtos(LineString route)
    {
        return route.Coordinates
            .Select(c => new GeoPointDto(c.Y, c.X))
            .ToList();
    }
}
