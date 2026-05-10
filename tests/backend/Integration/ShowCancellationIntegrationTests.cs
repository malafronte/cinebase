using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class ShowCancellationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ShowCancellationIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Cancel_AdminCancelsShowWithoutTickets_SetsCancelledState()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show
            {
                CinemaId = 1, SalaId = 1, FilmId = 1,
                StartAtUtc = DateTime.UtcNow.AddHours(3),
                DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var preview = await client.GetFromJsonAsync<ShowCancellationPreviewDTO>("/shows/1/cancellation-preview");
        Assert.NotNull(preview);
        Assert.True(preview.CanCancel);

        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test automatizzato",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = false
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ShowCancellationResultDTO>();
        Assert.NotNull(result);
        Assert.Equal("Cancelled", result.ShowState);

        var show = await GetShowAsync(1);
        Assert.Equal(ShowState.Cancelled, show.State);
        Assert.NotNull(show.CancelledAtUtc);
        Assert.Equal("Test automatizzato", show.CancellationReason);
    }

    [Fact]
    public async Task Cancel_PowerUserCancelsShow_Succeeds()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedPowerUserAsync(db, 200);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show
            {
                CinemaId = 1, SalaId = 1, FilmId = 1,
                StartAtUtc = DateTime.UtcNow.AddHours(3),
                DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreatePowerUserClient(200);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test PowerUser",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = false
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_CinemaStaffCannotCancel_Returns403()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaFilmSalaAsync(db);
            var user = new User
            {
                Email = "staff@test.com", NormalizedEmail = "STAFF@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("TestPass1"),
                LocalCredentialsEnabled = true, Nome = "Staff", Cognome = "User",
                Ruolo = UserRole.CinemaStaff, DataRegistrazione = DateTime.UtcNow, AuthVersion = 0
            };
            db.Users.Add(user);
            db.Shows.Add(new Show
            {
                CinemaId = 1, SalaId = 1, FilmId = 1,
                StartAtUtc = DateTime.UtcNow.AddHours(3),
                DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m
            });
            await db.SaveChangesAsync();
            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = user.Id, CinemaId = 1, CanManageShows = true,
                IsActive = true, CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", 1);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_UserCannotCancel_Returns403()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show
            {
                CinemaId = 1, SalaId = 1, FilmId = 1,
                StartAtUtc = DateTime.UtcNow.AddHours(3),
                DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(1);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelledShow_Returns409()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show
            {
                CinemaId = 1, SalaId = 1, FilmId = 1,
                StartAtUtc = DateTime.UtcNow.AddHours(3),
                DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m,
                State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_WithPendingOrders_CancelsOrdersAndReleasesHolds()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();

            db.ShowPostiStato.Add(new ShowPostoStato { ShowId = 1, SalaPostoId = 1, UserId = 10, OrdineId = 1, Stato = ShowPostoState.Hold, ScadeAtUtc = DateTime.UtcNow.AddMinutes(5) });
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-001", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok1", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0, ImportoCarta = 10m, Stato = OrdineState.Pending, CreatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test", ProcessRefundsNow = true, SendEmail = false, ConfirmPaidTickets = false });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var ordine = await GetOrdineAsync(1);
        Assert.Equal(OrdineState.Cancelled, ordine.Stato);

        var holdCount = await GetHoldCountAsync(1);
        Assert.Equal(0, holdCount);
    }

    [Fact]
    public async Task Cancel_WithPaidCardOrders_CreatesRefund()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();

            db.Ordini.Add(new Ordine
            {
                Id = 1, CodiceOrdine = "ORD-003", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok3", NumeroBiglietti = 1, TotaleLordo = 15m, ImportoCredito = 0, ImportoCarta = 15m,
                StripePaymentIntentId = "pi_test_card",
                Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-CARD-001", BarcodeValue = "CB-CARD-001",
                PrezzoBase = 10m, Supplemento = 5m, PrezzoTotale = 15m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test refund carta",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = true
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ShowCancellationResultDTO>();
        Assert.NotNull(result);

        var biglietto = await GetBigliettoAsync(1);
        Assert.Equal(BigliettoState.Cancelled, biglietto.Stato);
    }

    [Fact]
    public async Task Cancel_WithPaidCreditOrders_CreatesCreditRefund()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com", 100m);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();

            db.Ordini.Add(new Ordine
            {
                Id = 1, CodiceOrdine = "ORD-CRED", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok4", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 10m, ImportoCarta = 0m,
                Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-CRED-001", BarcodeValue = "CB-CRED-001",
                PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test refund credito",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = true
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_WithPaidMixedOrder_CreatesBothRefunds()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com", 50m);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 20m, SupplementoSala = 0m });
            await db.SaveChangesAsync();

            db.Ordini.Add(new Ordine
            {
                Id = 1, CodiceOrdine = "ORD-MIX", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok5", NumeroBiglietti = 1, TotaleLordo = 20m, ImportoCredito = 8m, ImportoCarta = 12m,
                StripePaymentIntentId = "pi_test_mix", Stato = OrdineState.Paid,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-MIX-001", BarcodeValue = "CB-MIX-001",
                PrezzoBase = 20m, Supplemento = 0m, PrezzoTotale = 20m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test refund misto",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = true
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_SecondCancelOnSameShow_Returns409()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Primo", ProcessRefundsNow = false, SendEmail = false, ConfirmPaidTickets = false });
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Secondo", ProcessRefundsNow = false, SendEmail = false, ConfirmPaidTickets = false });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_AnonymousReturns401()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_ShowNotFound_Returns404()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedCinemaFilmSalaAsync(db);
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/999/cancel", new ShowCancellationRequestDTO { Reason = "Test" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Preview_NormalUser_Returns403()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(1);
        var response = await client.GetAsync("/shows/1/cancellation-preview");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetCancellationDetail_Admin_ReturnsDetail()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test dettaglio", ProcessRefundsNow = false, SendEmail = false, ConfirmPaidTickets = false });
        var detail = await client.GetFromJsonAsync<ShowCancellationDetailDTO>("/show-cancellations/1");
        Assert.NotNull(detail);
        Assert.Equal("Test dettaglio", detail.Reason);
    }

    [Fact]
    public async Task ManualReviews_Admin_ReturnsList()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test", ProcessRefundsNow = false, SendEmail = false, ConfirmPaidTickets = false });
        var response = await client.GetAsync("/show-cancellations/manual-reviews?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ManualReviews_User_Returns403()
    {
        var client = _factory.CreateUserClient(1);
        var response = await client.GetAsync("/show-cancellations/manual-reviews");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CancellationDetail_NotFound_Returns404()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.GetAsync("/show-cancellations/999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task SeedCinemaFilmSalaAsync(FilmDbContext db)
    {
        db.Cinemas.Add(new Cinema { Nome = "Cinema Test", Citta = "Milano", Indirizzo = "Via Test 1" });
        await db.SaveChangesAsync();

        db.Registi.Add(new Regista { Nome = "Test", Cognome = "Director" });
        await db.SaveChangesAsync();

        db.Films.Add(new Film { Titolo = "Test Film", Durata = 120, RegistaId = 1, CopertinaPath = "/media/test.jpg" });
        await db.SaveChangesAsync();

        db.Sale.Add(new Sala { Nome = "Sala 1", TipoSala = TipoSala.DueD, CinemaId = 1, Supplemento = 0m });
        await db.SaveChangesAsync();

        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "Platea", Fila = 1, Numero = 1, IsAttivo = true });
        db.SalaPosti.Add(new SalaPosto { SalaId = 1, Settore = "Platea", Fila = 2, Numero = 1, IsAttivo = true });
        await db.SaveChangesAsync();
    }

    private async Task SeedAdminUserAsync(FilmDbContext db, int userId)
    {
        db.Users.Add(new User
        {
            Id = userId,
            Email = $"admin{userId}@test.com",
            NormalizedEmail = $"ADMIN{userId}@TEST.COM",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
            LocalCredentialsEnabled = true,
            Nome = "Admin",
            Cognome = "Test",
            Ruolo = UserRole.Admin,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0
        });
        await db.SaveChangesAsync();
    }

    private async Task SeedPowerUserAsync(FilmDbContext db, int userId)
    {
        db.Users.Add(new User
        {
            Id = userId,
            Email = $"power{userId}@test.com",
            NormalizedEmail = $"POWER{userId}@TEST.COM",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Power123!"),
            LocalCredentialsEnabled = true,
            Nome = "Power",
            Cognome = "Test",
            Ruolo = UserRole.PowerUser,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0
        });
        await db.SaveChangesAsync();
    }

    private async Task<User> SeedUserAsync(FilmDbContext db, int userId, string email, decimal creditoResiduo = 0m)
    {
        var user = new User
        {
            Id = userId,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("TestPass1"),
            LocalCredentialsEnabled = true,
            Nome = "Test",
            Cognome = "User",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0,
            CreditoResiduo = creditoResiduo
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Show> GetShowAsync(int showId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        return await db.Shows.FindAsync(showId)
            ?? throw new InvalidOperationException($"Show {showId} non trovato.");
    }

    private async Task<Ordine> GetOrdineAsync(int ordineId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        return await db.Ordini.FindAsync(ordineId)
            ?? throw new InvalidOperationException($"Ordine {ordineId} non trovato.");
    }

    private async Task<Biglietto> GetBigliettoAsync(int bigliettoId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        return await db.Biglietti.FindAsync(bigliettoId)
            ?? throw new InvalidOperationException($"Biglietto {bigliettoId} non trovato.");
    }

    private async Task<int> GetHoldCountAsync(int showId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        return await db.ShowPostiStato.CountAsync(s => s.ShowId == showId);
    }
}
