using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Endpoints;

public static class FilmsEndpoints
{
    public static void MapFilmsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/films");

        group.MapGet("", async (int? page, int? pageSize, string? search, string? stato, IFilmService service) =>
        {
            var filmStatus = ParseFilmStatus(stato);

            if (!page.HasValue && !pageSize.HasValue && string.IsNullOrWhiteSpace(search) && !filmStatus.HasValue)
            {
                return Results.Ok(await service.GetAllAsync(filmStatus));
            }

            var result = await service.GetPagedAsync(page ?? 1, pageSize ?? 10, search, filmStatus);
            return Results.Ok(result);
        }).AllowAnonymous();

        group.MapGet("/{id}", async (int id, IFilmService service) =>
        {
            var result = await service.GetByIdAsync(id);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).AllowAnonymous();

        group.MapPost("", async (FilmCreateDTO dto, HttpContext context, IFilmService service) =>
        {
            try
            {
                var result = await service.CreateAsync(dto);
                return Results.Created(EndpointRouteLocation.BuildCreatedLocation(context, $"/films/{result.Id}"), result);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("già presente", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Conflict(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapPut("/{id}", async (int id, FilmUpdateDTO dto, IFilmService service) =>
        {
            try
            {
                var result = await service.UpdateAsync(id, dto);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith("SHOW_ATTIVI|"))
            {
                var parts = ex.Message.Split('|');
                return Results.Conflict(new
                {
                    codice = "SHOW_ATTIVI",
                    showFuturi = int.Parse(parts[1]),
                    showTotali = int.Parse(parts[2]),
                    hasBiglietti = parts[3] == "1"
                });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapGet("/{id}/show-count", async (int id, IFilmService service) =>
        {
            var result = await service.GetShowCountAsync(id);
            return Results.Ok(result);
        }).RequireAuthorization("PowerUserOrAdmin");

        group.MapDelete("/{id}", async (int id, IFilmService service) =>
        {
            var result = await service.DeleteAsync(id);
            return result ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization("PowerUserOrAdmin");
    }

    private static FilmStatus? ParseFilmStatus(string? stato)
    {
        if (string.IsNullOrWhiteSpace(stato))
            return null;

        if (Enum.TryParse<FilmStatus>(stato, ignoreCase: true, out var result))
            return result;

        return null;
    }
}
