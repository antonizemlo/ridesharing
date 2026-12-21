using Ridesharing.Monolith.Notifications.Infrastructure.Smtp;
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

        return services;
    }
}
