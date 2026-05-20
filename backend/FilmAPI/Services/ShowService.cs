using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class ShowService : IShowService
{
    private readonly FilmDbContext _context;

    public ShowService(FilmDbContext context)
    {
        _context = context;
    }

    public async Task<List<ShowDTO>> GetAllAsync(bool includeCancellationMetadata = false)
    {
        var shows = await _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    public async Task<ShowPagedResultDTO> GetPagedAsync(int page, int pageSize, int? cinemaId = null, int? salaId = null, int? filmId = null, DateTime? date = null, bool includeCancellationMetadata = false)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1 ? 10 : pageSize;

        var query = _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .AsNoTracking()
            .AsQueryable();

        if (cinemaId.HasValue)
        {
            query = query.Where(s => s.CinemaId == cinemaId.Value);
        }

        if (salaId.HasValue)
        {
            query = query.Where(s => s.SalaId == salaId.Value);
        }

        if (filmId.HasValue)
        {
            query = query.Where(s => s.FilmId == filmId.Value);
        }

        if (date.HasValue)
        {
            var dayStart = date.Value.Date;
            var dayEnd = dayStart.AddDays(1);
            query = query.Where(s => s.StartAtUtc >= dayStart && s.StartAtUtc < dayEnd);
        }

        var totalCount = await query.CountAsync();
        var totalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        if (normalizedPage > totalPages)
        {
            normalizedPage = totalPages;
        }

        var items = await query
            .OrderBy(s => s.StartAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(items);

        return new ShowPagedResultDTO
        {
            Items = items,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    public async Task<ShowDTO?> GetByIdAsync(int id, bool includeCancellationMetadata = false)
    {
        var show = await _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (show is null) return null;

        var dto = MapToDTO(show);
        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(new List<ShowDTO> { dto });
        return dto;
    }

    public async Task<ShowDTO> CreateAsync(ShowCreateDTO dto)
    {
        var film = await _context.Films.FindAsync(dto.FilmId);
        if (film is null)
            throw new ArgumentException("Film non trovato.");

        var cinema = await _context.Cinemas.FindAsync(dto.CinemaId);
        if (cinema is null)
            throw new ArgumentException("Cinema non trovato.");

        var sala = await _context.Sale.FindAsync(dto.SalaId);
        if (sala is null)
            throw new ArgumentException("Sala non trovata.");

        if (sala.CinemaId != dto.CinemaId)
            throw new ArgumentException("La sala non appartiene al cinema specificato.");

        var durata = dto.DurataMinutiSnapshot ?? film.Durata;
        if (durata <= 0)
            throw new ArgumentException("Durata non valida. Specificare DurataMinutiSnapshot o assicurarsi che il film abbia una durata configurata.");

        var prezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(dto.PrezzoBase ?? 10m);

        var startAtUtc = dto.StartAtUtc;
        var endAtUtc = startAtUtc.AddMinutes(durata);

        await ValidateNoOverlapAsync(dto.SalaId, startAtUtc, endAtUtc, excludeShowId: null);

        var show = new Show
        {
            CinemaId = dto.CinemaId,
            SalaId = dto.SalaId,
            FilmId = dto.FilmId,
            StartAtUtc = startAtUtc,
            DurataMinutiSnapshot = durata,
            PrezzoBase = prezzoBase,
            SupplementoSala = TicketPriceNormalizer.NormalizeUnitPrice(sala.Supplemento)
        };

        _context.Shows.Add(show);
        await _context.SaveChangesAsync();

        ApplySeatPrices(show.Id, dto.SeatPrices, prezzoBase);
        await _context.SaveChangesAsync();

        return await GetByIdAsync(show.Id)
            ?? throw new InvalidOperationException("Errore imprevisto dopo la creazione dello show.");
    }

    public async Task<ShowDTO?> UpdateAsync(int id, ShowUpdateDTO dto)
    {
        var show = await _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Sala)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (show is null) return null;

        var newFilmId = dto.FilmId ?? show.FilmId;
        var newSalaId = dto.SalaId ?? show.SalaId;
        var newCinemaId = dto.CinemaId ?? show.CinemaId;
        var newStartAtUtc = dto.StartAtUtc ?? show.StartAtUtc;
        var newDurata = dto.DurataMinutiSnapshot ?? show.DurataMinutiSnapshot;
        var newPrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(dto.PrezzoBase ?? show.PrezzoBase);

        var film = await _context.Films.FindAsync(newFilmId);
        if (film is null)
            throw new ArgumentException("Film non trovato.");

        var sala = await _context.Sale.FindAsync(newSalaId);
        if (sala is null)
            throw new ArgumentException("Sala non trovata.");

        var cinema = await _context.Cinemas.FindAsync(newCinemaId);
        if (cinema is null)
            throw new ArgumentException("Cinema non trovato.");

        if (sala.CinemaId != newCinemaId)
            throw new ArgumentException("La sala non appartiene al cinema specificato.");

        var endAtUtc = newStartAtUtc.AddMinutes(newDurata);

        await ValidateNoOverlapAsync(newSalaId, newStartAtUtc, endAtUtc, excludeShowId: id);

        show.CinemaId = newCinemaId;
        show.SalaId = newSalaId;
        show.FilmId = newFilmId;
        show.StartAtUtc = newStartAtUtc;
        show.DurataMinutiSnapshot = newDurata;
        show.PrezzoBase = newPrezzoBase;
        show.SupplementoSala = TicketPriceNormalizer.NormalizeUnitPrice(sala.Supplemento);

        if (dto.SeatPrices != null)
        {
            UpdateSeatPrices(show.Id, dto.SeatPrices, newPrezzoBase);
        }

        await _context.SaveChangesAsync();

        return await GetByIdAsync(show.Id);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var show = await _context.Shows.FindAsync(id);
        if (show is null) return false;

        if (show.State == ShowState.Cancelled)
            throw new InvalidOperationException(
                "Impossibile eliminare lo show: è stato annullato. Usare la funzione di annullamento per gestire i rimborsi.");

        var hasSoldTickets = await _context.Biglietti
            .AnyAsync(b => b.ShowId == id && b.Stato != BigliettoState.Cancelled);

        if (hasSoldTickets)
            throw new InvalidOperationException(
                "Impossibile eliminare lo show: esistono biglietti emessi. Annullare lo show invece di eliminarlo per gestire i rimborsi.");

        _context.Shows.Remove(show);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<ShowDTO>> GetByCinemaAsync(int cinemaId, bool includeCancellationMetadata = false)
    {
        var shows = await _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .Where(s => s.CinemaId == cinemaId)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    public async Task<List<ShowDTO>> GetByFilmAsync(int filmId, bool includeCancellationMetadata = false)
    {
        var shows = await _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .Where(s => s.FilmId == filmId)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    public async Task<List<ShowDTO>> GetByDateAsync(DateTime date, bool includeCancellationMetadata = false)
    {
        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);

        var shows = await _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .Where(s => s.StartAtUtc >= dayStart && s.StartAtUtc < dayEnd)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    private async Task ValidateNoOverlapAsync(int salaId, DateTime newStartAtUtc, DateTime newEndAtUtc, int? excludeShowId)
    {
        var query = _context.Shows
            .Where(s => s.SalaId == salaId
                && s.StartAtUtc < newEndAtUtc
                && s.StartAtUtc.AddMinutes(s.DurataMinutiSnapshot) > newStartAtUtc);

        if (excludeShowId.HasValue)
        {
            query = query.Where(s => s.Id != excludeShowId.Value);
        }

        var overlappingShow = await query.FirstOrDefaultAsync();

        if (overlappingShow is not null)
        {
            var existingEnd = overlappingShow.StartAtUtc.AddMinutes(overlappingShow.DurataMinutiSnapshot);
            throw new InvalidOperationException(
                $"Sovrapposizione con show esistente (ID: {overlappingShow.Id}) " +
                $"nella stessa sala: {overlappingShow.StartAtUtc:HH:mm} - {existingEnd:HH:mm}.");
        }
    }

    private async Task EnrichCancellationMetadataAsync(List<ShowDTO> shows)
    {
        var cancelledShowIds = shows
            .Where(s => s.State == ShowState.Cancelled.ToString())
            .Select(s => s.Id)
            .ToList();

        if (cancelledShowIds.Count == 0)
            return;

        var cancellations = await _context.ShowCancellations
            .Where(sc => cancelledShowIds.Contains(sc.ShowId))
            .Select(sc => new
            {
                sc.Id,
                sc.ShowId,
                sc.CancelledAtUtc,
                ManualReviewCount = sc.ManualReviews.Count,
                RefundsPendingCount = sc.Refunds.Count(r => r.Status == RefundStatus.Pending),
                RefundsFailedCount = sc.Refunds.Count(r => r.Status == RefundStatus.Failed),
                EmailsFailedCount = sc.Refunds.Count(r => r.EmailSentAtUtc == null && r.EmailLastError != null)
            })
            .ToListAsync();

        var byShowId = cancellations
            .GroupBy(c => c.ShowId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.CancelledAtUtc).First());

        foreach (var show in shows)
        {
            if (!byShowId.TryGetValue(show.Id, out var cancellation))
                continue;

            show.CancellationId = cancellation.Id;
            show.ManualReviewCount = cancellation.ManualReviewCount;
            show.RefundsPendingCount = cancellation.RefundsPendingCount;
            show.RefundsFailedCount = cancellation.RefundsFailedCount;
            show.EmailsFailedCount = cancellation.EmailsFailedCount;
        }
    }

    internal static ShowDTO MapToDTO(Show show)
    {
        var resolvedSeatPrices = ShowSeatPricingPolicy.BuildResolvedPriceMap(show.SeatPrices, show.PrezzoBase);
        var seatPrices = resolvedSeatPrices
            .OrderBy(sp => (int)sp.Key)
            .Select(sp => new ShowSeatPriceDTO
            {
                SeatCategory = sp.Key.ToString(),
                PrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(sp.Value)
            })
            .ToList();

        var supplemento = TicketPriceNormalizer.NormalizeUnitPrice(show.SupplementoSala);

        var prezzoMinimo = seatPrices.Min(sp => sp.PrezzoBase) + supplemento;
        var prezzoMassimo = seatPrices.Max(sp => sp.PrezzoBase) + supplemento;

        return new ShowDTO
        {
            Id = show.Id,
            CinemaId = show.CinemaId,
            SalaId = show.SalaId,
            FilmId = show.FilmId,
            StartAtUtc = show.StartAtUtc,
            DurataMinutiSnapshot = show.DurataMinutiSnapshot,
            PrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(show.PrezzoBase),
            SupplementoSala = supplemento,
            PrezzoMinimo = prezzoMinimo,
            PrezzoMassimo = prezzoMassimo,
            SeatPrices = seatPrices,
            FilmTitolo = show.Film?.Titolo,
            CinemaNome = show.Cinema?.Nome,
            SalaNome = show.Sala?.Nome,
            SalaTipo = show.Sala?.TipoSala,
            State = show.State.ToString(),
            CancelledAtUtc = show.CancelledAtUtc,
            CancellationReason = show.CancellationReason,
            CancellationPublicMessage = show.CancellationPublicMessage
        };
    }

    private void ApplySeatPrices(int showId, List<ShowSeatPriceDTO>? seatPrices, decimal fallbackBasePrice)
    {
        var pricesToPersist = BuildSeatPricesToPersist(showId, seatPrices, fallbackBasePrice);
        foreach (var seatPrice in pricesToPersist)
        {
            _context.ShowSeatPrices.Add(seatPrice);
        }
    }

    private void UpdateSeatPrices(int showId, List<ShowSeatPriceDTO>? seatPrices, decimal fallbackBasePrice)
    {
        var existing = _context.ShowSeatPrices.Where(sp => sp.ShowId == showId).ToList();
        _context.ShowSeatPrices.RemoveRange(existing);
        ApplySeatPrices(showId, seatPrices, fallbackBasePrice);
    }

    private static IReadOnlyList<ShowSeatPrice> BuildSeatPricesToPersist(int showId, List<ShowSeatPriceDTO>? seatPrices, decimal fallbackBasePrice)
    {
        if (seatPrices == null || seatPrices.Count == 0)
            return ShowSeatPricingPolicy.BuildDefaults(showId, fallbackBasePrice);

        var pricesByCategory = new Dictionary<SeatCategory, decimal>();

        foreach (var seatPrice in seatPrices)
        {
            if (!Enum.TryParse<SeatCategory>(seatPrice.SeatCategory, ignoreCase: true, out var category))
                throw new ArgumentException($"Categoria posto non supportata: {seatPrice.SeatCategory}.");

            if (pricesByCategory.ContainsKey(category))
                throw new ArgumentException($"La categoria posto {category} è presente più di una volta nel listino show.");

            var normalizedPrice = TicketPriceNormalizer.NormalizeUnitPrice(seatPrice.PrezzoBase);
            if (normalizedPrice < 0m)
                throw new ArgumentException($"Il prezzo base per la categoria {category} non può essere negativo.");

            pricesByCategory[category] = normalizedPrice;
        }

        var missingCategories = ShowSeatPricingPolicy.SupportedCategories
            .Where(category => !pricesByCategory.ContainsKey(category))
            .Select(category => category.ToString())
            .ToList();

        if (missingCategories.Count > 0)
        {
            throw new ArgumentException(
                $"Il listino show deve includere tutte le categorie supportate ({string.Join(", ", ShowSeatPricingPolicy.SupportedCategories)}). Mancano: {string.Join(", ", missingCategories)}.");
        }

        return ShowSeatPricingPolicy.SupportedCategories
            .Select(category => new ShowSeatPrice
            {
                ShowId = showId,
                SeatCategory = category,
                PrezzoBase = pricesByCategory[category]
            })
            .ToList();
    }
}
