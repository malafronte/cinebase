using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class AuthLifecycleSmokeTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthLifecycleSmokeTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }


    [Fact]
    public async Task AL1_RefreshTokenRotation_RevokesOldToken_AndIssuesNewOne()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("rotation@test.com", "Password123!", "Rotation", "Test");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "rotation@test.com",
            Password = "Password123!",
            DeviceId = "rotation-device"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        AddAllowedOriginHeaders(client);
        var firstRefresh = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "rotation-device" });
        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var storedTokens = await db.RefreshTokens
            .Where(rt => rt.DeviceId == "rotation-device")
            .ToListAsync();

        Assert.Equal(2, storedTokens.Count);
        Assert.Contains(storedTokens, rt => rt.RevokedAt != null);
        Assert.Contains(storedTokens, rt => rt.RevokedAt == null);
    }

    [Fact]
    public async Task AL2_LogoutIsIdempotent_AndRevokesTokenServerSide()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("idem@test.com", "Password123!", "Idempotent", "Logout");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "idem@test.com",
            Password = "Password123!",
            DeviceId = "idem-device"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        AddAllowedOriginHeaders(client);
        var firstLogout = await client.PostAsJsonAsync("/auth/logout", new RefreshTokenRequestDTO { DeviceId = "idem-device" });
        Assert.Equal(HttpStatusCode.OK, firstLogout.StatusCode);

        var secondLogout = await client.PostAsJsonAsync("/auth/logout", new RefreshTokenRequestDTO { DeviceId = "idem-device" });
        Assert.Equal(HttpStatusCode.OK, secondLogout.StatusCode);

        var refreshAfterLogout = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "idem-device" });
        Assert.Equal(HttpStatusCode.Unauthorized, refreshAfterLogout.StatusCode);
    }

    [Fact]
    public async Task AL3_ExpiredCookie_RefreshReturnsUnauthorized()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("expired@test.com", "Password123!", "Expired", "Cookie");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "expired@test.com",
            Password = "Password123!",
            DeviceId = "expired-device"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var token = await db.RefreshTokens.SingleAsync(rt => rt.DeviceId == "expired-device");
        token.ExpiresAt = DateTime.UtcNow.AddHours(-1);
        token.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        AddAllowedOriginHeaders(client);
        var refreshResponse = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "expired-device" });
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task AL4_RefreshWithoutOrigin_ReturnsForbidden()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("noorigin@test.com", "Password123!", "NoOrigin", "Test");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "noorigin@test.com",
            Password = "Password123!",
            DeviceId = "noorigin-device"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var refreshResponse = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "noorigin-device" });
        Assert.Equal(HttpStatusCode.Forbidden, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task AL5_MeWithoutToken_ReturnsUnauthorized()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AL6_CookieDoesNotLeakRefreshToken_Body()
    {
        await _factory.ResetDatabaseAsync();
        await CreateVerifiedUserAsync("noleak@test.com", "Password123!", "NoLeak", "Test");
        var client = _factory.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "noleak@test.com",
            Password = "Password123!",
            DeviceId = "noleak-device"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", loginBody, StringComparison.OrdinalIgnoreCase);

        AddAllowedOriginHeaders(client);
        var refreshResponse = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequestDTO { DeviceId = "noleak-device" });
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var refreshBody = await refreshResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", refreshBody, StringComparison.OrdinalIgnoreCase);
    }

    private static void AddAllowedOriginHeaders(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Remove("Referer");
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5001");
        client.DefaultRequestHeaders.Add("Referer", "http://localhost:5001/");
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
}
