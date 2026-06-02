using System.Text;
using System.Text.Json;
using System.Globalization;
using FilmAPI.Data;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;

namespace FilmApiSeeder;

internal static class Program
{
    private const int MinimumMovies = 50;
    private const int SeedDays = 28;
    private const int ComingSoonMovies = 8;
    private static readonly TimeZoneInfo RomeTimeZone = ResolveRomeTimeZone();

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        try
        {
            var cancellationToken = CancellationToken.None;
            var options = ParseOptions(args);
            if (options.ShowHelp)
            {
                PrintHelp();
                return 0;
            }

            if ((options.ResetShows || options.ResetAll) && !options.Force)
            {
                throw new InvalidOperationException(
                    "Le operazioni di reset richiedono conferma esplicita. Riesegui con --force insieme a --reset-shows oppure --reset-all.");
            }

            var days = ResolveSeedDays(options);

            LoadEnvFiles();

            var tmdbBearerToken = Environment.GetEnvironmentVariable("TMDB_BEARER_TOKEN");
            if (options.RefreshSnapshot)
            {
                if (string.IsNullOrWhiteSpace(tmdbBearerToken))
                {
                    throw new InvalidOperationException(
                        "--refresh-snapshot richiede TMDB_BEARER_TOKEN per generare poster offline e trailer reali.");
                }

                using var refreshHttpClient = new HttpClient();
                var refreshTmdb = new TmdbClient(refreshHttpClient, tmdbBearerToken);
                await RefreshSnapshotAssetsAsync(refreshTmdb, cancellationToken);
                return 0;
            }

            var sourceMode = ResolveSeedSourceMode();
            if (sourceMode == SeedSourceMode.Live && string.IsNullOrWhiteSpace(tmdbBearerToken))
            {
                throw new InvalidOperationException(
                    "SEED_SOURCE_MODE=live richiede TMDB_BEARER_TOKEN. Per il bootstrap offline usa SEED_SOURCE_MODE=snapshot.");
            }

            Console.WriteLine(sourceMode == SeedSourceMode.Snapshot
                ? "Sorgente seed: snapshot offline."
                : "Sorgente seed: live TMDB.");

            using var httpClient = new HttpClient();
            var tmdb = sourceMode == SeedSourceMode.Live
                ? new TmdbClient(httpClient, tmdbBearerToken!)
                : null;

            await using var dbContext = await CreateDbContextWithRetryAsync(cancellationToken);

            if (options.ResetAll)
            {
                Console.WriteLine("Reset completo seed in corso...");
                await ResetAllAsync(dbContext, cancellationToken);
            }
            else if (options.ResetShows)
            {
                Console.WriteLine("Reset programmazione in corso...");
                await ResetShowsAsync(dbContext, cancellationToken);
            }

            var startDate = ResolveStartDate(options, dbContext);

            Console.WriteLine(options.AppendSchedule
                ? $"Append programmazione da {startDate:yyyy-MM-dd} per {days} giorni."
                : $"Generazione programmazione da {startDate:yyyy-MM-dd} per {days} giorni.");

            Console.WriteLine("Seeding categorie...");
            var categorieByName = await EnsureCategoriesAsync(dbContext, cancellationToken);

            Console.WriteLine(sourceMode == SeedSourceMode.Snapshot
                ? "Caricamento catalogo film da snapshot..."
                : "Recupero catalogo film da TMDB...");
            var movieDefinitions = await LoadMovieDefinitionsAsync(sourceMode, tmdb, cancellationToken);
            if (movieDefinitions.Count < MinimumMovies)
            {
                var sourceLabel = sourceMode == SeedSourceMode.Snapshot ? "Lo snapshot" : "TMDB";
                throw new InvalidOperationException($"{sourceLabel} ha restituito solo {movieDefinitions.Count} film validi; ne servono almeno {MinimumMovies}.");
            }

            Console.WriteLine("Aggiornamento film e registi...");
            var seededFilms = await UpsertFilmsAsync(dbContext, tmdb, movieDefinitions, categorieByName, options.AppendSchedule, cancellationToken);

            if (!options.AppendSchedule)
            {
                seededFilms = await PrepareComingSoonFilmsAsync(dbContext, seededFilms, startDate, cancellationToken);
            }
            else
            {
                Console.WriteLine("Graduazione film InArrivo...");
                seededFilms = await GraduateInArrivoFilmsAsync(dbContext, seededFilms, startDate, cancellationToken);
                seededFilms = await PrepareComingSoonFilmsAsync(dbContext, seededFilms, startDate, cancellationToken);
                await EnrichInArrivoIfNeededAsync(dbContext, seededFilms, startDate, tmdbBearerToken, cancellationToken);
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            Console.WriteLine("Aggiornamento cinema e sale...");
            var saleByCinemaCode = await UpsertCinemasAndSaleAsync(dbContext, cancellationToken);

            Console.WriteLine("Generazione show e programmazione...");
            await UpsertShowsAsync(dbContext, seededFilms, saleByCinemaCode, startDate, days, cancellationToken);

            Console.WriteLine($"Completato: {seededFilms.Count} film, {saleByCinemaCode.Count} cinema, {saleByCinemaCode.Sum(kvp => kvp.Value.Count)} sale.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int ResolveSeedDays(SeederOptions options)
    {
        if (options.Weeks.HasValue)
        {
            return options.Weeks.Value * 7;
        }

        return options.Days ?? SeedDays;
    }

    private static DateOnly ResolveStartDate(SeederOptions options, FilmDbContext dbContext)
    {
        if (options.StartDate.HasValue)
        {
            return options.StartDate.Value;
        }

        if (!options.AppendSchedule)
        {
            return DateOnly.FromDateTime(DateTime.Today);
        }

        var lastShowUtc = dbContext.Shows.Max(s => (DateTime?)s.StartAtUtc);
        if (lastShowUtc.HasValue)
        {
            var lastLocal = TimeZoneInfo.ConvertTimeFromUtc(lastShowUtc.Value, RomeTimeZone);
            return DateOnly.FromDateTime(lastLocal).AddDays(1);
        }

        return DateOnly.FromDateTime(DateTime.Today);
    }

    private static FilmDbContext CreateDbContext()
    {
        var dbHost = Environment.GetEnvironmentVariable("DB_HOST") ?? "localhost";
        var dbPort = Environment.GetEnvironmentVariable("DB_PORT") ?? "3306";
        var dbName = Environment.GetEnvironmentVariable("DB_NAME") ?? "film-api-db";
        var dbUser = Environment.GetEnvironmentVariable("DB_USER") ?? "root";
        var dbPassword = Environment.GetEnvironmentVariable("DB_PASSWORD") ?? "root";
        var dbUseAutoDetect = (Environment.GetEnvironmentVariable("DB_USE_AUTODETECT") ?? "true")
            .Equals("true", StringComparison.OrdinalIgnoreCase);
        var dbServerVersion = Environment.GetEnvironmentVariable("DB_SERVER_VERSION") ?? "10.11.0-mariadb";

        var connectionString = $"Server={dbHost};Port={dbPort};Database={dbName};User Id={dbUser};Password={dbPassword};";
        var options = new DbContextOptionsBuilder<FilmDbContext>()
            .UseMySql(connectionString, dbUseAutoDetect
                ? ServerVersion.AutoDetect(connectionString)
                : ServerVersion.Parse(dbServerVersion))
            .EnableDetailedErrors()
            .Options;

        return new FilmDbContext(options);
    }

    private static async Task<FilmDbContext> CreateDbContextWithRetryAsync(CancellationToken cancellationToken)
    {
        var maxRetries = ParsePositiveInt(Environment.GetEnvironmentVariable("DB_STARTUP_MAX_RETRIES"), 10);
        var retryDelay = TimeSpan.FromSeconds(ParsePositiveInt(Environment.GetEnvironmentVariable("DB_STARTUP_RETRY_DELAY_SECONDS"), 3));

        for (var attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                var dbContext = CreateDbContext();
                await dbContext.Database.MigrateAsync(cancellationToken);
                return dbContext;
            }
            catch (Exception ex) when (attempt < maxRetries)
            {
                Console.WriteLine($"Connessione DB non ancora pronta (tentativo {attempt}/{maxRetries}): {ex.Message}");
                await Task.Delay(retryDelay, cancellationToken);
            }
        }

        var finalContext = CreateDbContext();
        await finalContext.Database.MigrateAsync(cancellationToken);
        return finalContext;
    }

    private static async Task<Dictionary<string, Categoria>> EnsureCategoriesAsync(FilmDbContext dbContext, CancellationToken cancellationToken)
    {
        var existing = await dbContext.Categorie.ToListAsync(cancellationToken);
        foreach (var nome in SeedCatalog.CategoriaNames)
        {
            if (existing.Any(c => string.Equals(c.Nome, nome, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var categoria = new Categoria { Nome = nome };
            dbContext.Categorie.Add(categoria);
            existing.Add(categoria);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return existing.ToDictionary(c => c.Nome, StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<List<SeedMovieDefinition>> LoadMovieDefinitionsAsync(
        SeedSourceMode sourceMode,
        TmdbClient? tmdb,
        CancellationToken cancellationToken)
    {
        return sourceMode switch
        {
            SeedSourceMode.Snapshot => await LoadSnapshotMovieDefinitionsAsync(cancellationToken),
            SeedSourceMode.Live => await LoadLiveMovieDefinitionsAsync(
                tmdb ?? throw new InvalidOperationException("TmdbClient non inizializzato per la modalità live."),
                cancellationToken),
            _ => throw new InvalidOperationException($"Modalità seed non supportata: {sourceMode}.")
        };
    }

    private static async Task<List<SeedMovieDefinition>> LoadLiveMovieDefinitionsAsync(
        TmdbClient tmdb,
        CancellationToken cancellationToken)
    {
        var movieDetails = await LoadMovieDetailsAsync(tmdb, cancellationToken);

        return movieDetails
            .Select(details =>
            {
                var directorCredit = GetDirectorCredit(details);
                return new SeedMovieDefinition(
                    details,
                    ResolveCategoryNames(details),
                    directorCredit.Name,
                    null);
            })
            .ToList();
    }

    private static async Task<List<SeedMovieDefinition>> LoadSnapshotMovieDefinitionsAsync(CancellationToken cancellationToken)
    {
        var snapshotPath = ResolveSnapshotPath();
        if (!File.Exists(snapshotPath))
        {
            throw new InvalidOperationException(
                $"File snapshot non trovato: {snapshotPath}. Imposta SEED_SNAPSHOT_FILE oppure includi data/catalog-snapshot.json nel publish.");
        }

        await using var stream = File.OpenRead(snapshotPath);
        var snapshot = await JsonSerializer.DeserializeAsync<CatalogSnapshot>(
            stream,
            new JsonSerializerOptions(JsonSerializerDefaults.Web),
            cancellationToken: cancellationToken);

        if (snapshot?.Movies is null || snapshot.Movies.Count == 0)
        {
            throw new InvalidOperationException($"Il file snapshot {snapshotPath} non contiene film utilizzabili.");
        }

        return snapshot.Movies
            .Select(BuildSnapshotMovieDefinition)
            .ToList();
    }

    private static async Task RefreshSnapshotAssetsAsync(TmdbClient tmdb, CancellationToken cancellationToken)
    {
        var repositoryRoot = ResolveRepositoryRoot();
        var snapshotOutputPath = Path.Combine(repositoryRoot, "backend", "scripts", "FilmApiSeeder", "data", "catalog-snapshot.json");
        var posterOutputDirectory = Path.Combine(repositoryRoot, "backend", "FilmAPI", "wwwroot", "media", "posters", "snapshot");
        var tempSnapshotPath = Path.Combine(Path.GetTempPath(), $"cinebase-catalog-snapshot-{Guid.NewGuid():N}.json");
        var tempPosterDirectory = Path.Combine(Path.GetTempPath(), $"cinebase-posters-snapshot-{Guid.NewGuid():N}");

        Directory.CreateDirectory(tempPosterDirectory);

        try
        {
            using var assetClient = new HttpClient();
            var snapshotMovies = await BuildOfflineSnapshotMoviesAsync(tmdb, assetClient, tempPosterDirectory, cancellationToken);
            var snapshot = new CatalogSnapshot { Movies = snapshotMovies };
            var snapshotJson = JsonSerializer.Serialize(
                snapshot,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
                {
                    WriteIndented = true
                });

            await File.WriteAllTextAsync(tempSnapshotPath, snapshotJson + Environment.NewLine, cancellationToken);

            if (Directory.Exists(posterOutputDirectory))
            {
                Directory.Delete(posterOutputDirectory, recursive: true);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(posterOutputDirectory)!);
            Directory.Move(tempPosterDirectory, posterOutputDirectory);
            File.Copy(tempSnapshotPath, snapshotOutputPath, overwrite: true);

            Console.WriteLine($"Snapshot offline aggiornato: {Path.GetRelativePath(repositoryRoot, snapshotOutputPath)}");
            Console.WriteLine($"Poster offline aggiornati: {Path.GetRelativePath(repositoryRoot, posterOutputDirectory)}");
            Console.WriteLine($"Film snapshot generati: {snapshotMovies.Count}");
        }
        finally
        {
            if (Directory.Exists(tempPosterDirectory))
            {
                Directory.Delete(tempPosterDirectory, recursive: true);
            }

            if (File.Exists(tempSnapshotPath))
            {
                File.Delete(tempSnapshotPath);
            }
        }
    }

    private static async Task<List<CatalogSnapshotMovie>> BuildOfflineSnapshotMoviesAsync(
        TmdbClient tmdb,
        HttpClient assetClient,
        string posterOutputDirectory,
        CancellationToken cancellationToken)
    {
        var snapshotTargets = SeedCatalog.MovieTargets.ToList();
        var snapshotMovies = new List<CatalogSnapshotMovie>(snapshotTargets.Count);

        for (var index = 0; index < snapshotTargets.Count; index++)
        {
            var target = snapshotTargets[index];
            var details = await tmdb.SearchMovieWithDetailsAsync(target, cancellationToken);
                    if (details is null || !IsUsableMovie(details))
                    {
                        continue;
                    }

            var directorCredit = GetDirectorCredit(details);
            var director = await tmdb.GetPersonDetailsAsync(directorCredit.Id, cancellationToken);
            var posterPath = await DownloadPosterAsync(assetClient, details, posterOutputDirectory, cancellationToken);
            if (string.IsNullOrWhiteSpace(posterPath))
            {
                throw new InvalidOperationException($"Il film snapshot '{target.Title}' non ha un poster scaricabile da TMDB.");
            }

            if (string.IsNullOrWhiteSpace(details.TrailerUrl))
            {
                throw new InvalidOperationException($"Il film snapshot '{target.Title}' non ha un trailer TMDB utilizzabile.");
            }

            snapshotMovies.Add(new CatalogSnapshotMovie
            {
                TmdbId = details.Id,
                Title = details.Title.Trim(),
                OriginalTitle = string.IsNullOrWhiteSpace(details.OriginalTitle)
                    ? details.Title.Trim()
                    : details.OriginalTitle.Trim(),
                ReleaseDate = (details.ReleaseDate ?? throw new InvalidOperationException($"Il film snapshot '{details.Title}' non ha una data di rilascio.")).ToString("yyyy-MM-dd"),
                Runtime = details.Runtime!.Value,
                Categories = ResolveCategoryNames(details),
                DirectorName = directorCredit.Name.Trim(),
                DirectorTmdbId = directorCredit.Id,
                DirectorNationality = Truncate(ResolveNationality(director?.PlaceOfBirth), 100),
                Cast = details.Credits?.Cast?
                    .OrderBy(member => member.Order)
                    .Take(8)
                    .Select(member => member.Name.Trim())
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .ToList()
                    ?? [],
                Overview = Truncate(details.Overview, 2000),
                PosterFullUrl = posterPath,
                TrailerUrl = details.TrailerUrl
            });

            Console.WriteLine($"[{index + 1}/{snapshotTargets.Count}] {target.Title} -> {posterPath}");
        }

        return snapshotMovies;
    }

    private static SeedMovieDefinition BuildSnapshotMovieDefinition(CatalogSnapshotMovie movie)
    {
        if (movie.TmdbId <= 0)
        {
            throw new InvalidOperationException("Il catalogo snapshot contiene un film con tmdbId non valido.");
        }

        if (string.IsNullOrWhiteSpace(movie.Title))
        {
            throw new InvalidOperationException("Il catalogo snapshot contiene un film senza titolo.");
        }

        if (movie.Runtime <= 0)
        {
            throw new InvalidOperationException($"Il film snapshot '{movie.Title}' ha una durata non valida.");
        }

        if (string.IsNullOrWhiteSpace(movie.ReleaseDate) || !DateOnly.TryParse(movie.ReleaseDate, out _))
        {
            throw new InvalidOperationException($"Il film snapshot '{movie.Title}' ha una releaseDate non valida.");
        }

        var directorName = string.IsNullOrWhiteSpace(movie.DirectorName)
            ? "Regista Sconosciuto"
            : movie.DirectorName.Trim();

        var details = new TmdbMovieDetails
        {
            Id = movie.TmdbId,
            Title = movie.Title.Trim(),
            OriginalTitle = string.IsNullOrWhiteSpace(movie.OriginalTitle)
                ? movie.Title.Trim()
                : movie.OriginalTitle.Trim(),
            Overview = Truncate(movie.Overview, 2000),
            Runtime = movie.Runtime,
            ReleaseDateRaw = movie.ReleaseDate,
            Credits = new TmdbCredits
            {
                Cast = (movie.Cast ?? [])
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Take(8)
                    .Select((name, order) => new TmdbCastMember
                    {
                        Name = name.Trim(),
                        Order = order
                    })
                    .ToList(),
                Crew =
                [
                    new TmdbCrewMember
                    {
                        Id = movie.DirectorTmdbId ?? movie.TmdbId,
                        Name = directorName,
                        Job = "Director",
                        Department = "Directing"
                    }
                ]
            }
        };

        details.PosterFullUrl = string.IsNullOrWhiteSpace(movie.PosterFullUrl)
            ? null
            : movie.PosterFullUrl.Trim();
        details.TrailerUrl = string.IsNullOrWhiteSpace(movie.TrailerUrl)
            ? null
            : movie.TrailerUrl.Trim();

        var categoryNames = (movie.Categories ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (categoryNames.Count == 0)
        {
            categoryNames.Add("Drammatico");
        }

        return new SeedMovieDefinition(
            details,
            categoryNames,
            directorName,
            string.IsNullOrWhiteSpace(movie.DirectorNationality) ? null : movie.DirectorNationality.Trim());
    }

    private static async Task<string?> DownloadPosterAsync(
        HttpClient assetClient,
        TmdbMovieDetails details,
        string posterOutputDirectory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(details.PosterFullUrl))
        {
            return null;
        }

        Directory.CreateDirectory(posterOutputDirectory);

        using var response = await assetClient.GetAsync(details.PosterFullUrl, cancellationToken);
        response.EnsureSuccessStatusCode();

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (!string.IsNullOrWhiteSpace(mediaType) && !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"TMDB ha restituito un contenuto non immagine per il poster di '{details.Title}'.");
        }

        var extension = ResolvePosterExtension(details);
        var slug = BuildAsciiSlug(details.Title);
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = "film";
        }

        if (slug.Length > 48)
        {
            slug = slug[..48];
        }

        var fileName = $"{details.Id}-{slug}{extension}";
        var outputPath = Path.Combine(posterOutputDirectory, fileName);

        await using var output = File.Create(outputPath);
        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        await content.CopyToAsync(output, cancellationToken);

        return $"/media/posters/snapshot/{fileName}";
    }

    private static string ResolvePosterExtension(TmdbMovieDetails details)
    {
        var sourcePath = !string.IsNullOrWhiteSpace(details.PosterPath)
            ? details.PosterPath
            : details.BackdropPath;
        var extension = Path.GetExtension(sourcePath);

        return string.IsNullOrWhiteSpace(extension)
            ? ".jpg"
            : extension.ToLowerInvariant() switch
            {
                ".jpeg" => ".jpg",
                ".jpg" => ".jpg",
                ".png" => ".png",
                ".webp" => ".webp",
                _ => ".jpg"
            };
    }

    private static string BuildAsciiSlug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (character <= 127 && char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }

    private static string ResolveSnapshotPath()
    {
        var candidates = new[]
        {
            Environment.GetEnvironmentVariable("SEED_SNAPSHOT_FILE"),
            Path.Combine(AppContext.BaseDirectory, "data", "catalog-snapshot.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "catalog-snapshot.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "backend", "scripts", "FilmApiSeeder", "data", "catalog-snapshot.json")
        }
        .Where(path => !string.IsNullOrWhiteSpace(path))
        .Select(path => Path.GetFullPath(path!))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

        return candidates.FirstOrDefault(File.Exists) ?? candidates.First();
    }

    private static string ResolveRepositoryRoot()
    {
        foreach (var startPath in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(Path.GetFullPath(startPath));
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "CineBase.slnx"))
                    && Directory.Exists(Path.Combine(directory.FullName, "backend", "FilmAPI"))
                    && Directory.Exists(Path.Combine(directory.FullName, "backend", "scripts", "FilmApiSeeder")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        throw new InvalidOperationException("Impossibile individuare la root del repository richiesta da --refresh-snapshot.");
    }

    private static async Task<List<TmdbMovieDetails>> LoadMovieDetailsAsync(TmdbClient tmdb, CancellationToken cancellationToken)
    {
        var movies = new List<TmdbMovieDetails>();
        var seenIds = new HashSet<int>();

        foreach (var target in SeedCatalog.MovieTargets)
        {
            var details = await tmdb.SearchMovieWithDetailsAsync(target, cancellationToken);
            if (details is null || !seenIds.Add(details.Id))
            {
                continue;
            }

            if (!IsUsableMovie(details))
            {
                continue;
            }

            movies.Add(details);
        }

        if (movies.Count >= MinimumMovies)
        {
            return movies;
        }

        foreach (var genreId in SeedCatalog.FallbackDiscoverGenres)
        {
            for (var page = 1; page <= 3 && movies.Count < MinimumMovies; page++)
            {
                var movieIds = await tmdb.DiscoverMovieIdsByGenreAsync(genreId, page, cancellationToken);
                foreach (var movieId in movieIds)
                {
                    if (!seenIds.Add(movieId))
                    {
                        continue;
                    }

                    var details = await tmdb.GetMovieDetailsAsync(movieId, cancellationToken);
                    if (details is null || !IsUsableMovie(details))
                    {
                        continue;
                    }

                    movies.Add(details);
                    if (movies.Count >= MinimumMovies)
                    {
                        return movies;
                    }
                }
            }
        }

        return movies;
    }

    private static bool IsUsableMovie(TmdbMovieDetails details)
    {
        if (string.IsNullOrWhiteSpace(details.Title) || details.Runtime is null || details.Runtime <= 0)
        {
            return false;
        }

        if (details.ReleaseDate is null)
        {
            return false;
        }

        return details.Credits?.Crew?.Any(c =>
            string.Equals(c.Job, "Director", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Department, "Directing", StringComparison.OrdinalIgnoreCase)) == true;
    }

    private static bool IsLatinTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        foreach (var c in title)
        {
            if (c > '\u00FF')
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<List<SeededFilm>> UpsertFilmsAsync(
        FilmDbContext dbContext,
        TmdbClient? tmdb,
        IReadOnlyList<SeedMovieDefinition> movieDefinitions,
        IReadOnlyDictionary<string, Categoria> categorieByName,
        bool isAppendMode,
        CancellationToken cancellationToken)
    {
        var registi = await dbContext.Registi.ToListAsync(cancellationToken);
        var films = await dbContext.Films
            .Include(f => f.FilmCategorie)
            .ToListAsync(cancellationToken);

        var seededFilms = new List<SeededFilm>();

        foreach (var movieDefinition in movieDefinitions)
        {
            var details = movieDefinition.Details;
            var directorCredit = GetDirectorCredit(details);

            var director = await GetOrCreateDirectorAsync(
                dbContext,
                tmdb,
                registi,
                directorCredit,
                movieDefinition.DirectorName,
                movieDefinition.DirectorNationality,
                cancellationToken);
            Film film;
            if (FindExistingFilm(films, details) is { } existing)
            {
                film = existing;
            }
            else
            {
                film = new Film();
                dbContext.Films.Add(film);
                films.Add(film);
            }

            var isNewFilm = film.Id == 0;

            var releaseDate = details.ReleaseDate ?? throw new InvalidOperationException($"Il film '{details.Title}' non ha una data di rilascio valida.");
            film.Titolo = details.Title.Trim();
            film.RegistaId = director.Id;
            film.DataProduzione = DateTime.SpecifyKind(releaseDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            film.DataRilascio = releaseDate;
            film.Durata = details.Runtime!.Value;
            film.DescrizioneLunga = Truncate(details.Overview, 2000);
            film.CastText = BuildCastText(details.Credits?.Cast ?? []);
            film.CopertinaPath = details.PosterFullUrl;
            film.FilmatoPath = details.TrailerUrl;
            film.TmdbId = details.Id;
            if (isNewFilm || !isAppendMode)
            {
                film.Stato = FilmStatus.InCartellone;
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            var categoriaNames = movieDefinition.CategoryNames.ToList();

            if (categoriaNames.Count == 0)
            {
                categoriaNames.Add("Drammatico");
            }

            var existingCategoriaIds = film.FilmCategorie.Select(fc => fc.CategoriaId).ToHashSet();
            foreach (var categoriaName in categoriaNames)
            {
                var categoria = categorieByName[categoriaName!];
                if (existingCategoriaIds.Add(categoria.Id))
                {
                    film.FilmCategorie.Add(new FilmCategoria
                    {
                        FilmId = film.Id,
                        CategoriaId = categoria.Id
                    });
                }
            }

            seededFilms.Add(new SeededFilm(film, categoriaNames!));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return seededFilms;
    }

    private static List<string> ResolveCategoryNames(TmdbMovieDetails details)
    {
        var categoryNames = details.Genres
            .Select(g => SeedCatalog.TmdbGenreToCategoria.TryGetValue(g.Id, out var categoriaName) ? categoriaName : null)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (categoryNames.Count == 0)
        {
            categoryNames.Add("Drammatico");
        }

        return categoryNames;
    }

    private static async Task<List<SeededFilm>> PrepareComingSoonFilmsAsync(
        FilmDbContext dbContext,
        List<SeededFilm> seededFilms,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (seededFilms.Count == 0)
        {
            return seededFilms;
        }
        var filmIds = seededFilms.Select(f => f.Film.Id).ToList();
        var protectedFilmIds = await dbContext.Shows
            .Where(s => filmIds.Contains(s.FilmId) && s.State != ShowState.Cancelled)
            .Where(s => dbContext.Biglietti.Any(b => b.ShowId == s.Id)
                || dbContext.Ordini.Any(o => o.ShowId == s.Id)
                || dbContext.ShowPostiStato.Any(sp => sp.ShowId == s.Id)
                || dbContext.ShowCancellations.Any(sc => sc.ShowId == s.Id))
            .Select(s => s.FilmId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);

        var filmsWithActiveShows = await dbContext.Shows
            .Where(s => filmIds.Contains(s.FilmId) && s.State != ShowState.Cancelled)
            .Select(s => s.FilmId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);

        var eligibleComingSoonFilms = seededFilms
            .Where(f => !protectedFilmIds.Contains(f.Film.Id))
            .Where(f => !filmsWithActiveShows.Contains(f.Film.Id))
            .Where(f => f.Film.DataRilascio.HasValue)
            .OrderByDescending(f => f.Film.DataRilascio)
            .ThenBy(f => f.Film.Titolo)
            .ToList();

        var comingSoonIds = eligibleComingSoonFilms
            .Take(Math.Min(ComingSoonMovies, eligibleComingSoonFilms.Count))
            .Select(f => f.Film.Id)
            .ToHashSet();

        if (comingSoonIds.Count > 0)
        {
            var activeShowsToRemove = await dbContext.Shows
                .Where(s => comingSoonIds.Contains(s.FilmId) && s.State != ShowState.Cancelled)
                .ToListAsync(cancellationToken);

            if (activeShowsToRemove.Count > 0)
            {
                dbContext.Shows.RemoveRange(activeShowsToRemove);
            }
        }

        var releaseOffset = 2;
        var preparedFilms = new List<SeededFilm>(seededFilms.Count);

        foreach (var seededFilm in seededFilms)
        {
            var isComingSoonOnly = comingSoonIds.Contains(seededFilm.Film.Id);
            if (isComingSoonOnly)
            {
                seededFilm.Film.DataRilascio = today.AddDays(releaseOffset);
                seededFilm.Film.Stato = FilmStatus.InArrivo;
                releaseOffset = Math.Min(releaseOffset + 1, 14);
            }

            preparedFilms.Add(seededFilm with { IsComingSoonOnly = isComingSoonOnly });
        }

        return preparedFilms;
    }

    private static async Task<List<SeededFilm>> GraduateInArrivoFilmsAsync(
        FilmDbContext dbContext,
        List<SeededFilm> seededFilms,
        DateOnly startDate,
        CancellationToken cancellationToken)
    {
        var graduatingFilms = await dbContext.Films
            .Where(f => f.Stato == FilmStatus.InArrivo && f.DataRilascio.HasValue && f.DataRilascio.Value <= startDate)
            .ToListAsync(cancellationToken);

        if (graduatingFilms.Count == 0)
        {
            return seededFilms;
        }

        var graduatingIds = graduatingFilms.Select(f => f.Id).ToHashSet();
        var graduated = new List<SeededFilm>(seededFilms.Count);

        foreach (var film in graduatingFilms)
        {
            film.Stato = FilmStatus.InCartellone;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var seededFilm in seededFilms)
        {
            if (graduatingIds.Contains(seededFilm.Film.Id))
            {
                graduated.Add(seededFilm with { IsComingSoonOnly = false });
            }
            else
            {
                graduated.Add(seededFilm);
            }
        }

        foreach (var id in graduatingIds)
        {
            if (!seededFilms.Any(f => f.Film.Id == id))
            {
                var film = graduatingFilms.First(f => f.Id == id);
                var categories = film.FilmCategorie
                    .Select(fc => fc.Categoria?.Nome ?? string.Empty)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .ToList();
                graduated.Add(new SeededFilm(film, categories, IsComingSoonOnly: false));
            }
        }

        Console.WriteLine($"  {graduatingFilms.Count} film InArrivo promossi a InCartellone.");

        return graduated;
    }

    private static async Task EnrichInArrivoIfNeededAsync(
        FilmDbContext dbContext,
        List<SeededFilm> seededFilms,
        DateOnly today,
        string? tmdbBearerToken,
        CancellationToken cancellationToken)
    {
        var currentInArrivo = seededFilms.Count(f => f.IsComingSoonOnly);
        if (currentInArrivo >= ComingSoonMovies)
        {
            return;
        }

        var needed = ComingSoonMovies - currentInArrivo;

        if (string.IsNullOrWhiteSpace(tmdbBearerToken))
        {
            Console.WriteLine($"  Attenzione: solo {currentInArrivo}/{ComingSoonMovies} film InArrivo. La riserva offline è esaurita.");
            Console.WriteLine("  Per arricchire il catalogo, esegui con TMDB_BEARER_TOKEN per recuperare nuovi film da TMDB.");
            return;
        }

        Console.WriteLine($"  Riserva offline esaurita ({currentInArrivo}/{ComingSoonMovies}). Recupero {needed} nuovi film da TMDB...");

        using var httpClient = new HttpClient();
        var tmdb = new TmdbClient(httpClient, tmdbBearerToken);

        var existingTmdbIds = await dbContext.Films
            .Where(f => f.TmdbId > 0)
            .Select(f => f.TmdbId)
            .ToListAsync(cancellationToken);

        var existingIds = existingTmdbIds.ToHashSet();
        var newMovies = new List<TmdbMovieDetails>();

        foreach (var genreId in SeedCatalog.FallbackDiscoverGenres)
        {
            if (newMovies.Count >= needed)
            {
                break;
            }

            for (var page = 1; page <= 5 && newMovies.Count < needed; page++)
            {
                var movieIds = await tmdb.DiscoverMovieIdsByGenreAsync(genreId, page, cancellationToken);
                foreach (var movieId in movieIds)
                {
                    if (!existingIds.Add(movieId))
                    {
                        continue;
                    }

                    var details = await tmdb.GetMovieDetailsAsync(movieId, cancellationToken);
                    if (details is null || !IsUsableMovie(details))
                    {
                        continue;
                    }

                    if (!IsLatinTitle(details.Title))
                    {
                        continue;
                    }

                    newMovies.Add(details);
                    if (newMovies.Count >= needed)
                    {
                        break;
                    }
                }
            }
        }

        if (newMovies.Count == 0)
        {
            Console.WriteLine($"  TMDB non ha restituito nuovi film utilizzabili. Film InArrivo: {currentInArrivo}/{ComingSoonMovies}.");
            return;
        }

        var registi = await dbContext.Registi.ToListAsync(cancellationToken);
        var films = await dbContext.Films
            .Include(f => f.FilmCategorie)
            .ToListAsync(cancellationToken);

        var categorieByName = await dbContext.Categorie
            .ToDictionaryAsync(c => c.Nome, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var releaseOffset = 2 + currentInArrivo;

        foreach (var details in newMovies)
        {
            var directorCredit = GetDirectorCredit(details);
            var director = await GetOrCreateDirectorAsync(
                dbContext, tmdb, registi, directorCredit,
                directorCredit.Name, null, cancellationToken);

            var film = new Film();
            dbContext.Films.Add(film);
            films.Add(film);

            var releaseDate = details.ReleaseDate ?? throw new InvalidOperationException($"Il film TMDB '{details.Title}' non ha una data di rilascio valida.");
            film.Titolo = details.Title.Trim();
            film.RegistaId = director.Id;
            film.DataProduzione = DateTime.SpecifyKind(releaseDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            film.DataRilascio = today.AddDays(releaseOffset);
            film.Durata = details.Runtime!.Value;
            film.DescrizioneLunga = Truncate(details.Overview, 2000);
            film.CastText = BuildCastText(details.Credits?.Cast ?? []);
            film.CopertinaPath = details.PosterFullUrl;
            film.FilmatoPath = details.TrailerUrl;
            film.TmdbId = details.Id;
            film.Stato = FilmStatus.InArrivo;

            var categoryNames = ResolveCategoryNames(details);
            if (categoryNames.Count == 0)
            {
                categoryNames.Add("Drammatico");
            }

            foreach (var catName in categoryNames)
            {
                if (categorieByName.TryGetValue(catName, out var categoria))
                {
                    film.FilmCategorie.Add(new FilmCategoria
                    {
                        FilmId = film.Id,
                        CategoriaId = categoria.Id
                    });
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            seededFilms.Add(new SeededFilm(film, categoryNames, IsComingSoonOnly: true));

            Console.WriteLine($"  + {film.Titolo} (TMDB {film.TmdbId}) aggiunto come InArrivo.");
            releaseOffset = Math.Min(releaseOffset + 1, 14);
        }

        Console.WriteLine($"  TMDB: {newMovies.Count} nuovi film aggiunti. Film InArrivo: {currentInArrivo + newMovies.Count}/{ComingSoonMovies}.");
    }

    private static async Task<Regista> GetOrCreateDirectorAsync(
        FilmDbContext dbContext,
        TmdbClient? tmdb,
        List<Regista> registi,
        TmdbCrewMember directorCredit,
        string directorName,
        string? directorNationality,
        CancellationToken cancellationToken)
    {
        var effectiveDirectorName = string.IsNullOrWhiteSpace(directorName)
            ? directorCredit.Name
            : directorName.Trim();

        var normalizedName = NormalizeKey(effectiveDirectorName);
        var existing = registi.FirstOrDefault(r => NormalizeKey($"{r.Nome} {r.Cognome}") == normalizedName);
        if (existing is not null)
        {
            return existing;
        }

        var person = tmdb is null || !string.IsNullOrWhiteSpace(directorNationality)
            ? null
            : await tmdb.GetPersonDetailsAsync(directorCredit.Id, cancellationToken);
        var (nome, cognome) = SplitName(person?.Name ?? effectiveDirectorName);
        var regista = new Regista
        {
            Nome = Truncate(nome, 100)!,
            Cognome = Truncate(cognome, 100)!,
            Nazionalita = Truncate(
                !string.IsNullOrWhiteSpace(directorNationality)
                    ? directorNationality.Trim()
                    : ResolveNationality(person?.PlaceOfBirth),
                100)!,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Registi.Add(regista);
        registi.Add(regista);
        await dbContext.SaveChangesAsync(cancellationToken);
        return regista;
    }

    private static TmdbCrewMember GetDirectorCredit(TmdbMovieDetails details)
    {
        if (details.Credits?.Crew is null || details.Credits.Crew.Count == 0)
        {
            throw new InvalidOperationException($"Il film '{details.Title}' non ha un regista valido nella sorgente seed.");
        }

        return details.Credits.Crew.FirstOrDefault(c =>
                   string.Equals(c.Job, "Director", StringComparison.OrdinalIgnoreCase))
               ?? details.Credits.Crew.FirstOrDefault(c =>
                   string.Equals(c.Department, "Directing", StringComparison.OrdinalIgnoreCase))
               ?? throw new InvalidOperationException($"Il film '{details.Title}' non ha un regista valido nella sorgente seed.");
    }

    private static Film? FindExistingFilm(List<Film> films, TmdbMovieDetails details)
    {
        var detailKeys = new[]
        {
            NormalizeKey(details.Title),
            NormalizeKey(details.OriginalTitle)
        };

        return films.FirstOrDefault(f => detailKeys.Contains(NormalizeKey(f.Titolo)));
    }

    private static string BuildCastText(IEnumerable<TmdbCastMember> cast)
    {
        return string.Join(", ", cast
            .OrderBy(c => c.Order)
            .Take(8)
            .Select(c => c.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name)));
    }

    private static async Task<Dictionary<string, List<Sala>>> UpsertCinemasAndSaleAsync(FilmDbContext dbContext, CancellationToken cancellationToken)
    {
        var cinemas = await dbContext.Cinemas
            .Include(c => c.Sale)
            .ThenInclude(s => s.Posti)
            .ToListAsync(cancellationToken);

        var result = new Dictionary<string, List<Sala>>(StringComparer.OrdinalIgnoreCase);

        foreach (var cinemaSeed in SeedCatalog.Cinemas)
        {
            var cinema = cinemas.FirstOrDefault(c => string.Equals(c.CodiceLocale, cinemaSeed.CodiceLocale, StringComparison.OrdinalIgnoreCase));
            if (cinema is null)
            {
                cinema = new Cinema();
                dbContext.Cinemas.Add(cinema);
                cinemas.Add(cinema);
            }

            cinema.CodiceLocale = cinemaSeed.CodiceLocale;
            cinema.Nome = cinemaSeed.Nome;
            cinema.Citta = cinemaSeed.Citta;
            cinema.Indirizzo = cinemaSeed.Indirizzo;
            cinema.Latitudine = cinemaSeed.Latitudine;
            cinema.Longitudine = cinemaSeed.Longitudine;
            cinema.Telefono = cinemaSeed.Telefono;

            await dbContext.SaveChangesAsync(cancellationToken);

            var sale = BuildSalaSeeds(cinemaSeed)
                .Select(seed => UpsertSala(cinema, seed))
                .ToList();

            await dbContext.SaveChangesAsync(cancellationToken);

            foreach (var sala in sale)
            {
                if (sala.Posti.Any())
                {
                    continue;
                }

                var posti = BuildSeatLayout(sala.TipoSala)
                    .Select(p => new SalaPosto
                    {
                        SalaId = sala.Id,
                        Settore = p.Settore,
                        Fila = p.Fila,
                        Numero = p.Numero,
                        PosX = p.PosX,
                        PosY = p.PosY,
                        SeatCategory = ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair(p.Settore, p.IsWheelchair),
                        IsWheelchair = p.IsWheelchair,
                        IsAttivo = true
                    })
                    .ToList();

                dbContext.SalaPosti.AddRange(posti);
                sala.Posti = posti;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            result[cinemaSeed.CodiceLocale] = sale;
        }

        return result;

        Sala UpsertSala(Cinema cinema, SalaSeed salaSeed)
        {
            var sala = cinema.Sale.FirstOrDefault(s => s.NumeroProgressivo == salaSeed.NumeroProgressivo);
            if (sala is null)
            {
                sala = new Sala
                {
                    CinemaId = cinema.Id
                };
                cinema.Sale.Add(sala);
            }

            sala.NumeroProgressivo = salaSeed.NumeroProgressivo;
            sala.Nome = salaSeed.Nome;
            sala.TipoSala = salaSeed.TipoSala;
            sala.Supplemento = salaSeed.Supplemento;
            sala.IsAttiva = true;
            return sala;
        }
    }

    private static async Task UpsertShowsAsync(
        FilmDbContext dbContext,
        IReadOnlyList<SeededFilm> seededFilms,
        IReadOnlyDictionary<string, List<Sala>> saleByCinemaCode,
        DateOnly startDate,
        int days,
        CancellationToken cancellationToken)
    {
        var scheduledFilms = seededFilms.ToList();
        if (scheduledFilms.Count == 0)
        {
            throw new InvalidOperationException("Impossibile generare la programmazione: nessun film disponibile per gli show.");
        }

        var cinemas = await dbContext.Cinemas.AsNoTracking().ToListAsync(cancellationToken);
        var existingShows = await dbContext.Shows.ToListAsync(cancellationToken);
        var touchedShows = new HashSet<Show>();
        var rawDefaultTicketPrice = Environment.GetEnvironmentVariable("DEFAULT_TICKET_PRICE");
        var defaultTicketPrice = !string.IsNullOrWhiteSpace(rawDefaultTicketPrice)
            && (decimal.TryParse(rawDefaultTicketPrice, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                || decimal.TryParse(rawDefaultTicketPrice, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.GetCultureInfo("it-IT"), out parsed)
                || decimal.TryParse(rawDefaultTicketPrice, out parsed))
            ? parsed
            : 8.50m;

        var rawPreshow = Environment.GetEnvironmentVariable("SHOW_PRESHOW_MINUTES");
        var showPreshowMinutes = int.TryParse(rawPreshow, out var preshowParsed) && preshowParsed >= 0 ? preshowParsed : 15;

        var rawInterval = Environment.GetEnvironmentVariable("SHOW_INTERVAL_MINUTES");
        var showIntervalMinutes = int.TryParse(rawInterval, out var intervalParsed) && intervalParsed >= 0 ? intervalParsed : 15;

        var rawTurnaround = Environment.GetEnvironmentVariable("SHOW_TURNAROUND_MINUTES");
        var showTurnaroundMinutes = int.TryParse(rawTurnaround, out var turnaroundParsed) && turnaroundParsed >= 0 ? turnaroundParsed : 30;

        for (var cinemaIndex = 0; cinemaIndex < SeedCatalog.Cinemas.Count; cinemaIndex++)
        {
            var cinemaSeed = SeedCatalog.Cinemas[cinemaIndex];
            var cinema = cinemas.First(c => string.Equals(c.CodiceLocale, cinemaSeed.CodiceLocale, StringComparison.OrdinalIgnoreCase));
            var sale = saleByCinemaCode[cinemaSeed.CodiceLocale];

            for (var dayOffset = 0; dayOffset < days; dayOffset++)
            {
                var date = startDate.AddDays(dayOffset);
                foreach (var sala in sale.Where(s => s.IsAttiva))
                {
                    var weekend = date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;
                    var openingTime = weekend ? new TimeOnly(9, 30) : new TimeOnly(10, 0);
                    var dayStart = date.ToDateTime(openingTime, DateTimeKind.Unspecified);
                    var dayEnd = date.ToDateTime(new TimeOnly(23, 59), DateTimeKind.Unspecified);
                    var currentSlot = dayStart;
                    var slotIndex = 0;
                    const int maxSlots = 20;

                    while (slotIndex < maxSlots)
                    {
                        var film = PickFilm(scheduledFilms, sala.TipoSala, cinemaIndex, dayOffset, slotIndex, date);
                        var grossDuration = film.Film.Durata + showPreshowMinutes + showIntervalMinutes;
                        var endTime = currentSlot.AddMinutes(grossDuration);

                        if (endTime > dayEnd)
                            break;

                        var startAtUtc = TimeZoneInfo.ConvertTimeToUtc(currentSlot, RomeTimeZone);

                        var existing = existingShows.FirstOrDefault(s =>
                            s.CinemaId == cinema.Id &&
                            s.SalaId == sala.Id &&
                            s.StartAtUtc == startAtUtc);

                        if (existing is null)
                        {
                            existing = new Show();
                            dbContext.Shows.Add(existing);
                            existingShows.Add(existing);
                        }

                        existing.CinemaId = cinema.Id;
                        existing.SalaId = sala.Id;
                        existing.FilmId = film.Film.Id;
                        existing.StartAtUtc = startAtUtc;
                        existing.DurataMinutiSnapshot = film.Film.Durata;
                        existing.PrezzoBase = defaultTicketPrice;
                        existing.SupplementoSala = sala.Supplemento;
                        existing.IsPublished = !film.IsComingSoonOnly;
                        existing.PublishAtUtc = film.IsComingSoonOnly && film.Film.DataRilascio.HasValue
                            ? DateTime.SpecifyKind(film.Film.DataRilascio.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc)
                            : null;
                        touchedShows.Add(existing);

                        currentSlot = endTime.AddMinutes(showTurnaroundMinutes);
                        slotIndex++;
                    }
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var touchedShowIds = touchedShows
            .Select(show => show.Id)
            .Where(id => id > 0)
            .ToHashSet();

        if (touchedShowIds.Count > 0)
        {
            var existingSeatPrices = await dbContext.ShowSeatPrices
                .Where(sp => touchedShowIds.Contains(sp.ShowId))
                .ToListAsync(cancellationToken);

            if (existingSeatPrices.Count > 0)
            {
                dbContext.ShowSeatPrices.RemoveRange(existingSeatPrices);
            }

            var showsToRefresh = await dbContext.Shows
                .Where(s => touchedShowIds.Contains(s.Id))
                .ToListAsync(cancellationToken);

            foreach (var show in showsToRefresh)
            {
                var seatPrices = ShowSeatPricingPolicy.BuildDefaults(show.Id, show.PrezzoBase);
                dbContext.ShowSeatPrices.AddRange(seatPrices);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task ResetShowsAsync(FilmDbContext dbContext, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var manualReviews = await dbContext.ManualRefundReviews.ToListAsync(cancellationToken);
        if (manualReviews.Count > 0)
        {
            dbContext.ManualRefundReviews.RemoveRange(manualReviews);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var biglietti = await dbContext.Biglietti.ToListAsync(cancellationToken);
        if (biglietti.Count > 0)
        {
            dbContext.Biglietti.RemoveRange(biglietti);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var seatStates = await dbContext.ShowPostiStato.ToListAsync(cancellationToken);
        if (seatStates.Count > 0)
        {
            dbContext.ShowPostiStato.RemoveRange(seatStates);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var refunds = await dbContext.OrdineRefunds.ToListAsync(cancellationToken);
        if (refunds.Count > 0)
        {
            dbContext.OrdineRefunds.RemoveRange(refunds);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var showCancellations = await dbContext.ShowCancellations.ToListAsync(cancellationToken);
        if (showCancellations.Count > 0)
        {
            dbContext.ShowCancellations.RemoveRange(showCancellations);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var movimenti = await dbContext.MovimentiCredito.ToListAsync(cancellationToken);
        if (movimenti.Count > 0)
        {
            dbContext.MovimentiCredito.RemoveRange(movimenti);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var ordini = await dbContext.Ordini.ToListAsync(cancellationToken);
        if (ordini.Count > 0)
        {
            dbContext.Ordini.RemoveRange(ordini);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var shows = await dbContext.Shows.ToListAsync(cancellationToken);
        if (shows.Count > 0)
        {
            dbContext.Shows.RemoveRange(shows);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ResetAllAsync(FilmDbContext dbContext, CancellationToken cancellationToken)
    {
        await ResetShowsAsync(dbContext, cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var userCinemaAssignments = await dbContext.UserCinemaAssignments.ToListAsync(cancellationToken);
        if (userCinemaAssignments.Count > 0)
        {
            dbContext.UserCinemaAssignments.RemoveRange(userCinemaAssignments);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var salaPosti = await dbContext.SalaPosti.ToListAsync(cancellationToken);
        if (salaPosti.Count > 0)
        {
            dbContext.SalaPosti.RemoveRange(salaPosti);
        }

        var sale = await dbContext.Sale.ToListAsync(cancellationToken);
        if (sale.Count > 0)
        {
            dbContext.Sale.RemoveRange(sale);
        }

        var filmCategorie = await dbContext.FilmCategorie.ToListAsync(cancellationToken);
        if (filmCategorie.Count > 0)
        {
            dbContext.FilmCategorie.RemoveRange(filmCategorie);
        }

        var films = await dbContext.Films.ToListAsync(cancellationToken);
        if (films.Count > 0)
        {
            dbContext.Films.RemoveRange(films);
        }

        var registi = await dbContext.Registi.ToListAsync(cancellationToken);
        if (registi.Count > 0)
        {
            dbContext.Registi.RemoveRange(registi);
        }

        var usersWithCinemaPreferito = await dbContext.Users
            .Where(u => u.CinemaPreferitoId != null)
            .ToListAsync(cancellationToken);
        foreach (var user in usersWithCinemaPreferito)
        {
            user.CinemaPreferitoId = null;
        }

        var cinemas = await dbContext.Cinemas.ToListAsync(cancellationToken);
        if (cinemas.Count > 0)
        {
            dbContext.Cinemas.RemoveRange(cinemas);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static SeededFilm PickFilm(IReadOnlyList<SeededFilm> seededFilms, TipoSala tipoSala, int cinemaIndex, int dayOffset, int slotIndex, DateOnly scheduleDate)
    {
        var eligibleFilms = seededFilms
            .Where(f => !f.Film.DataRilascio.HasValue || f.Film.DataRilascio.Value <= scheduleDate)
            .ToList();

        if (eligibleFilms.Count == 0)
        {
            throw new InvalidOperationException($"Nessun film schedulabile disponibile per la data {scheduleDate:yyyy-MM-dd}.");
        }

        var preferredCategories = tipoSala switch
        {
            TipoSala.TreD => new[] { "Azione", "Fantascienza", "Avventura", "Fantasy", "Animazione" },
            TipoSala.XL or TipoSala.ISENSE => new[] { "Azione", "Fantascienza", "Avventura", "Fantasy", "Storico" },
            _ => new[] { "Drammatico", "Commedia", "Thriller", "Romantico", "Documentario", "Storico", "Azione" }
        };

        var pool = eligibleFilms
            .Where(f => f.Categorie.Any(c => preferredCategories.Contains(c, StringComparer.OrdinalIgnoreCase)))
            .OrderByDescending(f => f.Film.DataRilascio)
            .ThenBy(f => f.Film.Titolo)
            .ToList();

        if (pool.Count == 0)
        {
            pool = eligibleFilms
                .OrderByDescending(f => f.Film.DataRilascio)
                .ThenBy(f => f.Film.Titolo)
                .ToList();
        }

        var index = Math.Abs((cinemaIndex * 97) + (dayOffset * 29) + (slotIndex * 11) + ((int)tipoSala * 17)) % pool.Count;
        return pool[index];
    }

    private static IReadOnlyList<SalaSeed> BuildSalaSeeds(CinemaSeed cinemaSeed)
    {
        var seeds = new List<SalaSeed>
        {
            new(1, TipoSala.DueD, "Sala 1", SeedCatalog.SupplementiBySala[TipoSala.DueD]),
            new(2, TipoSala.TreD, "Sala 2", SeedCatalog.SupplementiBySala[TipoSala.TreD]),
            new(3, TipoSala.DueD, "Sala 3", SeedCatalog.SupplementiBySala[TipoSala.DueD])
        };

        if (cinemaSeed.HasXl)
        {
            seeds.Add(new(seeds.Count + 1, TipoSala.XL, "Sala XL", SeedCatalog.SupplementiBySala[TipoSala.XL]));
        }

        if (cinemaSeed.HasIsense)
        {
            seeds.Add(new(seeds.Count + 1, TipoSala.ISENSE, "Sala ISENSE", SeedCatalog.SupplementiBySala[TipoSala.ISENSE]));
        }

        while (seeds.Count < cinemaSeed.NumeroSale)
        {
            var nextIndex = seeds.Count + 1;
            seeds.Add(new(nextIndex, nextIndex % 2 == 0 ? TipoSala.TreD : TipoSala.DueD, $"Sala {nextIndex}", nextIndex % 2 == 0 ? SeedCatalog.SupplementiBySala[TipoSala.TreD] : 0m));
        }

        return seeds.OrderBy(s => s.NumeroProgressivo).ToList();
    }

    private static List<SeatSeed> BuildSeatLayout(TipoSala tipoSala)
    {
        var layout = new List<SeatSeed>();
        var profile = tipoSala switch
        {
            TipoSala.ISENSE => new LayoutProfile(18, 5, 24, 5, 14),
            TipoSala.XL => new LayoutProfile(17, 5, 22, 5, 14),
            TipoSala.TreD => new LayoutProfile(15, 4, 20, 4, 12),
            _ => new LayoutProfile(14, 4, 18, 4, 10)
        };

        for (var fila = 1; fila <= profile.TotalRows; fila++)
        {
            if (fila <= 5)
            {
                AddSection("PLATEA-SX", fila, profile.SideSeats, 1, fila);
                AddSection("PLATEA-CENTRO", fila, profile.CenterSeats, 7, fila);
                AddSection("PLATEA-DX", fila, profile.SideSeats, 7 + profile.CenterSeats + 3, fila);
                continue;
            }

            if (fila <= profile.TotalRows - 2)
            {
                AddSection("GALLERIA-SX", fila, Math.Max(2, profile.SideSeats - 1), 3, fila + 1);
                AddSection("GALLERIA-CENTRO", fila, profile.CenterSeats - 2, 8, fila + 1);
                AddSection("GALLERIA-DX", fila, Math.Max(2, profile.SideSeats - 1), 9 + profile.CenterSeats, fila + 1);
                continue;
            }

            AddSection("VIP", fila, profile.VipSeats, 10, fila + 2);
        }

        var wheelchairRow = profile.TotalRows;
        layout.Add(new SeatSeed("ACCESS-SX", wheelchairRow, 1, 5, wheelchairRow + 3, true));
        layout.Add(new SeatSeed("ACCESS-DX", wheelchairRow, 1, 10 + profile.VipSeats + 2, wheelchairRow + 3, true));

        return layout;

        void AddSection(string settore, int fila, int seats, int startX, int posY)
        {
            for (var posto = 1; posto <= seats; posto++)
            {
                layout.Add(new SeatSeed(settore, fila, posto, startX + posto - 1, posY, false));
            }
        }
    }

    private static string ResolveNationality(string? placeOfBirth)
    {
        if (string.IsNullOrWhiteSpace(placeOfBirth))
        {
            return "Internazionale";
        }

        var country = placeOfBirth.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        if (string.IsNullOrWhiteSpace(country))
        {
            return "Internazionale";
        }

        return country.Trim() switch
        {
            "USA" or "United States" or "United States of America" => "Stati Uniti",
            "UK" or "United Kingdom" or "England" or "Scotland" or "Wales" => "Regno Unito",
            "South Korea" => "Corea del Sud",
            "New Zealand" => "Nuova Zelanda",
            "Japan" => "Giappone",
            "France" => "Francia",
            "Germany" => "Germania",
            "Italy" => "Italia",
            "Spain" => "Spagna",
            "Mexico" => "Messico",
            "Canada" => "Canada",
            "Australia" => "Australia",
            _ => country.Trim()
        };
    }

    private static (string Nome, string Cognome) SplitName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return ("Nome", "Sconosciuto");
        }

        if (parts.Length == 1)
        {
            return (parts[0], "Sconosciuto");
        }

        return (string.Join(' ', parts[..^1]), parts[^1]);
    }

    private static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return new string(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    private static TimeZoneInfo ResolveRomeTimeZone()
    {
        foreach (var id in new[] { "Europe/Rome", "W. Europe Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
        }

        return TimeZoneInfo.Local;
    }

    private static void LoadEnvFiles()
    {
        var envFiles = new[]
        {
            Environment.GetEnvironmentVariable("SEED_ENV_FILE"),
            Path.Combine(Directory.GetCurrentDirectory(), "backend", ".env"),
            Path.Combine(Directory.GetCurrentDirectory(), ".env"),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".env"),
            Path.Combine(AppContext.BaseDirectory, ".env")
        }
        .Where(path => !string.IsNullOrWhiteSpace(path))
        .Select(path => Path.GetFullPath(path!))
        .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var envFile in envFiles.Where(File.Exists))
        {
            foreach (var rawLine in File.ReadAllLines(envFile))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                {
                    continue;
                }

                var separatorIndex = line.IndexOf('=');
                if (separatorIndex <= 0)
                {
                    continue;
                }

                var key = line[..separatorIndex].Trim();
                var value = line[(separatorIndex + 1)..].Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(key) || Environment.GetEnvironmentVariable(key) is not null)
                {
                    continue;
                }

                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }

    private static SeedSourceMode ResolveSeedSourceMode()
    {
        var rawMode = Environment.GetEnvironmentVariable("SEED_SOURCE_MODE");
        if (string.IsNullOrWhiteSpace(rawMode))
        {
            return SeedSourceMode.Snapshot;
        }

        return rawMode.Trim().ToLowerInvariant() switch
        {
            "snapshot" => SeedSourceMode.Snapshot,
            "live" => SeedSourceMode.Live,
            _ => throw new InvalidOperationException(
                $"Valore non supportato per SEED_SOURCE_MODE: '{rawMode}'. Usa 'snapshot' oppure 'live'.")
        };
    }

    private static SeederOptions ParseOptions(string[] args)
    {
        var options = new SeederOptions();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i].Trim();
            switch (arg)
            {
                case "--reset-shows":
                    options.ResetShows = true;
                    break;
                case "--reset-all":
                    options.ResetAll = true;
                    break;
                case "--help":
                case "-h":
                case "/?":
                    options.ShowHelp = true;
                    break;
                case "--force":
                    options.Force = true;
                    break;
                case "--refresh-snapshot":
                    options.RefreshSnapshot = true;
                    break;
                case "--append-schedule":
                    options.AppendSchedule = true;
                    break;
                case "--start-date":
                    if (i + 1 >= args.Length || !DateOnly.TryParse(args[i + 1].Trim(), out var parsedDate))
                    {
                        throw new ArgumentException("--start-date richiede una data valida nel formato YYYY-MM-DD.");
                    }

                    options.StartDate = parsedDate;
                    i++;
                    break;
                case "--days":
                    if (i + 1 >= args.Length || !int.TryParse(args[i + 1].Trim(), out var parsedDays) || parsedDays <= 0)
                    {
                        throw new ArgumentException("--days richiede un numero intero positivo.");
                    }

                    options.Days = parsedDays;
                    i++;
                    break;
                case "--weeks":
                    if (i + 1 >= args.Length || !int.TryParse(args[i + 1].Trim(), out var parsedWeeks) || parsedWeeks <= 0)
                    {
                        throw new ArgumentException("--weeks richiede un numero intero positivo.");
                    }

                    options.Weeks = parsedWeeks;
                    i++;
                    break;
                default:
                    throw new ArgumentException($"Argomento non supportato: {arg}");
            }
        }

        if (options.ResetShows && options.ResetAll)
        {
            throw new ArgumentException("Usa solo una modalità di reset alla volta: --reset-shows oppure --reset-all.");
        }

        if (options.RefreshSnapshot && (options.ResetShows || options.ResetAll || options.AppendSchedule))
        {
            throw new ArgumentException("--refresh-snapshot non può essere combinato con --reset-shows, --reset-all o --append-schedule.");
        }

        if (options.AppendSchedule && (options.ResetShows || options.ResetAll))
        {
            throw new ArgumentException("--append-schedule non può essere combinato con --reset-shows o --reset-all.");
        }

        if (options.Days.HasValue && options.Weeks.HasValue)
        {
            throw new ArgumentException("Usa solo una modalità di durata alla volta: --days oppure --weeks.");
        }

        return options;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Uso: dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj [opzioni]");
        Console.WriteLine("Opzioni:");
        Console.WriteLine("  --reset-shows     Elimina programmazione e dati ticketing collegati, poi rigenera gli show.");
        Console.WriteLine("  --reset-all       Elimina anche film, registi, cinema, sale e posti seedati, poi rigenera tutto.");
        Console.WriteLine("  --append-schedule Aggiunge programmazione senza eliminare dati esistenti (non distruttivo).");
        Console.WriteLine("  --start-date DATE Data di partenza per la generazione show nel formato YYYY-MM-DD (default: oggi).");
        Console.WriteLine("  --days N          Numero di giorni di programmazione da generare (default: 28).");
        Console.WriteLine("  --weeks N         Numero di settimane di programmazione da generare (alternativa a --days).");
        Console.WriteLine("  --refresh-snapshot Rigenera catalog-snapshot.json e scarica i poster offline da TMDB.");
        Console.WriteLine("  --force           Conferma esplicita richiesta per usare le modalità di reset.");
        Console.WriteLine("  --help            Mostra questo help.");
        Console.WriteLine("Esempi:");
        Console.WriteLine("  Seed completo da una data specifica:");
        Console.WriteLine("    dotnet run -- --reset-all --force --start-date 2026-07-01 --days 14");
        Console.WriteLine("  Append non distruttivo (auto-detect ultima data):");
        Console.WriteLine("    dotnet run -- --append-schedule --weeks 4");
        Console.WriteLine("  Append non distruttivo da data specifica:");
        Console.WriteLine("    dotnet run -- --append-schedule --start-date 2026-08-01 --weeks 6");
        Console.WriteLine("Variabili ambiente:");
        Console.WriteLine("  SEED_SOURCE_MODE   snapshot (default) oppure live.");
        Console.WriteLine("  SEED_SNAPSHOT_FILE Percorso opzionale del catalogo snapshot JSON.");
        Console.WriteLine("  DB_STARTUP_MAX_RETRIES Tentativi massimi di connessione/migrazione DB (default 10).");
        Console.WriteLine("  DB_STARTUP_RETRY_DELAY_SECONDS Attesa tra i tentativi DB (default 3 secondi).");
    }

    private static int ParsePositiveInt(string? rawValue, int fallback)
    {
        return int.TryParse(rawValue, out var parsed) && parsed > 0
            ? parsed
            : fallback;
    }

    private sealed record SeedMovieDefinition(
        TmdbMovieDetails Details,
        IReadOnlyList<string> CategoryNames,
        string DirectorName,
        string? DirectorNationality);

    private sealed record SeededFilm(Film Film, IReadOnlyList<string> Categorie, bool IsComingSoonOnly = false);
    private sealed record SalaSeed(int NumeroProgressivo, TipoSala TipoSala, string Nome, decimal Supplemento);
    private sealed record SeatSeed(string Settore, int Fila, int Numero, int PosX, int PosY, bool IsWheelchair);
    private sealed record LayoutProfile(int TotalRows, int SideSeats, int CenterSeats, int SideRearSeats, int VipSeats);

    private sealed class CatalogSnapshot
    {
        public List<CatalogSnapshotMovie> Movies { get; set; } = [];
    }

    private sealed class CatalogSnapshotMovie
    {
        public int TmdbId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? OriginalTitle { get; set; }
        public string ReleaseDate { get; set; } = string.Empty;
        public int Runtime { get; set; }
        public List<string> Categories { get; set; } = [];
        public string DirectorName { get; set; } = string.Empty;
        public int? DirectorTmdbId { get; set; }
        public string? DirectorNationality { get; set; }
        public List<string> Cast { get; set; } = [];
        public string? Overview { get; set; }
        public string? PosterFullUrl { get; set; }
        public string? TrailerUrl { get; set; }
    }

    private enum SeedSourceMode
    {
        Snapshot,
        Live
    }

    private sealed class SeederOptions
    {
        public bool ResetShows { get; set; }
        public bool ResetAll { get; set; }
        public bool RefreshSnapshot { get; set; }
        public bool Force { get; set; }
        public bool ShowHelp { get; set; }
        public bool AppendSchedule { get; set; }
        public DateOnly? StartDate { get; set; }
        public int? Days { get; set; }
        public int? Weeks { get; set; }
    }
}
