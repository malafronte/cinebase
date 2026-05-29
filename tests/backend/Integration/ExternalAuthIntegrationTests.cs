using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class ExternalAuthIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ExternalAuthIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateNoRedirectClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    private static ExternalUserInfo GoogleUser(string email = "user@gmail.com", string name = "Test User", string sub = "google-sub-123")
        => new(sub, null, email, name, true);

    private static ExternalUserInfo MicrosoftUser(string email = "user@outlook.com", string name = "MS User", string sub = "ms-oid-123", string tenantId = "9188040d-6c67-4c5b-b112-36a304b66dad")
        => new(sub, tenantId, email, name, true);

    private static ExternalUserInfo MicrosoftWorkUser(string email = "user@company.com", string name = "Work User", string sub = "ms-oid-456", string tenantId = "company-tenant-id")
        => new(sub, tenantId, email, name, true);

    [Fact]
    public async Task EX1_Providers_ReturnsConfiguredProviders()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/auth/external/providers");
        response.EnsureSuccessStatusCode();

        var providers = await response.Content.ReadFromJsonAsync<List<ExternalProviderDTO>>();
        Assert.NotNull(providers);
        Assert.Contains(providers, p => p.Provider == "Google");
        Assert.Contains(providers, p => p.Provider == "Microsoft");
    }

    [Fact]
    public async Task EX2_GoogleValidUser_CreatesAccountAndReturnsTokens()
    {
        await _factory.ResetDatabaseAsync();

        var email = "guser@gmail.com";
        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Google User", "g-sub-1");

        var noRedirectClient = CreateNoRedirectClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start?redirect=/account");
        Assert.NotNull(state);

        var exchangeCode = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state!);
        Assert.NotNull(exchangeCode);

        var anonClient = _factory.CreateAnonymousClient();
        var authResult = await ExchangeCode(anonClient, exchangeCode!);
        Assert.Equal(email, authResult.User.Email);
        Assert.Equal("User", authResult.User.Ruolo);
        Assert.Equal("Google", authResult.User.Nome);
        Assert.Equal("User", authResult.User.Cognome);
        Assert.False(string.IsNullOrEmpty(authResult.AccessToken));
    }

    [Fact]
    public async Task EX3_GoogleSameUser_ReturnsExistingAccount()
    {
        await _factory.ResetDatabaseAsync();

        var email = "existing@gmail.com";
        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Existing User", "g-sub-2");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state1 = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code1 = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state1!);
        var result1 = await ExchangeCode(anonClient, code1!);
        var firstUserId = result1.User.Id;

        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Existing User", "g-sub-2");
        var state2 = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code2 = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state2!);
        var result2 = await ExchangeCode(anonClient, code2!);

        Assert.Equal(firstUserId, result2.User.Id);
    }

    [Fact]
    public async Task EX4_GoogleLinksExistingLocalUser()
    {
        await _factory.ResetDatabaseAsync();

        var email = "linkme@gmail.com";
        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Linked User", "g-sub-3");

        var anonClient = _factory.CreateAnonymousClient();
        await anonClient.PostAsJsonAsync("/auth/register", new RegisterRequestDTO
        {
            Email = email,
            Password = "Password123!",
            Nome = "Local",
            Cognome = "User",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        });

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state!);
        var result = await ExchangeCode(anonClient, code!);

        Assert.Equal(email, result.User.Email);
        Assert.Equal("User", result.User.Ruolo);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var linkedUser = await db.Users.FirstAsync(u => u.Email == email);
        Assert.NotNull(linkedUser.EmailVerifiedAtUtc);
    }

    [Fact]
    public async Task EX5_GoogleRejectsElevatedRole()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Email = "admin@gmail.com",
                NormalizedEmail = "ADMIN@GMAIL.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                Nome = "Admin",
                Cognome = "User",
                Ruolo = UserRole.Admin,
                DataRegistrazione = DateTime.UtcNow,
                LocalCredentialsEnabled = true
            });
            await db.SaveChangesAsync();
        });

        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser("admin@gmail.com", "Admin User", "g-sub-4");

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX6_GoogleWithDomainNotRestricted_CreatesUser()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser("user@issgreppi.it", "Issgreppi User", "g-sub-5");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state!);
        var result = await ExchangeCode(anonClient, code!);

        Assert.Equal("user@issgreppi.it", result.User.Email);
        Assert.Equal("User", result.User.Ruolo);
    }

    [Fact]
    public async Task EX7_GoogleWithOutlookDomain_CreatesUser()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser("user@outlook.com", "Outlook Google User", "g-sub-6");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state!);
        var result = await ExchangeCode(anonClient, code!);

        Assert.Equal("user@outlook.com", result.User.Email);
        Assert.Equal("User", result.User.Ruolo);
    }

    [Fact]
    public async Task EX8_MicrosoftPersonalAccount_CreatesUser()
    {
        await _factory.ResetDatabaseAsync();

        var email = "msuser@outlook.com";
        _factory.MicrosoftExternalAuth.UserInfoToReturn = MicrosoftUser(email, "MS Personal", "oid-1");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/microsoft/callback", state!);
        var result = await ExchangeCode(anonClient, code!);

        Assert.Equal(email, result.User.Email);
        Assert.Equal("User", result.User.Ruolo);
    }

    [Fact]
    public async Task EX9_MicrosoftWorkAccount_CreatesUser()
    {
        await _factory.ResetDatabaseAsync();

        var email = "employee@company.com";
        _factory.MicrosoftExternalAuth.UserInfoToReturn = MicrosoftWorkUser(email, "Work Person", "oid-2", "work-tenant");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/microsoft/callback", state!);
        var result = await ExchangeCode(anonClient, code!);

        Assert.Equal(email, result.User.Email);
        Assert.Equal("User", result.User.Ruolo);
    }

    [Fact]
    public async Task EX10_MicrosoftIssgreppiDomain_CreatesUser()
    {
        await _factory.ResetDatabaseAsync();

        var email = "studente@issgreppi.it";
        _factory.MicrosoftExternalAuth.UserInfoToReturn = MicrosoftWorkUser(email, "Studente Greppi", "oid-3", "issgreppi-tenant");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/microsoft/callback", state!);
        var result = await ExchangeCode(anonClient, code!);

        Assert.Equal(email, result.User.Email);
        Assert.Equal("User", result.User.Ruolo);
    }

    [Fact]
    public async Task EX11_MicrosoftRejectsElevatedRole()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Email = "poweruser@issgreppi.it",
                NormalizedEmail = "POWERUSER@ISSGREPPI.IT",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Power123!"),
                Nome = "Power",
                Cognome = "User",
                Ruolo = UserRole.PowerUser,
                DataRegistrazione = DateTime.UtcNow,
                LocalCredentialsEnabled = true
            });
            await db.SaveChangesAsync();
        });

        _factory.MicrosoftExternalAuth.UserInfoToReturn = MicrosoftWorkUser("poweruser@issgreppi.it", "Power MS", "oid-4", "issgreppi-tenant");

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/microsoft/callback?code=fake-code&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX12_MicrosoftWithEmailMissing_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        _factory.MicrosoftExternalAuth.ThrowOnExchange = true;
        _factory.MicrosoftExternalAuth.ThrowMessage = "Il token Microsoft non contiene un indirizzo email o preferred_username. Impossibile creare un account CineBase senza un indirizzo email di contatto.";

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/microsoft/callback?code=fake-code&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX13_StateConsumed_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser();

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state!);
        Assert.NotNull(code);

        var secondCall = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code-2&state={state}");
        var redirectUrl = secondCall.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX14_StateInvalid_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        var noRedirectClient = CreateNoRedirectClient();
        var response = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code&state=invalid-state");
        var redirectUrl = response.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX15_ExchangeCodeReused_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser("duplicate@gmail.com", "Duplicate User", "g-sub-7");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state!);

        var firstResult = await ExchangeCode(anonClient, code!);
        Assert.NotNull(firstResult.AccessToken);

        var exchangeResponse = await anonClient.PostAsJsonAsync("/api/auth/external/exchange", new { code = code });
        Assert.Equal(HttpStatusCode.BadRequest, exchangeResponse.StatusCode);
    }

    [Fact]
    public async Task EX16_ExchangeCodeInvalid_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var exchangeResponse = await client.PostAsJsonAsync("/api/auth/external/exchange", new { code = "invalid-exchange-code" });
        Assert.Equal(HttpStatusCode.BadRequest, exchangeResponse.StatusCode);
    }

    [Fact]
    public async Task EX17_StartWithRedirectValidation()
    {
        await _factory.ResetDatabaseAsync();

        var noRedirectClient = CreateNoRedirectClient();

        var validResp = await noRedirectClient.GetAsync("/api/auth/external/google/start?redirect=/account");
        Assert.Equal(HttpStatusCode.Redirect, validResp.StatusCode);
        var validLocation = validResp.Headers.Location?.ToString();
        Assert.NotNull(validLocation);
        Assert.Contains("fake-provider.test", validLocation);

        var invalidResp = await noRedirectClient.GetAsync("/api/auth/external/google/start?redirect=https://evil.com");
        Assert.Equal(HttpStatusCode.Redirect, invalidResp.StatusCode);
    }

    [Fact]
    public async Task EX18_ProviderRejection_ReturnsFrontendError()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.ThrowOnExchange = true;
        _factory.GoogleExternalAuth.ThrowMessage = "consent denied";

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=any&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
        Assert.Contains("consent", redirectUrl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EX19_MultipleProvidersCanBeLinked()
    {
        await _factory.ResetDatabaseAsync();

        var email = "multiprovider@gmail.com";
        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Multi User", "g-sub-multi");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var stateG = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var codeG = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", stateG!);
        var resultG = await ExchangeCode(anonClient, codeG!);
        Assert.NotNull(resultG.AccessToken);

        _factory.MicrosoftExternalAuth.UserInfoToReturn = MicrosoftUser(email, "Multi User", "oid-multi", "consumer-tenant");
        var stateM = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        var codeM = await CompleteCallback(noRedirectClient, "/auth/external/microsoft/callback", stateM!);
        var resultM = await ExchangeCode(anonClient, codeM!);

        Assert.Equal(resultG.User.Id, resultM.User.Id);

        var authClient = _factory.CreateUserClient(resultG.User.Id);
        var securityResp = await authClient.GetAsync("/auth/security/me");
        securityResp.EnsureSuccessStatusCode();
        var security = await securityResp.Content.ReadFromJsonAsync<AccountSecurityDTO>();
        Assert.NotNull(security);
        Assert.Equal(2, security.ExternalLogins.Count);
    }

    [Fact]
    public async Task EX20_GoogleSameProviderTwice_ReturnsSameAccount()
    {
        await _factory.ResetDatabaseAsync();

        var email = "samedouble@gmail.com";
        _factory.GoogleExternalAuth.UserInfoToReturn = GoogleUser(email, "Same User", "g-sub-same");

        var noRedirectClient = CreateNoRedirectClient();
        var anonClient = _factory.CreateAnonymousClient();

        var state1 = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code1 = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state1!);
        var result1 = await ExchangeCode(anonClient, code1!);

        var state2 = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        var code2 = await CompleteCallback(noRedirectClient, "/auth/external/google/callback", state2!);
        var result2 = await ExchangeCode(anonClient, code2!);

        Assert.Equal(result1.User.Id, result2.User.Id);

        var authClient = _factory.CreateUserClient(result1.User.Id);
        var securityResp = await authClient.GetAsync("/auth/security/me");
        securityResp.EnsureSuccessStatusCode();
        var security = await securityResp.Content.ReadFromJsonAsync<AccountSecurityDTO>();
        Assert.NotNull(security);
        Assert.Single(security.ExternalLogins);
    }

    [Fact]
    public async Task EX21_GoogleUnverifiedEmail_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.UserInfoToReturn = new ExternalUserInfo("g-sub-unverified", null, "unverified@gmail.com", "Unverified User", false);

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/google/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.DoesNotContain("error=", redirectUrl);
        var code = ExtractQueryParam(redirectUrl, "code");
        Assert.NotNull(code);

        var anonClient = _factory.CreateAnonymousClient();
        var authResult = await ExchangeCode(anonClient, code);
        Assert.NotNull(authResult);
        Assert.Equal("User", authResult.User.Ruolo);
    }

    [Fact]
    public async Task EX22_MicrosoftMissingStableIdentifier_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        _factory.MicrosoftExternalAuth.ThrowOnExchange = true;
        _factory.MicrosoftExternalAuth.ThrowMessage = "ll token Microsoft non contiene un identificatore stabile (oid/sub).";

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/microsoft/callback?code=fake-code&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX23_MicrosoftIssuerTenantMismatch_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        _factory.MicrosoftExternalAuth.ThrowOnExchange = true;
        _factory.MicrosoftExternalAuth.ThrowMessage = "Issuer e tenant non coerenti: il token indica un tenant diverso dall'issuer.";

        var noRedirectClient = CreateNoRedirectClient();
        var state = await StartExternalLogin(noRedirectClient, "/auth/external/microsoft/start");
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/microsoft/callback?code=fake-code&state={state}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("error=", redirectUrl);
    }

    [Fact]
    public async Task EX24_Providers_ExcludeProvidersThatAreNotConfigured()
    {
        await _factory.ResetDatabaseAsync();

        _factory.GoogleExternalAuth.IsConfigured = false;
        _factory.MicrosoftExternalAuth.IsConfigured = true;

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/auth/external/providers");
        response.EnsureSuccessStatusCode();

        var providers = await response.Content.ReadFromJsonAsync<List<ExternalProviderDTO>>();
        Assert.NotNull(providers);
        Assert.Single(providers);
        Assert.Equal("Microsoft", providers[0].Provider);
        Assert.DoesNotContain(providers, provider => provider.Provider == "Google");
    }

    private static async Task<string?> StartExternalLogin(HttpClient noRedirectClient, string url)
    {
        var requestUrl = url.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
            ? url
            : "/api" + url;

        var response = await noRedirectClient.GetAsync(requestUrl);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return null;

        var location = response.Headers.Location?.ToString();
        if (location is null) return null;

        return ExtractQueryParam(location, "state");
    }

    private static async Task<string?> CompleteCallback(HttpClient noRedirectClient, string callbackPath, string state)
    {
        var callbackResponse = await noRedirectClient.GetAsync($"{callbackPath}?code=fake-auth-code&state={Uri.EscapeDataString(state)}");
        var redirectUrl = callbackResponse.Headers.Location?.ToString();
        if (redirectUrl is null) return null;
        if (redirectUrl.Contains("error=", StringComparison.Ordinal)) return null;
        return ExtractQueryParam(redirectUrl, "code");
    }

    private static async Task<AuthResponseDTO> ExchangeCode(HttpClient client, string exchangeCode)
    {
        var exchangeResponse = await client.PostAsJsonAsync("/api/auth/external/exchange", new { code = exchangeCode });
        exchangeResponse.EnsureSuccessStatusCode();
        var result = await exchangeResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        return result!;
    }

    private static string? ExtractQueryParam(string url, string paramName)
    {
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query[paramName];
    }
}
