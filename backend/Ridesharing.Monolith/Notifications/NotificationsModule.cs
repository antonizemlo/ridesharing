using Ridesharing.Monolith.Notifications.Infrastructure.RabbitMq;
using Ridesharing.Monolith.Notifications.Infrastructure.Smtp;
using Ridesharing.Monolith.Notifications.Service;
using Ridesharing.Monolith.Notifications.Service.Adapters;

namespace Ridesharing.Monolith.Notifications;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // SMTP server comes from the "smtp" connection string (Mailpit locally via Aspire),
        // sender identity from the "Smtp" configuration section.
        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .PostConfigure(options =>
            {
                var connectionString = configuration.GetConnectionString(SmtpOptions.ConnectionStringName);

                if (!string.IsNullOrWhiteSpace(connectionString))
                {
                    options.ApplyConnectionString(connectionString);
                }
            })
            .Validate(
                x => !string.IsNullOrWhiteSpace(x.Host) &&
                     x.Port is > 0 and <= 65535 &&
                     !string.IsNullOrWhiteSpace(x.FromAddress),
                "Invalid SMTP configuration.")
            .ValidateOnStart();

        services.AddSingleton<IEmailSenderAdapter, SmtpEmailSenderAdapter>();

        services.AddOptions<RabbitMqNotificationsOptions>()
            .Bind(configuration.GetSection(RabbitMqNotificationsOptions.SectionName))
            .Validate(
                x => !string.IsNullOrWhiteSpace(x.QueueName) &&
                     !string.IsNullOrWhiteSpace(x.RetryQueueName) &&
                     !string.IsNullOrWhiteSpace(x.DeadLetterQueueName) &&
                     x.RetryDelaySeconds > 0 &&
                     x.MaxAttempts > 0 &&
                     x.ReconnectDelaySeconds > 0,
                "Invalid notifications RabbitMQ configuration.")
            .ValidateOnStart();

        services.AddScoped<INotificationService, NotificationService>();

        // Consumes ride and booking events from RabbitMQ and sends the emails.
        services.AddHostedService<RabbitMqNotificationsConsumer>();

        return services;
    }
}
