using Ridesharing.Monolith.Geo.Domain;

namespace Ridesharing.Monolith.Geo.Service.Adapters;

public interface IRouteCalculatorAdapter
{
    Task<GeoRouteEntity> CalculateRouteAsync(
        double startLatitude,
        double startLongitude,
        double endLatitude,
        double endLongitude,
        CancellationToken cancellationToken = default);
}
