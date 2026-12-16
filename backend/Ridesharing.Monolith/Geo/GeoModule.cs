using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Geo.Api;
using Ridesharing.Monolith.Geo.Infrastructure.Meilisearch;
using Ridesharing.Monolith.Geo.Infrastructure.Osrm;
using Ridesharing.Monolith.Geo.Infrastructure.Postgres;
using Ridesharing.Monolith.Geo.Service;
using Ridesharing.Monolith.Geo.Service.Adapters;
using Ridesharing.Monolith.Geo.Service.Repositories;

namespace Ridesharing.Monolith.Geo;

public static class GeoModule
{
    public static IServiceCollection AddGeoModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ridesharingdb")
            ?? throw new InvalidOperationException(
                "PostgreSQL connection string 'ridesharingdb' is missing.");

        // Configure EF Core with PostGIS (NetTopologySuite) and module-scoped migration history.
        services.AddDbContext<GeoDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql =>
                {
                    npgsql.UseNetTopologySuite();
                    npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "geo");
                }));

        // Configure OSRM HTTP adapter for road route calculation.
        var osrmOptions = configuration
            .GetSection(OsrmOptions.SectionName)
            .Get<OsrmOptions>() ?? new OsrmOptions();

        services.AddHttpClient<IRouteCalculatorAdapter, OsrmAdapter>(client =>
        {
            client.BaseAddress = new Uri(osrmOptions.BaseUrl);
        });

        // MeilisearchClient itself is registered in Program.cs via Aspire's AddMeilisearchClient.
        var meilisearchOptions = configuration
            .GetSection(MeilisearchOptions.SectionName)
            .Get<MeilisearchOptions>() ?? new MeilisearchOptions();

        services.AddSingleton(meilisearchOptions);
        services.AddScoped<ILocationRepository, MeilisearchRepository>();

        services.AddScoped<IGeoService, GeoService>();
        services.AddScoped<GeoApi>();

        return services;
    }
}
