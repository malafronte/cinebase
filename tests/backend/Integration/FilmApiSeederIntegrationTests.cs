using System.Diagnostics;
using FilmAPI.Data;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Collections;
using System.Reflection;

namespace FilmAPI.Tests.Integration;

public class FilmApiSeederIntegrationTests
{
    [Fact]
    public void ResolveSeedSourceMode_DefaultsToSnapshot_WhenEnvIsMissing()
    {
        var previous = Environment.GetEnvironmentVariable("SEED_SOURCE_MODE");

        try
        {
            Environment.SetEnvironmentVariable("SEED_SOURCE_MODE", null);

            var programType = Assembly.Load("FilmApiSeeder")
                .GetType("FilmApiSeeder.Program", throwOnError: true);

            var resolveSeedSourceMode = programType!
                .GetMethod("ResolveSeedSourceMode", BindingFlags.NonPublic | BindingFlags.Static);

            resolveSeedSourceMode.Should().NotBeNull();

            var result = resolveSeedSourceMode!.Invoke(null, null);
            result.Should().NotBeNull();
            result!.ToString().Should().Be("Snapshot");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SEED_SOURCE_MODE", previous);
        }
    }

    [Fact]
    public async Task LoadSnapshotMovieDefinitionsAsync_ReadsCommittedSnapshotCatalog()
    {
        var previous = Environment.GetEnvironmentVariable("SEED_SNAPSHOT_FILE");
        var snapshotPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../backend/scripts/FilmApiSeeder/data/catalog-snapshot.json"));

        try
        {
            Environment.SetEnvironmentVariable("SEED_SNAPSHOT_FILE", snapshotPath);

            var programType = Assembly.Load("FilmApiSeeder")
                .GetType("FilmApiSeeder.Program", throwOnError: true);

            var loadSnapshotMovieDefinitionsAsync = programType!
                .GetMethod("LoadSnapshotMovieDefinitionsAsync", BindingFlags.NonPublic | BindingFlags.Static);

            loadSnapshotMovieDefinitionsAsync.Should().NotBeNull();

            var task = (Task)loadSnapshotMovieDefinitionsAsync!.Invoke(null, [CancellationToken.None])!;
            await task;

            var result = (IEnumerable)task.GetType().GetProperty("Result")!.GetValue(task)!;
            var items = result.Cast<object>().ToList();

            items.Should().HaveCount(50);

            var firstItem = items[0];
            var details = firstItem.GetType().GetProperty("Details")!.GetValue(firstItem)!;
            var title = details.GetType().GetProperty("Title")!.GetValue(details) as string;
            var directorName = firstItem.GetType().GetProperty("DirectorName")!.GetValue(firstItem) as string;
            var posterUrl = details.GetType().GetProperty("PosterFullUrl")!.GetValue(details) as string;
            var trailerUrl = details.GetType().GetProperty("TrailerUrl")!.GetValue(details) as string;

            title.Should().Be("Oppenheimer");
            directorName.Should().NotBeNullOrWhiteSpace();
            posterUrl.Should().NotBeNullOrWhiteSpace();
            posterUrl.Should().StartWith("/media/posters/snapshot/");
            trailerUrl.Should().NotBeNullOrWhiteSpace();
            trailerUrl.Should().StartWith("https://");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SEED_SNAPSHOT_FILE", previous);
        }
    }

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

    [Fact]
    public async Task SeederStyleSeatLayout_AssignsSeatCategoryFromSettoreAndWheelchair()
    {
        var generatedSeats = new[]
        {
            new SalaPosto
            {
                Settore = "PLATEA-SX",
                IsWheelchair = false,
                SeatCategory = ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair("PLATEA-SX", false)
            },
            new SalaPosto
            {
                Settore = "GALLERIA-CENTRO",
                IsWheelchair = false,
                SeatCategory = ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair("GALLERIA-CENTRO", false)
            },
            new SalaPosto
            {
                Settore = "VIP",
                IsWheelchair = false,
                SeatCategory = ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair("VIP", false)
            },
            new SalaPosto
            {
                Settore = "ACCESS-DX",
                IsWheelchair = true,
                SeatCategory = ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair("ACCESS-DX", true)
            }
        };

        generatedSeats.Select(seat => seat.SeatCategory).Should().Equal(
            SeatCategory.Platea,
            SeatCategory.Galleria,
            SeatCategory.Vip,
            SeatCategory.Access);
    }

    [Fact]
    public async Task ResetAllAsync_RemovesUserCinemaAssignmentsBeforeDeletingCinemas()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<FilmDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new FilmDbContext(options);
        await db.Database.EnsureCreatedAsync();

        db.Users.AddRange(
            new User
            {
                Id = 1,
                Email = "staff@example.com",
                NormalizedEmail = "STAFF@EXAMPLE.COM",
                Nome = "Staff",
                Cognome = "User",
                Ruolo = UserRole.CinemaStaff,
                DataRegistrazione = DateTime.UtcNow,
                CreditoResiduo = 0m,
                LocalCredentialsEnabled = true,
                AuthVersion = 0,
                MustChangePassword = false,
                IsDisabled = false
            },
            new User
            {
                Id = 2,
                Email = "admin@example.com",
                NormalizedEmail = "ADMIN@EXAMPLE.COM",
                Nome = "Admin",
                Cognome = "User",
                Ruolo = UserRole.Admin,
                DataRegistrazione = DateTime.UtcNow,
                CreditoResiduo = 0m,
                LocalCredentialsEnabled = true,
                AuthVersion = 0,
                MustChangePassword = false,
                IsDisabled = false
            });
        db.Cinemas.Add(new Cinema { Id = 1, Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test", CodiceLocale = "roma-test" });
        db.Sale.Add(new Sala { Id = 1, CinemaId = 1, NumeroProgressivo = 1, TipoSala = TipoSala.DueD, Nome = "Sala 1", Supplemento = 0m, IsAttiva = true });
        db.SalaPosti.Add(new SalaPosto { Id = 1, SalaId = 1, Settore = "PLATEA", Fila = 1, Numero = 1, SeatCategory = SeatCategory.Platea, IsWheelchair = false, IsAttivo = true });
        db.Registi.Add(new Regista { Id = 1, Nome = "Test", Cognome = "Regista", Nazionalita = "IT" });
        db.Films.Add(new Film { Id = 1, Titolo = "Film Test", Durata = 120, RegistaId = 1, DataProduzione = new DateTime(2024, 1, 1) });
        db.UserCinemaAssignments.Add(new UserCinemaAssignment
        {
            Id = 1,
            UserId = 1,
            CinemaId = 1,
            CanManageShows = true,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 2
        });
        await db.SaveChangesAsync();

        var programType = Assembly.Load("FilmApiSeeder")
            .GetType("FilmApiSeeder.Program", throwOnError: true);

        var resetAllAsync = programType!
            .GetMethod("ResetAllAsync", BindingFlags.NonPublic | BindingFlags.Static);

        resetAllAsync.Should().NotBeNull();

        var task = (Task)resetAllAsync!.Invoke(null, [db, CancellationToken.None])!;
        await task;

        (await db.UserCinemaAssignments.CountAsync()).Should().Be(0);
        (await db.Cinemas.CountAsync()).Should().Be(0);
        (await db.Sale.CountAsync()).Should().Be(0);
        (await db.SalaPosti.CountAsync()).Should().Be(0);
        (await db.Films.CountAsync()).Should().Be(0);
        (await db.Registi.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task SeederProcess_RetriesDatabaseConnectionBeforeFailing()
    {
        var repoRoot = TestRepoPaths.GetRepoRoot();
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        process.StartInfo.ArgumentList.Add("run");
        process.StartInfo.ArgumentList.Add("--no-build");
        process.StartInfo.ArgumentList.Add("--project");
        process.StartInfo.ArgumentList.Add(Path.Combine("backend", "scripts", "FilmApiSeeder", "FilmApiSeeder.csproj"));

        process.StartInfo.Environment["DB_HOST"] = "127.0.0.1";
        process.StartInfo.Environment["DB_PORT"] = "9";
        process.StartInfo.Environment["DB_NAME"] = "cinebase-test";
        process.StartInfo.Environment["DB_USER"] = "root";
        process.StartInfo.Environment["DB_PASSWORD"] = "root";
        process.StartInfo.Environment["DB_USE_AUTODETECT"] = "false";
        process.StartInfo.Environment["DB_SERVER_VERSION"] = "10.11.0-mariadb";
        process.StartInfo.Environment["DB_STARTUP_MAX_RETRIES"] = "2";
        process.StartInfo.Environment["DB_STARTUP_RETRY_DELAY_SECONDS"] = "1";
        process.StartInfo.Environment["SEED_SOURCE_MODE"] = "snapshot";

        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw new TimeoutException("Il processo FilmApiSeeder non è terminato entro il timeout previsto.");
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        process.ExitCode.Should().Be(1, $"stdout:{Environment.NewLine}{stdout}{Environment.NewLine}stderr:{Environment.NewLine}{stderr}");
        stdout.Should().Contain("Connessione DB non ancora pronta (tentativo 1/2)");
    }
}
