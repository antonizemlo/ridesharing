namespace Ridesharing.Monolith.Rides.Service.Dto.Response;

public sealed record RideSummaryResponseDto(
    Guid Id,
    string StartLabel,
    string DestinationLabel,
    DateTimeOffset DepartureAtUtc,
    int AvailableSeats,
    decimal Price,
    string DriverName);

public sealed record RidesListResponseDto(IReadOnlyList<RideSummaryResponseDto> Rides);
