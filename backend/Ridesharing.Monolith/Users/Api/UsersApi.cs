using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Users.Infrastructure.Postgres;

namespace Ridesharing.Monolith.Users.Api;

public sealed class UsersApi(
    UsersDbContext dbContext)
{
    public Task<bool> UserExistsAsync(Guid userId)
    {
        return dbContext.Users
            .AnyAsync(x => x.Id == userId);
    }
}