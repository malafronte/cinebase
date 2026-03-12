using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Endpoints;

public static class CinemasEndpoints
{
    public static void MapCinemasEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/cinemas");

        group.MapGet("/", async (FilmDbContext db) =>
            await db.Cinemas.Select(c => new CinemaDTO
            {
                Id = c.Id,
                Nome = c.Nome,
                Indirizzo = c.Indirizzo,
                Citta = c.Citta
            }).ToListAsync());

        group.MapGet("/{id}", async (int id, FilmDbContext db) =>
        {
            var cinema = await db.Cinemas.FindAsync(id);
            if (cinema is null)
                return Results.NotFound();
            return Results.Ok(new CinemaDTO
            {
                Id = cinema.Id,
                Nome = cinema.Nome,
                Indirizzo = cinema.Indirizzo,
                Citta = cinema.Citta
            });
        });

        group.MapPost("/", async (CinemaCreateDTO dto, FilmDbContext db) =>
        {
            var cinema = new Cinema
            {
                Nome = dto.Nome,
                Indirizzo = dto.Indirizzo,
                Citta = dto.Citta
            };
            db.Cinemas.Add(cinema);
            await db.SaveChangesAsync();
            return Results.Created($"/cinemas/{cinema.Id}", new CinemaDTO
            {
                Id = cinema.Id,
                Nome = cinema.Nome,
                Indirizzo = cinema.Indirizzo,
                Citta = cinema.Citta
            });
        });

        group.MapPut("/{id}", async (int id, CinemaUpdateDTO dto, FilmDbContext db) =>
        {
            var cinema = await db.Cinemas.FindAsync(id);
            if (cinema is null)
                return Results.NotFound();
            cinema.Nome = dto.Nome;
            cinema.Indirizzo = dto.Indirizzo;
            cinema.Citta = dto.Citta;
            await db.SaveChangesAsync();
            return Results.Ok(new CinemaDTO
            {
                Id = cinema.Id,
                Nome = cinema.Nome,
                Indirizzo = cinema.Indirizzo,
                Citta = cinema.Citta
            });
        });

        group.MapDelete("/{id}", async (int id, FilmDbContext db) =>
        {
            var cinema = await db.Cinemas.FindAsync(id);
            if (cinema is null)
                return Results.NotFound();
            db.Cinemas.Remove(cinema);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
