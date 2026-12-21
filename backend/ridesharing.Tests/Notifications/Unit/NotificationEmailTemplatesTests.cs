using Ridesharing.Monolith.Notifications.Service.EmailTemplates;

namespace Ridesharing.Tests.Notifications.Unit;

[Trait("Requirement", "RF-14")]
public sealed class NotificationEmailTemplatesTests
{
    private static readonly DateTimeOffset WinterDepartureUtc = new(2027, 1, 15, 17, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1, "1 miejsce")]
    [InlineData(2, "2 miejsca")]
    [InlineData(4, "4 miejsca")]
    [InlineData(5, "5 miejsc")]
    [InlineData(12, "12 miejsc")]
    [InlineData(14, "14 miejsc")]
    [InlineData(22, "22 miejsca")]
    [InlineData(25, "25 miejsc")]
    public void BookingAccepted_UsesPolishPluralFormOfSeats(int seats, string expected)
    {
        var content = NotificationEmailTemplates.BookingAccepted("Ola", "Białystok", "Suwałki", WinterDepartureUtc, seats);

        Assert.Contains($"({expected})", content.TextBody);
    }

    [Theory]
    [InlineData(1, 15, "15.01.2027, 18:30")] // CET, UTC+1
    [InlineData(7, 15, "15.07.2027, 19:30")] // CEST, UTC+2
    public void Templates_ShowDepartureInWarsawTime(int month, int day, string expected)
    {
        var departureUtc = new DateTimeOffset(2027, month, day, 17, 30, 0, TimeSpan.Zero);

        var content = NotificationEmailTemplates.RideCancelled("Ola", "Białystok", "Suwałki", departureUtc);

        Assert.Contains($"Odjazd: {expected}", content.TextBody);
    }

    [Fact]
    public void Templates_HtmlEncodeUserProvidedValues()
    {
        var content = NotificationEmailTemplates.RideUpdated(
            "<script>x</script>", "<b>Łomża</b>", "Suwałki", WinterDepartureUtc);

        Assert.DoesNotContain("<script>", content.HtmlBody);
        Assert.DoesNotContain("<b>Łomża</b>", content.HtmlBody);
        Assert.Contains("&lt;b&gt;", content.HtmlBody);
        // The plain-text alternative is not HTML, so it keeps the original value.
        Assert.Contains("<b>Łomża</b> → Suwałki", content.TextBody);
    }

    [Fact]
    public void Templates_PrefixSubjectWithAppName()
    {
        var content = NotificationEmailTemplates.BookingRejected("Ola", "Białystok", "Suwałki", WinterDepartureUtc, 1);

        Assert.Equal("Ridesharing: Rezerwacja odrzucona", content.Subject);
    }
}
