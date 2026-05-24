using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Endpoints;

public static class RegistiEndpoints
{
    public static void MapRegistiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/registi").RequireAuthorization("PowerUserOrAdmin");

        group.MapGet("", async (int? page, int? pageSize, string? search, string? sort, string? filmStato, IRegistaService service) =>
        {
            if (!page.HasValue && !pageSize.HasValue && string.IsNullOrWhiteSpace(search) && string.IsNullOrWhiteSpace(sort))
            {
                return Results.Ok(await service.GetAllAsync());
            }

            var result = await service.GetPagedAsync(page ?? 1, pageSize ?? 10, search, sort, filmStato);
            return Results.Ok(result);
        });

        group.MapGet("/{id}", async (int id, IRegistaService service) =>
        {
            var result = await service.GetByIdAsync(id);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        group.MapPost("", async (RegistaCreateDTO dto, HttpContext context, IRegistaService service) =>
        {
            try
            {
                var result = await service.CreateAsync(dto);
                return Results.Created(EndpointRouteLocation.BuildCreatedLocation(context, $"/registi/{result.Id}"), result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });

        group.MapPut("/{id}", async (int id, RegistaUpdateDTO dto, IRegistaService service) =>
        {
            try
            {
                var result = await service.UpdateAsync(id, dto);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });

        group.MapDelete("/{id}", async (int id, IRegistaService service) =>
        {
            try
            {
                var result = await service.DeleteAsync(id);
                return result ? Results.NoContent() : Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });

        group.MapGet("/{id}/films", async (int id, IRegistaService service) =>
        {
            var result = await service.GetFilmsByRegistaIdAsync(id);
            return Results.Ok(result);
        });

        group.MapPost("/{id}/films", async (int id, FilmCreateDTO dto, HttpContext context, IFilmService filmService) =>
        {
            try
            {
                var filmDto = new FilmCreateDTO
                {
                    Titolo = dto.Titolo,
                    DataProduzione = dto.DataProduzione,
                    RegistaId = id,
                    Durata = dto.Durata,
                    CopertinaPath = dto.CopertinaPath,
                    FilmatoPath = dto.FilmatoPath
                };
                var result = await filmService.CreateAsync(filmDto);
                return Results.Created(EndpointRouteLocation.BuildCreatedLocation(context, $"/films/{result.Id}"), result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });
    }
}
