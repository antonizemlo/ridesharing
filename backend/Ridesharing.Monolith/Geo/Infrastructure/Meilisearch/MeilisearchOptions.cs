namespace Ridesharing.Monolith.Geo.Infrastructure.Meilisearch;

public sealed class MeilisearchOptions
{
    public const string SectionName = "Meilisearch";

    public string CitiesIndexName { get; set; } = "cities";
}
