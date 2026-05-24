using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IDashboardStatsService
{
    Task<DashboardRevenueSummaryDTO> GetRevenueSummaryAsync(int? cinemaId);
    Task<List<DashboardRevenueTrendPointDTO>> GetRevenueTrendAsync(int? cinemaId, string granularity);
    Task<List<DashboardTopFilmDTO>> GetTopFilmsByRevenueAsync(int? cinemaId, string period);
}
