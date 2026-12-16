using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ridesharing.Monolith.Users.Infrastructure.Postgres;

public sealed class UsersDbContextFactory
    : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "RIDESHARING_MIGRATIONS_CONNECTION")
            ?? "Host=localhost;Database=ridesharingdb;Username=postgres;Password=unused";

        var options = new DbContextOptionsBuilder<UsersDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    "users"))
            .Options;

        return new UsersDbContext(options);
    }
}