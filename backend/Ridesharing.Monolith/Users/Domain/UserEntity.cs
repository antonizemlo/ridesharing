using Microsoft.AspNetCore.Identity;

namespace Ridesharing.Monolith.Users.Domain;

public sealed class UserEntity : IdentityUser<Guid>
{
    public string Name { get; set; } = string.Empty;

    public string Surname { get; set; } = string.Empty;

    public DateTimeOffset RegisteredAtUtc { get; set; }
        = DateTimeOffset.UtcNow;
}