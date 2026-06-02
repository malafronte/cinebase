using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class FilmIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public FilmIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task FI1_GetFilms_WithStatoInCartellone_ReturnsOnlyInCartellone()
    {
        await _factory.ResetDatabaseAsync(SeedFilmsForStatusTestsAsync);

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/films?stato=InCartellone");

        response.EnsureSuccessStatusCode();
        var paged = await response.Content.ReadFromJsonAsync<FilmPagedResultDTO>();
        Assert.NotNull(paged);
        Assert.NotEmpty(paged.Items);
        Assert.All(paged.Items, f => Assert.Equal("InCartellone", f.Stato));
        Assert.DoesNotContain(paged.Items, f => f.Stato == "InArrivo");
    }

    [Fact]
    public async Task FI2_GetFilms_WithStatoInArrivo_ReturnsOnlyInArrivo()
    {
        await _factory.ResetDatabaseAsync(SeedFilmsForStatusTestsAsync);

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/films?stato=InArrivo");

        response.EnsureSuccessStatusCode();
        var paged = await response.Content.ReadFromJsonAsync<FilmPagedResultDTO>();
        Assert.NotNull(paged);
        Assert.NotEmpty(paged.Items);
        Assert.All(paged.Items, f => Assert.Equal("InArrivo", f.Stato));
        Assert.DoesNotContain(paged.Items, f => f.Stato == "InCartellone");
    }

    [Fact]
    public async Task FI3_GetFilms_WithoutStato_ReturnsAll()
    {
        await _factory.ResetDatabaseAsync(SeedFilmsForStatusTestsAsync);

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/films");

        response.EnsureSuccessStatusCode();
        var films = await response.Content.ReadFromJsonAsync<List<FilmDTO>>();
        Assert.NotNull(films);
        Assert.True(films.Count >= 2);
        Assert.Contains(films, f => f.Stato == "InArrivo");
        Assert.Contains(films, f => f.Stato == "InCartellone");
    }

    [Fact]
    public async Task FI4_CreateFilm_WithStatoInArrivo_CreatesCorrectly()
    {
        await _factory.ResetDatabaseAsync(SeedRegistaAndCategoriaAsync);

        var client = _factory.CreateAdminClient();
        var dto = new FilmCreateDTO
        {
            Titolo = "Nuovo Film In Arrivo",
            DataProduzione = new DateTime(2026, 12, 1),
            RegistaId = 1,
            Durata = 120,
            CopertinaPath = "/media/default.jpg",
            Stato = "InArrivo"
        };

        var response = await client.PostAsJsonAsync("/films", dto);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("InArrivo", film.Stato);
        Assert.Equal("Nuovo Film In Arrivo", film.Titolo);
        Assert.True(film.Id > 0);
    }

    [Fact]
    public async Task FI5_CreateFilm_WithoutStato_DefaultsToInArrivo()
    {
        await _factory.ResetDatabaseAsync(SeedRegistaAndCategoriaAsync);

        var client = _factory.CreateAdminClient();
        var dto = new FilmCreateDTO
        {
            Titolo = "Film Senza Stato Esplicito",
            DataProduzione = new DateTime(2026, 11, 1),
            RegistaId = 1,
            Durata = 100,
            CopertinaPath = "/media/default.jpg"
        };

        var response = await client.PostAsJsonAsync("/films", dto);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("InArrivo", film.Stato);
    }

    [Fact]
    public async Task FI6_UpdateFilm_ChangesStato()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedRegistaAndCategoriaAsync(db);
            var film = new Film
            {
                Titolo = "Film Da Modificare",
                DataProduzione = new DateTime(2026, 3, 1),
                RegistaId = 1,
                Durata = 110,
                CopertinaPath = "/media/default.jpg",
                Stato = FilmStatus.InArrivo
            };
            db.Films.Add(film);
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var dto = new FilmUpdateDTO
        {
            Titolo = "Film Da Modificare",
            DataProduzione = new DateTime(2026, 3, 1),
            RegistaId = 1,
            Durata = 110,
            CopertinaPath = "/media/default.jpg",
            Stato = "InCartellone"
        };

        var response = await client.PutAsJsonAsync("/films/1", dto);
        response.EnsureSuccessStatusCode();

        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("InCartellone", film.Stato);
    }

    [Fact]
    public async Task FI7_CreateShow_ForInArrivoDefaultsToHiddenAndKeepsFilmInArrivo()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedRegistaAndCategoriaAsync(db);
            var film = new Film
            {
                Titolo = "Film In Arrivo",
                DataProduzione = new DateTime(2026, 6, 1),
                RegistaId = 1,
                Durata = 120,
                CopertinaPath = "/media/default.jpg",
                Stato = FilmStatus.InArrivo
            };
            db.Films.Add(film);
            await db.SaveChangesAsync();

            var cinema = new Cinema { Nome = "Cinema Test", Indirizzo = "Via Test 1", Citta = "Roma" };
            db.Cinemas.Add(cinema);
            await db.SaveChangesAsync();

            db.Sale.Add(new Sala { Nome = "Sala 1", CinemaId = cinema.Id, NumeroProgressivo = 1, IsAttiva = true });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var showDto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 7, 1, 20, 0, 0, DateTimeKind.Utc),
            PrezzoBase = 10m
        };

        var showResponse = await client.PostAsJsonAsync("/shows", showDto);
        Assert.Equal(HttpStatusCode.Created, showResponse.StatusCode);
        var createdShow = await showResponse.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(createdShow);
        Assert.False(createdShow.IsPublished);

        var filmResponse = await client.GetAsync("/films/1");
        filmResponse.EnsureSuccessStatusCode();
        var film = await filmResponse.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("InArrivo", film.Stato);
    }

    [Fact]
    public async Task FI8_CreateFilm_WithDuplicateTmdbId_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedRegistaAndCategoriaAsync(db);
            var film = new Film
            {
                Titolo = "Film Esistente",
                DataProduzione = new DateTime(2024, 1, 1),
                RegistaId = 1,
                Durata = 100,
                CopertinaPath = "/media/default.jpg",
                TmdbId = 999,
                Stato = FilmStatus.InCartellone
            };
            db.Films.Add(film);
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var dto = new FilmCreateDTO
        {
            Titolo = "Film Duplicato",
            DataProduzione = new DateTime(2024, 5, 1),
            RegistaId = 1,
            Durata = 110,
            CopertinaPath = "/media/default.jpg",
            TmdbId = 999
        };

        var response = await client.PostAsJsonAsync("/films", dto);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task FI9_CreateFilm_WithAllNewFields_PersistsCorrectly()
    {
        await _factory.ResetDatabaseAsync(SeedRegistaAndCategoriaAsync);

        var client = _factory.CreateAdminClient();
        var dto = new FilmCreateDTO
        {
            Titolo = "Film Completo",
            DataProduzione = new DateTime(2026, 5, 15),
            DataRilascio = new DateOnly(2026, 6, 1),
            RegistaId = 1,
            Durata = 135,
            CopertinaPath = "/media/default.jpg",
            DescrizioneLunga = "Una descrizione lunga molto dettagliata del film.",
            CastText = "Attore Uno, Attore Due, Attore Tre, Attore Quattro, Attore Cinque",
            Stato = "InArrivo"
        };

        var response = await client.PostAsJsonAsync("/films", dto);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("Film Completo", film.Titolo);
        Assert.Equal("Una descrizione lunga molto dettagliata del film.", film.DescrizioneLunga);
        Assert.Equal("Attore Uno, Attore Due, Attore Tre, Attore Quattro, Attore Cinque", film.CastText);
        Assert.NotNull(film.DataRilascio);
        Assert.Equal("InArrivo", film.Stato);
    }

    [Fact]
    public async Task FI10_SetFuoriCartellone_WithFutureShows_Returns409Conflict()
    {
        await _factory.ResetDatabaseAsync(SeedFilmWithFutureShowsAsync);

        var client = _factory.CreateAdminClient();
        var dto = new FilmUpdateDTO
        {
            Titolo = "Film Con Show",
            DataProduzione = new DateTime(2026, 1, 1),
            RegistaId = 1,
            Durata = 120,
            Stato = "FuoriCartellone"
        };

        var response = await client.PutAsJsonAsync("/films/1", dto);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task FI11_SetFuoriCartellone_WithForce_ProceedsAndUpdates()
    {
        await _factory.ResetDatabaseAsync(SeedFilmWithFutureShowsAsync);

        var client = _factory.CreateAdminClient();
        var dto = new FilmUpdateDTO
        {
            Titolo = "Film Con Show",
            DataProduzione = new DateTime(2026, 1, 1),
            RegistaId = 1,
            Durata = 120,
            Stato = "FuoriCartellone",
            ForceFuoriCartellone = true
        };

        var response = await client.PutAsJsonAsync("/films/1", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("FuoriCartellone", film.Stato);
    }

    [Fact]
    public async Task FI12_SetFuoriCartellone_NoFutureShows_ProceedsImmediately()
    {
        await _factory.ResetDatabaseAsync(SeedRegistaAndCategoriaAsync);

        var client = _factory.CreateAdminClient();

        var createDto = new FilmCreateDTO
        {
            Titolo = "Film Senza Show",
            DataProduzione = new DateTime(2026, 1, 1),
            RegistaId = 1,
            Durata = 120,
            Stato = "InCartellone"
        };
        var createResponse = await client.PostAsJsonAsync("/films", createDto);
        createResponse.EnsureSuccessStatusCode();
        var createdFilm = await createResponse.Content.ReadFromJsonAsync<FilmDTO>();
        var filmId = createdFilm!.Id;

        var dto = new FilmUpdateDTO
        {
            Titolo = "Film Senza Show",
            DataProduzione = new DateTime(2026, 1, 1),
            RegistaId = 1,
            Durata = 120,
            Stato = "FuoriCartellone"
        };

        var response = await client.PutAsJsonAsync($"/films/{filmId}", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("FuoriCartellone", film.Stato);
    }

    [Fact]
    public async Task FI13_CreateShowOnFuoriCartelloneFilm_Returns400()
    {
        await _factory.ResetDatabaseAsync(SeedFuoriCartelloneFilmWithCinemaAsync);

        var client = _factory.CreateAdminClient();

        var showDto = new
        {
            filmId = 1,
            cinemaId = 1,
            salaId = 1,
            startAtUtc = DateTime.UtcNow.AddDays(1),
            durataMinutiSnapshot = 120,
            prezzoBase = 10m
        };

        var response = await client.PostAsJsonAsync("/shows", showDto);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FI14_GetShowCountForFilm_ReturnsCorrectCounts()
    {
        await _factory.ResetDatabaseAsync(SeedFilmWithFutureShowsAsync);

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/films/1/show-count");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var sc = await response.Content.ReadFromJsonAsync<FilmShowCountDTO>();
        Assert.NotNull(sc);
        Assert.True(sc.ShowFuturi >= 1);
        Assert.True(sc.ShowTotali >= sc.ShowFuturi);
    }

    [Fact]
    public async Task FI15_GetShowCountForFilm_Anonymous_Returns401Or403()
    {
        await _factory.ResetDatabaseAsync(SeedFilmWithFutureShowsAsync);

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/films/1/show-count");
        Assert.True(
            response.StatusCode == HttpStatusCode.Unauthorized ||
            response.StatusCode == HttpStatusCode.Forbidden ||
            response.StatusCode == HttpStatusCode.NotFound);
    }

    private static async Task SeedFuoriCartelloneFilmWithCinemaAsync(FilmDbContext db)
    {
        db.Cinemas.Add(new Cinema { Id = 1, Nome = "Cinema Test", Citta = "Roma" });
        db.Sale.Add(new Sala { Id = 1, CinemaId = 1, NumeroProgressivo = 1, TipoSala = TipoSala.DueD, IsAttiva = true });
        db.Registi.Add(new Regista { Id = 1, Nome = "Test", Cognome = "Regista", Nazionalita = "IT" });
        db.Films.Add(new Film
        {
            Id = 1,
            Titolo = "Film Fuori Cartellone",
            DataProduzione = new DateTime(2024, 1, 1),
            RegistaId = 1,
            Durata = 120,
            Stato = FilmStatus.FuoriCartellone
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedFilmWithFutureShowsAsync(FilmDbContext db)
    {
        db.Cinemas.Add(new Cinema { Id = 1, Nome = "Cinema Test", Citta = "Roma" });
        db.Sale.Add(new Sala { Id = 1, CinemaId = 1, NumeroProgressivo = 1, TipoSala = TipoSala.DueD, IsAttiva = true });
        db.Users.Add(new User { Id = 1, Email = "admin@test.com", PasswordHash = "hash", Nome = "Admin", Cognome = "User", Ruolo = UserRole.Admin, DataRegistrazione = DateTime.UtcNow, CreditoResiduo = 0 });
        db.Registi.Add(new Regista { Id = 1, Nome = "Test", Cognome = "Regista", Nazionalita = "IT" });
        db.Films.Add(new Film
        {
            Id = 1,
            Titolo = "Film Con Show",
            DataProduzione = new DateTime(2026, 1, 1),
            RegistaId = 1,
            Durata = 120,
            Stato = FilmStatus.InCartellone
        });
        db.Shows.Add(new Show
        {
            Id = 1,
            FilmId = 1,
            CinemaId = 1,
            SalaId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(7),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10m,
            State = ShowState.Scheduled
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedRegistaAndCategoriaAsync(FilmDbContext db)
    {
        db.Registi.Add(new Regista { Nome = "Christopher", Cognome = "Nolan", Nazionalita = "UK" });
        db.Categorie.Add(new Categoria { Nome = "Azione" });
        await db.SaveChangesAsync();
    }

    private static async Task SeedFilmsForStatusTestsAsync(FilmDbContext db)
    {
        await SeedRegistaAndCategoriaAsync(db);

        db.Films.Add(new Film
        {
            Titolo = "Film In Cartellone",
            DataProduzione = new DateTime(2025, 1, 1),
            RegistaId = 1,
            Durata = 120,
            CopertinaPath = "/media/default.jpg",
            Stato = FilmStatus.InCartellone
        });
        db.Films.Add(new Film
        {
            Titolo = "Film In Arrivo",
            DataProduzione = new DateTime(2025, 3, 1),
            RegistaId = 1,
            Durata = 110,
            CopertinaPath = "/media/default.jpg",
            Stato = FilmStatus.InArrivo
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task FI16_CatalogLifecycle_PromotesReleasedInArrivoFilm_WithoutChangingDataRilascio()
    {
        var expectedReleaseDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedRegistaAndCategoriaAsync(db);
            db.Films.Add(new Film
            {
                Titolo = "Film Step A",
                DataProduzione = new DateTime(2026, 1, 1),
                DataRilascio = expectedReleaseDate,
                RegistaId = 1,
                Durata = 100,
                CopertinaPath = "/media/default.jpg",
                Stato = FilmStatus.InArrivo
            });
            await db.SaveChangesAsync();
        });

        using var scope = _factory.Services.CreateScope();
        var lifecycleService = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

        var promotedCount = await lifecycleService.PromoteReleasedFilmsAsync();
        var film = await db.Films.SingleAsync();

        Assert.Equal(1, promotedCount);
        Assert.Equal(FilmStatus.InCartellone, film.Stato);
        Assert.Equal(expectedReleaseDate, film.DataRilascio);
    }

    [Fact]
    public async Task FI17_CatalogLifecycle_DoesNotPromoteFutureInArrivoFilm()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedRegistaAndCategoriaAsync(db);
            db.Films.Add(new Film
            {
                Titolo = "Film Futuro Step A",
                DataProduzione = new DateTime(2026, 1, 1),
                DataRilascio = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                RegistaId = 1,
                Durata = 100,
                CopertinaPath = "/media/default.jpg",
                Stato = FilmStatus.InArrivo
            });
            await db.SaveChangesAsync();
        });

        using var scope = _factory.Services.CreateScope();
        var lifecycleService = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

        var promotedCount = await lifecycleService.PromoteReleasedFilmsAsync();
        var film = await db.Films.SingleAsync();

        Assert.Equal(0, promotedCount);
        Assert.Equal(FilmStatus.InArrivo, film.Stato);
    }

    [Fact]
    public async Task FI18_CatalogLifecycle_IsIdempotentAcrossMultipleRuns()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedRegistaAndCategoriaAsync(db);
            db.Films.Add(new Film
            {
                Titolo = "Film Idempotente",
                DataProduzione = new DateTime(2026, 1, 1),
                DataRilascio = DateOnly.FromDateTime(DateTime.UtcNow),
                RegistaId = 1,
                Durata = 100,
                CopertinaPath = "/media/default.jpg",
                Stato = FilmStatus.InArrivo
            });
            await db.SaveChangesAsync();
        });

        using var scope = _factory.Services.CreateScope();
        var lifecycleService = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

        var firstRun = await lifecycleService.PromoteReleasedFilmsAsync();
        var secondRun = await lifecycleService.PromoteReleasedFilmsAsync();
        var film = await db.Films.SingleAsync();

        Assert.Equal(1, firstRun);
        Assert.Equal(0, secondRun);
        Assert.Equal(FilmStatus.InCartellone, film.Stato);
    }
}
