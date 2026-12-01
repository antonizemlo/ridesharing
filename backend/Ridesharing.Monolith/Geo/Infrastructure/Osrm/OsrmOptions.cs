namespace Ridesharing.Monolith.Geo.Infrastructure.Osrm;

public sealed class OsrmOptions
{
    public const string SectionName = "Osrm";

    public string BaseUrl { get; set; } = "http://localhost:5000";
}
