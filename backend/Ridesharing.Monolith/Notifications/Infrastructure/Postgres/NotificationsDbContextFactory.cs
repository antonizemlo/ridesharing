using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ridesharing.Monolith.Notifications.Infrastructure.Postgres;

// Used only by "dotnet ef migrations"; the runtime DbContext is configured in NotificationsModule.
public sealed class NotificationsDbContextFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("RIDESHARING_MIGRATIONS_CONNECTION")
            ?? "Host=localhost;Database=ridesharingdb;Username=postgres;Password=unused";

        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "notifications"))
            .Options;

        return new NotificationsDbContext(options);
    }
}
