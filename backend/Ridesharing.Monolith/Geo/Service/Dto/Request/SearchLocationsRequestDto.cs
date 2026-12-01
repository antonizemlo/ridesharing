namespace Ridesharing.Monolith.Geo.Service.Dto.Request;

public sealed record SearchLocationsRequestDto(
    string Label,
    string Type);
