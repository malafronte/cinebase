namespace FilmAPI.Services;

internal sealed record BackendStartupOptions(int MaxRetries, TimeSpan RetryDelay, bool SkipStartupBootstrap)
{
    public static BackendStartupOptions Load(IConfiguration configuration)
    {
        return new BackendStartupOptions(
            ParsePositiveInt(configuration["DB_STARTUP_MAX_RETRIES"], 10),
            TimeSpan.FromSeconds(ParsePositiveInt(configuration["DB_STARTUP_RETRY_DELAY_SECONDS"], 3)),
            ParseBoolean(configuration["APP_SKIP_STARTUP_BOOTSTRAP"], defaultValue: false));
    }

    private static int ParsePositiveInt(string? rawValue, int fallback)
    {
        return int.TryParse(rawValue, out var parsed) && parsed > 0
            ? parsed
            : fallback;
    }

    private static bool ParseBoolean(string? rawValue, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return defaultValue;
        }

        return rawValue.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }
}
