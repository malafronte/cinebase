using System.Net;
using System.Net.Http.Json;
using System.Text;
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

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var refund = await db.OrdineRefunds.SingleAsync();
        Assert.Equal(RefundStatus.Completed, refund.Status);
        Assert.Equal(15m, refund.ImportoCarta);
        Assert.Equal(0m, refund.ImportoCredito);
        Assert.Equal("pi_test_card", refund.StripePaymentIntentId);
        Assert.False(string.IsNullOrWhiteSpace(refund.StripeRefundId));

        var stripeRefund = Assert.Single(_factory.StripeGateway.GetRefundRequests());
        Assert.Equal(1, stripeRefund.OrderId);
        Assert.Equal("pi_test_card", stripeRefund.PaymentIntentId);
        Assert.Equal(15m, stripeRefund.Amount);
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

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var refund = await db.OrdineRefunds.SingleAsync();
        Assert.Equal(RefundStatus.Completed, refund.Status);
        Assert.Equal(0m, refund.ImportoCarta);
        Assert.Equal(10m, refund.ImportoCredito);
        Assert.Null(refund.StripeRefundId);
        Assert.Empty(_factory.StripeGateway.GetRefundRequests());

        var movement = await db.MovimentiCredito.SingleAsync(m => m.Tipo == MovimentoCreditoTipo.Refund && m.Note != null && m.Note.StartsWith("SHOW_CANCEL_REFUND:"));
        Assert.Equal(10m, movement.Importo);
        Assert.Equal(100m, movement.SaldoPre);
        Assert.Equal(110m, movement.SaldoPost);

        var user = await db.Users.FindAsync(10);
        Assert.NotNull(user);
        Assert.Equal(110m, user.CreditoResiduo);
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

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var refund = await db.OrdineRefunds.SingleAsync();
        Assert.Equal(RefundStatus.Completed, refund.Status);
        Assert.Equal(12m, refund.ImportoCarta);
        Assert.Equal(8m, refund.ImportoCredito);
        Assert.False(string.IsNullOrWhiteSpace(refund.StripeRefundId));
        Assert.NotNull(refund.CreditRefundMovementId);

        var stripeRefund = Assert.Single(_factory.StripeGateway.GetRefundRequests());
        Assert.Equal("pi_test_mix", stripeRefund.PaymentIntentId);
        Assert.Equal(12m, stripeRefund.Amount);

        var movement = await db.MovimentiCredito.SingleAsync(m => m.Tipo == MovimentoCreditoTipo.Refund && m.Note != null && m.Note.StartsWith("SHOW_CANCEL_REFUND:"));
        Assert.Equal(8m, movement.Importo);
        var user = await db.Users.FindAsync(10);
        Assert.NotNull(user);
        Assert.Equal(58m, user.CreditoResiduo);
    }

    [Fact]
    public async Task Cancel_WithPaidCardOrderMissingPaymentIntent_MarksRefundFailed()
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
                Id = 1, CodiceOrdine = "ORD-NOPI", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok-nopi", NumeroBiglietti = 1, TotaleLordo = 15m, ImportoCredito = 0m, ImportoCarta = 15m,
                Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-NOPI-001", BarcodeValue = "CB-NOPI-001",
                PrezzoBase = 10m, Supplemento = 5m, PrezzoTotale = 15m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test payment intent mancante",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = true
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ShowCancellationResultDTO>();
        Assert.NotNull(result);
        Assert.Equal(1, result.RefundsFailedCount);
        Assert.Empty(_factory.StripeGateway.GetRefundRequests());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var refund = await db.OrdineRefunds.SingleAsync();
        Assert.Equal(RefundStatus.Failed, refund.Status);
        Assert.Contains("PaymentIntent mancante", refund.FailureMessage);
    }

    [Fact]
    public async Task Cancel_WithPaidOrderWithoutConfirmation_Returns400()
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
                Id = 1, CodiceOrdine = "ORD-CONFIRM", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok-confirm", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m,
                StripePaymentIntentId = "pi_confirm", Stato = OrdineState.Paid,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-CONFIRM-001", BarcodeValue = "CB-CONFIRM-001",
                PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test senza conferma",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = false
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_WithValidatedTicket_Returns409AndDoesNotCancelShow()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-VAL", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok-val", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, StripePaymentIntentId = "pi_val", Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) });
            db.Biglietti.Add(new Biglietto { OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10, CodiceBiglietto = "CB-VAL-001", BarcodeValue = "CB-VAL-001", PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Validated, ValidatoAtUtc = DateTime.UtcNow.AddMinutes(-5) });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test validato", ProcessRefundsNow = true, SendEmail = false, ConfirmPaidTickets = true });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var show = await GetShowAsync(1);
        Assert.Equal(ShowState.Scheduled, show.State);
        Assert.Empty(_factory.StripeGateway.GetRefundRequests());
    }

    [Fact]
    public async Task Cancel_StartedShow_Returns409AndDoesNotCancelShow()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddMinutes(-10), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-STARTED", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok-started", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, StripePaymentIntentId = "pi_started", Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) });
            db.Biglietti.Add(new Biglietto { OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10, CodiceBiglietto = "CB-STARTED-001", BarcodeValue = "CB-STARTED-001", PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test iniziato", ProcessRefundsNow = true, SendEmail = false, ConfirmPaidTickets = true });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var show = await GetShowAsync(1);
        Assert.Equal(ShowState.Scheduled, show.State);
        Assert.Empty(_factory.StripeGateway.GetRefundRequests());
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
    public async Task Cancel_WithCheckoutInProgressOrder_ReleasesCreditExpiresSessionAndCreatesNoRefund()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com", 50m);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-CHECKOUT", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "hold-checkout", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, Stato = OrdineState.Pending, CreatedAtUtc = DateTime.UtcNow });
            db.ShowPostiStato.Add(new ShowPostoStato { ShowId = 1, SalaPostoId = 1, UserId = 10, OrdineId = 1, HoldToken = "hold-checkout", Stato = ShowPostoState.Hold, ScadeAtUtc = DateTime.UtcNow.AddMinutes(10), UpdatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var userClient = _factory.CreateUserClient(10);
        var sessionResponse = await userClient.PostAsJsonAsync("/checkout/orders/1/stripe-checkout-session", new CreateCheckoutSessionRequestDTO
        {
            MetodoPagamento = "mixed",
            ImportoCreditoRichiesto = 4m
        });
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        var session = await sessionResponse.Content.ReadFromJsonAsync<CreateCheckoutSessionResponseDTO>();
        Assert.NotNull(session);

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test checkout in corso",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = false
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var ordine = await db.Ordini.FindAsync(1);
        Assert.NotNull(ordine);
        Assert.Equal(OrdineState.Cancelled, ordine.Stato);
        Assert.Equal(0m, ordine.CreditoRiservato);
        Assert.Empty(await db.OrdineRefunds.ToListAsync());
        Assert.Equal(0, await db.ShowPostiStato.CountAsync(s => s.ShowId == 1));

        var user = await db.Users.FindAsync(10);
        Assert.NotNull(user);
        Assert.Equal(50m, user.CreditoResiduo);

        var checkoutSession = Assert.Single(_factory.StripeGateway.GetCheckoutSessions());
        Assert.Equal(session.StripeCheckoutSessionId, checkoutSession.Id);
        Assert.Equal("expired", checkoutSession.Status);
        Assert.Empty(_factory.StripeGateway.GetRefundRequests());
    }

    [Fact]
    public async Task StripeCheckoutSession_PrefillsCustomerEmail()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, 10, "buyer@test.com", 20m);
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-PREFILL", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "hold-prefill", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, Stato = OrdineState.Pending, CreatedAtUtc = DateTime.UtcNow });
            db.ShowPostiStato.Add(new ShowPostoStato { ShowId = 1, SalaPostoId = 1, UserId = 10, OrdineId = 1, HoldToken = "hold-prefill", Stato = ShowPostoState.Hold, ScadeAtUtc = DateTime.UtcNow.AddMinutes(10), UpdatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(10);
        var response = await client.PostAsJsonAsync("/checkout/orders/1/stripe-checkout-session", new CreateCheckoutSessionRequestDTO { MetodoPagamento = "card" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var session = Assert.Single(_factory.StripeGateway.GetCheckoutSessions());
        Assert.Equal("buyer@test.com", session.CustomerEmail);
    }

    [Fact]
    public async Task LateCheckoutWebhook_ForCancelledShow_RefundsCardAndDoesNotIssueTickets()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 15m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-LATE", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "hold-late", NumeroBiglietti = 1, TotaleLordo = 15m, ImportoCredito = 0m, ImportoCarta = 15m, Stato = OrdineState.Pending, CreatedAtUtc = DateTime.UtcNow });
            db.ShowPostiStato.Add(new ShowPostoStato { ShowId = 1, SalaPostoId = 1, UserId = 10, OrdineId = 1, HoldToken = "hold-late", Stato = ShowPostoState.Hold, ScadeAtUtc = DateTime.UtcNow.AddMinutes(10), UpdatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var userClient = _factory.CreateUserClient(10);
        var sessionResponse = await userClient.PostAsJsonAsync("/checkout/orders/1/stripe-checkout-session", new CreateCheckoutSessionRequestDTO { MetodoPagamento = "card" });
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        var session = await sessionResponse.Content.ReadFromJsonAsync<CreateCheckoutSessionResponseDTO>();
        Assert.NotNull(session);

        var adminClient = _factory.CreateAdminClient(100);
        var cancelResponse = await adminClient.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test race webhook", ProcessRefundsNow = true, SendEmail = false });
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);

        _factory.StripeGateway.SetCheckoutSessionStatus(session.StripeCheckoutSessionId, "complete", "pi_late_capture");
        var webhook = _factory.StripeGateway.CreateCheckoutWebhook("evt_late_checkout", "checkout.session.completed", session.StripeCheckoutSessionId);
        using var webhookRequest = new HttpRequestMessage(HttpMethod.Post, "/payments/stripe/webhook")
        {
            Content = new StringContent(webhook.Payload, Encoding.UTF8, "application/json")
        };
        webhookRequest.Headers.Add("Stripe-Signature", webhook.Signature);
        var webhookResponse = await _factory.CreateAnonymousClient().SendAsync(webhookRequest);
        Assert.Equal(HttpStatusCode.OK, webhookResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        Assert.Empty(await db.Biglietti.ToListAsync());

        var ordine = await db.Ordini.FindAsync(1);
        Assert.NotNull(ordine);
        Assert.Equal(OrdineState.Cancelled, ordine.Stato);
        Assert.Equal("pi_late_capture", ordine.StripePaymentIntentId);

        var refund = await db.OrdineRefunds.SingleAsync();
        Assert.Equal(RefundStatus.Completed, refund.Status);
        Assert.Equal(15m, refund.ImportoCarta);
        Assert.Equal("pi_late_capture", refund.StripePaymentIntentId);

        var stripeRefund = Assert.Single(_factory.StripeGateway.GetRefundRequests());
        Assert.Equal("pi_late_capture", stripeRefund.PaymentIntentId);
        Assert.Equal(15m, stripeRefund.Amount);
    }

    [Fact]
    public async Task SeatMap_CancelledShow_ReturnsNotFound()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(10);
        var response = await client.GetAsync("/checkout/shows/1/seat-map");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_CancelledShow_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
            db.ShowPostiStato.Add(new ShowPostoStato { ShowId = 1, SalaPostoId = 1, UserId = 10, HoldToken = "hold-cancelled", Stato = ShowPostoState.Hold, ScadeAtUtc = DateTime.UtcNow.AddMinutes(10), UpdatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(10);
        var response = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO { HoldToken = "hold-cancelled" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreateCheckoutSession_CancelledShow_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-CHECKOUT-CANCELLED", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "hold-checkout-cancelled", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, Stato = OrdineState.Pending, CreatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(10);
        var response = await client.PostAsJsonAsync("/checkout/orders/1/stripe-checkout-session", new CreateCheckoutSessionRequestDTO { MetodoPagamento = "card" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ValidateTicket_CancelledShow_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedPowerUserAsync(db, 200);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-TICKET-CANCELLED", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok-ticket-cancelled", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) });
            db.Biglietti.Add(new Biglietto { OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10, CodiceBiglietto = "CB-CANCELLED-SHOW", BarcodeValue = "CB-CANCELLED-SHOW", PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreatePowerUserClient(200);
        var response = await client.PostAsJsonAsync("/admin/tickets/validate", new TicketValidationRequestDTO { CodiceBiglietto = "CB-CANCELLED-SHOW", CinemaId = 1 });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task FilmScheda_DoesNotExposeCancelledShowAsPurchasable()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAnonymousClient();
        var scheda = await client.GetFromJsonAsync<FilmSchedaDTO>("/films/1/scheda");
        Assert.NotNull(scheda);
        Assert.Empty(scheda.ShowCalendar);
    }

    [Fact]
    public async Task ResolveManualReview_NoRefundWithoutNotes_Returns400()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow, CancelledByUserId = 100, CancellationReason = "Test" });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-MANUAL", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok-manual", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, StripePaymentIntentId = "pi_manual", Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) });
            db.ShowCancellations.Add(new ShowCancellation { Id = 1, ShowId = 1, CancelledAtUtc = DateTime.UtcNow, CancelledByUserId = 100, Reason = "Test", RefundMode = "ManualReview", EmailRequested = false, CreatedAtUtc = DateTime.UtcNow });
            db.ManualRefundReviews.Add(new ManualRefundReview { Id = 1, ShowCancellationId = 1, OrdineId = 1, UserId = 10, ReasonCode = "VALIDATED_TICKETS", Status = "Pending", CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 100 });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/show-cancellations/manual-reviews/1/resolve", new ResolveManualRefundReviewDTO { Decision = "NoRefund" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
    public async Task ShowsList_CancelledShow_ExposesCancellationMetadata()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "user@test.com");
            await SeedCinemaFilmSalaAsync(db);
            db.Shows.Add(new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m });
            await db.SaveChangesAsync();
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "ORD-META", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok-meta", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, StripePaymentIntentId = "pi_meta", Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) });
            db.Biglietti.Add(new Biglietto { OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10, CodiceBiglietto = "CB-META-001", BarcodeValue = "CB-META-001", PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var cancelResponse = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO { Reason = "Test metadata", ProcessRefundsNow = false, SendEmail = false, ConfirmPaidTickets = true });
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);

        var shows = await client.GetFromJsonAsync<ShowPagedResultDTO>("/shows?page=1&pageSize=10");
        Assert.NotNull(shows);
        var show = Assert.Single(shows.Items);
        Assert.Equal("Cancelled", show.State);
        Assert.Equal(1, show.CancellationId);
        Assert.Equal(1, show.RefundsPendingCount);
        Assert.Equal(0, show.ManualReviewCount);

        var publicShows = await _factory.CreateAnonymousClient().GetFromJsonAsync<ShowPagedResultDTO>("/shows?page=1&pageSize=10");
        Assert.NotNull(publicShows);
        var publicShow = Assert.Single(publicShows.Items);
        Assert.Null(publicShow.CancellationId);
        Assert.Null(publicShow.RefundsPendingCount);
        Assert.Null(publicShow.ManualReviewCount);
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
    public async Task ManualReviews_Search_FiltersByOrderEmailAndFilm()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminUserAsync(db, 100);
            await SeedUserAsync(db, 10, "alpha-search@test.com");
            await SeedUserAsync(db, 11, "beta-search@test.com");
            await SeedCinemaFilmSalaAsync(db);

            var secondFilm = new Film { Titolo = "Galaxy Refunds", Durata = 95, RegistaId = 1, CopertinaPath = "/media/galaxy-refunds.jpg" };
            db.Films.Add(secondFilm);
            await db.SaveChangesAsync();

            var firstShow = new Show { CinemaId = 1, SalaId = 1, FilmId = 1, StartAtUtc = DateTime.UtcNow.AddHours(3), DurataMinutiSnapshot = 120, PrezzoBase = 10m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow };
            var secondShow = new Show { CinemaId = 1, SalaId = 1, FilmId = secondFilm.Id, StartAtUtc = DateTime.UtcNow.AddHours(4), DurataMinutiSnapshot = 95, PrezzoBase = 12m, SupplementoSala = 0m, State = ShowState.Cancelled, CancelledAtUtc = DateTime.UtcNow };
            db.Shows.AddRange(firstShow, secondShow);
            await db.SaveChangesAsync();

            db.Ordini.AddRange(
                new Ordine { Id = 1, CodiceOrdine = "ORD-SEARCH-ALPHA", UserId = 10, ShowId = firstShow.Id, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "tok-search-alpha", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m, StripePaymentIntentId = "pi_search_alpha", Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) },
                new Ordine { Id = 2, CodiceOrdine = "ORD-OTHER-BETA", UserId = 11, ShowId = secondShow.Id, CinemaId = 1, SalaId = 1, FilmId = secondFilm.Id, HoldToken = "tok-search-beta", NumeroBiglietti = 1, TotaleLordo = 12m, ImportoCredito = 0m, ImportoCarta = 12m, StripePaymentIntentId = "pi_search_beta", Stato = OrdineState.Paid, CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1) });
            db.ShowCancellations.AddRange(
                new ShowCancellation { Id = 1, ShowId = firstShow.Id, CancelledAtUtc = DateTime.UtcNow, CancelledByUserId = 100, Reason = "Search alpha", RefundMode = "ManualReview", EmailRequested = false, CreatedAtUtc = DateTime.UtcNow },
                new ShowCancellation { Id = 2, ShowId = secondShow.Id, CancelledAtUtc = DateTime.UtcNow, CancelledByUserId = 100, Reason = "Search beta", RefundMode = "ManualReview", EmailRequested = false, CreatedAtUtc = DateTime.UtcNow });
            db.ManualRefundReviews.AddRange(
                new ManualRefundReview { Id = 1, ShowCancellationId = 1, OrdineId = 1, UserId = 10, ReasonCode = "VALIDATED_TICKETS", Status = "Pending", CreatedAtUtc = DateTime.UtcNow.AddMinutes(-2), CreatedByUserId = 100 },
                new ManualRefundReview { Id = 2, ShowCancellationId = 2, OrdineId = 2, UserId = 11, ReasonCode = "VALIDATED_TICKETS", Status = "Pending", CreatedAtUtc = DateTime.UtcNow.AddMinutes(-1), CreatedByUserId = 100 });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);

        var byOrder = await client.GetFromJsonAsync<ManualRefundReviewListDTO>("/show-cancellations/manual-reviews?search=search-alpha");
        Assert.NotNull(byOrder);
        Assert.Equal(1, byOrder.TotalCount);
        Assert.Equal("ORD-SEARCH-ALPHA", Assert.Single(byOrder.Items).CodiceOrdine);

        var byEmail = await client.GetFromJsonAsync<ManualRefundReviewListDTO>("/show-cancellations/manual-reviews?search=beta-search");
        Assert.NotNull(byEmail);
        Assert.Equal(1, byEmail.TotalCount);
        Assert.Equal("ORD-OTHER-BETA", Assert.Single(byEmail.Items).CodiceOrdine);

        var byFilm = await client.GetFromJsonAsync<ManualRefundReviewListDTO>("/show-cancellations/manual-reviews?search=galaxy");
        Assert.NotNull(byFilm);
        Assert.Equal(1, byFilm.TotalCount);
        Assert.Equal("Galaxy Refunds", Assert.Single(byFilm.Items).FilmTitolo);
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

    [Fact]
    public async Task RetryFailedRefunds_DoesNotDuplicateRefunds()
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
                Id = 1, CodiceOrdine = "ORD-RETRY", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok-retry", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m,
                StripePaymentIntentId = "pi_retry", Stato = OrdineState.Paid,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-RETRY-001", BarcodeValue = "CB-RETRY-001",
                PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var cancelResponse = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test retry",
            ProcessRefundsNow = true,
            SendEmail = false,
            ConfirmPaidTickets = true
        });
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        var cancelResult = await cancelResponse.Content.ReadFromJsonAsync<ShowCancellationResultDTO>();
        Assert.NotNull(cancelResult);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
            var refund = await db.OrdineRefunds.SingleAsync();
            refund.Status = RefundStatus.Failed;
            refund.FailureMessage = "Simulated Stripe failure";
            await db.SaveChangesAsync();
        }

        await client.PostAsync($"/show-cancellations/{cancelResult.CancellationId}/refunds/process", null);
        await client.PostAsync($"/show-cancellations/{cancelResult.CancellationId}/refunds/retry", null);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
            var refund = await db.OrdineRefunds.SingleAsync();
            Assert.Equal(RefundStatus.Completed, refund.Status);
            Assert.False(string.IsNullOrWhiteSpace(refund.StripeRefundId));
        }
    }

    [Fact]
    public async Task Cancel_SendEmail_TracksEmailSent()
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
                Id = 1, CodiceOrdine = "ORD-EMAIL", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok-email", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m,
                StripePaymentIntentId = "pi_email", Stato = OrdineState.Paid,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-EMAIL-001", BarcodeValue = "CB-EMAIL-001",
                PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(100);
        var response = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test email",
            ProcessRefundsNow = true,
            SendEmail = true,
            ConfirmPaidTickets = true
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ShowCancellationResultDTO>();
        Assert.NotNull(result);
        Assert.True(result.EmailsSentCount >= 1);

        var sentEmails = _factory.EmailService.SentEmails;
        Assert.NotEmpty(sentEmails);
    }

    [Fact]
    public async Task RetryFailedEmails_RetriesEmailSending()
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
                Id = 1, CodiceOrdine = "ORD-EMAIL-RETRY", UserId = 10, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1,
                HoldToken = "tok-email-retry", NumeroBiglietti = 1, TotaleLordo = 10m, ImportoCredito = 0m, ImportoCarta = 10m,
                StripePaymentIntentId = "pi_email_retry", Stato = OrdineState.Paid,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            });
            db.Biglietti.Add(new Biglietto
            {
                OrdineId = 1, ShowId = 1, SalaPostoId = 1, UserId = 10,
                CodiceBiglietto = "CB-EMAIL-RETRY-001", BarcodeValue = "CB-EMAIL-RETRY-001",
                PrezzoBase = 10m, Supplemento = 0m, PrezzoTotale = 10m, Stato = BigliettoState.Issued
            });
            await db.SaveChangesAsync();
        });

        _factory.EmailService.ForceFailure = true;
        var client = _factory.CreateAdminClient(100);
        var cancelResponse = await client.PostAsJsonAsync("/shows/1/cancel", new ShowCancellationRequestDTO
        {
            Reason = "Test email retry",
            ProcessRefundsNow = true,
            SendEmail = true,
            ConfirmPaidTickets = true
        });
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        var cancelResult = await cancelResponse.Content.ReadFromJsonAsync<ShowCancellationResultDTO>();
        Assert.NotNull(cancelResult);
        Assert.True(cancelResult.EmailsFailedCount >= 1);

        _factory.EmailService.ForceFailure = false;
        var retryResponse = await client.PostAsync($"/show-cancellations/{cancelResult.CancellationId}/emails/retry", null);
        Assert.Equal(HttpStatusCode.OK, retryResponse.StatusCode);

        var sentEmails = _factory.EmailService.SentEmails;
        Assert.NotEmpty(sentEmails);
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
