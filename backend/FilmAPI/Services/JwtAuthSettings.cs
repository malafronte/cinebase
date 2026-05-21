using System.Text;

namespace FilmAPI.Services;

public sealed class JwtAuthSettings
{
    public string Secret { get; }
    public string Issuer { get; }
    public string Audience { get; }
    public int AccessTokenExpiryMinutes { get; }
    public int RefreshTokenExpiryDays { get; }

    private JwtAuthSettings(string secret, string issuer, string audience, int accessTokenExpiryMinutes, int refreshTokenExpiryDays)
    {
        Secret = secret;
        Issuer = issuer;
        Audience = audience;
        AccessTokenExpiryMinutes = accessTokenExpiryMinutes;
        RefreshTokenExpiryDays = refreshTokenExpiryDays;
    }

    public static JwtAuthSettings LoadFromEnvironment()
    {
        var secret = ReadRequiredSetting("JWT_SECRET");
        if (Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("JWT_SECRET deve contenere almeno 32 byte effettivi e non può usare placeholder o fallback deboli.");
        }

        return new JwtAuthSettings(
            secret,
            ReadOptionalSetting("JWT_ISSUER", "CineBaseAPI"),
            ReadOptionalSetting("JWT_AUDIENCE", "CineBaseWeb"),
            ReadPositiveIntSetting("JWT_ACCESS_TOKEN_EXPIRY_MINUTES", 15),
            ReadPositiveIntSetting("JWT_REFRESH_TOKEN_EXPIRY_DAYS", 7));
    }

    private static string ReadRequiredSetting(string name)
    {
        var value = Environment.GetEnvironmentVariable(name)?.Trim();
        if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value))
        {
            throw new InvalidOperationException($"Variabile ambiente obbligatoria mancante o non valida: {name}");
        }

        return value;
    }

    private static string ReadOptionalSetting(string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name)?.Trim();
        return string.IsNullOrWhiteSpace(value) || IsPlaceholder(value)
            ? fallback
            : value;
    }

    private static int ReadPositiveIntSetting(string name, int fallback)
    {
        var rawValue = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return fallback;
        }

        if (!int.TryParse(rawValue, out var parsedValue) || parsedValue <= 0)
        {
            throw new InvalidOperationException($"Variabile ambiente non valida: {name}");
        }

        return parsedValue;
    }

    private static bool IsPlaceholder(string value)
    {
        return value.StartsWith('<') && value.EndsWith('>');
    }
}
