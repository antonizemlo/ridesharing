using Ridesharing.Monolith.Users.Service.Dto.Request;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Service;

public interface IAuthService
{
    Task<RegisterResponseDto> RegisterAsync(
        RegisterRequestDto request);

    Task<LoginResponseDto?> LoginAsync(
        LoginRequestDto request);
}