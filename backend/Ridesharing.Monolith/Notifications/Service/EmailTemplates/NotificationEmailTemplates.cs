using System.Globalization;
using System.Net;
using System.Text;
using Ridesharing.Monolith.Notifications.Domain;

namespace Ridesharing.Monolith.Notifications.Service.EmailTemplates;

// Polish email texts for ride and booking notifications (HTML + plain-text alternative).
public static class NotificationEmailTemplates
{
    private static readonly CultureInfo PolishCulture = CultureInfo.GetCultureInfo("pl-PL");

    // Dates are stored in UTC and shown to users in Polish local time.
    private static readonly TimeZoneInfo WarsawTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static EmailContent BookingRequested(
        string recipientName, string startLabel, string destinationLabel, DateTimeOffset departureAtUtc, int seats)
    {
        return Build(
            "Nowa prośba o rezerwację",
            recipientName,
            $"Pasażer chce zarezerwować {FormatSeats(seats)} w Twoim przejeździe:",
            startLabel, destinationLabel, departureAtUtc,
            "Otwórz aplikację, aby zaakceptować lub odrzucić prośbę.");
    }

    public static EmailContent BookingAccepted(
        string recipientName, string startLabel, string destinationLabel, DateTimeOffset departureAtUtc, int seats)
    {
        return Build(
            "Rezerwacja potwierdzona",
            recipientName,
            $"Twoja rezerwacja ({FormatSeats(seats)}) została potwierdzona:",
            startLabel, destinationLabel, departureAtUtc,
            "Szczegóły znajdziesz w sekcji „Moje rezerwacje”.");
    }

    public static EmailContent BookingRejected(
        string recipientName, string startLabel, string destinationLabel, DateTimeOffset departureAtUtc, int seats)
    {
        return Build(
            "Rezerwacja odrzucona",
            recipientName,
            $"Kierowca odrzucił Twoją prośbę o rezerwację ({FormatSeats(seats)}) w przejeździe:",
            startLabel, destinationLabel, departureAtUtc,
            "Możesz wyszukać inny przejazd w aplikacji.");
    }

    public static EmailContent BookingCancelled(
        string recipientName, string startLabel, string destinationLabel, DateTimeOffset departureAtUtc, int seats)
    {
        return Build(
            "Pasażer anulował rezerwację",
            recipientName,
            $"Pasażer anulował rezerwację ({FormatSeats(seats)}) w Twoim przejeździe:",
            startLabel, destinationLabel, departureAtUtc,
            "Zwolnione miejsca wróciły do puli dostępnych miejsc.");
    }

    public static EmailContent RideUpdated(
        string recipientName, string startLabel, string destinationLabel, DateTimeOffset departureAtUtc)
    {
        return Build(
            "Zmiana w przejeździe",
            recipientName,
            "Kierowca zmienił szczegóły przejazdu, w którym masz rezerwację. Aktualne dane:",
            startLabel, destinationLabel, departureAtUtc,
            "Szczegóły znajdziesz w sekcji „Moje rezerwacje”.");
    }

    public static EmailContent RideCancelled(
        string recipientName, string startLabel, string destinationLabel, DateTimeOffset departureAtUtc)
    {
        return Build(
            "Przejazd anulowany",
            recipientName,
            "Kierowca anulował przejazd, w którym masz rezerwację:",
            startLabel, destinationLabel, departureAtUtc,
            "Twoja rezerwacja ma status „anulowana przez kierowcę”. Możesz wyszukać inny przejazd w aplikacji.");
    }

    private static EmailContent Build(
        string subject,
        string recipientName,
        string intro,
        string startLabel,
        string destinationLabel,
        DateTimeOffset departureAtUtc,
        string outro)
    {
        var route = $"{startLabel} → {destinationLabel}";
        var departure = FormatDeparture(departureAtUtc);

        var text = new StringBuilder()
            .AppendLine($"Cześć {recipientName},")
            .AppendLine()
            .AppendLine(intro)
            .AppendLine($"Trasa: {route}")
            .AppendLine($"Odjazd: {departure}")
            .AppendLine()
            .AppendLine(outro)
            .AppendLine()
            .AppendLine("Zespół Ridesharing")
            .ToString();

        // User-provided values (names, place labels) are HTML-encoded to prevent markup injection.
        var html = new StringBuilder()
            .Append($"<p>Cześć {Encode(recipientName)},</p>")
            .Append($"<p>{Encode(intro)}</p>")
            .Append("<ul>")
            .Append($"<li><strong>Trasa:</strong> {Encode(route)}</li>")
            .Append($"<li><strong>Odjazd:</strong> {Encode(departure)}</li>")
            .Append("</ul>")
            .Append($"<p>{Encode(outro)}</p>")
            .Append("<p>Zespół Ridesharing</p>")
            .ToString();

        return new EmailContent($"Ridesharing: {subject}", html, text);
    }

    private static string FormatDeparture(DateTimeOffset departureAtUtc)
    {
        var local = TimeZoneInfo.ConvertTime(departureAtUtc, WarsawTimeZone);
        return local.ToString("dd.MM.yyyy, HH:mm", PolishCulture);
    }

    // Polish plural forms: 1 miejsce, 2-4 miejsca (except 12-14), otherwise miejsc.
    private static string FormatSeats(int seats)
    {
        var lastDigit = seats % 10;
        var lastTwoDigits = seats % 100;

        var noun = seats == 1
            ? "miejsce"
            : lastDigit is >= 2 and <= 4 && lastTwoDigits is < 12 or > 14
                ? "miejsca"
                : "miejsc";

        return $"{seats} {noun}";
    }

    private static string Encode(string value)
    {
        return WebUtility.HtmlEncode(value);
    }
}
