using Ridesharing.Monolith.Notifications.Domain;

namespace Ridesharing.Tests.Notifications.Unit;

[Trait("Requirement", "RF-14")]
public sealed class NotificationRecipientRulesTests
{
    private static readonly Guid PassengerId = Guid.NewGuid();
    private static readonly Guid DriverId = Guid.NewGuid();

    [Theory]
    [InlineData(NotificationType.BookingRequested, true)]
    [InlineData(NotificationType.BookingCancelled, true)]
    [InlineData(NotificationType.BookingAccepted, false)]
    [InlineData(NotificationType.BookingRejected, false)]
    public void ForBooking_NotifiesDriverAboutRequestsAndCancellations_PassengerAboutDecisions(
        NotificationType type, bool expectDriver)
    {
        var recipient = NotificationRecipientRules.ForBooking(type, PassengerId, DriverId);

        Assert.Equal(expectDriver ? DriverId : PassengerId, recipient);
    }

    [Fact]
    public void ForBooking_RejectsRideNotificationType()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NotificationRecipientRules.ForBooking(NotificationType.RideCancelled, PassengerId, DriverId));
    }

    [Theory]
    [InlineData(NotificationType.RideUpdated)]
    [InlineData(NotificationType.RideCancelled)]
    [Trait("Requirement", "RB-07")]
    public void ForRide_NotifiesEachPassengerOnce_AndNeverTheDriver(NotificationType type)
    {
        var otherPassengerId = Guid.NewGuid();

        var recipients = NotificationRecipientRules.ForRide(
            type, [PassengerId, DriverId, otherPassengerId, PassengerId], DriverId);

        Assert.Equal([PassengerId, otherPassengerId], recipients);
    }

    [Fact]
    public void ForRide_RejectsBookingNotificationType()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NotificationRecipientRules.ForRide(NotificationType.BookingAccepted, [PassengerId], DriverId));
    }
}
