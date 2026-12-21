using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ridesharing.Monolith.Geo.Infrastructure.Postgres;
using Testcontainers.PostgreSql;

namespace Ridesharing.Tests.Geo;

public sealed class GeoIntegrationTestFixture : IAsyncLifetime
{
    private PostgreSqlContainer _postgresContainer = null!;
    private IContainer _osrmContainer = null!;
    private IContainer _meilisearchContainer = null!;
    private WebApplicationFactory<Program> _factory = null!;

    public async ValueTask InitializeAsync()
    {
        var osrmDataPath = FindAppHostDataDirectory("osrm");
        var meilisearchDataPath = FindAppHostDataDirectory("meilisearch");
        const string meilisearchMasterKey = "test-master-key-123456";

        _postgresContainer = new PostgreSqlBuilder()
            .WithImage("postgis/postgis:17-3.5")
            .WithDatabase("Ridesharing.Monolith")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        _osrmContainer = new ContainerBuilder()
            .WithImage("ghcr.io/project-osrm/osrm-backend")
            .WithBindMount(osrmDataPath, "/data", AccessMode.ReadOnly)
            .WithCommand("osrm-routed", "--algorithm", "mld", "/data/podlaskie-261128.osrm")
            .WithPortBinding(5000, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r
                    .ForPort(5000)
                    .ForPath("/nearest/v1/driving/23.1688,53.1325")))
            .Build();

        _meilisearchContainer = new ContainerBuilder()
            .WithImage("getmeili/meilisearch:v1.54.0")
            .WithBindMount(meilisearchDataPath, "/dumps", AccessMode.ReadOnly)
            .WithEnvironment("MEILI_MASTER_KEY", meilisearchMasterKey)
            .WithEnvironment("MEILI_IMPORT_DUMP", "/dumps/seed.dump")
            .WithEnvironment("MEILI_IGNORE_DUMP_IF_DB_EXISTS", "true")
            .WithPortBinding(7700, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r
                    .ForPort(7700)
                    .ForPath("/health")))
            .Build();

        await Task.WhenAll(
            _postgresContainer.StartAsync(),
            _osrmContainer.StartAsync(),
            _meilisearchContainer.StartAsync());

        var osrmBaseUrl = $"http://{_osrmContainer.Hostname}:{_osrmContainer.GetMappedPublicPort(5000)}";
        var meilisearchUrl = $"http://{_meilisearchContainer.Hostname}:{_meilisearchContainer.GetMappedPublicPort(7700)}";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:ridesharingdb", _postgresContainer.GetConnectionString());
                // Users module validates JWT settings on start; tests must not depend on local user-secrets.
                builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789");
                builder.UseSetting("ConnectionStrings:meilisearch", $"Endpoint={meilisearchUrl};MasterKey={meilisearchMasterKey}");
                builder.UseSetting("Osrm:BaseUrl", osrmBaseUrl);
            });

        // Trigger WebApplicationFactory host startup (which auto-applies all migrations in Program.cs).
        _ = _factory.Services;
    }

    public HttpClient CreateClient()
    {
        return _factory.CreateClient();
    }

    public AsyncServiceScope CreateScope()
    {
        return _factory.Services.CreateAsyncScope();
    }

    public async Task ResetDatabaseAsync()
    {
        await using var scope = CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<GeoDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE geo.geo_routes;");
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_meilisearchContainer is not null)
        {
            await _meilisearchContainer.DisposeAsync();
        }

        if (_osrmContainer is not null)
        {
            await _osrmContainer.DisposeAsync();
        }

        if (_postgresContainer is not null)
        {
            await _postgresContainer.DisposeAsync();
        }
    }

    private static string FindAppHostDataDirectory(string toolName)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "AppHost1", "data", toolName);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate 'AppHost1/data/{toolName}' directory in parent hierarchy.");
    }
}
