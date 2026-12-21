using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Ridesharing.Monolith.Notifications.Domain;
using Ridesharing.Monolith.Notifications.Infrastructure.Postgres;
using Ridesharing.Monolith.Notifications.Service;
using Ridesharing.Monolith.Notifications.Service.Adapters;
using Ridesharing.Monolith.Notifications.Service.Dto.Request;
using Ridesharing.Monolith.Users.Api;
using Ridesharing.Monolith.Users.Domain;
using Ridesharing.Monolith.Users.Infrastructure.Postgres;

namespace Ridesharing.Tests.Notifications.Unit;

// NotificationService with in-memory databases and a substituted email sender.
[Trait("Requirement", "RF-14")]
public sealed class NotificationServiceTests : IDisposable
{
    private static readonly DateTimeOffset DepartureUtc = new(2027, 1, 15, 17, 30, 0, TimeSpan.Zero);

    private readonly UsersDbContext _usersDbContext;
    private readonly NotificationsDbContext _notificationsDbContext;
    private readonly IEmailSenderAdapter _emailSender = Substitute.For<IEmailSenderAdapter>();
    private readonly NotificationService _service;

    private readonly UserEntity _ola;
    private readonly UserEntity _jan;
    private readonly UserEntity _driver;

    public NotificationServiceTests()
    {
        var databaseName = Guid.NewGuid().ToString();

        _usersDbContext = new UsersDbContext(new DbContextOptionsBuilder<UsersDbContext>()
            .UseInMemoryDatabase($"users-{databaseName}")
            .Options);

        _notificationsDbContext = new NotificationsDbContext(new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseInMemoryDatabase($"notifications-{databaseName}")
            .Options);

        _ola = AddUser("Ola", "ola@example.com");
        _jan = AddUser("Jan", "jan@example.com");
        _driver = AddUser("Kierowca", "driver@example.com");
        _usersDbContext.SaveChanges();

        _service = new NotificationService(
            _notificationsDbContext,
            new UsersApi(_usersDbContext),
            _emailSender,
            NullLogger<NotificationService>.Instance);
    }

    [Fact]
    public async Task SendBookingNotificationAsync_BookingAccepted_EmailsPassenger()
    {
        var result = await _service.SendBookingNotificationAsync(BookingRequest(NotificationType.BookingAccepted));

        Assert.Equal(1, result.SentCount);
        await _emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m =>
                m.ToAddress == "ola@example.com" &&
                m.ToName == "Ola" &&
                m.Content.Subject == "Ridesharing: Rezerwacja potwierdzona"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendBookingNotificationAsync_BookingRequested_EmailsDriver()
    {
        await _service.SendBookingNotificationAsync(BookingRequest(NotificationType.BookingRequested));

        await _emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.ToAddress == "driver@example.com"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "RB-07")]
    public async Task SendRideNotificationAsync_RideCancelled_EmailsEachPassenger_AndSkipsMissingUser()
    {
        var missingUserId = Guid.NewGuid();

        var result = await _service.SendRideNotificationAsync(
            RideRequest(Guid.NewGuid(), [_ola.Id, _jan.Id, missingUserId]));

        Assert.Equal(2, result.SentCount);
        Assert.Equal([missingUserId], result.MissingRecipientIds);
        await _emailSender.Received(2).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        await _emailSender.DidNotReceive().SendAsync(
            Arg.Is<EmailMessage>(m => m.ToAddress == "driver@example.com"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "RN-08")]
    public async Task SendBookingNotificationAsync_SameEventTwice_SendsOnlyOnce()
    {
        var request = BookingRequest(NotificationType.BookingAccepted);

        await _service.SendBookingNotificationAsync(request);
        var second = await _service.SendBookingNotificationAsync(request);

        Assert.Equal(0, second.SentCount);
        Assert.Equal(1, second.AlreadySentCount);
        await _emailSender.Received(1).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "RN-08")]
    public async Task SendRideNotificationAsync_RetryAfterPartialFailure_SendsOnlyToRemainingRecipients()
    {
        var eventId = Guid.NewGuid();

        // The first attempt reaches Ola, then SMTP fails for Jan.
        _emailSender
            .SendAsync(Arg.Is<EmailMessage>(m => m.ToAddress == "jan@example.com"), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("SMTP unavailable")));

        await Assert.ThrowsAsync<IOException>(() =>
            _service.SendRideNotificationAsync(RideRequest(eventId, [_ola.Id, _jan.Id])));

        // The retried delivery must not email Ola again.
        _emailSender.ClearReceivedCalls();
        _emailSender
            .SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var retry = await _service.SendRideNotificationAsync(RideRequest(eventId, [_ola.Id, _jan.Id]));

        Assert.Equal(1, retry.SentCount);
        Assert.Equal(1, retry.AlreadySentCount);
        await _emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.ToAddress == "jan@example.com"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendBookingNotificationAsync_SenderFails_PropagatesAndDoesNotRecordAsSent()
    {
        var request = BookingRequest(NotificationType.BookingAccepted);
        _emailSender
            .SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Throws(new IOException("SMTP unavailable"));

        await Assert.ThrowsAsync<IOException>(() => _service.SendBookingNotificationAsync(request));

        Assert.False(await _notificationsDbContext.SentNotifications.AnyAsync(x => x.EventId == request.EventId));
    }

    public void Dispose()
    {
        _usersDbContext.Dispose();
        _notificationsDbContext.Dispose();
    }

    private BookingNotificationRequestDto BookingRequest(NotificationType type)
    {
        return new BookingNotificationRequestDto(
            Guid.NewGuid(), type, _ola.Id, _driver.Id, "Białystok", "Suwałki", DepartureUtc, 2);
    }

    private RideNotificationRequestDto RideRequest(Guid eventId, IReadOnlyList<Guid> passengerIds)
    {
        return new RideNotificationRequestDto(
            eventId, NotificationType.RideCancelled, _driver.Id, passengerIds, "Białystok", "Augustów", DepartureUtc);
    }

    private UserEntity AddUser(string name, string email)
    {
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            UserName = name.ToLowerInvariant(),
            NormalizedUserName = name.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = "not-used",
            SecurityStamp = Guid.NewGuid().ToString(),
            Name = name,
            Surname = "Test"
        };

        _usersDbContext.Users.Add(user);
        return user;
    }
}
