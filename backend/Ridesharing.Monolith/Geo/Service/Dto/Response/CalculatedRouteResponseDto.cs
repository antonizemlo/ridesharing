using Ridesharing.Monolith.Geo.Service.Dto.Request;

namespace Ridesharing.Monolith.Geo.Service.Dto.Response;

public sealed record CalculatedRouteResponseDto(
    GeoPointDto StartPoint,
    GeoPointDto EndPoint,
    IReadOnlyList<GeoPointDto> RoutePoints,
    double DistanceMeters,
    double DurationSeconds);
