using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IExternalAuthService
{
    List<ExternalProviderDTO> GetProviders();
    Task<string> StartAsync(ExternalLoginProvider provider, string? redirectPath, TokenCreationContext? context);
    Task<ExternalCallbackResult> HandleCallbackAsync(ExternalLoginProvider provider, string code, string state);
    Task<AuthResponseDTO> ExchangeCodeAsync(string exchangeCode, string? deviceId);
}

public record ExternalCallbackResult(string ExchangeCode, string RedirectUrl);
