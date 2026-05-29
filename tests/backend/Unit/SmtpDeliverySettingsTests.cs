using FilmAPI.Services;
using MailKit.Security;

namespace FilmAPI.Tests.Unit;

public class SmtpDeliverySettingsTests
{
    [Fact]
    public void LoadFromEnvironment_AllowsLocalMailpitWithoutAuth()
    {
        using var scope = new EnvironmentVariableScope(new Dictionary<string, string?>
        {
            ["SMTP_HOST"] = "mailpit",
            ["SMTP_PORT"] = "1025",
            ["SMTP_USER"] = "<unused>",
            ["SMTP_PASSWORD"] = "<unused>",
            ["SMTP_FROM_EMAIL"] = "noreply@cinebase.test",
            ["SMTP_FROM_NAME"] = "CineBase Test",
            ["SMTP_REQUIRE_AUTH"] = "false",
            ["SMTP_SECURE_SOCKET_OPTIONS"] = "None"
        });

        var settings = SmtpDeliverySettings.LoadFromEnvironment();

        Assert.Equal("mailpit", settings.Host);
        Assert.Equal(1025, settings.Port);
        Assert.Null(settings.User);
        Assert.Null(settings.Password);
        Assert.Equal("noreply@cinebase.test", settings.FromEmail);
        Assert.Equal("CineBase Test", settings.FromName);
        Assert.False(settings.RequireAuth);
        Assert.Equal(SecureSocketOptions.None, settings.SecureSocketOptions);
        Assert.True(settings.HasCompleteConfiguration());
    }

    [Fact]
    public void LoadFromEnvironment_DefaultsToAuthenticatedStartTls()
    {
        using var scope = new EnvironmentVariableScope(new Dictionary<string, string?>
        {
            ["SMTP_HOST"] = "smtp.example.test",
            ["SMTP_PORT"] = "587",
            ["SMTP_USER"] = null,
            ["SMTP_PASSWORD"] = null,
            ["SMTP_FROM_EMAIL"] = "noreply@cinebase.test",
            ["SMTP_FROM_NAME"] = "CineBase"
        });

        var settings = SmtpDeliverySettings.LoadFromEnvironment();

        Assert.True(settings.RequireAuth);
        Assert.Equal(SecureSocketOptions.StartTls, settings.SecureSocketOptions);
        Assert.False(settings.HasCompleteConfiguration());
    }

    private sealed class EnvironmentVariableScope : IDisposable
    {
        private readonly Dictionary<string, string?> _originalValues;

        public EnvironmentVariableScope(IReadOnlyDictionary<string, string?> values)
        {
            _originalValues = values.Keys.ToDictionary(
                key => key,
                key => Environment.GetEnvironmentVariable(key),
                StringComparer.Ordinal);

            foreach (var (key, value) in values)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }

        public void Dispose()
        {
            foreach (var (key, value) in _originalValues)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
