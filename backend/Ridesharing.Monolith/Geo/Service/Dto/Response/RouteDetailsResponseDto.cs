using Ridesharing.Monolith.Geo.Service.Dto.Request;

namespace Ridesharing.Monolith.Geo.Service.Dto.Response;

public sealed record RouteDetailsResponseDto(
    Guid Id,
    string StartAddress,
    string EndAddress,
    GeoPointDto StartPoint,
    GeoPointDto EndPoint,
    IReadOnlyList<GeoPointDto> RoutePoints,
    double DistanceMeters,
    double DurationSeconds,
    DateTime CreatedAtUtc);
