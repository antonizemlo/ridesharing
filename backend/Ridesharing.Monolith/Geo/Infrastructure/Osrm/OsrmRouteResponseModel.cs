using System.Text.Json.Serialization;

namespace Ridesharing.Monolith.Geo.Infrastructure.Osrm;

public sealed class OsrmRouteResponseModel
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("routes")]
    public List<OsrmRouteItemModel> Routes { get; set; } = [];
}

public sealed class OsrmRouteItemModel
{
    [JsonPropertyName("distance")]
    public double Distance { get; set; }

    [JsonPropertyName("duration")]
    public double Duration { get; set; }

    [JsonPropertyName("geometry")]
    public OsrmGeometryModel Geometry { get; set; } = new();
}

public sealed class OsrmGeometryModel
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("coordinates")]
    public List<double[]> Coordinates { get; set; } = [];
}
