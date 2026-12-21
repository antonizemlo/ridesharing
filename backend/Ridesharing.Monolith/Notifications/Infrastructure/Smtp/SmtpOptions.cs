using System.Data.Common;
using MailKit.Security;

namespace Ridesharing.Monolith.Notifications.Infrastructure.Smtp;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public const string ConnectionStringName = "smtp";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 25;

    public string? Username { get; set; }

    public string? Password { get; set; }

    public SecureSocketOptions SecureSocketOptions { get; set; } = SecureSocketOptions.StartTlsWhenAvailable;

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "Ridesharing";

    // Applies "Endpoint=smtp://host:port;Username=...;Password=..." (format provided by Aspire, e.g. Mailpit).
    public void ApplyConnectionString(string connectionString)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };

        if (builder.TryGetValue("Endpoint", out var endpoint) &&
            Uri.TryCreate(endpoint?.ToString(), UriKind.Absolute, out var endpointUri))
        {
            Host = endpointUri.Host;
            Port = endpointUri.Port > 0 ? endpointUri.Port : Port;
        }

        if (builder.TryGetValue("Username", out var username))
        {
            Username = username?.ToString();
        }

        if (builder.TryGetValue("Password", out var password))
        {
            Password = password?.ToString();
        }
    }
}
