using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Endpoints;

public static class RegistiEndpoints
{
    private static readonly string DefaultCoverPath = Environment.GetEnvironmentVariable("DEFAULT_COVER_IMAGE_PATH") ?? "/media/defaults/cover-default.jpg";

    public static void MapRegistiEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/registi");

        group.MapGet("/", async (FilmDbContext db) =>
            await db.Registi.Select(r => new RegistaDTO
            {
                Id = r.Id,
                Nome = r.Nome,
                Cognome = r.Cognome,
                Nazionalita = r.Nazionalita
            }).ToListAsync());

        group.MapGet("/{id}", async (int id, FilmDbContext db) =>
        {
            var regista = await db.Registi.FindAsync(id);
            if (regista is null)
                return Results.NotFound();
            return Results.Ok(new RegistaDTO
            {
                Id = regista.Id,
                Nome = regista.Nome,
                Cognome = regista.Cognome,
                Nazionalita = regista.Nazionalita
            });
        });

        group.MapPost("/", async (RegistaCreateDTO dto, FilmDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(dto.Nome) ||
                string.IsNullOrWhiteSpace(dto.Cognome) ||
                string.IsNullOrWhiteSpace(dto.Nazionalita))
            {
                return Results.BadRequest("Nome, Cognome e Nazionalita sono obbligatori");
            }

            var regista = new Regista
            {
                Nome = dto.Nome,
                Cognome = dto.Cognome,
                Nazionalita = dto.Nazionalita
            };
            db.Registi.Add(regista);
            await db.SaveChangesAsync();
            return Results.Created($"/registi/{regista.Id}", new RegistaDTO
            {
                Id = regista.Id,
                Nome = regista.Nome,
                Cognome = regista.Cognome,
                Nazionalita = regista.Nazionalita
            });
        });

        group.MapPut("/{id}", async (int id, RegistaUpdateDTO dto, FilmDbContext db) =>
        {
            var regista = await db.Registi.FindAsync(id);
            if (regista is null)
                return Results.NotFound();
            regista.Nome = dto.Nome;
            regista.Cognome = dto.Cognome;
            regista.Nazionalita = dto.Nazionalita;
            await db.SaveChangesAsync();
            return Results.Ok(new RegistaDTO
            {
                Id = regista.Id,
                Nome = regista.Nome,
                Cognome = regista.Cognome,
                Nazionalita = regista.Nazionalita
            });
        });

        group.MapDelete("/{id}", async (int id, FilmDbContext db) =>
        {
            var regista = await db.Registi.FindAsync(id);
            if (regista is null)
                return Results.NotFound();
            db.Registi.Remove(regista);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        group.MapGet("/{id}/films", async (int id, FilmDbContext db) =>
        {
            var regista = await db.Registi
                .Include(r => r.Films)
                .FirstOrDefaultAsync(r => r.Id == id);
            if (regista is null)
                return Results.NotFound();
            return Results.Ok(regista.Films.Select(f => new FilmDTO
            {
                Id = f.Id,
                Titolo = f.Titolo,
                DataProduzione = f.DataProduzione,
                RegistaId = f.RegistaId,
                Durata = f.Durata,
                CopertinaPath = f.CopertinaPath ?? DefaultCoverPath,
                FilmatoPath = f.FilmatoPath
            }).ToList());
        });

        group.MapPost("/{id}/films", async (int id, FilmCreateDTO dto, FilmDbContext db) =>
        {
            var regista = await db.Registi.FindAsync(id);
            if (regista is null)
                return Results.NotFound("Regista non trovato");

            var film = new Film
            {
                Titolo = dto.Titolo,
                DataProduzione = dto.DataProduzione,
                RegistaId = id,
                Durata = dto.Durata,
                CopertinaPath = string.IsNullOrEmpty(dto.CopertinaPath) ? DefaultCoverPath : dto.CopertinaPath,
                FilmatoPath = dto.FilmatoPath
            };
            db.Films.Add(film);
            await db.SaveChangesAsync();
            return Results.Created($"/films/{film.Id}", new FilmDTO
            {
                Id = film.Id,
                Titolo = film.Titolo,
                DataProduzione = film.DataProduzione,
                RegistaId = film.RegistaId,
                Durata = film.Durata,
                CopertinaPath = film.CopertinaPath,
                FilmatoPath = film.FilmatoPath
            });
        });
    }
}
