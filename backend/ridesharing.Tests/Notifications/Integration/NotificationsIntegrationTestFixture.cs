using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Ridesharing.Tests.Notifications.Integration;

public sealed record TestUser(Guid Id, string Email);

// Runs the whole app (including the RabbitMQ consumer) against real Postgres, RabbitMQ and Mailpit.
public sealed class NotificationsIntegrationTestFixture : IAsyncLifetime
{
    public const int MaxAttempts = 4;

    private const int MailpitSmtpPort = 1025;
    private const int MailpitHttpPort = 8025;

    private PostgreSqlContainer _postgresContainer = null!;
    private RabbitMqContainer _rabbitMqContainer = null!;
    private IContainer _mailpitContainer = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _mailpitClient = null!;

    public HttpClient ApiClient { get; private set; } = null!;

    public IServiceProvider Services => _factory.Services;

    public async ValueTask InitializeAsync()
    {
        // PostGIS image because Program.cs applies all modules' migrations, including Geo.
        _postgresContainer = new PostgreSqlBuilder()
            .WithImage("postgis/postgis:17-3.5")
            .WithDatabase("ridesharingdb")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        _rabbitMqContainer = new RabbitMqBuilder()
            .WithImage("rabbitmq:4.3-management")
            .Build();

        // Chaos mode lets tests make the SMTP server reject emails on demand.
        _mailpitContainer = new ContainerBuilder()
            .WithImage("axllent/mailpit:v1.31.2")
            .WithEnvironment("MP_ENABLE_CHAOS", "true")
            .WithPortBinding(MailpitSmtpPort, true)
            .WithPortBinding(MailpitHttpPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r.ForPort(MailpitHttpPort).ForPath("/readyz")))
            .Build();

        await Task.WhenAll(
            _postgresContainer.StartAsync(),
            _rabbitMqContainer.StartAsync(),
            _mailpitContainer.StartAsync());

        var mailpitHost = _mailpitContainer.Hostname;
        var smtpPort = _mailpitContainer.GetMappedPublicPort(MailpitSmtpPort);

        _mailpitClient = new HttpClient
        {
            BaseAddress = new Uri($"http://{mailpitHost}:{_mailpitContainer.GetMappedPublicPort(MailpitHttpPort)}")
        };

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:ridesharingdb", _postgresContainer.GetConnectionString());
                builder.UseSetting("ConnectionStrings:rabbitmq", _rabbitMqContainer.GetConnectionString());
                builder.UseSetting("ConnectionStrings:smtp", $"Endpoint=smtp://{mailpitHost}:{smtpPort}");
                // Meilisearch is not used by Notifications; the client only needs a syntactically valid connection string.
                builder.UseSetting("ConnectionStrings:meilisearch", "Endpoint=http://localhost:1;MasterKey=unused");
                builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789");
                // Short retries keep the retry and dead-letter tests fast.
                builder.UseSetting("Notifications:RabbitMq:RetryDelaySeconds", "1");
                builder.UseSetting("Notifications:RabbitMq:MaxAttempts", MaxAttempts.ToString());
            });

        // Starts the host: applies migrations and starts the notifications consumer.
        ApiClient = _factory.CreateClient();

        // The consumer declares its queues asynchronously after startup.
        await WaitUntilAsync(QueuesExistAsync, TimeSpan.FromSeconds(30), "notification queues to be declared");
    }

    // Each test registers its own users with unique emails, so tests don't see each other's emails.
    public async Task<TestUser> RegisterUserAsync(string name)
    {
        var login = $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}";
        var email = $"{login}@example.com";

        var response = await ApiClient.PostAsJsonAsync("/api/auth/register", new
        {
            username = login,
            email,
            password = "Passw0rdX",
            name,
            surname = "Test"
        });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new TestUser(body.GetProperty("id").GetGuid(), email);
    }

    // Subjects of all emails delivered to the address.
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

    public async Task SetSmtpFailingAsync(bool failing)
    {
        object chaos = failing
            ? new { Sender = new { ErrorCode = 451, Probability = 100 } }
            : new { };

        var response = await _mailpitClient.PutAsJsonAsync("/api/v1/chaos", chaos);
        response.EnsureSuccessStatusCode();
    }

    public async Task<uint> GetMessageCountAsync(string queueName)
    {
        await using var channel = await Services.GetRequiredService<IConnection>().CreateChannelAsync();
        return await channel.MessageCountAsync(queueName);
    }

    public async Task PurgeQueueAsync(string queueName)
    {
        await using var channel = await Services.GetRequiredService<IConnection>().CreateChannelAsync();
        await channel.QueuePurgeAsync(queueName);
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

            await Task.Delay(200);
        }

        throw new TimeoutException($"Timed out after {timeout.TotalSeconds} s waiting for {description}.");
    }

    public async ValueTask DisposeAsync()
    {
        ApiClient?.Dispose();
        _mailpitClient?.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        foreach (var container in new IAsyncDisposable?[] { _mailpitContainer, _rabbitMqContainer, _postgresContainer })
        {
            if (container is not null)
            {
                await container.DisposeAsync();
            }
        }
    }

    private async Task<bool> QueuesExistAsync()
    {
        try
        {
            await using var channel = await Services.GetRequiredService<IConnection>().CreateChannelAsync();
            await channel.QueueDeclarePassiveAsync("notifications.email.dlq");
            return true;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            // Passive declare of a missing queue closes the channel with 404.
            return false;
        }
    }
}
