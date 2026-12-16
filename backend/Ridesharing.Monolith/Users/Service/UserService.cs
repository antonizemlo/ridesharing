using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Users.Infrastructure.Postgres;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Service;

public sealed class UserService(
    UsersDbContext dbContext) : IUserService
{
    public async Task<UserResponseDto?> GetByIdAsync(
        Guid userId)
    {
        return await dbContext.Users
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new UserResponseDto
            {
                Id = x.Id,
                Username = x.UserName!,
                Email = x.Email!,
                Name = x.Name,
                Surname = x.Surname,
                RegisteredAtUtc = x.RegisteredAtUtc
            })
            .FirstOrDefaultAsync();
    }
}