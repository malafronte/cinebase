using System.Globalization;

namespace FilmAPI.Services;

internal static class ShowDateTimeFormatter
{
    private static readonly CultureInfo ItalianCulture = CultureInfo.GetCultureInfo("it-IT");

    private static readonly TimeZoneInfo ItalyTimeZone = ResolveItalyTimeZone();

    private static TimeZoneInfo ResolveItalyTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome"); }
        catch (TimeZoneNotFoundException) { }

        try { return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time"); }
        catch (TimeZoneNotFoundException) { }

        return TimeZoneInfo.GetSystemTimeZones()
                   .FirstOrDefault(tz => tz.SupportsDaylightSavingTime && tz.BaseUtcOffset == TimeSpan.FromHours(1))
               ?? TimeZoneInfo.Utc;
    }

    public static string Format(DateTime startAt)
    {
        var utcValue = startAt.Kind == DateTimeKind.Utc
            ? startAt
            : DateTime.SpecifyKind(startAt, DateTimeKind.Utc);
        var localTime = TimeZoneInfo.ConvertTimeFromUtc(utcValue, ItalyTimeZone);
        return localTime.ToString("dd/MM/yyyy HH:mm", ItalianCulture);
    }
}
