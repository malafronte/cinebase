using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FilmAPI.Model;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace FilmAPI.Services;

public class MicrosoftExternalAuthProvider : IExternalAuthProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;
    private readonly string _authority;
    private readonly bool _requireEmailClaim;

    private const string CommonAuthority = "common";

    public ExternalLoginProvider Provider => ExternalLoginProvider.Microsoft;
    public bool IsConfigured => HasConfiguredValue(_clientId) && HasConfiguredValue(_clientSecret);

    public MicrosoftExternalAuthProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _clientId = Environment.GetEnvironmentVariable("MICROSOFT_OAUTH_CLIENT_ID") ?? string.Empty;
        _clientSecret = Environment.GetEnvironmentVariable("MICROSOFT_OAUTH_CLIENT_SECRET") ?? string.Empty;
        _redirectUri = Environment.GetEnvironmentVariable("MICROSOFT_OAUTH_REDIRECT_URI") ?? "http://localhost:5000/auth/external/microsoft/callback";
        _authority = Environment.GetEnvironmentVariable("MICROSOFT_AUTHORITY") ?? CommonAuthority;
        _requireEmailClaim = (Environment.GetEnvironmentVariable("MICROSOFT_REQUIRE_EMAIL_CLAIM") ?? "true")
            .Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    public string BuildAuthorizationUrl(string state, string codeChallenge, string nonce)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Microsoft OAuth non configurato. Verifica MICROSOFT_OAUTH_CLIENT_ID e MICROSOFT_OAUTH_CLIENT_SECRET.");

        var authority = NormalizeAuthority(_authority);

        var url = $"{authority}/oauth2/v2.0/authorize" +
                  $"?client_id={Uri.EscapeDataString(_clientId)}" +
                  $"&response_type=code" +
                  $"&redirect_uri={Uri.EscapeDataString(_redirectUri)}" +
                  $"&scope={Uri.EscapeDataString("openid profile email")}" +
                  $"&state={Uri.EscapeDataString(state)}" +
                  $"&code_challenge={Uri.EscapeDataString(codeChallenge)}" +
                  $"&code_challenge_method=S256" +
                  $"&nonce={Uri.EscapeDataString(nonce)}" +
                  $"&prompt=login" +
                  $"&max_age=0" +
                  $"&response_mode=query";
        return url;
    }

    public async Task<ExternalUserInfo> ExchangeCodeAsync(string code, string codeVerifier, string expectedNonce)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Microsoft OAuth non configurato. Verifica MICROSOFT_OAUTH_CLIENT_ID e MICROSOFT_OAUTH_CLIENT_SECRET.");

        var tokenResponse = await ExchangeAuthorizationCodeAsync(code, codeVerifier);
        var idToken = tokenResponse.IdToken;
        if (string.IsNullOrWhiteSpace(idToken))
            throw new InvalidOperationException("La risposta token Microsoft non contiene un ID token.");

        await ValidateIdTokenAsync(idToken, expectedNonce);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(idToken);

        var tid = GetPayloadValue(jwt, "tid")
            ?? throw new InvalidOperationException("Il token Microsoft non contiene un tenant ID (tid).");

        var oid = GetPayloadValue(jwt, "oid")
            ?? GetPayloadValue(jwt, JwtRegisteredClaimNames.Sub)
            ?? throw new InvalidOperationException("Il token Microsoft non contiene un identificatore stabile (oid o sub).");

        var email = GetPayloadValue(jwt, "email")
            ?? GetPayloadValue(jwt, "preferred_username");

        if (_requireEmailClaim && string.IsNullOrWhiteSpace(email))
            throw new InvalidOperationException("Il token Microsoft non contiene un indirizzo email o preferred_username. Impossibile creare un account CineBase senza un indirizzo email di contatto.");

        if (!string.IsNullOrWhiteSpace(email) && !email.Contains('@', StringComparison.Ordinal))
            throw new InvalidOperationException($"L'indirizzo restituito da Microsoft ({email}) non è un indirizzo email valido. Accedi con un account che fornisca un indirizzo email.");

        var name = GetPayloadValue(jwt, "name");

        return new ExternalUserInfo(
            ProviderUserId: oid,
            ProviderTenantId: tid,
            Email: email ?? string.Empty,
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

        var tokenUrl = $"{NormalizeAuthority(_authority)}/oauth2/v2.0/token";
        var response = await _httpClient.PostAsync(tokenUrl, content);
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            var error = ParseError(body);
            throw new InvalidOperationException($"Errore scambio codice Microsoft: {error}");
        }

        var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower })
            ?? throw new InvalidOperationException("Risposta token Microsoft non valida.");

        if (string.IsNullOrWhiteSpace(tokenResponse.IdToken))
            throw new InvalidOperationException("La risposta token Microsoft non contiene un ID token.");

        return tokenResponse;
    }

    private async Task<System.Security.Claims.ClaimsPrincipal> ValidateIdTokenAsync(string idToken, string expectedNonce)
    {
        var tenantId = await ExtractTenantIdFromIdTokenAsync(idToken);
        var metadataAddress = $"https://login.microsoftonline.com/{tenantId}/v2.0/.well-known/openid-configuration";

        var configurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            metadataAddress,
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever(_httpClient) { RequireHttps = true });

        var config = await configurationManager.GetConfigurationAsync();

        var validIssuers = new List<string>
        {
            $"https://login.microsoftonline.com/{tenantId}/v2.0",
            $"https://login.microsoftonline.com/{tenantId}/",
            $"https://sts.windows.net/{tenantId}/"
        };

        var tokenHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = validIssuers,
            ValidateAudience = true,
            ValidAudience = _clientId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = config.SigningKeys,
            RequireSignedTokens = true
        };

        var result = await tokenHandler.ValidateTokenAsync(idToken, validationParameters);
        if (!result.IsValid)
            throw new InvalidOperationException($"ID token Microsoft non valido: {result.Exception?.Message ?? "validazione fallita"}");

        if (result.SecurityToken is JwtSecurityToken jwt)
        {
            var tokenTid = jwt.Payload["tid"]?.ToString();
            if (!string.Equals(tokenTid, tenantId, StringComparison.Ordinal))
                throw new InvalidOperationException("Il tenant ID del token Microsoft non corrisponde all'issuer del tenant.");
        }

        if (result.SecurityToken is JwtSecurityToken nonceJwt)
        {
            var tokenNonce = nonceJwt.Payload["nonce"]?.ToString();
            if (!string.Equals(tokenNonce, expectedNonce, StringComparison.Ordinal))
                throw new InvalidOperationException("Nonce Microsoft non corrispondente.");
        }

        return new System.Security.Claims.ClaimsPrincipal(result.ClaimsIdentity);
    }

    private async Task<string> ExtractTenantIdFromIdTokenAsync(string idToken)
    {
        var handler = new JwtSecurityTokenHandler();
        if (handler.CanReadToken(idToken))
        {
            var jwt = handler.ReadJwtToken(idToken);
            var tid = jwt.Payload["tid"]?.ToString();
            if (!string.IsNullOrWhiteSpace(tid))
                return tid;
        }

        return _authority != CommonAuthority ? _authority : "common";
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

    private static string NormalizeAuthority(string authority)
    {
        if (string.IsNullOrWhiteSpace(authority))
            return "https://login.microsoftonline.com/common";

        if (authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return authority.TrimEnd('/');

        return $"https://login.microsoftonline.com/{authority.TrimEnd('/')}";
    }

    private class TokenResponse
    {
        public string? IdToken { get; set; }
        public string? AccessToken { get; set; }
        public string? TokenType { get; set; }
        public string? RefreshToken { get; set; }
    }
}
