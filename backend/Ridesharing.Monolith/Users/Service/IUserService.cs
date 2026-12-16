using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Service;

public interface IUserService
{
    Task<UserResponseDto?> GetByIdAsync(Guid userId);
}