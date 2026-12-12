namespace Ridesharing.Monolith.Geo.Service.Dto.Request;

public sealed record FindNearbyRoutesRequestDto(
    GeoPointDto StartPoint,
    GeoPointDto EndPoint,
    double RadiusKilometers = 1);
