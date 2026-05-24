using FilmAPI.DTO;
using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class DashboardStatsEndpoints
{
    public static void MapDashboardStatsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/admin/dashboard");

        group.MapGet("/revenue-summary", async (int? cinemaId, IDashboardStatsService service) =>
        {
            var summary = await service.GetRevenueSummaryAsync(cinemaId);
            return Results.Ok(summary);
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapGet("/revenue-trend", async (int? cinemaId, string granularity, IDashboardStatsService service) =>
        {
            if (granularity is not "mensile" and not "settimanale")
                granularity = "mensile";
            var trend = await service.GetRevenueTrendAsync(cinemaId, granularity);
            return Results.Ok(trend);
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapGet("/top-films", async (int? cinemaId, string period, IDashboardStatsService service) =>
        {
            if (period is not "settimana" and not "anno")
                period = "mese";
            var films = await service.GetTopFilmsByRevenueAsync(cinemaId, period);
            return Results.Ok(films);
        }).RequireAuthorization("PowerUserOrAdmin");
    }
}
