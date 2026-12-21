using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Ridesharing.Tests.Rides.Integration;

public sealed record RidesTestUser(Guid Id, string Name, string Email, string Token);

public sealed record ApiResponse(HttpStatusCode Status, JsonElement Body)
{
    public string Code => Body.GetProperty("code").GetString()!;
}

public sealed record CapturedEvent(string Type, JsonElement Body);

// Runs the whole app against real Postgres/PostGIS, OSRM, Meilisearch (seeded Podlaskie data), RabbitMQ and Mailpit.
// A test queue bound to the events exchange captures every published integration event.
public sealed class RidesIntegrationTestFixture : IAsyncLifetime
{
    private const string MeilisearchMasterKey = "test-master-key-123456";
    private const string EventsExchange = "ridesharing.events";
    private const int MailpitSmtpPort = 1025;
    private const int MailpitHttpPort = 8025;

    private readonly ConcurrentQueue<CapturedEvent> _events = new();

    private PostgreSqlContainer _postgresContainer = null!;
    private RabbitMqContainer _rabbitMqContainer = null!;
    private IContainer _osrmContainer = null!;
    private IContainer _meilisearchContainer = null!;
    private IContainer _mailpitContainer = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _mailpitClient = null!;
    private IChannel _eventsChannel = null!;

    public HttpClient ApiClient { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _postgresContainer = new PostgreSqlBuilder()
            .WithImage("postgis/postgis:17-3.5")
            .WithDatabase("ridesharingdb")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        _rabbitMqContainer = new RabbitMqBuilder()
            .WithImage("rabbitmq:4.3-management")
            .Build();

        _osrmContainer = new ContainerBuilder()
            .WithImage("ghcr.io/project-osrm/osrm-backend")
            .WithBindMount(FindAppHostDataDirectory("osrm"), "/data", AccessMode.ReadOnly)
            .WithCommand("osrm-routed", "--algorithm", "mld", "/data/podlaskie-261128.osrm")
            .WithPortBinding(5000, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r.ForPort(5000).ForPath("/nearest/v1/driving/23.1688,53.1325")))
            .Build();

        _meilisearchContainer = new ContainerBuilder()
            .WithImage("getmeili/meilisearch:v1.54.0")
            .WithBindMount(FindAppHostDataDirectory("meilisearch"), "/dumps", AccessMode.ReadOnly)
            .WithEnvironment("MEILI_MASTER_KEY", MeilisearchMasterKey)
            .WithEnvironment("MEILI_IMPORT_DUMP", "/dumps/seed.dump")
            .WithEnvironment("MEILI_IGNORE_DUMP_IF_DB_EXISTS", "true")
            .WithPortBinding(7700, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r.ForPort(7700).ForPath("/health")))
            .Build();

        _mailpitContainer = new ContainerBuilder()
            .WithImage("axllent/mailpit:v1.31.2")
            .WithPortBinding(MailpitSmtpPort, true)
            .WithPortBinding(MailpitHttpPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r.ForPort(MailpitHttpPort).ForPath("/readyz")))
            .Build();

        await Task.WhenAll(
            _postgresContainer.StartAsync(),
            _rabbitMqContainer.StartAsync(),
            _osrmContainer.StartAsync(),
            _meilisearchContainer.StartAsync(),
            _mailpitContainer.StartAsync());

        var osrmUrl = $"http://{_osrmContainer.Hostname}:{_osrmContainer.GetMappedPublicPort(5000)}";
        var meilisearchUrl = $"http://{_meilisearchContainer.Hostname}:{_meilisearchContainer.GetMappedPublicPort(7700)}";
        var mailpitHost = _mailpitContainer.Hostname;

        _mailpitClient = new HttpClient
        {
            BaseAddress = new Uri($"http://{mailpitHost}:{_mailpitContainer.GetMappedPublicPort(MailpitHttpPort)}")
        };

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:ridesharingdb", _postgresContainer.GetConnectionString());
                builder.UseSetting("ConnectionStrings:rabbitmq", _rabbitMqContainer.GetConnectionString());
                builder.UseSetting("ConnectionStrings:meilisearch", $"Endpoint={meilisearchUrl};MasterKey={MeilisearchMasterKey}");
                builder.UseSetting("ConnectionStrings:smtp", $"Endpoint=smtp://{mailpitHost}:{_mailpitContainer.GetMappedPublicPort(MailpitSmtpPort)}");
                builder.UseSetting("Osrm:BaseUrl", osrmUrl);
                builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789");
            });

        // Starts the host, which applies all migrations.
        ApiClient = _factory.CreateClient();

        await StartCapturingEventsAsync();
    }

    public AsyncServiceScope CreateScope()
    {
        return _factory.Services.CreateAsyncScope();
    }

    public async Task<RidesTestUser> RegisterUserAsync(string name)
    {
        // ASCII-only login and email; the display name may contain Polish letters.
        var login = $"user-{Guid.NewGuid():N}";
        var email = $"{login}@example.com";
        const string password = "Passw0rdX";

        var registered = await ApiClient.PostAsJsonAsync(
            "/api/auth/register",
            new { username = login, email, password, name, surname = "Test" });
        registered.EnsureSuccessStatusCode();
        var id = (await registered.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var loggedIn = await ApiClient.PostAsJsonAsync("/api/auth/login", new { email, password });
        loggedIn.EnsureSuccessStatusCode();
        var token = (await loggedIn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;

        return new RidesTestUser(id, name, email, token);
    }

    public async Task<ApiResponse> SendAsync(HttpMethod method, string url, RidesTestUser? user = null, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);

        if (user is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await ApiClient.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();

        // A server error is never an expected outcome; fail with the details right away.
        Assert.True((int)response.StatusCode < 500, $"{method} {url} -> {(int)response.StatusCode}: {text}");

        return new ApiResponse(
            response.StatusCode,
            string.IsNullOrEmpty(text) ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    public Task<ApiResponse> GetAsync(string url, RidesTestUser? user = null) => SendAsync(HttpMethod.Get, url, user);

    public Task<ApiResponse> PostAsync(string url, RidesTestUser? user = null, object? body = null) =>
        SendAsync(HttpMethod.Post, url, user, body);

    public Task<ApiResponse> PatchAsync(string url, RidesTestUser user, object body) =>
        SendAsync(HttpMethod.Patch, url, user, body);

    // Waits until an event of the type matching the predicate was published.
    public async Task<JsonElement> WaitForEventAsync(string type, Func<JsonElement, bool> predicate)
    {
        JsonElement? found = null;

        await WaitUntilAsync(
            () =>
            {
                found = _events.FirstOrDefault(e => e.Type == type && predicate(e.Body))?.Body;
                return Task.FromResult(found is not null);
            },
            TimeSpan.FromSeconds(15),
            $"event '{type}'");

        return found!.Value;
    }

    public IReadOnlyList<JsonElement> EventsFor(string type, Func<JsonElement, bool> predicate)
    {
        return _events.Where(e => e.Type == type && predicate(e.Body)).Select(e => e.Body).ToList();
    }

    public async Task<IReadOnlyList<string>> GetSubjectsSentToAsync(string address)
    {
        var list = await _mailpitClient.GetFromJsonAsync<JsonElement>("/api/v1/messages?limit=500");

        return list.GetProperty("messages")
            .EnumerateArray()
            .Where(m => m.GetProperty("To").EnumerateArray()
                .Any(to => string.Equals(to.GetProperty("Address").GetString(), address, StringComparison.OrdinalIgnoreCase)))
            .Select(m => m.GetProperty("Subject").GetString()!)
            .ToList();
    }

    public static async Task WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string description)
    {
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Timed out after {timeout.TotalSeconds} s waiting for {description}.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_eventsChannel is not null)
        {
            await _eventsChannel.DisposeAsync();
        }

        ApiClient?.Dispose();
        _mailpitClient?.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        foreach (var container in new IAsyncDisposable?[]
                 {
                     _mailpitContainer, _meilisearchContainer, _osrmContainer, _rabbitMqContainer, _postgresContainer
                 })
        {
            if (container is not null)
            {
                await container.DisposeAsync();
            }
        }
    }

    private async Task StartCapturingEventsAsync()
    {
        var connection = _factory.Services.GetRequiredService<IConnection>();
        _eventsChannel = await connection.CreateChannelAsync();

        // Same declaration as the publisher, so whichever runs first creates the exchange.
        await _eventsChannel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, durable: true, autoDelete: false);
        var queue = await _eventsChannel.QueueDeclareAsync(queue: string.Empty, durable: false, exclusive: true, autoDelete: true);
        await _eventsChannel.QueueBindAsync(queue.QueueName, EventsExchange, routingKey: "#");

        var consumer = new AsyncEventingBasicConsumer(_eventsChannel);
        consumer.ReceivedAsync += (_, delivery) =>
        {
            var body = JsonDocument.Parse(delivery.Body).RootElement.Clone();
            _events.Enqueue(new CapturedEvent(delivery.RoutingKey, body));
            return Task.CompletedTask;
        };

        await _eventsChannel.BasicConsumeAsync(queue.QueueName, autoAck: true, consumer);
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

        throw new DirectoryNotFoundException($"Could not locate 'AppHost1/data/{toolName}' directory in parent hierarchy.");
    }
}
