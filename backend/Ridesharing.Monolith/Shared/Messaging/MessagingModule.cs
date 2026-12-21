using Ridesharing.Monolith.Shared.Messaging.RabbitMq;

namespace Ridesharing.Monolith.Shared.Messaging;

public static class MessagingModule
{
    // The RabbitMQ IConnection itself is registered in Program.cs via Aspire's AddRabbitMQClient.
    public static IServiceCollection AddMessagingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .Validate(
                x => !string.IsNullOrWhiteSpace(x.ExchangeName),
                "RabbitMQ exchange name is missing.")
            .ValidateOnStart();

        services.AddSingleton<IEventPublisherAdapter, RabbitMqEventPublisherAdapter>();

        return services;
    }
}
