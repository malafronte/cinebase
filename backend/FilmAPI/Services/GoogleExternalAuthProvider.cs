using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FilmAPI.Model;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace FilmAPI.Services;

public class GoogleExternalAuthProvider : IExternalAuthProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;
    private readonly bool _requireEmailVerified;

    private const string Authority = "https://accounts.google.com";
    private const string MetadataAddress = "https://accounts.google.com/.well-known/openid-configuration";
    private static readonly string[] ValidIssuers = { "https://accounts.google.com", "accounts.google.com" };

    public ExternalLoginProvider Provider => ExternalLoginProvider.Google;
    public bool IsConfigured => HasConfiguredValue(_clientId) && HasConfiguredValue(_clientSecret);

    public GoogleExternalAuthProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _clientId = Environment.GetEnvironmentVariable("GOOGLE_OAUTH_CLIENT_ID") ?? string.Empty;
        _clientSecret = Environment.GetEnvironmentVariable("GOOGLE_OAUTH_CLIENT_SECRET") ?? string.Empty;
        _redirectUri = Environment.GetEnvironmentVariable("GOOGLE_OAUTH_REDIRECT_URI") ?? "http://localhost:5000/auth/external/google/callback";
        _requireEmailVerified = (Environment.GetEnvironmentVariable("GOOGLE_REQUIRE_EMAIL_VERIFIED") ?? "true")
            .Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    public string BuildAuthorizationUrl(string state, string codeChallenge, string nonce)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Google OAuth non configurato. Verifica GOOGLE_OAUTH_CLIENT_ID e GOOGLE_OAUTH_CLIENT_SECRET.");

        var url = $"{Authority}/o/oauth2/v2/auth" +
                  $"?client_id={Uri.EscapeDataString(_clientId)}" +
                  $"&response_type=code" +
                  $"&redirect_uri={Uri.EscapeDataString(_redirectUri)}" +
                  $"&scope={Uri.EscapeDataString("openid profile email")}" +
                  $"&state={Uri.EscapeDataString(state)}" +
                  $"&code_challenge={Uri.EscapeDataString(codeChallenge)}" +
                  $"&code_challenge_method=S256" +
                  $"&nonce={Uri.EscapeDataString(nonce)}" +
                  $"&prompt=select_account" +
                  $"&max_age=0" +
                  $"&response_mode=query";
        return url;
    }

    public async Task<ExternalUserInfo> ExchangeCodeAsync(string code, string codeVerifier, string expectedNonce)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Google OAuth non configurato. Verifica GOOGLE_OAUTH_CLIENT_ID e GOOGLE_OAUTH_CLIENT_SECRET.");

        var tokenResponse = await ExchangeAuthorizationCodeAsync(code, codeVerifier);
        var idToken = tokenResponse.IdToken;
        if (string.IsNullOrWhiteSpace(idToken))
            throw new InvalidOperationException("La risposta token Google non contiene un ID token.");

        await ValidateIdTokenAsync(idToken, expectedNonce);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(idToken);

        var email = GetPayloadValue(jwt, "email")
            ?? throw new InvalidOperationException("Il token Google non contiene un indirizzo email.");

        var emailVerified = GetPayloadValue(jwt, "email_verified");
        if (_requireEmailVerified && !string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("L'email Google non è verificata. CineBase richiede un account Google con email verificata.");

        var sub = GetPayloadValue(jwt, JwtRegisteredClaimNames.Sub)
            ?? throw new InvalidOperationException("Il token Google non contiene un subject valido.");

        var name = GetPayloadValue(jwt, "name");

        return new ExternalUserInfo(
            ProviderUserId: sub,
            ProviderTenantId: null,
            Email: email,
            Name: name,
            EmailVerified: true);
    }

    private async Task<TokenResponse> ExchangeAuthorizationCodeAsync(string code, string codeVerifier)
    {
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret,
            ["redirect_uri"] = _redirectUri,
            ["grant_type"] = "authorization_code",
            ["code_verifier"] = codeVerifier
        });

        var response = await _httpClient.PostAsync("https://oauth2.googleapis.com/token", content);
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            var error = ParseError(body);
            throw new InvalidOperationException($"Errore scambio codice Google: {error}");
        }

        var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower })
            ?? throw new InvalidOperationException("Risposta token Google non valida.");

        if (string.IsNullOrWhiteSpace(tokenResponse.IdToken))
            throw new InvalidOperationException("La risposta token Google non contiene un ID token.");

        return tokenResponse;
    }

    private async Task<System.Security.Claims.ClaimsPrincipal> ValidateIdTokenAsync(string idToken, string expectedNonce)
    {
        var configurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            MetadataAddress,
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever(_httpClient) { RequireHttps = true });

        var config = await configurationManager.GetConfigurationAsync();

        var tokenHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = ValidIssuers,
            ValidateAudience = true,
            ValidAudience = _clientId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = config.SigningKeys,
            RequireSignedTokens = true
        };

        var result = await tokenHandler.ValidateTokenAsync(idToken, validationParameters);
        if (!result.IsValid)
            throw new InvalidOperationException($"ID token Google non valido: {result.Exception?.Message ?? "validazione fallita"}");

        var nonce = result.SecurityToken is JwtSecurityToken jwt
            ? GetPayloadValue(jwt, "nonce")
            : null;
        if (!string.Equals(nonce, expectedNonce, StringComparison.Ordinal))
            throw new InvalidOperationException("Nonce Google non corrispondente.");

        return new System.Security.Claims.ClaimsPrincipal(result.ClaimsIdentity);
    }

    private static string? GetPayloadValue(JwtSecurityToken jwt, string key)
    {
        return jwt.Payload.TryGetValue(key, out var value) ? value?.ToString() : null;
    }

    private static string ParseError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error_description", out var desc))
                return desc.GetString() ?? body;
            if (doc.RootElement.TryGetProperty("error", out var err))
                return err.GetString() ?? body;
        }
        catch { }
        return body;
    }

    private static bool HasConfiguredValue(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && !(value.StartsWith('<') && value.EndsWith('>'));
    }

    private class TokenResponse
    {
        public string? IdToken { get; set; }
        public string? AccessToken { get; set; }
        public string? TokenType { get; set; }
        public string? RefreshToken { get; set; }
    }
}
