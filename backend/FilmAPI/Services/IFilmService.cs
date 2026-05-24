using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IFilmService
{
    Task<List<FilmDTO>> GetAllAsync(FilmStatus? stato = null);
    Task<FilmPagedResultDTO> GetPagedAsync(int page, int pageSize, string? search, FilmStatus? stato = null);
    Task<FilmDTO?> GetByIdAsync(int id);
    Task<FilmDTO> CreateAsync(FilmCreateDTO dto);
    Task<FilmDTO?> UpdateAsync(int id, FilmUpdateDTO dto);
    Task<bool> DeleteAsync(int id);
    Task<FilmShowCountDTO> GetShowCountAsync(int filmId);
}
