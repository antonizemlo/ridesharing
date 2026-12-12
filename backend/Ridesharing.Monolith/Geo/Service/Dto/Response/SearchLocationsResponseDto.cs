namespace Ridesharing.Monolith.Geo.Service.Dto.Response;

public sealed record SearchLocationsResponseDto(
    IReadOnlyList<LocationSuggestionDto> Items);
