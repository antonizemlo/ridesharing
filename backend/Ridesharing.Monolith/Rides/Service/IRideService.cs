using Ridesharing.Monolith.Rides.Service.Dto.Request;
using Ridesharing.Monolith.Rides.Service.Dto.Response;

namespace Ridesharing.Monolith.Rides.Service;

// userId is the authenticated caller (from the access token), never taken from the request body.
public interface IRideService
{
    Task<RideDetailsResponseDto> PublishAsync(Guid userId, PublishRideRequestDto request, CancellationToken cancellationToken = default);

    Task<RidesListResponseDto> SearchAsync(SearchRidesRequestDto request, CancellationToken cancellationToken = default);

    Task<RideDetailsResponseDto> GetDetailsAsync(Guid rideId, CancellationToken cancellationToken = default);

    Task<MyRidesResponseDto> GetMyRidesAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<RideDetailsResponseDto> UpdateAsync(Guid userId, Guid rideId, UpdateRideRequestDto request, CancellationToken cancellationToken = default);

    Task CancelAsync(Guid userId, Guid rideId, CancellationToken cancellationToken = default);
}
