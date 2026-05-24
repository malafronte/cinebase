using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class TmdbEndpoints
{
    public static void MapTmdbEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/tmdb");

        group.MapGet("/search", async (string? query, ITmdbImportService service, TmdbAvailability availability, CancellationToken ct) =>
        {
            if (!availability.IsAvailable)
            {
                return Results.Json(new { message = "Servizio TMDB non configurato. Impostare TMDB_BEARER_TOKEN." }, statusCode: 503);
            }

            if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
            {
                return Results.BadRequest("La query di ricerca deve contenere almeno 2 caratteri.");
            }

            try
            {
                var results = await service.SearchAsync(query.Trim(), ct);
                return Results.Ok(results);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapGet("/movie/{tmdbId:int}", async (int tmdbId, ITmdbImportService service, TmdbAvailability availability, CancellationToken ct) =>
        {
            if (!availability.IsAvailable)
            {
                return Results.Json(new { message = "Servizio TMDB non configurato. Impostare TMDB_BEARER_TOKEN." }, statusCode: 503);
            }

            try
            {
                var preview = await service.GetPreviewAsync(tmdbId, ct);
                return Results.Ok(preview);
            }
            catch (ArgumentException ex)
            {
                return Results.NotFound(new { message = ex.Message });
            }
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapPost("/import/{tmdbId:int}", async (int tmdbId, HttpContext context, ITmdbImportService service, TmdbAvailability availability, CancellationToken ct) =>
        {
            if (!availability.IsAvailable)
            {
                return Results.Json(new { message = "Servizio TMDB non configurato. Impostare TMDB_BEARER_TOKEN." }, statusCode: 503);
            }

            try
            {
                var film = await service.ImportAsync(tmdbId, ct);
                return Results.Created(
                    EndpointRouteLocation.BuildCreatedLocation(context, $"/films/{film.Id}"),
                    film);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("già presente"))
            {
                return Results.Conflict(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
        }).RequireAuthorization("PowerUserOrAdmin");
    }
}
