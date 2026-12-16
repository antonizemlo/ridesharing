using Ridesharing.Monolith.Users.Domain;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Service.Adapters;

public interface IAccessTokenAdapter
{
    LoginResponseDto GenerateToken(UserEntity user);
}