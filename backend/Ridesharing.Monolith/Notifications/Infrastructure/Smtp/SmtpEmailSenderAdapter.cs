using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using Ridesharing.Monolith.Notifications.Domain;
using Ridesharing.Monolith.Notifications.Service.Adapters;

namespace Ridesharing.Monolith.Notifications.Infrastructure.Smtp;

public sealed class SmtpEmailSenderAdapter(
    IOptions<SmtpOptions> options) : IEmailSenderAdapter
{
    private readonly SmtpOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        using var mimeMessage = new MimeMessage();
        mimeMessage.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        mimeMessage.To.Add(new MailboxAddress(message.ToName, message.ToAddress));
        mimeMessage.Subject = message.Content.Subject;

        // multipart/alternative: clients without HTML support fall back to the plain-text body.
        mimeMessage.Body = new BodyBuilder
        {
            HtmlBody = message.Content.HtmlBody,
            TextBody = message.Content.TextBody
        }.ToMessageBody();

        // A new connection per email keeps the adapter stateless; notification volume is low.
        using var client = new SmtpClient();

        await client.ConnectAsync(_options.Host, _options.Port, _options.SecureSocketOptions, cancellationToken);

        if (!string.IsNullOrEmpty(_options.Username))
        {
            await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(mimeMessage, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}
