using FilmAPI.Model;

namespace FilmAPI.Services;

public record ExternalUserInfo(
    string ProviderUserId,
    string? ProviderTenantId,
    string Email,
    string? Name,
    bool EmailVerified);

public interface IExternalAuthProvider
{
    ExternalLoginProvider Provider { get; }
    bool IsConfigured { get; }
    string BuildAuthorizationUrl(string state, string codeChallenge, string nonce);
    Task<ExternalUserInfo> ExchangeCodeAsync(string code, string codeVerifier, string expectedNonce);
}
