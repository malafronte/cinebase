using FilmAPI.DTO;
using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class ProgrammazioneEndpoints
{
    public static void MapProgrammazioneEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapProgrammazioneFilms(endpoints);
        MapProgrammazioneCinemas(endpoints);
        MapFilmScheda(endpoints);
        MapMyCinemas(endpoints);
    }

    private static void MapProgrammazioneFilms(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/programmazione/films", async (
            string? tab,
            string? search,
            int? categoriaId,
            int? cinemaId,
            int? page,
            int? pageSize,
            IProgrammazioneService service) =>
        {
            var results = await service.GetFilmsAsync(tab, search, categoriaId, cinemaId, page ?? 1, pageSize ?? 20);
            return Results.Ok(results);
        }).AllowAnonymous();
    }

    private static void MapProgrammazioneCinemas(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/programmazione/cinemas", async (
            double? lat,
            double? lng,
            IProgrammazioneService service) =>
        {
            var results = await service.GetCinemasAsync(lat, lng);
            return Results.Ok(results);
        }).AllowAnonymous();
    }

    private static void MapFilmScheda(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/films/{id}/scheda", async (
            int id,
            int? cinemaId,
            IProgrammazioneService service) =>
        {
            var result = await service.GetFilmSchedaAsync(id, cinemaId);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).AllowAnonymous();
    }

    private static void MapMyCinemas(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/my-cinemas", async (
            double? lat,
            double? lng,
            IProgrammazioneService service) =>
        {
            var results = await service.GetMyCinemasAsync(lat, lng);
            return Results.Ok(results);
        }).AllowAnonymous();

        endpoints.MapGet("/my-cinemas/{cinemaId}/schedule", async (
            int cinemaId,
            DateOnly? date,
            IProgrammazioneService service) =>
        {
            var result = await service.GetCinemaScheduleAsync(cinemaId, date);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).AllowAnonymous();
    }
}
