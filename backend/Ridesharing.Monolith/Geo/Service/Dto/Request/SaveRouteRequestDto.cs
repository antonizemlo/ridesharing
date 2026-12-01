namespace Ridesharing.Monolith.Geo.Service.Dto.Request;

public sealed record SaveRouteRequestDto(
    string StartLocationId,
    string EndLocationId);
