using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IAuthService
{
    Task<AuthResponseDTO> RegisterAsync(RegisterRequestDTO dto);
    Task<AuthResponseDTO> LoginAsync(LoginRequestDTO dto);
    Task<AuthResponseDTO> RefreshAsync(string refreshToken, string? deviceId);
    Task<bool> LogoutAsync(string refreshToken, string? deviceId);
    Task<UserInfoDTO?> GetUserByIdAsync(int id);
    Task ChangePasswordAsync(int userId, ChangePasswordRequestDTO dto);
    Task ForgotPasswordAsync(ForgotPasswordRequestDTO dto, TokenCreationContext context);
    Task ResetPasswordAsync(ResetPasswordRequestDTO dto, TokenCreationContext context);
    Task RequestSetPasswordAsync(int userId, TokenCreationContext context);
    Task<AccountSecurityDTO> GetAccountSecurityAsync(int userId);
    Task AcceptLegalDocumentsAsync(int userId);
}
