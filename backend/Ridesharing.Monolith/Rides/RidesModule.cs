using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ridesharing.Monolith.Rides.Infrastructure.Postgres;

namespace Ridesharing.Monolith.Rides;

public static class RidesModule
{
    public static IServiceCollection AddRidesModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ridesharingdb")
            ?? throw new InvalidOperationException(
                "PostgreSQL connection string 'ridesharingdb' is missing.");

        services.AddDbContext<RidesDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "rides")));

        // Business rules depend on "now" (RB-01, RB-03, RF-11); tests can replace the clock.
        services.TryAddSingleton(TimeProvider.System);

        return services;
    }
}
