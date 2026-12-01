namespace Ridesharing.Monolith.Geo.Service.Dto.Request;

public sealed record CalculateRouteRequestDto(
    GeoPointDto StartPoint,
    GeoPointDto EndPoint);
