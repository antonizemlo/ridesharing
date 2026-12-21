using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Ridesharing.Monolith.Shared.Events;
using Ridesharing.Monolith.Shared.Messaging;

namespace Ridesharing.Tests.Notifications.Integration;

// End-to-end: event published to RabbitMQ -> consumer -> NotificationService -> email in Mailpit.
// Tests in this class run sequentially and share the containers; each test uses its own users.
[Trait("Requirement", "RF-14")]
public sealed class NotificationsIntegrationTests(NotificationsIntegrationTestFixture fixture)
    : IClassFixture<NotificationsIntegrationTestFixture>, IAsyncLifetime
{
    private const string DeadLetterQueue = "notifications.email.dlq";
    private const string BookingAcceptedSubject = "Ridesharing: Rezerwacja potwierdzona";
    private const string BookingRejectedSubject = "Ridesharing: Rezerwacja odrzucona";
    private const string RideCancelledSubject = "Ridesharing: Przejazd anulowany";

    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromSeconds(20);
    private static readonly DateTimeOffset DepartureUtc = new(2027, 1, 15, 17, 30, 0, TimeSpan.Zero);

    private IEventPublisherAdapter Publisher => fixture.Services.GetRequiredService<IEventPublisherAdapter>();

    public async ValueTask InitializeAsync()
    {
        await fixture.SetSmtpFailingAsync(false);
        await fixture.PurgeQueueAsync(DeadLetterQueue);
    }

    public async ValueTask DisposeAsync()
    {
        await fixture.SetSmtpFailingAsync(false);
    }

    [Fact]
    public async Task TC_N_01_BookingAccepted_EmailsPassenger()
    {
        var passenger = await fixture.RegisterUserAsync("Ola");
        var driver = await fixture.RegisterUserAsync("Jan");

        await Publisher.PublishAsync(BookingAccepted(passenger, driver));

        await WaitForEmailAsync(passenger, BookingAcceptedSubject);
        Assert.Empty(await fixture.GetSubjectsSentToAsync(driver.Email));
    }

    [Fact]
    [Trait("Requirement", "RB-07")]
    public async Task TC_N_02_RideCancelled_EmailsEveryPassenger_NotTheDriver()
    {
        var ola = await fixture.RegisterUserAsync("Ola");
        var ewa = await fixture.RegisterUserAsync("Ewa");
        var driver = await fixture.RegisterUserAsync("Jan");

        await Publisher.PublishAsync(RideCancelled(driver, [ola.Id, ewa.Id]));

        await WaitForEmailAsync(ola, RideCancelledSubject);
        await WaitForEmailAsync(ewa, RideCancelledSubject);
        Assert.Empty(await fixture.GetSubjectsSentToAsync(driver.Email));
    }

    [Fact]
    [Trait("Requirement", "RN-08")]
    public async Task TC_N_03_SameEventPublishedTwice_SendsOneEmail()
    {
        var passenger = await fixture.RegisterUserAsync("Ola");
        var driver = await fixture.RegisterUserAsync("Jan");
        var accepted = BookingAccepted(passenger, driver);

        await Publisher.PublishAsync(accepted);
        await Publisher.PublishAsync(accepted);
        await PublishMarkerAndWaitAsync(passenger, driver);

        var subjects = await fixture.GetSubjectsSentToAsync(passenger.Email);
        Assert.Single(subjects, s => s == BookingAcceptedSubject);
    }

    [Fact]
    public async Task TC_N_04_MissingPassenger_IsSkipped_OthersAreNotified()
    {
        var ola = await fixture.RegisterUserAsync("Ola");
        var driver = await fixture.RegisterUserAsync("Jan");

        await Publisher.PublishAsync(RideCancelled(driver, [Guid.NewGuid(), ola.Id]));
        await WaitForEmailAsync(ola, RideCancelledSubject);
        await PublishMarkerAndWaitAsync(ola, driver);

        // A missing recipient is permanent, so the message is acked rather than dead-lettered.
        Assert.Equal(0u, await fixture.GetMessageCountAsync(DeadLetterQueue));
    }

    [Fact]
    [Trait("Requirement", "RN-08")]
    public async Task TC_N_05_SmtpTemporarilyUnavailable_EmailIsSentAfterRetry()
    {
        var passenger = await fixture.RegisterUserAsync("Ola");
        var driver = await fixture.RegisterUserAsync("Jan");

        await fixture.SetSmtpFailingAsync(true);
        await Publisher.PublishAsync(BookingAccepted(passenger, driver));

        // Let the first attempt(s) fail, then bring SMTP back before MaxAttempts is reached.
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        await fixture.SetSmtpFailingAsync(false);

        await WaitForEmailAsync(passenger, BookingAcceptedSubject);
        Assert.Equal(0u, await fixture.GetMessageCountAsync(DeadLetterQueue));
    }

    [Fact]
    [Trait("Requirement", "RN-08")]
    public async Task TC_N_06_SmtpDownForAllAttempts_MessageEndsInDeadLetterQueue()
    {
        var passenger = await fixture.RegisterUserAsync("Ola");
        var driver = await fixture.RegisterUserAsync("Jan");

        await fixture.SetSmtpFailingAsync(true);
        await Publisher.PublishAsync(BookingAccepted(passenger, driver));

        await NotificationsIntegrationTestFixture.WaitUntilAsync(
            async () => await fixture.GetMessageCountAsync(DeadLetterQueue) == 1,
            DeliveryTimeout,
            $"the message to reach {DeadLetterQueue} after {NotificationsIntegrationTestFixture.MaxAttempts} attempts");

        await fixture.SetSmtpFailingAsync(false);
        Assert.Empty(await fixture.GetSubjectsSentToAsync(passenger.Email));
    }

    [Fact]
    [Trait("Requirement", "RN-08")]
    public async Task TC_N_07_UnknownTypeAndInvalidJson_GoToDeadLetterQueue_ConsumerKeepsRunning()
    {
        var passenger = await fixture.RegisterUserAsync("Ola");
        var driver = await fixture.RegisterUserAsync("Jan");

        await using (var channel = await fixture.Services.GetRequiredService<IConnection>().CreateChannelAsync())
        {
            await channel.BasicPublishAsync("ridesharing.events", "bookings.teleported", Encoding.UTF8.GetBytes("{}"));
            await channel.BasicPublishAsync("ridesharing.events", BookingAcceptedEvent.RoutingKey, Encoding.UTF8.GetBytes("not json"));
        }

        await NotificationsIntegrationTestFixture.WaitUntilAsync(
            async () => await fixture.GetMessageCountAsync(DeadLetterQueue) == 2,
            DeliveryTimeout,
            $"both invalid messages to reach {DeadLetterQueue}");

        // The consumer still processes valid events afterwards.
        await Publisher.PublishAsync(BookingAccepted(passenger, driver));
        await WaitForEmailAsync(passenger, BookingAcceptedSubject);
    }

    // The consumer processes the queue in order, so once the marker email arrives,
    // every event published before it has been handled.
    private async Task PublishMarkerAndWaitAsync(TestUser passenger, TestUser driver)
    {
        await Publisher.PublishAsync(new BookingRejectedEvent(
            Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), Guid.NewGuid(), passenger.Id, driver.Id,
            "Białystok", "Suwałki", DepartureUtc, 1));

        await WaitForEmailAsync(passenger, BookingRejectedSubject);
    }

    private Task WaitForEmailAsync(TestUser recipient, string subject)
    {
        return NotificationsIntegrationTestFixture.WaitUntilAsync(
            async () => (await fixture.GetSubjectsSentToAsync(recipient.Email)).Contains(subject),
            DeliveryTimeout,
            $"email '{subject}' to be delivered");
    }

    private static BookingAcceptedEvent BookingAccepted(TestUser passenger, TestUser driver)
    {
        return new BookingAcceptedEvent(
            Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), Guid.NewGuid(), passenger.Id, driver.Id,
            "Białystok", "Suwałki", DepartureUtc, 2);
    }

    private static RideCancelledEvent RideCancelled(TestUser driver, IReadOnlyList<Guid> passengerIds)
    {
        return new RideCancelledEvent(
            Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), driver.Id, passengerIds,
            "Białystok", "Augustów", DepartureUtc);
    }
}
