using Ridesharing.Monolith.Notifications.Domain;

namespace Ridesharing.Monolith.Notifications.Service.Adapters;

public interface IEmailSenderAdapter
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
