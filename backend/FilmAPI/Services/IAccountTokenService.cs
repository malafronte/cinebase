using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IAccountTokenService
{
    Task<string> CreateTokenAsync(int userId, AccountActionTokenPurpose purpose, TimeSpan ttl, int? actorUserId, TokenCreationContext? context);
    Task<AccountActionToken?> ValidateTokenAsync(string token, AccountActionTokenPurpose purpose);
    Task<AccountActionToken?> ConsumeTokenAsync(string token, AccountActionTokenPurpose purpose);
    Task RevokeActiveTokensAsync(int userId, AccountActionTokenPurpose purpose);
}
