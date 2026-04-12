using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IProfiloService
{
    Task<UserInfoDTO?> GetProfiloAsync(int userId);
    Task<UserInfoDTO?> UpdateProfiloAsync(int userId, ProfiloUpdateDTO dto);
}
