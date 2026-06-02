using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using FilmAPI.Services;

namespace FilmAPI.Tests.Integration;

public class ShowIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ShowIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SH1_GetShows_ReturnsEmptyList()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<ShowDTO>>();
        Assert.NotNull(payload);
        Assert.Empty(payload);
    }

    [Fact]
    public async Task SH2_GetShows_ReturnsAllShows()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<ShowDTO>>();
        Assert.NotNull(payload);
        Assert.Single(payload);
        Assert.Equal("Film Test", payload[0].FilmTitolo);
        Assert.Equal("Cinema Test", payload[0].CinemaNome);
        Assert.Equal("Sala 1", payload[0].SalaNome);
    }

    [Fact]
    public async Task SH3_GetShowsPaged_ReturnsPagedResult()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows?page=1&pageSize=10");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal(1, payload.Page);
        Assert.Single(payload.Items);
    }

    [Fact]
    public async Task SH4_GetShowsByCinema_FiltersByCinemaId()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows?cinemaId=1");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Single(payload.Items);
        Assert.All(payload.Items, s => Assert.Equal(1, s.CinemaId));
    }

    [Fact]
    public async Task SH5_GetShowsByFilm_FiltersByFilmId()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows?filmId=1");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Single(payload.Items);
        Assert.All(payload.Items, s => Assert.Equal(1, s.FilmId));
    }

    [Fact]
    public async Task SH6_GetShowById_ReturnsShow()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows/1");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.Id);
        Assert.Equal(1, payload.CinemaId);
        Assert.Equal(1, payload.SalaId);
        Assert.Equal(1, payload.FilmId);
    }

    [Fact]
    public async Task SH7_GetShowById_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SH8_CreateShow_ReturnsCreated()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc),
            PrezzoBase = 12.50m
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.CinemaId);
        Assert.Equal(1, payload.SalaId);
        Assert.Equal(1, payload.FilmId);
        Assert.Equal(12.50m, payload.PrezzoBase);
        Assert.Equal("Film Test", payload.FilmTitolo);
    }

    [Fact]
    public async Task SH8B_CreateShow_NormalizesCentBasedPrezzoBase()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 2, 20, 0, 0, DateTimeKind.Utc),
            PrezzoBase = 850m
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(8.50m, payload.PrezzoBase);
    }

    [Fact]
    public async Task SH9_CreateShow_UsesFilmDurataWhenNotSpecified()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(120, payload.DurataMinutiSnapshot);
    }

    [Fact]
    public async Task SH9B_CreateShow_PartialSeatPrices_FillsMissingCategoriesWithDefaults()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 3, 20, 0, 0, DateTimeKind.Utc),
            PrezzoBase = 10m,
            SeatPrices =
            [
                new ShowSeatPriceDTO { SeatCategory = "Vip", PrezzoBase = 15m }
            ]
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Collection(payload.SeatPrices.OrderBy(sp => sp.SeatCategory),
            price =>
            {
                Assert.Equal("Access", price.SeatCategory);
                Assert.Equal(8m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Galleria", price.SeatCategory);
                Assert.Equal(10m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Platea", price.SeatCategory);
                Assert.Equal(10m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Vip", price.SeatCategory);
                Assert.Equal(15m, price.PrezzoBase);
            });
    }

    [Fact]
    public async Task SH10_CreateShow_BadRequestOnInvalidCinema()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 999,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SH11_CreateShow_BadRequestOnInvalidSala()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 999,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SH12_CreateShow_BadRequestOnInvalidFilm()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 999,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SH13_CreateShow_BadRequestOnSalaNotInCinema()
    {
        await _factory.ResetDatabaseAsync(db => SeedTwoCinemasWithSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 2,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SH14_CreateShow_ConflictOnOverlap()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 30, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SH15_CreateShow_AllowedInDifferentSala()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaWithTwoSaleAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 2,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task SH16_CreateShow_ForbiddenForUser()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateUserClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SH16B_CreateShow_UnauthorizedForAnonymous()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAnonymousClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SH17_UpdateShow_UpdatesFields()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowUpdateDTO
        {
            PrezzoBase = 15.00m,
            DurataMinutiSnapshot = 130
        };

        var response = await client.PutAsJsonAsync("/shows/1", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(15.00m, payload.PrezzoBase);
        Assert.Equal(130, payload.DurataMinutiSnapshot);
    }

    [Fact]
    public async Task SH17B_UpdateShow_PrezzoBaseRefreshesDefaultDerivedSeatPrices_ButKeepsCustomOverrides()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowWithSeatPricesAsync(db, 10m, vipPrice: 15m));
        var client = _factory.CreateAdminClient();

        var dto = new ShowUpdateDTO
        {
            PrezzoBase = 20m,
            SeatPrices =
            [
                new ShowSeatPriceDTO { SeatCategory = "Vip", PrezzoBase = 15m }
            ]
        };

        var response = await client.PutAsJsonAsync("/shows/1", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(20m, payload.PrezzoBase);
        Assert.Collection(payload.SeatPrices.OrderBy(sp => sp.SeatCategory),
            price =>
            {
                Assert.Equal("Access", price.SeatCategory);
                Assert.Equal(16m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Galleria", price.SeatCategory);
                Assert.Equal(20m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Platea", price.SeatCategory);
                Assert.Equal(20m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Vip", price.SeatCategory);
                Assert.Equal(15m, price.PrezzoBase);
            });
    }

    [Fact]
    public async Task SH17C_UpdateShow_WithNullSeatPrices_KeepsExistingSeatPricesUntouched()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowWithSeatPricesAsync(db, 10m, vipPrice: 15m));
        var client = _factory.CreateAdminClient();

        var dto = new ShowUpdateDTO
        {
            PrezzoBase = 20m
        };

        var response = await client.PutAsJsonAsync("/shows/1", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Collection(payload.SeatPrices.OrderBy(sp => sp.SeatCategory),
            price =>
            {
                Assert.Equal("Access", price.SeatCategory);
                Assert.Equal(8m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Galleria", price.SeatCategory);
                Assert.Equal(10m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Platea", price.SeatCategory);
                Assert.Equal(10m, price.PrezzoBase);
            },
            price =>
            {
                Assert.Equal("Vip", price.SeatCategory);
                Assert.Equal(15m, price.PrezzoBase);
            });
    }

    [Fact]
    public async Task SH18_UpdateShow_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var dto = new ShowUpdateDTO { PrezzoBase = 10m };

        var response = await client.PutAsJsonAsync("/shows/999", dto);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SH19_UpdateShow_ConflictOnOverlap()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndTwoShowsAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowUpdateDTO
        {
            StartAtUtc = new DateTime(2026, 5, 1, 20, 30, 0, DateTimeKind.Utc)
        };

        var response = await client.PutAsJsonAsync("/shows/1", dto);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SH20_DeleteShow_DeletesEntity()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/shows/1");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getResponse = await client.GetAsync("/shows/1");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task SH21_DeleteShow_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/shows/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SH22_DeleteShow_BlockedByIssuedTickets()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowAndTicketAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/shows/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SH23_CreateShow_ExactBoundaryNoOverlap()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 22, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task SH24_GetShowsByDate_FiltersByDate()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows?dateFrom=2026-05-01&dateTo=2026-05-01");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Single(payload.Items);
    }

    [Fact]
    public async Task SH25_GetShowsByDate_NoResultsForDifferentDate()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows?dateFrom=2026-06-15&dateTo=2026-06-15");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Empty(payload.Items);
    }

    [Fact]
    public async Task SH26_CreateShow_PowerUserAllowed()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreatePowerUserClient();

        var dto = new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc)
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task SH27_UpdateShow_PowerUserAllowed()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreatePowerUserClient();

        var dto = new ShowUpdateDTO { PrezzoBase = 11m };

        var response = await client.PutAsJsonAsync("/shows/1", dto);

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task SH28_DeleteShow_PowerUserAllowed()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreatePowerUserClient();

        var response = await client.DeleteAsync("/shows/1");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task SeedCinemaAsync(FilmAPI.Data.FilmDbContext db)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaAsync(db);

        var sala = new Sala
        {
            CinemaId = 1,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = true
        };
        db.Sale.Add(sala);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaAsync(db);

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film
        {
            Titolo = "Film Test",
            Durata = 120,
            RegistaId = 1,
            DataProduzione = new DateTime(2024, 1, 1)
        };
        db.Films.Add(film);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmAndShowAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAsync(db);

        var show = new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmAndShowWithSeatPricesAsync(FilmAPI.Data.FilmDbContext db, decimal basePrice, decimal vipPrice)
    {
        await SeedCinemaSalaFilmAndShowAsync(db);

        db.ShowSeatPrices.AddRange(
            new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Platea, PrezzoBase = basePrice },
            new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Galleria, PrezzoBase = basePrice },
            new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Vip, PrezzoBase = vipPrice },
            new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Access, PrezzoBase = Math.Round(basePrice * 0.80m, 2, MidpointRounding.AwayFromZero) }
        );

        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmAndTwoShowsAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAsync(db);

        var show1 = new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 18, 0, 0, DateTimeKind.Utc),
            DurataMinutiSnapshot = 90,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        var show2 = new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 21, 0, 0, DateTimeKind.Utc),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.AddRange(show1, show2);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaWithTwoSaleAndShowAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAsync(db);

        var sala2 = new Sala
        {
            CinemaId = 1,
            NumeroProgressivo = 2,
            TipoSala = TipoSala.TreD,
            Nome = "Sala 2",
            Supplemento = 2,
            IsAttiva = true
        };
        db.Sale.Add(sala2);
        await db.SaveChangesAsync();

        var show = new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();
    }

    private static async Task SeedTwoCinemasWithSaleAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAsync(db);

        var cinema2 = new Cinema { Nome = "Cinema Due", Citta = "Milano", Indirizzo = "Via Due 1" };
        db.Cinemas.Add(cinema2);
        await db.SaveChangesAsync();

        var sala2 = new Sala
        {
            CinemaId = cinema2.Id,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = true
        };
        db.Sale.Add(sala2);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmShowAndTicketAsync(FilmAPI.Data.FilmDbContext db)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();

        var sala = new Sala
        {
            CinemaId = cinema.Id,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = true
        };
        db.Sale.Add(sala);
        await db.SaveChangesAsync();

        var posto = new SalaPosto { SalaId = sala.Id, Settore = "PLATEA", Fila = 1, Numero = 1 };
        db.SalaPosti.Add(posto);
        await db.SaveChangesAsync();

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film
        {
            Titolo = "Film Test",
            Durata = 120,
            RegistaId = regista.Id,
            DataProduzione = new DateTime(2024, 1, 1)
        };
        db.Films.Add(film);
        await db.SaveChangesAsync();

        var user = new User
        {
            Email = "ticket@test.com",
            NormalizedEmail = "TICKET@TEST.COM",
            PasswordHash = "hash",
            Nome = "Test",
            Cognome = "User",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            CreditoResiduo = 0
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var show = new Show
        {
            CinemaId = cinema.Id,
            SalaId = sala.Id,
            FilmId = film.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(-1),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();

        var ordine = new Ordine
        {
            CodiceOrdine = "ORD-SHOW-001",
            UserId = user.Id,
            ShowId = show.Id,
            CinemaId = cinema.Id,
            SalaId = sala.Id,
            FilmId = film.Id,
            HoldToken = "test-token",
            NumeroBiglietti = 1,
            TotaleLordo = 10,
            ImportoCredito = 0,
            ImportoCarta = 10,
            Stato = OrdineState.Paid,
            CreatedAtUtc = DateTime.UtcNow,
            PaidAtUtc = DateTime.UtcNow
        };
        db.Ordini.Add(ordine);
        await db.SaveChangesAsync();

        var biglietto = new Biglietto
        {
            OrdineId = ordine.Id,
            ShowId = show.Id,
            SalaPostoId = posto.Id,
            UserId = user.Id,
            CodiceBiglietto = "TKT-SHOW-001",
            BarcodeValue = "BC-SHOW-001",
            PrezzoBase = 10,
            Supplemento = 0,
            PrezzoTotale = 10,
            Stato = BigliettoState.Issued
        };
        db.Biglietti.Add(biglietto);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaWithTwoSaleFilmAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAsync(db);

        var sala2 = new Sala
        {
            CinemaId = 1,
            NumeroProgressivo = 2,
            TipoSala = TipoSala.TreD,
            Nome = "Sala 2",
            Supplemento = 2,
            IsAttiva = true
        };
        db.Sale.Add(sala2);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task SH29_GetOccupancy_ReturnsOccupiedSlots()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var fromUtc = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc);

        var response = await client.GetAsync($"/shows/occupancy?salaId=1&from={fromUtc:O}&to={toUtc:O}");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowOccupancyDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.SalaId);
        Assert.Single(payload.OccupiedSlots);
        Assert.Equal("Film Test", payload.OccupiedSlots[0].FilmTitolo);
        Assert.Equal(new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc), payload.OccupiedSlots[0].StartAtUtc);
        Assert.Equal(new DateTime(2026, 5, 1, 22, 0, 0, DateTimeKind.Utc), payload.OccupiedSlots[0].EndAtUtc);
    }

    [Fact]
    public async Task SH30_GetOccupancy_EmptyWhenNoShows()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var fromUtc = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc);

        var response = await client.GetAsync($"/shows/occupancy?salaId=1&from={fromUtc:O}&to={toUtc:O}");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowOccupancyDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.SalaId);
        Assert.Empty(payload.OccupiedSlots);
    }

    [Fact]
    public async Task SH31_PlanShows_CreatesMultipleShows()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaWithTwoSaleFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var request = new BatchShowPlanRequestDTO
        {
            FilmId = 1,
            CinemaId = 1,
            Entries =
            [
                new BatchShowEntryDTO
                {
                    SalaId = 1,
                    StartAtUtc = new DateTime(2026, 5, 10, 18, 0, 0, DateTimeKind.Utc),
                    PrezzoBase = 12m
                },
                new BatchShowEntryDTO
                {
                    SalaId = 2,
                    StartAtUtc = new DateTime(2026, 5, 10, 21, 0, 0, DateTimeKind.Utc),
                    PrezzoBase = 14m
                }
            ]
        };

        var response = await client.PostAsJsonAsync("/shows/batch", request);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<BatchShowPlanResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(2, payload.Created.Count);
        Assert.Empty(payload.Conflicts);
        Assert.Contains(payload.Created, s => s.SalaId == 1 && s.PrezzoBase == 12m);
        Assert.Contains(payload.Created, s => s.SalaId == 2 && s.PrezzoBase == 14m);
        Assert.All(payload.Created, s => Assert.Equal("Film Test", s.FilmTitolo));
    }

    [Fact]
    public async Task SH32_PlanShows_DetectsOverlapWithExisting()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAdminClient();

        var request = new BatchShowPlanRequestDTO
        {
            FilmId = 1,
            CinemaId = 1,
            Entries =
            [
                new BatchShowEntryDTO
                {
                    SalaId = 1,
                    StartAtUtc = new DateTime(2026, 5, 1, 20, 30, 0, DateTimeKind.Utc),
                    PrezzoBase = 12m
                }
            ]
        };

        var response = await client.PostAsJsonAsync("/shows/batch", request);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<BatchShowPlanResultDTO>();
        Assert.NotNull(payload);
        Assert.Empty(payload.Created);
        Assert.Single(payload.Conflicts);
        Assert.Contains("Sovrapposizione", payload.Conflicts[0].Reason);
    }

    [Fact]
    public async Task SH33_PlanShows_DetectsInternalOverlap()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var request = new BatchShowPlanRequestDTO
        {
            FilmId = 1,
            CinemaId = 1,
            Entries =
            [
                new BatchShowEntryDTO
                {
                    SalaId = 1,
                    StartAtUtc = new DateTime(2026, 5, 10, 18, 0, 0, DateTimeKind.Utc),
                    PrezzoBase = 12m
                },
                new BatchShowEntryDTO
                {
                    SalaId = 1,
                    StartAtUtc = new DateTime(2026, 5, 10, 18, 30, 0, DateTimeKind.Utc),
                    PrezzoBase = 12m
                }
            ]
        };

        var response = await client.PostAsJsonAsync("/shows/batch", request);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<BatchShowPlanResultDTO>();
        Assert.NotNull(payload);
        Assert.Single(payload.Created);
        Assert.Single(payload.Conflicts);
        Assert.Contains("Sovrapposizione", payload.Conflicts[0].Reason);
    }

    [Fact]
    public async Task SH34_PlanShows_RequiresAdminOrPowerUser()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAsync(db));
        var userClient = _factory.CreateUserClient();
        var anonClient = _factory.CreateAnonymousClient();

        var request = new BatchShowPlanRequestDTO
        {
            FilmId = 1,
            CinemaId = 1,
            Entries =
            [
                new BatchShowEntryDTO
                {
                    SalaId = 1,
                    StartAtUtc = new DateTime(2026, 5, 10, 18, 0, 0, DateTimeKind.Utc)
                }
            ]
        };

        var userResponse = await userClient.PostAsJsonAsync("/shows/batch", request);
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);

        var anonResponse = await anonClient.PostAsJsonAsync("/shows/batch", request);
        Assert.Equal(HttpStatusCode.Unauthorized, anonResponse.StatusCode);
    }

    [Fact]
    public async Task SH35_GetOccupancy_UnknownSala_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var fromUtc = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc);

        var response = await client.GetAsync($"/shows/occupancy?salaId=999&from={fromUtc:O}&to={toUtc:O}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SH36_GetShows_HidesUnpublishedShowFromAnonymous()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndUnpublishedShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<ShowDTO>>();
        Assert.NotNull(payload);
        Assert.Empty(payload);
    }

    [Fact]
    public async Task SH37_GetShows_IncludeHiddenRequiresAuthentication()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndUnpublishedShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/shows?includeHidden=true");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SH38_GetShows_IncludeHiddenReturnsUnpublishedShowForAdmin()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndUnpublishedShowAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/shows?includeHidden=true");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<ShowDTO>>();
        Assert.NotNull(payload);
        Assert.Single(payload);
        Assert.False(payload[0].IsPublished);
        Assert.NotNull(payload[0].PublishAtUtc);
    }

    [Fact]
    public async Task SH39_GetShowById_IncludeHiddenReturnsUnpublishedShowForAdmin()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndUnpublishedShowAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/shows/1?includeHidden=true");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.Id);
        Assert.False(payload.IsPublished);
    }

    [Fact]
    public async Task SH40_GetOccupancy_RequiresAuthentication()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndShowAsync(db));
        var client = _factory.CreateAnonymousClient();

        var fromUtc = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc);

        var response = await client.GetAsync($"/shows/occupancy?salaId=1&from={fromUtc:O}&to={toUtc:O}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SH41_GetOccupancy_CinemaStaffAllowedOnlyForAssignedCinema()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowAndStaffAssignmentAsync(db));
        var client = _factory.CreateCinemaStaffClient(10);

        var fromUtc = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc);

        var response = await client.GetAsync($"/shows/occupancy?salaId=1&from={fromUtc:O}&to={toUtc:O}");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowOccupancyDTO>();
        Assert.NotNull(payload);
        Assert.Single(payload.OccupiedSlots);
    }

    [Fact]
    public async Task SH42_GetOccupancy_CinemaStaffForbiddenForOtherCinema()
    {
        await _factory.ResetDatabaseAsync(db => SeedTwoCinemaShowsAndStaffAssignmentAsync(db));
        var client = _factory.CreateCinemaStaffClient(10);

        var fromUtc = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 5, 2, 0, 0, 0, DateTimeKind.Utc);

        var response = await client.GetAsync($"/shows/occupancy?salaId=2&from={fromUtc:O}&to={toUtc:O}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SH43_UpdateShow_WithoutPublishFields_PreservesPublicationState()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmAndUnpublishedShowAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.PutAsJsonAsync("/shows/1", new ShowUpdateDTO
        {
            PrezzoBase = 15m
        });

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.False(payload.IsPublished);
        Assert.NotNull(payload.PublishAtUtc);
        Assert.Equal(15m, payload.PrezzoBase);
    }

    [Fact]
    public async Task SH44_CreateShow_ForComingSoonFilm_DefaultsToUnpublishedUntilReleaseDate()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaComingSoonFilmAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.PostAsJsonAsync("/shows", new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 20, 20, 0, 0, DateTimeKind.Utc)
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ShowDTO>();
        Assert.NotNull(payload);
        Assert.False(payload.IsPublished);
        Assert.Equal(new DateTime(2026, 5, 15, 0, 0, 0, DateTimeKind.Utc), payload.PublishAtUtc);
    }

    [Fact]
    public async Task SH45_CatalogLifecycle_PublishesScheduledShowsAndPromotesFilm()
    {
        await _factory.ResetDatabaseAsync(db => SeedComingSoonFilmWithDueShowAsync(db));

        using var scope = _factory.Services.CreateScope();
        var lifecycle = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        var publishedCount = await lifecycle.PublishScheduledShowsAsync();

        Assert.Equal(1, publishedCount);

        var show = await db.Shows.Include(s => s.Film).SingleAsync(s => s.Id == 1);
        Assert.True(show.IsPublished);
        Assert.Null(show.PublishAtUtc);
        Assert.Equal(FilmStatus.InCartellone, show.Film!.Stato);
    }

    private static async Task SeedCinemaSalaComingSoonFilmAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaAsync(db);

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        db.Films.Add(new Film
        {
            Titolo = "Film In Arrivo",
            Durata = 120,
            RegistaId = regista.Id,
            DataProduzione = new DateTime(2024, 1, 1),
            Stato = FilmStatus.InArrivo,
            DataRilascio = new DateOnly(2026, 5, 15)
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmAndUnpublishedShowAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAsync(db);

        db.Shows.Add(new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 10, 20, 0, 0, DateTimeKind.Utc),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10m,
            SupplementoSala = 0m,
            IsPublished = false,
            PublishAtUtc = new DateTime(2026, 5, 15, 0, 0, 0, DateTimeKind.Utc)
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmShowAndStaffAssignmentAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmAndShowAsync(db);

        db.Users.Add(new User
        {
            Id = 10,
            Email = "staff@test.com",
            NormalizedEmail = "STAFF@TEST.COM",
            PasswordHash = "hash",
            Nome = "Staff",
            Cognome = "User",
            Ruolo = UserRole.CinemaStaff,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0
        });
        await db.SaveChangesAsync();

        db.UserCinemaAssignments.Add(new UserCinemaAssignment
        {
            UserId = 10,
            CinemaId = 1,
            CanManageShows = true,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedTwoCinemaShowsAndStaffAssignmentAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaFilmShowAndStaffAssignmentAsync(db);

        db.Cinemas.Add(new Cinema { Nome = "Cinema Due", Citta = "Milano", Indirizzo = "Via Due 2" });
        await db.SaveChangesAsync();

        db.Sale.Add(new Sala
        {
            Id = 2,
            CinemaId = 2,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 2",
            Supplemento = 0m,
            IsAttiva = true
        });
        await db.SaveChangesAsync();

        db.Shows.Add(new Show
        {
            Id = 2,
            CinemaId = 2,
            SalaId = 2,
            FilmId = 1,
            StartAtUtc = new DateTime(2026, 5, 1, 21, 0, 0, DateTimeKind.Utc),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10m,
            SupplementoSala = 0m
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedComingSoonFilmWithDueShowAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaSalaComingSoonFilmAsync(db);

        db.Shows.Add(new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(1),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10m,
            SupplementoSala = 0m,
            IsPublished = false,
            PublishAtUtc = DateTime.UtcNow.AddMinutes(-5)
        });
        await db.SaveChangesAsync();
    }
}
