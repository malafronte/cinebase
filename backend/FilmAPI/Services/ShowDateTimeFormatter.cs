using System.Globalization;

namespace FilmAPI.Services;

internal static class ShowDateTimeFormatter
{
    private static readonly CultureInfo ItalianCulture = CultureInfo.GetCultureInfo("it-IT");

    public static string Format(DateTime startAt)
    {
        // Show times are stored as cinema-local wall-clock values despite the legacy Utc suffix.
        return startAt.ToString("dd/MM/yyyy HH:mm", ItalianCulture);
    }
}
