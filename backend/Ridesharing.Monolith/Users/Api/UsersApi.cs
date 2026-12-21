using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Users.Infrastructure.Postgres;

namespace Ridesharing.Monolith.Users.Api;

public sealed record UserContact(Guid Id, string Email, string Name);

public sealed class UsersApi(
    UsersDbContext dbContext)
{
    public Task<bool> UserExistsAsync(Guid userId)
    {
        return dbContext.Users
            .AnyAsync(x => x.Id == userId);
    }

    // Contact data for modules that message users (e.g. Notifications); null when the user doesn't exist.
    public async Task<UserContact?> GetUserContactAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new { x.Id, x.Email, x.Name })
            .SingleOrDefaultAsync(cancellationToken);

        // Email is nullable in Identity; without it the user can't be contacted.
        if (user is null || string.IsNullOrWhiteSpace(user.Email))
        {
            return null;
        }

        return new UserContact(user.Id, user.Email, user.Name);
    }

    // First names for displaying users to others (e.g. driver on a ride); no emails (RN-06).
    // Unknown ids are left out of the result.
    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();

        if (ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await dbContext.Users
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
    }
}