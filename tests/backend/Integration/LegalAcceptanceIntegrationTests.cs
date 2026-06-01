using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class LegalAcceptanceIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public LegalAcceptanceIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static ExternalUserInfo GoogleUser(string email = "user@gmail.com", string name = "Test User", string sub = "google-sub-legal")
        => new(sub, null, email, name, true);

    private HttpClient CreateNoRedirectClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    private static string? ExtractQueryParam(string url, string paramName)
    {
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query[paramName];
    }

    [Fact]
    public async Task LA1_Registration_RejectsWithoutLegalAcceptance()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/auth/register", new RegisterRequestDTO
        {
            Email = "legal-reject@test.com",
            Password = "Password123!",
            Nome = "Legal",
            Cognome = "Test"
        });

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task LA2_Registration_SavesLegalAcceptance()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var registerResponse = await client.PostAsJsonAsync("/auth/register", new RegisterRequestDTO
        {
            Email = "legalok@test.com",
            Password = "Password123!",
            Nome = "Legal",
            Cognome = "OK",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        });
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var authResult = await registerResponse.Content.ReadFromJsonAsync<RegisterResponseDTO>();
        Assert.NotNull(authResult);
        Assert.True(authResult.RequiresEmailVerification);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var user = await db.Users.FirstAsync(u => u.Email == "legalok@test.com");
        Assert.NotNull(user.PrivacyPolicyVersion);
        Assert.NotNull(user.PrivacyPolicyAcceptedAtUtc);
        Assert.NotNull(user.TermsAcceptedVersion);
        Assert.NotNull(user.TermsAcceptedAtUtc);
    }

    [Fact]
    public async Task LA3_SocialLogin_NewAccount_LegalVersionsNotAutoAccepted()
    {
        await _factory.ResetDatabaseAsync();

        var email = "sociallegal@test.com";
        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Social Legal", "g-sub-legal");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await noRedirectClient.GetAsync("/api/auth/external/google/start");
        var redirectUrl = state.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        var stateParam = ExtractQueryParam(redirectUrl, "state");
        Assert.NotNull(stateParam);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code&state={Uri.EscapeDataString(stateParam)}");
        var location = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(location);
        Assert.DoesNotContain("error=", location, StringComparison.OrdinalIgnoreCase);
        var codeParam = ExtractQueryParam(location, "code");
        Assert.NotNull(codeParam);

        var exchangeResponse = await anonClient.PostAsJsonAsync("/api/auth/external/exchange", new ExternalExchangeRequestDTO { Code = codeParam });
        Assert.Equal(HttpStatusCode.OK, exchangeResponse.StatusCode);
        var authResult = await exchangeResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(authResult);
        Assert.True(authResult.RequiresLegalAcceptance);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var user = await db.Users.FirstAsync(u => u.Email == email);
        Assert.NotNull(user);
        Assert.Null(user.PrivacyPolicyVersion);
        Assert.Null(user.PrivacyPolicyAcceptedAtUtc);
    }

    [Fact]
    public async Task LA4_AuthenticatedUser_CanAcceptLegalDocuments()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Email = "accept-legacy@test.com",
                NormalizedEmail = "ACCEPT-LEGACY@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!"),
                LocalCredentialsEnabled = true,
                EmailVerifiedAtUtc = DateTime.UtcNow,
                Nome = "Legacy",
                Cognome = "User",
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow.AddDays(-30),
                AuthVersion = 0
            });
            await db.SaveChangesAsync();
        });

        var userClient = _factory.CreateAuthenticatedClient("User", userId: 1, email: "accept-legacy@test.com", nome: "Legacy");
        var response = await userClient.PostAsync("/auth/me/legal-acceptance", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var user = await db.Users.FindAsync(1);
        Assert.NotNull(user);
        Assert.NotNull(user.PrivacyPolicyVersion);
        Assert.NotNull(user.PrivacyPolicyAcceptedAtUtc);
        Assert.NotNull(user.TermsAcceptedVersion);
        Assert.NotNull(user.TermsAcceptedAtUtc);
    }

    [Fact]
    public async Task LA5_LegalAcceptance_RequiresAuthentication()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsync("/auth/me/legal-acceptance", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LA6_FrontendConfig_ExposesLegalVersions()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/api/config/frontend");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var stripeCheckoutEnabled = json.GetProperty("stripeCheckoutEnabled").GetBoolean();
        var legal = json.GetProperty("legal");
        var privacyVersion = legal.GetProperty("privacyPolicyVersion").GetString();
        var termsVersion = legal.GetProperty("termsConditionsVersion").GetString();
        var dpoEnabled = legal.GetProperty("dpoEnabled").GetBoolean();

        Assert.False(stripeCheckoutEnabled);
        Assert.NotNull(privacyVersion);
        Assert.NotNull(termsVersion);
        Assert.False(dpoEnabled);
    }
}
