using System.Text.Json;

namespace Ridesharing.Monolith.Shared.Messaging;

// Single JSON format shared by event publishers and consumers.
public static class IntegrationEventSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static byte[] Serialize<TEvent>(TEvent integrationEvent)
    {
        return JsonSerializer.SerializeToUtf8Bytes(integrationEvent, Options);
    }

    public static TEvent Deserialize<TEvent>(ReadOnlySpan<byte> body)
    {
        return JsonSerializer.Deserialize<TEvent>(body, Options)
            ?? throw new JsonException($"Message body could not be deserialized to {typeof(TEvent).Name}.");
    }
}
