using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ridesharing.Monolith.Rides.Infrastructure.Postgres;

// Used only by "dotnet ef migrations"; the runtime DbContext is configured in RidesModule.
public sealed class RidesDbContextFactory : IDesignTimeDbContextFactory<RidesDbContext>
{
    public RidesDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("RIDESHARING_MIGRATIONS_CONNECTION")
            ?? "Host=localhost;Database=ridesharingdb;Username=postgres;Password=unused";

        var options = new DbContextOptionsBuilder<RidesDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "rides"))
            .Options;

        return new RidesDbContext(options);
    }
}
