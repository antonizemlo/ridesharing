namespace Ridesharing.Monolith.Geo.Service.Dto.Response;

public sealed record NearbyRoutesResponseDto(
    IReadOnlyList<GeoRouteResponseDto> Routes);
