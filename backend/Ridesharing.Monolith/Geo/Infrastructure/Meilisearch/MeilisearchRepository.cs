using Meilisearch;
using Ridesharing.Monolith.Geo.Service.Repositories;

namespace Ridesharing.Monolith.Geo.Infrastructure.Meilisearch;

public sealed class MeilisearchRepository(
    MeilisearchClient client,
    MeilisearchOptions options) : ILocationRepository
{
    public async Task<IReadOnlyList<LocationDocument>> FindByLabelAsync(
        string label,
        string? type = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        var index = client.Index(options.CitiesIndexName);

        // Restrict full-text search to 'label' and cap results at 5 items.
        var searchQuery = new SearchQuery
        {
            AttributesToSearchOn = ["label"],
            Limit = 5
        };

        // Optionally filter results by exact location type (e.g., "place" or "address").
        if (!string.IsNullOrWhiteSpace(type))
        {
            var escapedType = type.Replace("\\", "\\\\").Replace("\"", "\\\"");
            searchQuery.Filter = $"type = \"{escapedType}\"";
        }

        var result = await index.SearchAsync<LocationDocument>(
            label,
            searchQuery,
            cancellationToken);

        return result.Hits.ToList();
    }

    public async Task<LocationDocument?> FindByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        var index = client.Index(options.CitiesIndexName);

        try
        {
            // Direct primary-key lookup (strict exact match, no typo tolerance).
            return await index.GetDocumentAsync<LocationDocument>(
                id,
                cancellationToken: cancellationToken);
        }
        catch (MeilisearchApiError ex) when (string.Equals(ex.Code, "document_not_found", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }
}
