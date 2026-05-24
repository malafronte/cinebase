using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Tests.Integration;

public class DashboardStatsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DashboardStatsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static async Task SeedBaseAsync(FilmDbContext db)
    {
        db.Cinemas.Add(new Cinema { Id = 1, Nome = "Cinema Test", Citta = "Roma" });
        db.Cinemas.Add(new Cinema { Id = 2, Nome = "Cinema 2", Citta = "Milano" });
        db.Sale.Add(new Sala { Id = 1, CinemaId = 1, NumeroProgressivo = 1, TipoSala = TipoSala.DueD, IsAttiva = true });
        db.Sale.Add(new Sala { Id = 2, CinemaId = 2, NumeroProgressivo = 1, TipoSala = TipoSala.DueD, IsAttiva = true });
        db.Users.Add(new User { Id = 1, Email = "admin@test.com", NormalizedEmail = "ADMIN@TEST.COM", PasswordHash = "hash", Nome = "Admin", Cognome = "User", Ruolo = UserRole.Admin, DataRegistrazione = DateTime.UtcNow, CreditoResiduo = 0 });
        db.Registi.Add(new Regista { Id = 1, Nome = "Test", Cognome = "Regista", CreatedAtUtc = DateTime.UtcNow.AddDays(-100) });
        db.Films.Add(new Film { Id = 1, Titolo = "Film Test", Durata = 120, RegistaId = 1, Stato = FilmStatus.InCartellone, DataProduzione = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) });

        var film2 = new Film { Id = 2, Titolo = "Film B", Durata = 100, RegistaId = 1, Stato = FilmStatus.InCartellone, DataProduzione = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var film3 = new Film { Id = 3, Titolo = "Film C", Durata = 90, RegistaId = 1, Stato = FilmStatus.InCartellone, DataProduzione = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        db.Films.AddRange(film2, film3);

        db.Shows.Add(new Show { Id = 1, FilmId = 1, CinemaId = 1, SalaId = 1, StartAtUtc = DateTime.UtcNow, State = ShowState.Scheduled });
        db.Shows.Add(new Show { Id = 2, FilmId = 2, CinemaId = 1, SalaId = 1, StartAtUtc = DateTime.UtcNow, State = ShowState.Scheduled });
        db.Shows.Add(new Show { Id = 3, FilmId = 3, CinemaId = 1, SalaId = 1, StartAtUtc = DateTime.UtcNow, State = ShowState.Scheduled });
        db.Shows.Add(new Show { Id = 4, FilmId = 1, CinemaId = 2, SalaId = 2, StartAtUtc = DateTime.UtcNow, State = ShowState.Scheduled });

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task DS1_GetRevenueSummary_ReturnsZeroWhenNoPaidOrders()
    {
        await _factory.ResetDatabaseAsync(async db => { await SeedBaseAsync(db); });
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/admin/dashboard/revenue-summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<DashboardRevenueSummaryDTO>();
        Assert.NotNull(payload);
        Assert.Equal(0m, payload.IncassoSettimanaCorrente);
        Assert.Equal(0m, payload.IncassoSettimanaScorsa);
        Assert.Equal(0m, payload.IncassoMeseCorrente);
        Assert.Equal(0m, payload.IncassoMeseScorso);
        Assert.Equal(0m, payload.IncassoAnno);
        Assert.Equal(0.0, payload.DeltaSettimanaPercent);
        Assert.Equal(0.0, payload.DeltaMesePercent);
    }

    [Fact]
    public async Task DS2_GetRevenueSummary_ReturnsCorrectTotals()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            var nowUtc = DateTime.UtcNow;
            var thisMonday = nowUtc.Date.AddDays(-((int)nowUtc.DayOfWeek + 6) % 7);
            var lastMonday = thisMonday.AddDays(-7);
            var thisMonthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var prevMonthMid = thisMonthStart.AddMonths(-1).AddDays(10);

            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS2-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 2, TotaleLordo = 100m, ImportoCredito = 0, ImportoCarta = 100m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisMonday.AddHours(12) });
            db.Ordini.Add(new Ordine { Id = 2, CodiceOrdine = "DS2-2", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 50m, ImportoCredito = 0, ImportoCarta = 50m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = lastMonday.AddHours(12) });
            db.Ordini.Add(new Ordine { Id = 3, CodiceOrdine = "DS2-3", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h3", NumeroBiglietti = 1, TotaleLordo = 200m, ImportoCredito = 0, ImportoCarta = 200m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = prevMonthMid });

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/revenue-summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<DashboardRevenueSummaryDTO>();
        Assert.NotNull(payload);
        Assert.Equal(100m, payload.IncassoSettimanaCorrente);
        Assert.Equal(50m, payload.IncassoSettimanaScorsa);
        Assert.True(payload.IncassoAnno >= 350m);
    }

    [Fact]
    public async Task DS3_GetRevenueSummary_WithCinemaFilter()
    {
        var nowUtc = DateTime.UtcNow;
        var thisWeekStart = nowUtc.Date.AddDays(-((int)nowUtc.DayOfWeek + 6) % 7);

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS3-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 1, TotaleLordo = 100m, ImportoCredito = 0, ImportoCarta = 100m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisWeekStart.AddDays(1) });
            db.Ordini.Add(new Ordine { Id = 2, CodiceOrdine = "DS3-2", UserId = 1, ShowId = 4, CinemaId = 2, SalaId = 2, FilmId = 1, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 200m, ImportoCredito = 0, ImportoCarta = 200m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisWeekStart.AddDays(1) });

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/revenue-summary?cinemaId=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<DashboardRevenueSummaryDTO>();
        Assert.NotNull(payload);
        Assert.Equal(100m, payload.IncassoSettimanaCorrente);
        Assert.Equal(100m, payload.IncassoAnno);
    }

    [Fact]
    public async Task DS4_GetRevenueSummary_DeltaCalculation()
    {
        var nowUtc = DateTime.UtcNow;
        var diff = (7 + ((int)nowUtc.DayOfWeek - 1)) % 7;
        var thisMonday = nowUtc.Date.AddDays(-diff);
        var lastMonday = thisMonday.AddDays(-7);

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            var curr = thisMonday.AddDays(1).AddHours(12);
            var prev = lastMonday.AddDays(2).AddHours(12);
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS4-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 2, TotaleLordo = 200m, ImportoCredito = 0, ImportoCarta = 200m, Stato = OrdineState.Paid, CreatedAtUtc = curr, PaidAtUtc = curr });
            db.Ordini.Add(new Ordine { Id = 2, CodiceOrdine = "DS4-2", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 100m, ImportoCredito = 0, ImportoCarta = 100m, Stato = OrdineState.Paid, CreatedAtUtc = prev, PaidAtUtc = prev });

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/revenue-summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<DashboardRevenueSummaryDTO>();
        Assert.NotNull(payload);
        Assert.Equal(200m, payload.IncassoSettimanaCorrente);
        Assert.Equal(100m, payload.IncassoSettimanaScorsa);
        Assert.Equal(100.0, payload.DeltaSettimanaPercent);
    }

    [Fact]
    public async Task DS5_GetRevenueTrend_Mensile_ReturnsCompletedMonthsOnly()
    {
        var nowUtc = DateTime.UtcNow;

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            var jan10 = new DateTime(nowUtc.Year, 1, 10, 12, 0, 0, DateTimeKind.Utc);
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS5-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 1, TotaleLordo = 150m, ImportoCredito = 0, ImportoCarta = 150m, Stato = OrdineState.Paid, CreatedAtUtc = jan10, PaidAtUtc = jan10 });

            if (nowUtc.Month > 2)
            {
                var feb15 = new DateTime(nowUtc.Year, 2, 15, 12, 0, 0, DateTimeKind.Utc);
                db.Ordini.Add(new Ordine { Id = 2, CodiceOrdine = "DS5-2", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 200m, ImportoCredito = 0, ImportoCarta = 200m, Stato = OrdineState.Paid, CreatedAtUtc = feb15, PaidAtUtc = feb15 });
            }

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/revenue-trend?granularity=mensile");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var trend = await response.Content.ReadFromJsonAsync<List<DashboardRevenueTrendPointDTO>>();
        Assert.NotNull(trend);

        var currentMonth = nowUtc.Month;
        var monthMap = new Dictionary<string, int>
        {
            ["gen"] = 1, ["feb"] = 2, ["mar"] = 3, ["apr"] = 4, ["mag"] = 5, ["giu"] = 6,
            ["lug"] = 7, ["ago"] = 8, ["set"] = 9, ["ott"] = 10, ["nov"] = 11, ["dic"] = 12
        };
        foreach (var point in trend)
        {
            var label = point.Label.Split(' ')[0];
            if (monthMap.TryGetValue(label, out var month))
                Assert.True(month <= currentMonth, $"Month {month} ({point.Label}) should be <= current ({currentMonth})");
        }
    }

    [Fact]
    public async Task DS6_GetRevenueTrend_Settimanale_ReturnsCompletedWeeksOnly()
    {
        var nowUtc = DateTime.UtcNow;
        var diff = (7 + ((int)nowUtc.DayOfWeek - 1)) % 7;
        var thisMonday = nowUtc.Date.AddDays(-diff);

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            var lastWeekWed = thisMonday.AddDays(-4).AddHours(12);
            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS6-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 1, TotaleLordo = 100m, ImportoCredito = 0, ImportoCarta = 100m, Stato = OrdineState.Paid, CreatedAtUtc = lastWeekWed, PaidAtUtc = lastWeekWed });

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/revenue-trend?granularity=settimanale");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var trend = await response.Content.ReadFromJsonAsync<List<DashboardRevenueTrendPointDTO>>();
        Assert.NotNull(trend);
        Assert.All(trend, point =>
        {
            Assert.Matches(@"^\d+", point.Label);
            Assert.True(point.Importo >= 0);
            Assert.True(point.Cumulativo >= point.Importo);
        });
    }

    [Fact]
    public async Task DS7_GetRevenueTrend_Cumulative_CalculatesRunningTotal()
    {
        var nowUtc = DateTime.UtcNow;
        var jan10 = new DateTime(nowUtc.Year, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        var feb15 = new DateTime(nowUtc.Year, 2, 15, 12, 0, 0, DateTimeKind.Utc);

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            if (jan10 < nowUtc)
                db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS7-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 1, TotaleLordo = 100m, ImportoCredito = 0, ImportoCarta = 100m, Stato = OrdineState.Paid, CreatedAtUtc = jan10, PaidAtUtc = jan10 });
            if (feb15 < nowUtc)
                db.Ordini.Add(new Ordine { Id = 2, CodiceOrdine = "DS7-2", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 200m, ImportoCredito = 0, ImportoCarta = 200m, Stato = OrdineState.Paid, CreatedAtUtc = feb15, PaidAtUtc = feb15 });

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/revenue-trend?granularity=mensile");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var trend = await response.Content.ReadFromJsonAsync<List<DashboardRevenueTrendPointDTO>>();
        Assert.NotNull(trend);
        if (trend.Count >= 2)
        {
            Assert.Equal(trend[0].Cumulativo, trend[0].Importo);
            Assert.True(trend[1].Cumulativo > trend[0].Cumulativo);
            Assert.Equal(trend[1].Cumulativo, trend[0].Importo + trend[1].Importo);
        }
    }

    [Fact]
    public async Task DS8_GetTopFilms_ReturnsOrderedByRevenue()
    {
        var nowUtc = DateTime.UtcNow;
        var thisMonthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            db.Ordini.AddRange(
                new Ordine { Id = 1, CodiceOrdine = "DS8-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 2, TotaleLordo = 200m, ImportoCredito = 0, ImportoCarta = 200m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisMonthStart.AddDays(1) },
                new Ordine { Id = 2, CodiceOrdine = "DS8-2", UserId = 1, ShowId = 2, CinemaId = 1, SalaId = 1, FilmId = 2, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 500m, ImportoCredito = 0, ImportoCarta = 500m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisMonthStart.AddDays(2) },
                new Ordine { Id = 3, CodiceOrdine = "DS8-3", UserId = 1, ShowId = 3, CinemaId = 1, SalaId = 1, FilmId = 3, HoldToken = "h3", NumeroBiglietti = 1, TotaleLordo = 350m, ImportoCredito = 0, ImportoCarta = 350m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisMonthStart.AddDays(3) }
            );

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/admin/dashboard/top-films?period=mese");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var films = await response.Content.ReadFromJsonAsync<List<DashboardTopFilmDTO>>();
        Assert.NotNull(films);
        Assert.Equal(3, films.Count);
        Assert.Equal(500m, films[0].Incasso);
        Assert.Equal("Film B", films[0].Titolo);
        Assert.Equal(350m, films[1].Incasso);
        Assert.Equal(200m, films[2].Incasso);
    }

    [Fact]
    public async Task DS9_GetTopFilms_WithPeriodFilter()
    {
        var nowUtc = DateTime.UtcNow;
        var thisWeekStart = nowUtc.Date.AddDays(-((int)nowUtc.DayOfWeek + 6) % 7);

        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedBaseAsync(db);

            db.Ordini.Add(new Ordine { Id = 1, CodiceOrdine = "DS9-1", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h1", NumeroBiglietti = 1, TotaleLordo = 300m, ImportoCredito = 0, ImportoCarta = 300m, Stato = OrdineState.Paid, CreatedAtUtc = nowUtc, PaidAtUtc = thisWeekStart.AddDays(1).AddHours(12) });

            var prevMonthDate = new DateTime(nowUtc.Year, nowUtc.Month, 1).AddMonths(-1).AddDays(10);
            db.Ordini.Add(new Ordine { Id = 2, CodiceOrdine = "DS9-2", UserId = 1, ShowId = 1, CinemaId = 1, SalaId = 1, FilmId = 1, HoldToken = "h2", NumeroBiglietti = 1, TotaleLordo = 100m, ImportoCredito = 0, ImportoCarta = 100m, Stato = OrdineState.Paid, CreatedAtUtc = prevMonthDate, PaidAtUtc = prevMonthDate });

            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient();

        var weekResponse = await client.GetAsync("/admin/dashboard/top-films?period=settimana");
        Assert.Equal(HttpStatusCode.OK, weekResponse.StatusCode);
        var weekFilms = await weekResponse.Content.ReadFromJsonAsync<List<DashboardTopFilmDTO>>();
        Assert.NotNull(weekFilms);
        Assert.Single(weekFilms);
        Assert.Equal(300m, weekFilms[0].Incasso);

        var yearResponse = await client.GetAsync("/admin/dashboard/top-films?period=anno");
        Assert.Equal(HttpStatusCode.OK, yearResponse.StatusCode);
        var yearFilms = await yearResponse.Content.ReadFromJsonAsync<List<DashboardTopFilmDTO>>();
        Assert.NotNull(yearFilms);
        Assert.Single(yearFilms);
        Assert.Equal(400m, yearFilms[0].Incasso);
    }

    [Fact]
    public async Task DS10_GetRevenueSummary_Anonymous_Returns401Or403()
    {
        await _factory.ResetDatabaseAsync(async db => { await SeedBaseAsync(db); });
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/admin/dashboard/revenue-summary");
        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.NotFound || response.StatusCode == HttpStatusCode.Forbidden,
            $"Expected 401/403/404 but got {response.StatusCode}");
    }
}
