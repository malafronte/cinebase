using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Tests.Integration;

public class SalaIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SalaIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task S1_GetSaleByCinema_ReturnsEmptyList()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/cinemas/1/sale");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaDTO>>();
        Assert.NotNull(payload);
        Assert.Empty(payload);
    }

    [Fact]
    public async Task S2_GetSaleByCinema_ReturnsSaleForCinema()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/cinemas/1/sale");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaDTO>>();
        Assert.NotNull(payload);
        Assert.Single(payload);
        Assert.Equal(1, payload[0].NumeroProgressivo);
        Assert.Equal(TipoSala.DueD, payload[0].TipoSala);
    }

    [Fact]
    public async Task S3_GetSalaById_ReturnsSala()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/sale/1");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SalaDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.Id);
        Assert.Equal(1, payload.CinemaId);
        Assert.Equal(1, payload.NumeroProgressivo);
    }

    [Fact]
    public async Task S4_GetSalaById_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/sale/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task S5_CreateSala_ReturnsCreated()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaCreateDTO
        {
            CinemaId = 1,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Supplemento = 0
        };

        var response = await client.PostAsJsonAsync("/cinemas/1/sale", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SalaDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.CinemaId);
        Assert.Equal(1, payload.NumeroProgressivo);
        Assert.Equal("Sala 1", payload.Nome);
    }

    [Fact]
    public async Task S6_CreateSala_ConflictOnDuplicateNumero()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaCreateDTO
        {
            CinemaId = 1,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.TreD,
            Supplemento = 2
        };

        var response = await client.PostAsJsonAsync("/cinemas/1/sale", dto);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task S7_CreateSala_BadRequestOnInvalidCinema()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var dto = new SalaCreateDTO
        {
            CinemaId = 999,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Supplemento = 0
        };

        var response = await client.PostAsJsonAsync("/cinemas/999/sale", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task S8_CreateSala_ForbiddenForUser()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAsync(db));
        var client = _factory.CreateUserClient();

        var dto = new SalaCreateDTO
        {
            CinemaId = 1,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Supplemento = 0
        };

        var response = await client.PostAsJsonAsync("/cinemas/1/sale", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task S9_UpdateSala_UpdatesFields()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaUpdateDTO
        {
            TipoSala = TipoSala.ISENSE,
            Nome = "Sala Premium",
            Supplemento = 3.50m,
            IsAttiva = true
        };

        var response = await client.PutAsJsonAsync("/sale/1", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SalaDTO>();
        Assert.NotNull(payload);
        Assert.Equal(TipoSala.ISENSE, payload.TipoSala);
        Assert.Equal("Sala Premium", payload.Nome);
        Assert.Equal(3.50m, payload.Supplemento);
    }

    [Fact]
    public async Task S10_UpdateSala_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var dto = new SalaUpdateDTO
        {
            TipoSala = TipoSala.DueD,
            Supplemento = 0,
            IsAttiva = true
        };

        var response = await client.PutAsJsonAsync("/sale/999", dto);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task S11_DeleteSala_DeletesEntity()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/sale/1");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getResponse = await client.GetAsync("/sale/1");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task S12_DeleteSala_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/sale/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task S13_DeleteSala_BlockedByFutureShows()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaAndFutureShowAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/sale/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task S14_GetPosti_ReturnsEmptyList()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/sale/1/posti");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaPostoDTO>>();
        Assert.NotNull(payload);
        Assert.Empty(payload);
    }

    [Fact]
    public async Task S15_GetPosti_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/sale/999/posti");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task S16_SavePosti_CreatesLayout()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaLayoutSaveDTO
        {
            Posti = new List<SalaPostoDTO>
            {
                new() { Settore = "PLATEA", Fila = 1, Numero = 1, PosX = 0, PosY = 0 },
                new() { Settore = "PLATEA", Fila = 1, Numero = 2, PosX = 1, PosY = 0 },
                new() { Settore = "PLATEA", Fila = 2, Numero = 1, PosX = 0, PosY = 1 },
            }
        };

        var response = await client.PutAsJsonAsync("/sale/1/posti", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaPostoDTO>>();
        Assert.NotNull(payload);
        Assert.Equal(3, payload.Count);
        Assert.Equal("PLATEA", payload[0].Settore);
        Assert.Equal(1, payload[0].Fila);
        Assert.Equal(1, payload[0].Numero);
    }

    [Fact]
    public async Task S17_SavePosti_ReplacesExistingLayout()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaWithPostiAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaLayoutSaveDTO
        {
            Posti = new List<SalaPostoDTO>
            {
                new() { Settore = "BALCONE", Fila = 1, Numero = 1 },
            }
        };

        var response = await client.PutAsJsonAsync("/sale/1/posti", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaPostoDTO>>();
        Assert.NotNull(payload);
        Assert.Single(payload);
        Assert.Equal("BALCONE", payload[0].Settore);
    }

    [Fact]
    public async Task S18_SavePosti_NotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var dto = new SalaLayoutSaveDTO { Posti = new List<SalaPostoDTO>() };

        var response = await client.PutAsJsonAsync("/sale/999/posti", dto);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task S19_SavePosti_ForbiddenForUser()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateUserClient();

        var dto = new SalaLayoutSaveDTO { Posti = new List<SalaPostoDTO>() };

        var response = await client.PutAsJsonAsync("/sale/1/posti", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task S20_DeleteSala_BlockedByIssuedTickets()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaWithTicketsAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.DeleteAsync("/sale/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task S24_GetShowCount_ReturnsCounts()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaAndFutureShowAsync(db));
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/sale/1/show-count");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SalaShowCountDTO>();
        Assert.NotNull(payload);
        Assert.True(payload.ShowFuturi >= 1);
        Assert.True(payload.ShowTotali >= 1);
    }

    [Fact]
    public async Task S25_GetShowCount_SalaNotFound_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/sale/999/show-count");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task S26_CreateShow_InDisattivataSala_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaDisattivataSalaAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new ShowCreateDTO
        {
            FilmId = 1,
            CinemaId = 1,
            SalaId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(1),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10
        };

        var response = await client.PostAsJsonAsync("/shows", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("sala non è attiva", body);
    }

    [Fact]
    public async Task S27_GetSeatMap_ForShowInDisattivataSala_Returns410()
    {
        await _factory.ResetDatabaseAsync(db => SeedShowInDisattivataSalaAsync(db));
        var client = _factory.CreateUserClient();

        var response = await client.GetAsync("/checkout/shows/1/seat-map");

        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("non è più attiva", body);
    }

    [Fact]
    public async Task S28_CreateHold_ForShowInDisattivataSala_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync(db => SeedShowInDisattivataSalaAsync(db));
        var client = _factory.CreateUserClient();

        var dto = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var response = await client.PostAsJsonAsync("/checkout/holds", dto);

        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("non è più attiva", body);
    }

    [Fact]
    public async Task S29_UpdateSala_DisabilitaConShowFuturi_Accepted()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaAndFutureShowAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaUpdateDTO { TipoSala = TipoSala.DueD, Supplemento = 0, IsAttiva = false };

        var response = await client.PutAsJsonAsync("/sale/1", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SalaDTO>();
        Assert.NotNull(payload);
        Assert.False(payload.IsAttiva);
    }

    [Fact]
    public async Task S30_UpdateSala_Riattiva_Accepted()
    {
        await _factory.ResetDatabaseAsync(db => SeedDisattivataSalaAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaUpdateDTO { TipoSala = TipoSala.DueD, Supplemento = 0, IsAttiva = true };

        var response = await client.PutAsJsonAsync("/sale/1", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SalaDTO>();
        Assert.NotNull(payload);
        Assert.True(payload.IsAttiva);
    }

    [Fact]
    public async Task S31_GetFilmScheda_FiltersDisabledSalaShows()
    {
        await _factory.ResetDatabaseAsync(db => SeedFilmWithShowInDisattivataSalaAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/films/1/scheda");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<FilmSchedaDTO>();
        Assert.NotNull(payload);
        Assert.Empty(payload.ShowCalendar);
    }

    private static async Task SeedCinemaAsync(FilmAPI.Data.FilmDbContext db)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaAndSaleAsync(FilmAPI.Data.FilmDbContext db)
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

    [Fact]
    public async Task S21_SavePosti_WithSeatCategory_PreservesCategory()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaLayoutSaveDTO
        {
            Posti = new List<SalaPostoDTO>
            {
                new() { Settore = "PLATEA", Fila = 1, Numero = 1, SeatCategory = "Platea" },
                new() { Settore = "VIP", Fila = 1, Numero = 2, SeatCategory = "Vip" },
                new() { Settore = "ACCESS", Fila = 2, Numero = 1, SeatCategory = "Access", IsWheelchair = true },
            }
        };

        var response = await client.PutAsJsonAsync("/sale/1/posti", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaPostoDTO>>();
        Assert.NotNull(payload);
        Assert.Equal(3, payload.Count);

        var platea = payload.First(p => p.Numero == 1 && p.Fila == 1);
        Assert.Equal("Platea", platea.SeatCategory);

        var vip = payload.First(p => p.Numero == 2 && p.Fila == 1);
        Assert.Equal("Vip", vip.SeatCategory);

        var access = payload.First(p => p.Numero == 1 && p.Fila == 2);
        Assert.Equal("Access", access.SeatCategory);
        Assert.True(access.IsWheelchair);
    }

    [Fact]
    public async Task S22_GetPosti_ReturnsSeatCategoryFromPersistedData()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaWithMixedCategoryPostiAsync(db));
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/sale/1/posti");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaPostoDTO>>();
        Assert.NotNull(payload);
        Assert.Equal(3, payload.Count);
        Assert.Contains(payload, p => p.SeatCategory == "Platea");
        Assert.Contains(payload, p => p.SeatCategory == "Vip");
        Assert.Contains(payload, p => p.SeatCategory == "Access");
    }

    [Fact]
    public async Task S23_SavePosti_WithoutSeatCategory_InferredFromSettore()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaAndSaleAsync(db));
        var client = _factory.CreateAdminClient();

        var dto = new SalaLayoutSaveDTO
        {
            Posti = new List<SalaPostoDTO>
            {
                new() { Settore = "GALLERIA-CENTRO", Fila = 1, Numero = 1, SeatCategory = "" },
                new() { Settore = "VIP-RIGHT", Fila = 1, Numero = 2, SeatCategory = "" },
                new() { Settore = "ACCESS-DX", Fila = 2, Numero = 1, SeatCategory = "" },
            }
        };

        var response = await client.PutAsJsonAsync("/sale/1/posti", dto);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<SalaPostoDTO>>();
        Assert.NotNull(payload);
        Assert.Equal(3, payload.Count);

        var galleria = payload.First(p => p.Settore == "GALLERIA-CENTRO");
        Assert.Equal("Galleria", galleria.SeatCategory);

        var vip = payload.First(p => p.Settore == "VIP-RIGHT");
        Assert.Equal("Vip", vip.SeatCategory);

        var access = payload.First(p => p.Settore == "ACCESS-DX");
        Assert.Equal("Access", access.SeatCategory);
    }

    private static async Task SeedCinemaSalaWithMixedCategoryPostiAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaAndSaleAsync(db);

        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "PLATEA", Fila = 1, Numero = 1, SeatCategory = SeatCategory.Platea });
        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "VIP", Fila = 1, Numero = 2, SeatCategory = SeatCategory.Vip });
        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "ACCESS", Fila = 2, Numero = 1, SeatCategory = SeatCategory.Access, IsWheelchair = true });
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaWithPostiAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaAndSaleAsync(db);

        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "PLATEA", Fila = 1, Numero = 1 });
        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "PLATEA", Fila = 1, Numero = 2 });
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaAndFutureShowAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaAndSaleAsync(db);

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film { Titolo = "Film Test", Durata = 120, RegistaId = 1, DataProduzione = new DateTime(2024, 1, 1) };
        db.Films.Add(film);
        await db.SaveChangesAsync();

        var show = new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(7),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaWithTicketsAsync(FilmAPI.Data.FilmDbContext db)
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

        var posto1 = new SalaPosto { SalaId = sala.Id, Settore = "PLATEA", Fila = 1, Numero = 1 };
        var posto2 = new SalaPosto { SalaId = sala.Id, Settore = "PLATEA", Fila = 1, Numero = 2 };
        db.SalaPosti.AddRange(posto1, posto2);
        await db.SaveChangesAsync();

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film { Titolo = "Film Test", Durata = 120, RegistaId = regista.Id, DataProduzione = new DateTime(2024, 1, 1) };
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
            CodiceOrdine = "ORD-TEST-001",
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
            SalaPostoId = posto1.Id,
            UserId = user.Id,
            CodiceBiglietto = "TKT-001",
            BarcodeValue = "BC-001",
            PrezzoBase = 10,
            Supplemento = 0,
            PrezzoTotale = 10,
            Stato = BigliettoState.Issued
        };
        db.Biglietti.Add(biglietto);
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaDisattivataSalaAsync(FilmAPI.Data.FilmDbContext db)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();

        var sala = new Sala
        {
            CinemaId = 1,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = false
        };
        db.Sale.Add(sala);
        await db.SaveChangesAsync();

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film { Titolo = "Film Test", Durata = 120, RegistaId = 1, DataProduzione = new DateTime(2024, 1, 1) };
        db.Films.Add(film);
        await db.SaveChangesAsync();
    }

    private static async Task SeedDisattivataSalaAsync(FilmAPI.Data.FilmDbContext db)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();

        var sala = new Sala
        {
            CinemaId = 1,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = false
        };
        db.Sale.Add(sala);
        await db.SaveChangesAsync();
    }

    private static async Task SeedShowInDisattivataSalaAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedCinemaDisattivataSalaAsync(db);

        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "PLATEA", Fila = 1, Numero = 1 });
        await db.SaveChangesAsync();

        var show = new Show
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(7),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();

        var user = new User
        {
            Email = "seat@test.com",
            NormalizedEmail = "SEAT@TEST.COM",
            PasswordHash = "hash",
            Nome = "Test",
            Cognome = "User",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            CreditoResiduo = 0
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    private static async Task SeedFilmWithShowInDisattivataSalaAsync(FilmAPI.Data.FilmDbContext db)
    {
        await SeedShowInDisattivataSalaAsync(db);

        var film = await db.Films.FindAsync(1);
        if (film is not null)
        {
            film.Stato = FilmStatus.InCartellone;
            await db.SaveChangesAsync();
        }
    }
}
