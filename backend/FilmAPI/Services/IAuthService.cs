using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IAuthService
{
    Task<RegisterResponseDTO> RegisterAsync(RegisterRequestDTO dto, TokenCreationContext context);
    Task<AuthResponseDTO> LoginAsync(LoginRequestDTO dto);
    Task<AuthResponseDTO> RefreshAsync(string refreshToken, string? deviceId);
    Task<bool> LogoutAsync(string refreshToken, string? deviceId);
    Task<UserInfoDTO?> GetUserByIdAsync(int id);
    Task VerifyEmailAsync(string token, TokenCreationContext context);
    Task ResendEmailVerificationAsync(string email, TokenCreationContext context);
    Task ChangePasswordAsync(int userId, ChangePasswordRequestDTO dto);
    Task ForgotPasswordAsync(ForgotPasswordRequestDTO dto, TokenCreationContext context);
    Task ResetPasswordAsync(ResetPasswordRequestDTO dto, TokenCreationContext context);
    Task RequestSetPasswordAsync(int userId, TokenCreationContext context);
    Task<AccountSecurityDTO> GetAccountSecurityAsync(int userId);
    Task AcceptLegalDocumentsAsync(int userId);
}
