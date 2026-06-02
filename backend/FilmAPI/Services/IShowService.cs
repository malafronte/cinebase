using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IShowService
{
    Task<ShowPagedResultDTO> GetPagedAsync(int page, int pageSize, int? cinemaId = null, int? salaId = null, int? filmId = null, DateTime? dateFrom = null, DateTime? dateTo = null, bool includeCancellationMetadata = false, bool includeUnpublished = false, IReadOnlyCollection<int>? allowedCinemaIds = null);
    Task<List<ShowDTO>> GetAllAsync(bool includeCancellationMetadata = false, bool includeUnpublished = false, IReadOnlyCollection<int>? allowedCinemaIds = null);
    Task<ShowDTO?> GetByIdAsync(int id, bool includeCancellationMetadata = false, bool includeUnpublished = false, IReadOnlyCollection<int>? allowedCinemaIds = null);
    Task<ShowDTO> CreateAsync(ShowCreateDTO dto);
    Task<ShowDTO?> UpdateAsync(int id, ShowUpdateDTO dto);
    Task<bool> DeleteAsync(int id);
    Task<List<ShowDTO>> GetByCinemaAsync(int cinemaId, bool includeCancellationMetadata = false, bool includeUnpublished = false);
    Task<List<ShowDTO>> GetByFilmAsync(int filmId, bool includeCancellationMetadata = false, bool includeUnpublished = false);
    Task<List<ShowDTO>> GetByDateAsync(DateTime date, bool includeCancellationMetadata = false, bool includeUnpublished = false);
    Task<ShowOccupancyDTO> GetOccupancyAsync(int salaId, DateTime fromUtc, DateTime toUtc);
    Task<BatchShowPlanResultDTO> PlanShowsAsync(BatchShowPlanRequestDTO request);
}
