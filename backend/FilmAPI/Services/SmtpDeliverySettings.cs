using MailKit.Net.Smtp;
using MailKit.Security;

namespace FilmAPI.Services;

internal sealed record SmtpDeliverySettings(
    string? Host,
    int Port,
    string? User,
    string? Password,
    string? FromEmail,
    string FromName,
    bool RequireAuth,
    SecureSocketOptions SecureSocketOptions)
{
    public static SmtpDeliverySettings LoadFromEnvironment()
    {
        var smtpPort = int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var port)
            ? port
            : 587;

        return new SmtpDeliverySettings(
            ReadSetting("SMTP_HOST"),
            smtpPort,
            ReadSetting("SMTP_USER"),
            ReadSetting("SMTP_PASSWORD"),
            ReadSetting("SMTP_FROM_EMAIL"),
            ReadSetting("SMTP_FROM_NAME") ?? "CineBase",
            ParseBoolean(Environment.GetEnvironmentVariable("SMTP_REQUIRE_AUTH"), defaultValue: true),
            ParseSecureSocketOptions(Environment.GetEnvironmentVariable("SMTP_SECURE_SOCKET_OPTIONS")));
    }

    public bool HasCompleteConfiguration()
    {
        if (string.IsNullOrWhiteSpace(Host) || string.IsNullOrWhiteSpace(FromEmail))
        {
            return false;
        }

        if (!RequireAuth)
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(User)
            && !string.IsNullOrWhiteSpace(Password);
    }

    public async Task ConnectAsync(SmtpClient client, CancellationToken cancellationToken)
    {
        await client.ConnectAsync(Host!, Port, SecureSocketOptions, cancellationToken);

        if (RequireAuth)
        {
            await client.AuthenticateAsync(User!, Password!, cancellationToken);
        }
    }

    internal static bool ParseBoolean(string? rawValue, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return defaultValue;
        }

        return rawValue.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    internal static SecureSocketOptions ParseSecureSocketOptions(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return SecureSocketOptions.StartTls;
        }

        return rawValue.Trim().ToLowerInvariant() switch
        {
            "none" => SecureSocketOptions.None,
            "auto" => SecureSocketOptions.Auto,
            "sslonconnect" or "ssl_on_connect" => SecureSocketOptions.SslOnConnect,
            "starttls" or "start_tls" => SecureSocketOptions.StartTls,
            "starttlswhenavailable" or "start_tls_when_available" => SecureSocketOptions.StartTlsWhenAvailable,
            _ => SecureSocketOptions.StartTls
        };
    }

    private static string? ReadSetting(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return IsPlaceholder(trimmed) ? null : trimmed;
    }

    private static bool IsPlaceholder(string value)
    {
        return value.StartsWith('<') && value.EndsWith('>');
    }
}
