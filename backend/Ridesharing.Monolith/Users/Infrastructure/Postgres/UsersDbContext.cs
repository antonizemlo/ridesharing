using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Users.Domain;
using Ridesharing.Monolith.Users.Infrastructure.Postgres.Tables;

namespace Ridesharing.Monolith.Users.Infrastructure.Postgres;

public sealed class UsersDbContext(
    DbContextOptions<UsersDbContext> options)
    : IdentityUserContext<UserEntity, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("users");

        modelBuilder.ApplyConfiguration(new UserTableConfiguration());
        modelBuilder.ApplyConfiguration(new UserClaimTableConfiguration());
        modelBuilder.ApplyConfiguration(new UserLoginTableConfiguration());
        modelBuilder.ApplyConfiguration(new UserTokenTableConfiguration());
    }
}