using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Endpoints;

public static class ProiezioniEndpoints
{
    public static void MapProiezioniEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/proiezioni");

        group.MapGet("/", async (FilmDbContext db) =>
            await db.Proiezioni.Select(p => new ProiezioneDTO
            {
                Id = p.Id,
                CinemaId = p.CinemaId,
                FilmId = p.FilmId,
                Data = p.Data,
                Ora = p.Ora
            }).ToListAsync());

        group.MapGet("/{id}", async (int id, FilmDbContext db) =>
        {
            var proiezione = await db.Proiezioni.FindAsync(id);
            if (proiezione is null)
                return Results.NotFound();
            return Results.Ok(new ProiezioneDTO
            {
                Id = proiezione.Id,
                CinemaId = proiezione.CinemaId,
                FilmId = proiezione.FilmId,
                Data = proiezione.Data,
                Ora = proiezione.Ora
            });
        });

        group.MapPost("/", async (ProiezioneCreateDTO dto, FilmDbContext db) =>
        {
            var film = await db.Films.FindAsync(dto.FilmId);
            if (film is null)
                return Results.BadRequest("Film non trovato");

            var cinema = await db.Cinemas.FindAsync(dto.CinemaId);
            if (cinema is null)
                return Results.BadRequest("Cinema non trovato");

            var proiezione = new Proiezione
            {
                CinemaId = dto.CinemaId,
                FilmId = dto.FilmId,
                Data = dto.Data,
                Ora = dto.Ora
            };
            db.Proiezioni.Add(proiezione);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Results.Conflict("Esiste già una proiezione per questo cinema, film, data e ora");
            }
            return Results.Created($"/proiezioni/{proiezione.Id}", new ProiezioneDTO
            {
                Id = proiezione.Id,
                CinemaId = proiezione.CinemaId,
                FilmId = proiezione.FilmId,
                Data = proiezione.Data,
                Ora = proiezione.Ora
            });
        });

        group.MapPut("/{id}", async (int id, ProiezioneUpdateDTO dto, FilmDbContext db) =>
        {
            var proiezione = await db.Proiezioni.FindAsync(id);
            if (proiezione is null)
                return Results.NotFound();

            var film = await db.Films.FindAsync(dto.FilmId);
            if (film is null)
                return Results.BadRequest("Film non trovato");

            var cinema = await db.Cinemas.FindAsync(dto.CinemaId);
            if (cinema is null)
                return Results.BadRequest("Cinema non trovato");

            proiezione.CinemaId = dto.CinemaId;
            proiezione.FilmId = dto.FilmId;
            proiezione.Data = dto.Data;
            proiezione.Ora = dto.Ora;
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Results.Conflict("Esiste già una proiezione per questo cinema, film, data e ora");
            }
            return Results.Ok(new ProiezioneDTO
            {
                Id = proiezione.Id,
                CinemaId = proiezione.CinemaId,
                FilmId = proiezione.FilmId,
                Data = proiezione.Data,
                Ora = proiezione.Ora
            });
        });

        group.MapDelete("/{id}", async (int id, FilmDbContext db) =>
        {
            var proiezione = await db.Proiezioni.FindAsync(id);
            if (proiezione is null)
                return Results.NotFound();
            db.Proiezioni.Remove(proiezione);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
