using Ridesharing.Monolith.Geo.Service.Dto.Request;
using Ridesharing.Monolith.Geo.Service.Dto.Response;

namespace Ridesharing.Monolith.Geo.Service;

public interface IGeoService
{
    Task<CalculatedRouteResponseDto> CalculateRouteAsync(CalculateRouteRequestDto request);
    Task<SavedRouteResponseDto> SaveRouteAsync(SaveRouteRequestDto request);
    Task<NearbyRoutesResponseDto> FindNearbyRoutesAsync(FindNearbyRoutesRequestDto request);
    Task<SearchLocationsResponseDto> SearchLocationsAsync(SearchLocationsRequestDto request);
    Task<RouteDetailsResponseDto?> GetRouteByIdAsync(GetRouteByIdRequestDto request);
}
