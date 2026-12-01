using System.Text.Json.Serialization;

namespace Ridesharing.Monolith.Geo.Service.Repositories;

public sealed class LocationDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("_geo")]
    public LocationGeoDocument Geo { get; set; } = new();
}

public sealed class LocationGeoDocument
{
    [JsonPropertyName("lat")]
    public double Lat { get; set; }

    [JsonPropertyName("lng")]
    public double Lng { get; set; }
}

public interface ILocationRepository
{
    Task<IReadOnlyList<LocationDocument>> FindByLabelAsync(
        string label,
        string? type = null,
        CancellationToken cancellationToken = default);

    Task<LocationDocument?> FindByIdAsync(
        string id,
        CancellationToken cancellationToken = default);
}
