using FilmAPI.Data;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Tests.Integration;

public class FilmApiSeederIntegrationTests
{
    [Fact]
    public async Task SeederStyleTouchedShows_RefreshesSeatPricesFromUpdatedBasePrice()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<FilmDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new FilmDbContext(options);
        await db.Database.EnsureCreatedAsync();

        db.Cinemas.Add(new Cinema { Id = 1, Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test" });
        db.Sale.Add(new Sala { Id = 1, CinemaId = 1, NumeroProgressivo = 1, TipoSala = TipoSala.DueD, Nome = "Sala 1", Supplemento = 0m, IsAttiva = true });
        db.Registi.Add(new Regista { Id = 1, Nome = "Test", Cognome = "Regista" });
        db.Films.Add(new Film { Id = 1, Titolo = "Film Test", Durata = 120, RegistaId = 1, DataProduzione = new DateTime(2024, 1, 1) });
        await db.SaveChangesAsync();

        db.Shows.AddRange(
            new Show
            {
                Id = 1,
                CinemaId = 1,
                SalaId = 1,
                FilmId = 1,
                StartAtUtc = DateTime.UtcNow,
                DurataMinutiSnapshot = 120,
                PrezzoBase = 10m,
                SupplementoSala = 0m
            },
            new Show
            {
                Id = 2,
                CinemaId = 1,
                SalaId = 1,
                FilmId = 1,
                StartAtUtc = DateTime.UtcNow.AddHours(3),
                DurataMinutiSnapshot = 120,
                PrezzoBase = 10m,
                SupplementoSala = 0m
            });
        await db.SaveChangesAsync();

        db.ShowSeatPrices.AddRange(ShowSeatPricingPolicy.BuildDefaults(1, 10m));
        db.ShowSeatPrices.AddRange(
            new ShowSeatPrice { ShowId = 2, SeatCategory = SeatCategory.Platea, PrezzoBase = 10m },
            new ShowSeatPrice { ShowId = 2, SeatCategory = SeatCategory.Galleria, PrezzoBase = 10m },
            new ShowSeatPrice { ShowId = 2, SeatCategory = SeatCategory.Vip, PrezzoBase = 13.50m },
            new ShowSeatPrice { ShowId = 2, SeatCategory = SeatCategory.Access, PrezzoBase = 8m }
        );
        await db.SaveChangesAsync();

        var touchedShows = await db.Shows.Where(s => s.Id == 1).ToListAsync();
        foreach (var show in touchedShows)
        {
            show.PrezzoBase = 20m;
        }

        await db.SaveChangesAsync();

        var touchedShowIds = touchedShows.Select(show => show.Id).ToHashSet();
        var existingSeatPrices = await db.ShowSeatPrices
            .Where(sp => touchedShowIds.Contains(sp.ShowId))
            .ToListAsync();

        db.ShowSeatPrices.RemoveRange(existingSeatPrices);
        foreach (var show in touchedShows)
        {
            db.ShowSeatPrices.AddRange(ShowSeatPricingPolicy.BuildDefaults(show.Id, show.PrezzoBase));
        }

        await db.SaveChangesAsync();

        var show1Prices = await db.ShowSeatPrices
            .Where(sp => sp.ShowId == 1)
            .OrderBy(sp => sp.SeatCategory)
            .Select(sp => sp.PrezzoBase)
            .ToListAsync();
        var show2Prices = await db.ShowSeatPrices
            .Where(sp => sp.ShowId == 2)
            .OrderBy(sp => sp.SeatCategory)
            .Select(sp => sp.PrezzoBase)
            .ToListAsync();

        show1Prices.Should().Equal(20m, 20m, 24m, 16m);
        show2Prices.Should().Equal(10m, 10m, 13.50m, 8m);
    }
}
