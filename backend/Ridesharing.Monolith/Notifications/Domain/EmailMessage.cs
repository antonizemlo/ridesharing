namespace Ridesharing.Monolith.Notifications.Domain;

public sealed record EmailContent(string Subject, string HtmlBody, string TextBody);

public sealed record EmailMessage(string ToAddress, string ToName, EmailContent Content);
