using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Notifications.Domain;
using Ridesharing.Monolith.Notifications.Infrastructure.Postgres;
using Ridesharing.Monolith.Notifications.Service.Adapters;
using Ridesharing.Monolith.Notifications.Service.Dto.Request;
using Ridesharing.Monolith.Notifications.Service.Dto.Response;
using Ridesharing.Monolith.Notifications.Service.EmailTemplates;
using Ridesharing.Monolith.Users.Api;

namespace Ridesharing.Monolith.Notifications.Service;

public sealed class NotificationService(
    NotificationsDbContext dbContext,
    UsersApi usersApi,
    IEmailSenderAdapter emailSender,
    ILogger<NotificationService> logger) : INotificationService
{
    public Task<NotificationResultResponseDto> SendBookingNotificationAsync(
        BookingNotificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var recipientId = NotificationRecipientRules.ForBooking(
            request.Type,
            request.PassengerId,
            request.DriverId);

        return SendToRecipientsAsync(
            request.EventId,
            request.Type,
            [recipientId],
            recipientName => request.Type switch
            {
                NotificationType.BookingRequested => NotificationEmailTemplates.BookingRequested(
                    recipientName, request.StartLabel, request.DestinationLabel, request.DepartureAtUtc, request.Seats),
                NotificationType.BookingAccepted => NotificationEmailTemplates.BookingAccepted(
                    recipientName, request.StartLabel, request.DestinationLabel, request.DepartureAtUtc, request.Seats),
                NotificationType.BookingRejected => NotificationEmailTemplates.BookingRejected(
                    recipientName, request.StartLabel, request.DestinationLabel, request.DepartureAtUtc, request.Seats),
                NotificationType.BookingCancelled => NotificationEmailTemplates.BookingCancelled(
                    recipientName, request.StartLabel, request.DestinationLabel, request.DepartureAtUtc, request.Seats),
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Type, "Not a booking notification.")
            },
            cancellationToken);
    }

    public Task<NotificationResultResponseDto> SendRideNotificationAsync(
        RideNotificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var recipientIds = NotificationRecipientRules.ForRide(
            request.Type,
            request.PassengerIds,
            request.DriverId);

        return SendToRecipientsAsync(
            request.EventId,
            request.Type,
            recipientIds,
            recipientName => request.Type switch
            {
                NotificationType.RideUpdated => NotificationEmailTemplates.RideUpdated(
                    recipientName, request.StartLabel, request.DestinationLabel, request.DepartureAtUtc),
                NotificationType.RideCancelled => NotificationEmailTemplates.RideCancelled(
                    recipientName, request.StartLabel, request.DestinationLabel, request.DepartureAtUtc),
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Type, "Not a ride notification.")
            },
            cancellationToken);
    }

    // SMTP failures propagate to the caller so the message can be retried;
    // a missing recipient is permanent, so it is logged and skipped instead.
    private async Task<NotificationResultResponseDto> SendToRecipientsAsync(
        Guid eventId,
        NotificationType type,
        IReadOnlyList<Guid> recipientIds,
        Func<string, EmailContent> buildContent,
        CancellationToken cancellationToken)
    {
        var sentCount = 0;
        var alreadySentCount = 0;
        var missingRecipientIds = new List<Guid>();

        foreach (var recipientId in recipientIds)
        {
            // RabbitMQ delivers at least once and retries resend the whole event,
            // so recipients who already got this event's email are skipped.
            if (await IsAlreadySentAsync(eventId, recipientId, cancellationToken))
            {
                logger.LogInformation(
                    "Skipping {NotificationType} notification for event {EventId}: already sent to recipient {RecipientId}.",
                    type, eventId, recipientId);

                alreadySentCount++;
                continue;
            }

            var contact = await usersApi.GetUserContactAsync(recipientId, cancellationToken);

            if (contact is null)
            {
                logger.LogWarning(
                    "Skipping {NotificationType} notification for event {EventId}: recipient {RecipientId} not found or has no email.",
                    type, eventId, recipientId);

                missingRecipientIds.Add(recipientId);
                continue;
            }

            var message = new EmailMessage(contact.Email, contact.Name, buildContent(contact.Name));
            await emailSender.SendAsync(message, cancellationToken);
            await MarkAsSentAsync(eventId, recipientId, type, cancellationToken);
            sentCount++;

            // Log ids only, never the email address or message body (RN-06, RN-07).
            logger.LogInformation(
                "Sent {NotificationType} notification for event {EventId} to recipient {RecipientId}.",
                type, eventId, recipientId);
        }

        return new NotificationResultResponseDto(sentCount, alreadySentCount, missingRecipientIds);
    }

    private Task<bool> IsAlreadySentAsync(Guid eventId, Guid recipientId, CancellationToken cancellationToken)
    {
        return dbContext.SentNotifications
            .AnyAsync(x => x.EventId == eventId && x.RecipientId == recipientId, cancellationToken);
    }

    // Recorded right after sending; a crash in between can still cause one duplicate email (at-least-once).
    private async Task MarkAsSentAsync(
        Guid eventId, Guid recipientId, NotificationType type, CancellationToken cancellationToken)
    {
        dbContext.SentNotifications.Add(new SentNotificationEntity
        {
            EventId = eventId,
            RecipientId = recipientId,
            Type = type,
            SentAtUtc = DateTimeOffset.UtcNow
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();

            // Another consumer processed the same event concurrently and recorded it first; anything else is a real error.
            if (!await IsAlreadySentAsync(eventId, recipientId, cancellationToken))
            {
                throw;
            }
        }
        finally
        {
            dbContext.ChangeTracker.Clear();
        }
    }
}
