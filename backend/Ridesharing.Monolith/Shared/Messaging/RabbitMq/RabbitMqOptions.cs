namespace Ridesharing.Monolith.Shared.Messaging.RabbitMq;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string ExchangeName { get; set; } = "ridesharing.events";
}
