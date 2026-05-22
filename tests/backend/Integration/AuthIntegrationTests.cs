using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class AuthIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task A1_Register_ReturnsPendingVerificationResponse_WithValidData()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var request = new RegisterRequestDTO
        {
            Email = "user@test.com",
            Password = "Password123!",
            Nome = "Mario",
            Cognome = "Rossi",
            Telefono = "1234567890",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        };

        var response = await client.PostAsJsonAsync("/auth/register", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<RegisterResponseDTO>();
        Assert.NotNull(payload);
        Assert.Equal("user@test.com", payload.Email);
        Assert.True(payload.RequiresEmailVerification);
        Assert.Contains("verifica", payload.Message, StringComparison.OrdinalIgnoreCase);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var user = await db.Users.FirstAsync(u => u.Email == "user@test.com");
        Assert.Null(user.EmailVerifiedAtUtc);

        await Task.Delay(100);
        Assert.Contains(_factory.AccountEmailService.SentEmails, e => e.Tipo == "EmailVerification" && e.RecipientEmail == "user@test.com");
    }

    [Fact]
    public async Task A2_Register_ReturnsConflict_WhenEmailAlreadyExists()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var request = new RegisterRequestDTO
        {
            Email = "duplicate@test.com",
            Password = "Password123!",
            Nome = "Mario",
            Cognome = "Rossi",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        };

        await client.PostAsJsonAsync("/auth/register", request);
        var response = await client.PostAsJsonAsync("/auth/register", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A3_Login_ReturnsForbidden_WhenEmailNotVerified()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var registerRequest = new RegisterRequestDTO
        {
            Email = "login@test.com",
            Password = "Password123!",
            Nome = "Luigi",
            Cognome = "Verdi",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        };
        await client.PostAsJsonAsync("/auth/register", registerRequest);

        var loginRequest = new LoginRequestDTO
        {
            Email = "login@test.com",
            Password = "Password123!"
        };

        var response = await client.PostAsJsonAsync("/auth/login", loginRequest);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(payload);
        Assert.Equal("email_verification_required", payload["code"]);
    }

    [Fact]
    public async Task A4_Login_ReturnsUnauthorized_WithInvalidCredentials()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var registerRequest = new RegisterRequestDTO
        {
            Email = "wrong@test.com",
            Password = "Password123!",
            Nome = "Test",
            Cognome = "User",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        };
        await client.PostAsJsonAsync("/auth/register", registerRequest);

        var loginRequest = new LoginRequestDTO
        {
            Email = "wrong@test.com",
            Password = "WrongPassword!"
        };

        var response = await client.PostAsJsonAsync("/auth/login", loginRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A5_EmailVerification_EnablesLogin_WithValidToken()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        await client.PostAsJsonAsync("/auth/register", new RegisterRequestDTO
        {
            Email = "verify@test.com",
            Password = "Password123!",
            Nome = "Verify",
            Cognome = "User",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        });

        await Task.Delay(100);
        var email = _factory.AccountEmailService.SentEmails.Last(e => e.Tipo == "EmailVerification" && e.RecipientEmail == "verify@test.com");
        var token = ExtractToken(email.ActionUrl!);

        var confirmResponse = await client.PostAsJsonAsync("/auth/email-verification/confirm", new EmailVerificationConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "verify@test.com",
            Password = "Password123!"
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var payload = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(payload);
        Assert.Equal("verify@test.com", payload.User.Email);
        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var loginCookies));
        Assert.Contains(loginCookies, value => value.Contains("cinebase_refresh=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A6_EmailVerification_RejectsReusedToken()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        await client.PostAsJsonAsync("/auth/register", new RegisterRequestDTO
        {
            Email = "reuse-verify@test.com",
            Password = "Password123!",
            Nome = "Reuse",
            Cognome = "Verify",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        });

        await Task.Delay(100);
        var email = _factory.AccountEmailService.SentEmails.Last(e => e.Tipo == "EmailVerification" && e.RecipientEmail == "reuse-verify@test.com");
        var token = ExtractToken(email.ActionUrl!);

        var first = await client.PostAsJsonAsync("/auth/email-verification/confirm", new EmailVerificationConfirmDTO { Token = token });
        var second = await client.PostAsJsonAsync("/auth/email-verification/confirm", new EmailVerificationConfirmDTO { Token = token });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
    }

    [Fact]
    public async Task A7_EmailVerificationResend_CreatesNewToken_ForUnverifiedUser()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        await client.PostAsJsonAsync("/auth/register", new RegisterRequestDTO
        {
            Email = "resend@test.com",
            Password = "Password123!",
            Nome = "Resend",
            Cognome = "User",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        });

        await Task.Delay(100);
        var initialCount = _factory.AccountEmailService.SentEmails.Count(e => e.Tipo == "EmailVerification" && e.RecipientEmail == "resend@test.com");

        var resendResponse = await client.PostAsJsonAsync("/auth/email-verification/resend", new EmailVerificationRequestDTO { Email = "resend@test.com" });
        Assert.Equal(HttpStatusCode.OK, resendResponse.StatusCode);

        await Task.Delay(100);
        var newCount = _factory.AccountEmailService.SentEmails.Count(e => e.Tipo == "EmailVerification" && e.RecipientEmail == "resend@test.com");
        Assert.True(newCount > initialCount);
    }

    [Fact]
    public async Task A8_Refresh_ReturnsNewTokens_AndRevokesOldRefreshToken()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var registerRequest = new RegisterRequestDTO
        {
            Email = "refresh@test.com",
            Password = "Password123!",
            Nome = "Refresh",
            Cognome = "Test",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        };
        var verifyUser = await CreateVerifiedUserAsync("refresh@test.com", "Password123!", "Refresh", "Test");

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO { Email = verifyUser.Email, Password = "Password123!" });
        var loginPayload = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(loginPayload);

        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var loginCookies));
        var oldRefreshToken = ExtractRefreshToken(loginCookies);
        Assert.NotEmpty(oldRefreshToken);

        var refreshRequest = new RefreshTokenRequestDTO
        {
            DeviceId = "web-default"
        };

        AddAllowedOriginHeaders(client);

        var refreshResponse = await client.PostAsJsonAsync("/auth/refresh", refreshRequest);

        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var refreshPayload = await refreshResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(refreshPayload);
        Assert.NotEmpty(refreshPayload.AccessToken);
        Assert.True(refreshResponse.Headers.TryGetValues("Set-Cookie", out var refreshCookies));
        var newRefreshToken = ExtractRefreshToken(refreshCookies);
        Assert.NotEmpty(newRefreshToken);
        Assert.NotEqual(oldRefreshToken, newRefreshToken);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
            var storedTokens = await db.RefreshTokens
                .Where(rt => rt.UserId == verifyUser.Id)
                .ToListAsync();

            Assert.DoesNotContain(storedTokens, rt => rt.Token == oldRefreshToken || rt.Token == newRefreshToken);
            Assert.Contains(storedTokens, rt => rt.Token == RefreshTokenProtector.HashToken(oldRefreshToken) && rt.RevokedAt != null);
            Assert.Contains(storedTokens, rt => rt.Token == RefreshTokenProtector.HashToken(newRefreshToken) && rt.RevokedAt == null);
        }

        var reuseClient = _factory.CreateAnonymousClient();
        reuseClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", $"{AuthCookieService.RefreshTokenCookieName}={oldRefreshToken}");
        AddAllowedOriginHeaders(reuseClient);
        var reuseResponse = await reuseClient.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "web-default" });
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);
    }

    [Fact]
    public async Task A9_Refresh_ReturnsUnauthorized_WithInvalidToken()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();
        AddAllowedOriginHeaders(client);

        var refreshRequest = new RefreshTokenRequestDTO
        {
            RefreshToken = "invalid-token-that-does-not-exist"
        };

        var response = await client.PostAsJsonAsync("/auth/refresh", refreshRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A10_Logout_RevokesRefreshToken()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        await CreateVerifiedUserAsync("logout@test.com", "Password123!", "Logout", "Test");
        var registerPayload = await (await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "logout@test.com",
            Password = "Password123!"
        })).Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(registerPayload);

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "logout@test.com",
            Password = "Password123!"
        });
        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var loginCookies));
        var refreshToken = ExtractRefreshToken(loginCookies);

        var logoutRequest = new RefreshTokenRequestDTO
        {
            DeviceId = "web-default"
        };

        var logoutClient = _factory.CreateAnonymousClient();
        logoutClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", $"{AuthCookieService.RefreshTokenCookieName}={refreshToken}");
        AddAllowedOriginHeaders(logoutClient);
        var logoutResponse = await logoutClient.PostAsJsonAsync("/auth/logout", logoutRequest);

        Assert.Equal(HttpStatusCode.OK, logoutResponse.StatusCode);

        var repeatedLogoutResponse = await logoutClient.PostAsJsonAsync("/auth/logout", logoutRequest);
        Assert.Equal(HttpStatusCode.OK, repeatedLogoutResponse.StatusCode);

        var reuseClient = _factory.CreateAnonymousClient();
        reuseClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", $"{AuthCookieService.RefreshTokenCookieName}={refreshToken}");
        AddAllowedOriginHeaders(reuseClient);
        var reuseResponse = await reuseClient.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "web-default" });
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);
    }

    [Fact]
    public async Task A13_LoginRefreshLogout_UseCookieBasedSessionContract()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("cookie@test.com", "Password123!", "Cookie", "User");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "cookie@test.com",
            Password = "Password123!",
            DeviceId = "cookie-device"
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var loginCookies));
        var loginSetCookie = string.Join("\n", loginCookies);
        Assert.Contains("cinebase_refresh=", loginSetCookie, StringComparison.Ordinal);
        Assert.Contains("HttpOnly", loginSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=Strict", loginSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Path=/api/auth", loginSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refreshToken", loginBody, StringComparison.OrdinalIgnoreCase);

        AddAllowedOriginHeaders(client);
        var refreshResponse = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "cookie-device" });
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var refreshBody = await refreshResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", refreshBody, StringComparison.OrdinalIgnoreCase);

        var logoutResponse = await client.PostAsJsonAsync("/auth/logout", new RefreshTokenRequestDTO { DeviceId = "cookie-device" });
        Assert.Equal(HttpStatusCode.OK, logoutResponse.StatusCode);
        Assert.True(logoutResponse.Headers.TryGetValues("Set-Cookie", out var logoutCookies));
        Assert.Contains(logoutCookies, value => value.Contains("cinebase_refresh=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A14_Refresh_RejectsRequestWithoutAllowedOriginOrReferer()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("origin@test.com", "Password123!", "Origin", "Guard");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "origin@test.com",
            Password = "Password123!",
            DeviceId = "origin-device"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var refreshResponse = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "origin-device" });
        Assert.Equal(HttpStatusCode.Forbidden, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task A11_Me_ReturnsUserInfo_WhenAuthenticated()
    {
        await _factory.ResetDatabaseAsync(seed: async db =>
        {
            db.Users.Add(new User
            {
                Email = "me@test.com",
                NormalizedEmail = "ME@TEST.COM",
                PasswordHash = "hash",
                Nome = "MeUser",
                Cognome = "Test",
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "me@test.com", nome: "MeUser");

        var response = await client.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<UserInfoDTO>();
        Assert.NotNull(payload);
        Assert.Equal("me@test.com", payload.Email);
        Assert.Equal("MeUser", payload.Nome);
    }

    [Fact]
    public async Task A12_SeedAsync_BackfillsLegacyRawRefreshTokensToHashes()
    {
        var rawRefreshToken = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));

        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = new User
            {
                Email = "legacy-refresh@test.com",
                NormalizedEmail = "LEGACY-REFRESH@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!"),
                LocalCredentialsEnabled = true,
                EmailVerifiedAtUtc = DateTime.UtcNow,
                Nome = "Legacy",
                Cognome = "Refresh",
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();

            db.RefreshTokens.Add(new RefreshToken
            {
                Token = rawRefreshToken,
                UserId = user.Id,
                DeviceId = "legacy-device",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                CreatedAt = DateTime.UtcNow
            });
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var seeder = new DataSeeder(db);

        await seeder.SeedAsync();

        var storedToken = await db.RefreshTokens.SingleAsync();
        Assert.Equal(RefreshTokenProtector.HashToken(rawRefreshToken), storedToken.Token);
    }

    [Fact]
    public async Task A15_LoginCookie_DoesNotIncludeSecureFlag_InDevelopment()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("dev@test.com", "Password123!", "Dev", "Test");

        var client = _factory.CreateAnonymousClient();

        var loginRequest = new LoginRequestDTO
        {
            Email = "dev@test.com",
            Password = "Password123!",
            DeviceId = "dev-device"
        };

        var loginResponse = await client.PostAsJsonAsync("/auth/login", loginRequest);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var loginCookies));
        var loginSetCookie = string.Join("\n", loginCookies!);
        Assert.Contains("cinebase_refresh=", loginSetCookie, StringComparison.Ordinal);
        Assert.Contains("HttpOnly", loginSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=Strict", loginSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Path=/api/auth", loginSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Secure", loginSetCookie, StringComparison.OrdinalIgnoreCase);

        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", loginBody, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<User> CreateVerifiedUserAsync(string email, string password, string nome, string cognome)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

        var user = new User
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            LocalCredentialsEnabled = true,
            EmailVerifiedAtUtc = DateTime.UtcNow,
            Nome = nome,
            Cognome = cognome,
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static string ExtractToken(string url)
    {
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query["token"] ?? string.Empty;
    }

    private static string ExtractRefreshToken(IEnumerable<string> setCookieHeaders)
    {
        foreach (var header in setCookieHeaders)
        {
            var parts = header.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var cookie = parts.FirstOrDefault(part => part.StartsWith(AuthCookieService.RefreshTokenCookieName + "=", StringComparison.Ordinal));
            if (cookie is not null)
            {
                return Uri.UnescapeDataString(cookie[(AuthCookieService.RefreshTokenCookieName.Length + 1)..]);
            }
        }

        return string.Empty;
    }

    private static void AddAllowedOriginHeaders(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Remove("Referer");
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5001");
        client.DefaultRequestHeaders.Add("Referer", "http://localhost:5001/");
    }
}
