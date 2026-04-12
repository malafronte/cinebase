using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IAuthService
{
    Task<AuthResponseDTO> RegisterAsync(RegisterRequestDTO dto);
    Task<AuthResponseDTO> LoginAsync(LoginRequestDTO dto);
    Task<AuthResponseDTO> RefreshAsync(string refreshToken);
    Task<bool> LogoutAsync(string refreshToken);
    Task<UserInfoDTO?> GetUserByIdAsync(int id);
}
