using System.Collections.Concurrent;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public sealed record TmdbAvailability(bool IsAvailable);

public interface ITmdbImportService
{
    Task<IReadOnlyList<TmdbSearchResultDTO>> SearchAsync(string query, CancellationToken ct);
    Task<TmdbMoviePreviewDTO> GetPreviewAsync(int tmdbId, CancellationToken ct);
    Task<FilmDTO> ImportAsync(int tmdbId, CancellationToken ct);
}

public sealed record TmdbSearchResultDTO(
    int TmdbId,
    string Titolo,
    int? Anno,
    string? PosterUrl,
    string? OverviewBrief
);

public sealed record TmdbMoviePreviewDTO(
    int TmdbId,
    string Titolo,
    string? TitoloOriginale,
    int? Anno,
    string? Regista,
    string? Trama,
    string? Cast,
    List<string> GenereNomi,
    string? PosterUrl,
    int? Durata
);

public sealed class TmdbImportService : ITmdbImportService
{
    private readonly TmdbClient _tmdbClient;
    private readonly FilmDbContext _context;
    private static readonly ConcurrentDictionary<string, (IReadOnlyList<TmdbSearchResultDTO> Results, DateTime ExpiresAt)> SearchCache = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    private static readonly Dictionary<int, string> TmdbGenreToCategoria = new()
    {
        [18] = "Drammatico",
        [35] = "Commedia",
        [12] = "Avventura",
        [14] = "Fantasy",
        [27] = "Horror",
        [28] = "Azione",
        [878] = "Fantascienza",
        [53] = "Thriller",
        [16] = "Animazione",
        [99] = "Documentario",
        [10749] = "Romantico",
        [36] = "Storico"
    };

    public TmdbImportService(TmdbClient tmdbClient, FilmDbContext context)
    {
        _tmdbClient = tmdbClient;
        _context = context;
    }

    public async Task<IReadOnlyList<TmdbSearchResultDTO>> SearchAsync(string query, CancellationToken ct)
    {
        var normalizedQuery = query.Trim().ToLowerInvariant();

        if (SearchCache.TryGetValue(normalizedQuery, out var cached) && DateTime.UtcNow < cached.ExpiresAt)
        {
            return cached.Results;
        }

        var results = await _tmdbClient.SearchMoviesAsync(query, ct);
        var dtos = results
            .Where(r => r.ReleaseYear.HasValue && !string.IsNullOrWhiteSpace(r.Title))
            .Select(r =>
            {
                var posterUrl = r.PosterPath is not null
                    ? $"https://image.tmdb.org/t/p/w185{r.PosterPath}"
                    : null;
                return new TmdbSearchResultDTO(
                    r.Id,
                    r.Title,
                    r.ReleaseYear,
                    posterUrl,
                    Truncate(r.Overview, 200)
                );
            })
            .ToList() as IReadOnlyList<TmdbSearchResultDTO>;

        SearchCache[normalizedQuery] = (dtos, DateTime.UtcNow.Add(CacheDuration));
        return dtos;
    }

    public async Task<TmdbMoviePreviewDTO> GetPreviewAsync(int tmdbId, CancellationToken ct)
    {
        var details = await _tmdbClient.GetMovieDetailsAsync(tmdbId, ct);
        if (details is null)
        {
            throw new ArgumentException($"Film TMDB #{tmdbId} non trovato.");
        }

        var directorCredit = details.Credits?.Crew
            ?.FirstOrDefault(c =>
                string.Equals(c.Job, "Director", StringComparison.OrdinalIgnoreCase))
            ?? details.Credits?.Crew
                ?.FirstOrDefault(c =>
                    string.Equals(c.Department, "Directing", StringComparison.OrdinalIgnoreCase));

        var castNames = (details.Credits?.Cast ?? [])
            .OrderBy(c => c.Order)
            .Take(5)
            .Select(c => c.Name)
            .ToList();

        var genereNomi = details.Genres.Select(g => g.Name).ToList();

        return new TmdbMoviePreviewDTO(
            details.Id,
            details.Title,
            !string.Equals(details.OriginalTitle, details.Title, StringComparison.OrdinalIgnoreCase)
                ? details.OriginalTitle
                : null,
            details.ReleaseDate?.Year,
            directorCredit?.Name,
            details.Overview,
            castNames.Count > 0 ? string.Join(", ", castNames) : null,
            genereNomi,
            details.PosterFullUrl,
            details.Runtime
        );
    }

    public async Task<FilmDTO> ImportAsync(int tmdbId, CancellationToken ct)
    {
        var existing = await _context.Films.FirstOrDefaultAsync(f => f.TmdbId == tmdbId, ct);
        if (existing is not null)
        {
            throw new InvalidOperationException(
                $"Film già presente nel database (\"{existing.Titolo}\", ID {existing.Id}).");
        }

        var details = await _tmdbClient.GetMovieDetailsAsync(tmdbId, ct);
        if (details is null)
        {
            throw new ArgumentException($"Film TMDB #{tmdbId} non trovato.");
        }

        if (string.IsNullOrWhiteSpace(details.Title) || details.Runtime is null || details.Runtime <= 0 || details.ReleaseDate is null)
        {
            throw new ArgumentException($"Il film TMDB #{tmdbId} ha dati incompleti e non può essere importato.");
        }

        var directorCredit = details.Credits?.Crew
            ?.FirstOrDefault(c =>
                string.Equals(c.Job, "Director", StringComparison.OrdinalIgnoreCase))
            ?? details.Credits?.Crew
                ?.FirstOrDefault(c =>
                    string.Equals(c.Department, "Directing", StringComparison.OrdinalIgnoreCase));

        Regista? regista = null;
        if (directorCredit is not null)
        {
            var (nome, cognome) = SplitName(directorCredit.Name);

            regista = await _context.Registi.FirstOrDefaultAsync(
                r => r.Nome == nome && r.Cognome == cognome, ct);

            if (regista is null)
            {
                var nazionalita = "Da definire";
                if (directorCredit.Id > 0)
                {
                    var person = await _tmdbClient.GetPersonDetailsAsync(directorCredit.Id, ct);
                    if (person?.PlaceOfBirth is not null)
                    {
                        var parts = person.PlaceOfBirth.Split(',').Select(p => p.Trim()).ToList();
                        nazionalita = parts.Count > 0 ? parts[^1] : "Da definire";
                    }
                }

                regista = new Regista
                {
                    Nome = nome,
                    Cognome = cognome,
                    Nazionalita = Truncate(nazionalita, 100) ?? "Da definire"
                };
                _context.Registi.Add(regista);
                await _context.SaveChangesAsync(ct);
            }
        }

        var releaseDate = details.ReleaseDate!.Value;
        var film = new Film
        {
            Titolo = details.Title.Trim(),
            DataProduzione = DateTime.SpecifyKind(releaseDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc),
            DataRilascio = releaseDate,
            Durata = details.Runtime!.Value,
            DescrizioneLunga = Truncate(details.Overview, 2000),
            CastText = BuildCastText(details.Credits?.Cast ?? []),
            CopertinaPath = details.PosterFullUrl,
            FilmatoPath = details.TrailerUrl,
            TmdbId = details.Id,
            Stato = FilmStatus.InCartellone
        };

        if (regista is not null)
        {
            film.RegistaId = regista.Id;
        }

        _context.Films.Add(film);
        await _context.SaveChangesAsync(ct);

        var catNames = details.Genres
            .Select(g => TmdbGenreToCategoria.TryGetValue(g.Id, out var cat) ? cat : null)
            .Where(n => n is not null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (catNames.Count == 0)
        {
            catNames.Add("Drammatico");
        }

        var categories = await _context.Categorie
            .Where(c => catNames.Contains(c.Nome))
            .ToListAsync(ct);

        foreach (var cat in categories)
        {
            _context.Set<FilmCategoria>().Add(new FilmCategoria
            {
                FilmId = film.Id,
                CategoriaId = cat.Id
            });
        }

        await _context.SaveChangesAsync(ct);

        return new FilmDTO
        {
            Id = film.Id,
            Titolo = film.Titolo,
            DataProduzione = film.DataProduzione,
            RegistaId = film.RegistaId,
            RegistaNome = regista?.Nome,
            RegistaCognome = regista?.Cognome,
            Durata = film.Durata,
            CopertinaPath = film.CopertinaPath,
            FilmatoPath = film.FilmatoPath,
            DescrizioneLunga = film.DescrizioneLunga,
            CastText = film.CastText,
            DataRilascio = film.DataRilascio,
            Stato = film.Stato.ToString(),
            TmdbId = film.TmdbId,
            Categorie = categories.Select(c => new CategoriaDTO { Id = c.Id, Nome = c.Nome }).ToList()
        };
    }

    private static (string Nome, string Cognome) SplitName(string fullName)
    {
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return ("", "");
        }

        if (parts.Length == 1)
        {
            return (parts[0], "");
        }

        var cognome = parts[^1];
        var nome = string.Join(' ', parts[..^1]);
        return (nome, cognome);
    }

    private static string? BuildCastText(List<TmdbCastMember> cast)
    {
        var names = cast
            .OrderBy(c => c.Order)
            .Take(5)
            .Select(c => c.Name)
            .ToList();
        return names.Count > 0 ? string.Join(", ", names) : null;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
