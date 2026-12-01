using System.Globalization;
using System.Net.Http.Json;
using Ridesharing.Monolith.Geo.Domain;
using Ridesharing.Monolith.Geo.Service.Adapters;

namespace Ridesharing.Monolith.Geo.Infrastructure.Osrm;

public sealed class OsrmAdapter(HttpClient httpClient) : IRouteCalculatorAdapter
{
    public async Task<GeoRouteEntity> CalculateRouteAsync(
        double startLatitude,
        double startLongitude,
        double endLatitude,
        double endLongitude,
        CancellationToken cancellationToken = default)
    {
        // Format coordinates with invariant culture so decimals always use '.' regardless of OS locale.
        var startLon = startLongitude.ToString(CultureInfo.InvariantCulture);
        var startLat = startLatitude.ToString(CultureInfo.InvariantCulture);
        var endLon = endLongitude.ToString(CultureInfo.InvariantCulture);
        var endLat = endLatitude.ToString(CultureInfo.InvariantCulture);

        // Request full road geometry in GeoJSON format (OSRM expects lon,lat order).
        var requestUri = $"/route/v1/driving/{startLon},{startLat};{endLon},{endLat}?overview=full&geometries=geojson";

        using var response = await httpClient.GetAsync(requestUri, cancellationToken);
        response.EnsureSuccessStatusCode();

        var osrmResponse = await response.Content.ReadFromJsonAsync<OsrmRouteResponseModel>(cancellationToken)
            ?? throw new InvalidOperationException("OSRM returned an empty response.");

        if (!string.Equals(osrmResponse.Code, "Ok", StringComparison.OrdinalIgnoreCase)
            || osrmResponse.Routes.Count == 0)
        {
            throw new InvalidOperationException(
                $"OSRM failed to calculate route. Code: {osrmResponse.Code}, Message: {osrmResponse.Message}");
        }

        // OSRM returns the optimal route as the first element; GeoJSON coordinates are [lon, lat].
        var firstRoute = osrmResponse.Routes[0];
        var routePoints = firstRoute.Geometry.Coordinates
            .Select(coord => (Latitude: coord[1], Longitude: coord[0]))
            .ToList();

        return GeoRouteEntity.Create(
            startLatitude,
            startLongitude,
            endLatitude,
            endLongitude,
            routePoints,
            firstRoute.Distance,
            firstRoute.Duration);
    }
}
