using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class ShowService : IShowService
{
    private readonly FilmDbContext _context;
    private readonly IPlatformSettingsService _settings;
    private PlatformSettings? _cachedSettings;

    public ShowService(FilmDbContext context, IPlatformSettingsService settings)
    {
        _context = context;
        _settings = settings;
    }

    private async Task<PlatformSettings> GetSettingsAsync()
    {
        if (_cachedSettings is null)
            _cachedSettings = await _settings.GetAsync();
        return _cachedSettings;
    }

    private (decimal vipPercent, decimal accessPercent) _pricingPercentages;
    private bool _percentagesLoaded;

    private async Task<(decimal vipPercent, decimal accessPercent)> GetPricingPercentagesAsync()
    {
        if (!_percentagesLoaded)
        {
            var settings = await GetSettingsAsync();
            _pricingPercentages = (settings.VipSurchargePercent, settings.AccessDiscountPercent);
            _percentagesLoaded = true;
        }
        return _pricingPercentages;
    }

    public async Task<List<ShowDTO>> GetAllAsync(bool includeCancellationMetadata = false, bool includeUnpublished = false, IReadOnlyCollection<int>? allowedCinemaIds = null)
    {
        var shows = await BuildShowQuery(includeUnpublished, allowedCinemaIds)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    public async Task<ShowPagedResultDTO> GetPagedAsync(int page, int pageSize, int? cinemaId = null, int? salaId = null, int? filmId = null, DateTime? dateFrom = null, DateTime? dateTo = null, bool includeCancellationMetadata = false, bool includeUnpublished = false, IReadOnlyCollection<int>? allowedCinemaIds = null)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1 ? 10 : pageSize;

        var query = BuildShowQuery(includeUnpublished, allowedCinemaIds);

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

        if (dateFrom.HasValue)
        {
            var fromStart = UtcDateTime.EnsureUtc(dateFrom.Value.Date);
            query = query.Where(s => s.StartAtUtc >= fromStart);
        }

        if (dateTo.HasValue)
        {
            var toEnd = UtcDateTime.EnsureUtc(dateTo.Value.Date.AddDays(1));
            query = query.Where(s => s.StartAtUtc < toEnd);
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

    public async Task<ShowDTO?> GetByIdAsync(int id, bool includeCancellationMetadata = false, bool includeUnpublished = false, IReadOnlyCollection<int>? allowedCinemaIds = null)
    {
        var show = await BuildShowQuery(includeUnpublished, allowedCinemaIds)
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

        if (!sala.IsAttiva)
            throw new InvalidOperationException("Impossibile creare show: la sala non è attiva.");

        if (film.Stato == FilmStatus.FuoriCartellone)
            throw new InvalidOperationException("Impossibile creare show: il film non è più in cartellone.");

        var durata = dto.DurataMinutiSnapshot ?? film.Durata;
        if (durata <= 0)
            throw new ArgumentException("Durata non valida. Specificare DurataMinutiSnapshot o assicurarsi che il film abbia una durata configurata.");

        var settings = await GetSettingsAsync();
        var prezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(dto.PrezzoBase ?? settings.DefaultBaseTicketPrice);

        var startAtUtc = UtcDateTime.EnsureUtc(dto.StartAtUtc);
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

        ApplyPublicationState(show, film, dto.IsPublished, dto.PublishAtUtc);

        _context.Shows.Add(show);
        await _context.SaveChangesAsync();

        ApplySeatPrices(show.Id, dto.SeatPrices, prezzoBase);

        if (show.IsPublished && film.Stato == FilmStatus.InArrivo)
        {
            film.Stato = FilmStatus.InCartellone;
        }

        await _context.SaveChangesAsync();

        return await GetByIdAsync(show.Id, includeUnpublished: true)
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
        var newStartAtUtc = UtcDateTime.EnsureUtc(dto.StartAtUtc ?? show.StartAtUtc);
        var newDurata = dto.DurataMinutiSnapshot ?? show.DurataMinutiSnapshot;
        var newPrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(dto.PrezzoBase ?? show.PrezzoBase);
        var previousPrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(show.PrezzoBase);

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

        if (dto.SalaId.HasValue && !sala.IsAttiva)
            throw new InvalidOperationException("Impossibile spostare lo show: la sala non è attiva.");

        if (film.Stato == FilmStatus.FuoriCartellone)
            throw new InvalidOperationException("Impossibile modificare lo show: il film non è più in cartellone.");

        var endAtUtc = newStartAtUtc.AddMinutes(newDurata);

        await ValidateNoOverlapAsync(newSalaId, newStartAtUtc, endAtUtc, excludeShowId: id);

        var wasPublished = show.IsPublished;

        show.CinemaId = newCinemaId;
        show.SalaId = newSalaId;
        show.FilmId = newFilmId;
        show.StartAtUtc = newStartAtUtc;
        show.DurataMinutiSnapshot = newDurata;
        show.PrezzoBase = newPrezzoBase;
        show.SupplementoSala = TicketPriceNormalizer.NormalizeUnitPrice(sala.Supplemento);

        if (dto.IsPublished.HasValue || dto.PublishAtUtc.HasValue)
        {
            ApplyPublicationState(show, film, dto.IsPublished, dto.PublishAtUtc);
        }

        if (wasPublished && !show.IsPublished)
        {
            await EnsureShowCanBeUnpublishedAsync(show.Id);
        }

        if (dto.SeatPrices != null)
        {
            var existingSeatPrices = await _context.ShowSeatPrices
                .Where(sp => sp.ShowId == show.Id)
                .ToListAsync();

            UpdateSeatPrices(show.Id, dto.SeatPrices, existingSeatPrices, previousPrezzoBase, newPrezzoBase);
        }

        if (show.IsPublished && film.Stato == FilmStatus.InArrivo)
        {
            film.Stato = FilmStatus.InCartellone;
        }

        await _context.SaveChangesAsync();

        return await GetByIdAsync(show.Id, includeUnpublished: true);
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

    public async Task<List<ShowDTO>> GetByCinemaAsync(int cinemaId, bool includeCancellationMetadata = false, bool includeUnpublished = false)
    {
        var shows = await BuildShowQuery(includeUnpublished)
            .Where(s => s.CinemaId == cinemaId)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    public async Task<List<ShowDTO>> GetByFilmAsync(int filmId, bool includeCancellationMetadata = false, bool includeUnpublished = false)
    {
        var shows = await BuildShowQuery(includeUnpublished)
            .Where(s => s.FilmId == filmId)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => MapToDTO(s))
            .ToListAsync();

        if (includeCancellationMetadata)
            await EnrichCancellationMetadataAsync(shows);
        return shows;
    }

    public async Task<List<ShowDTO>> GetByDateAsync(DateTime date, bool includeCancellationMetadata = false, bool includeUnpublished = false)
    {
        var dayStart = UtcDateTime.EnsureUtc(date.Date);
        var dayEnd = dayStart.AddDays(1);

        var shows = await BuildShowQuery(includeUnpublished)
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
            StartAtUtc = UtcDateTime.EnsureUtc(show.StartAtUtc),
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
            SalaIsAttiva = show.Sala?.IsAttiva ?? true,
            State = show.State.ToString(),
            IsPublished = show.IsPublished,
            PublishAtUtc = UtcDateTime.EnsureUtc(show.PublishAtUtc),
            CancelledAtUtc = UtcDateTime.EnsureUtc(show.CancelledAtUtc),
            CancellationReason = show.CancellationReason,
            CancellationPublicMessage = show.CancellationPublicMessage
        };
    }

    private void ApplySeatPrices(int showId, List<ShowSeatPriceDTO>? seatPrices, decimal fallbackBasePrice)
    {
        var percentages = GetPricingPercentagesAsync().GetAwaiter().GetResult();
        var pricesToPersist = BuildSeatPricesToPersist(showId, seatPrices, fallbackBasePrice, percentages.vipPercent, percentages.accessPercent);
        foreach (var seatPrice in pricesToPersist)
        {
            _context.ShowSeatPrices.Add(seatPrice);
        }
    }

    private void UpdateSeatPrices(
        int showId,
        List<ShowSeatPriceDTO>? seatPrices,
        IReadOnlyCollection<ShowSeatPrice> existingSeatPrices,
        decimal previousBasePrice,
        decimal fallbackBasePrice)
    {
        var percentages = GetPricingPercentagesAsync().GetAwaiter().GetResult();
        var existing = existingSeatPrices.ToList();
        var pricesToPersist = BuildSeatPricesToPersist(showId, seatPrices, existing, previousBasePrice, fallbackBasePrice, percentages.vipPercent, percentages.accessPercent);

        _context.ShowSeatPrices.RemoveRange(existing);
        foreach (var seatPrice in pricesToPersist)
        {
            _context.ShowSeatPrices.Add(seatPrice);
        }
    }

    private IReadOnlyList<ShowSeatPrice> BuildSeatPricesToPersist(int showId, List<ShowSeatPriceDTO>? seatPrices, decimal fallbackBasePrice, decimal vipPercent, decimal accessPercent)
    {
        return BuildSeatPricesToPersist(showId, seatPrices, existingSeatPrices: null, previousBasePrice: fallbackBasePrice, fallbackBasePrice, vipPercent, accessPercent);
    }

    private static IReadOnlyList<ShowSeatPrice> BuildSeatPricesToPersist(
        int showId,
        List<ShowSeatPriceDTO>? seatPrices,
        IReadOnlyCollection<ShowSeatPrice>? existingSeatPrices,
        decimal previousBasePrice,
        decimal fallbackBasePrice,
        decimal vipPercent,
        decimal accessPercent)
    {
        if (seatPrices == null || seatPrices.Count == 0)
        {
            if (existingSeatPrices is not null)
                return existingSeatPrices
                    .Select(existing => new ShowSeatPrice
                    {
                        ShowId = showId,
                        SeatCategory = existing.SeatCategory,
                        PrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(existing.PrezzoBase)
                    })
                    .OrderBy(sp => (int)sp.SeatCategory)
                    .ToList();

            return ShowSeatPricingPolicy.BuildDefaults(showId, fallbackBasePrice, vipPercent, accessPercent);
        }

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

        var defaultSource = existingSeatPrices is not null
            ? BuildDefaultSourceMap(existingSeatPrices, previousBasePrice, fallbackBasePrice, vipPercent, accessPercent)
            : ShowSeatPricingPolicy.BuildDefaults(showId, fallbackBasePrice, vipPercent, accessPercent)
                .ToDictionary(sp => sp.SeatCategory, sp => sp.PrezzoBase);

        foreach (var category in ShowSeatPricingPolicy.SupportedCategories)
        {
            if (!pricesByCategory.ContainsKey(category))
            {
                pricesByCategory[category] = defaultSource[category];
            }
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

    private static Dictionary<SeatCategory, decimal> BuildDefaultSourceMap(
        IReadOnlyCollection<ShowSeatPrice> existingSeatPrices,
        decimal previousBasePrice,
        decimal fallbackBasePrice,
        decimal vipPercent,
        decimal accessPercent)
    {
        var previousDefaults = ShowSeatPricingPolicy.BuildResolvedPriceMap(existingSeatPrices, previousBasePrice, vipPercent, accessPercent);
        var newDefaults = ShowSeatPricingPolicy.BuildResolvedPriceMap(null, fallbackBasePrice);

        return ShowSeatPricingPolicy.SupportedCategories.ToDictionary(
            category => category,
            category => HasCustomPrice(existingSeatPrices, category, previousDefaults[category])
                ? TicketPriceNormalizer.NormalizeUnitPrice(existingSeatPrices.First(sp => sp.SeatCategory == category).PrezzoBase)
                : newDefaults[category]);
    }

    private static bool HasCustomPrice(
        IReadOnlyCollection<ShowSeatPrice> existingSeatPrices,
        SeatCategory category,
        decimal defaultPrice)
    {
        var existing = existingSeatPrices.FirstOrDefault(sp => sp.SeatCategory == category);
        if (existing is null)
            return false;

        var normalizedExisting = TicketPriceNormalizer.NormalizeUnitPrice(existing.PrezzoBase);
        var normalizedDefault = TicketPriceNormalizer.NormalizeUnitPrice(defaultPrice);
        return normalizedExisting != normalizedDefault;
    }

    public async Task<ShowOccupancyDTO> GetOccupancyAsync(int salaId, DateTime fromUtc, DateTime toUtc)
    {
        fromUtc = UtcDateTime.EnsureUtc(fromUtc);
        toUtc = UtcDateTime.EnsureUtc(toUtc);

        var sala = await _context.Sale.FindAsync(salaId);
        if (sala is null)
            throw new ArgumentException("Sala non trovata.");

        var shows = await _context.Shows
            .Include(s => s.Film)
            .Where(s => s.SalaId == salaId
                && s.State == ShowState.Scheduled
                && s.StartAtUtc < toUtc
                && s.StartAtUtc.AddMinutes(s.DurataMinutiSnapshot) > fromUtc)
            .OrderBy(s => s.StartAtUtc)
            .ToListAsync();

        return new ShowOccupancyDTO
        {
            SalaId = salaId,
            OccupiedSlots = shows.Select(s => new OccupiedSlotDTO
            {
                ShowId = s.Id,
                StartAtUtc = UtcDateTime.EnsureUtc(s.StartAtUtc),
                EndAtUtc = UtcDateTime.EnsureUtc(s.StartAtUtc.AddMinutes(s.DurataMinutiSnapshot)),
                FilmTitolo = s.Film?.Titolo ?? string.Empty,
                IsPublished = s.IsPublished
            }).ToList()
        };
    }

    public async Task<BatchShowPlanResultDTO> PlanShowsAsync(BatchShowPlanRequestDTO request)
    {
        var result = new BatchShowPlanResultDTO();
        var settings = await GetSettingsAsync();

        var film = await _context.Films.FindAsync(request.FilmId);
        if (film is null)
            throw new ArgumentException("Film non trovato.");

        if (film.Durata <= 0)
            throw new ArgumentException("Il film non ha una durata valida.");

        if (film.Stato == FilmStatus.FuoriCartellone)
            throw new InvalidOperationException("Impossibile pianificare show: il film non è più in cartellone.");

        var cinema = await _context.Cinemas.FindAsync(request.CinemaId);
        if (cinema is null)
            throw new ArgumentException("Cinema non trovato.");

        if (request.Entries.Count == 0)
            throw new ArgumentException("Nessuna proiezione da pianificare.");

        var saleIds = request.Entries.Select(e => e.SalaId).Distinct().ToList();
        var saleList = await _context.Sale
            .Where(s => saleIds.Contains(s.Id) && s.CinemaId == request.CinemaId)
            .ToListAsync();
        var sale = saleList.ToDictionary(s => s.Id);

        foreach (var entry in request.Entries)
        {
            if (!sale.TryGetValue(entry.SalaId, out var sala))
            {
                result.Conflicts.Add(new BatchShowConflictDTO
                {
                    Entry = entry,
                    Reason = $"Sala {entry.SalaId} non trovata o non appartiene al cinema specificato."
                });
                continue;
            }

            if (!sala.IsAttiva)
            {
                result.Conflicts.Add(new BatchShowConflictDTO
                {
                    Entry = entry,
                    Reason = $"Impossibile pianificare show nella sala {sala.Id} ({sala.Nome}): la sala non è attiva."
                });
                continue;
            }

            entry.StartAtUtc = UtcDateTime.EnsureUtc(entry.StartAtUtc);

            var endAtUtc = entry.StartAtUtc.AddMinutes(film.Durata);
            var prezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(entry.PrezzoBase ?? settings.DefaultBaseTicketPrice);

            var overlappingShow = await _context.Shows
                .Where(s => s.SalaId == entry.SalaId
                    && s.State == ShowState.Scheduled
                    && s.StartAtUtc < endAtUtc
                    && s.StartAtUtc.AddMinutes(s.DurataMinutiSnapshot) > entry.StartAtUtc)
                .FirstOrDefaultAsync();

            if (overlappingShow is not null)
            {
                var existingEnd = overlappingShow.StartAtUtc.AddMinutes(overlappingShow.DurataMinutiSnapshot);
                result.Conflicts.Add(new BatchShowConflictDTO
                {
                    Entry = entry,
                    Reason = $"Sovrapposizione con show esistente (ID: {overlappingShow.Id}) nella sala {sala.Id}: {overlappingShow.StartAtUtc:dd/MM HH:mm} - {existingEnd:dd/MM HH:mm}."
                });
                continue;
            }

            var internalOverlap = result.Created
                .Where(c => c.SalaId == entry.SalaId)
                .Any(c =>
                    c.StartAtUtc < endAtUtc
                    && c.StartAtUtc.AddMinutes(c.DurataMinutiSnapshot) > entry.StartAtUtc);

            if (internalOverlap)
            {
                result.Conflicts.Add(new BatchShowConflictDTO
                {
                    Entry = entry,
                    Reason = $"Sovrapposizione con un'altra proiezione pianificata nello stesso batch nella sala {sala.Id}."
                });
                continue;
            }

            var show = new Show
            {
                CinemaId = request.CinemaId,
                SalaId = entry.SalaId,
                FilmId = request.FilmId,
                StartAtUtc = entry.StartAtUtc,
                DurataMinutiSnapshot = film.Durata,
                PrezzoBase = prezzoBase,
                SupplementoSala = TicketPriceNormalizer.NormalizeUnitPrice(sala.Supplemento)
            };

            ApplyPublicationState(show, film, request.IsPublished, request.PublishAtUtc);

            _context.Shows.Add(show);
            await _context.SaveChangesAsync();

            ApplySeatPrices(show.Id, entry.SeatPrices, prezzoBase);
            await _context.SaveChangesAsync();

            var createdDto = await GetByIdAsync(show.Id, includeUnpublished: true);
            if (createdDto is not null)
                result.Created.Add(createdDto);
        }

        if (result.Created.Any(s => s.IsPublished) && film.Stato == FilmStatus.InArrivo)
        {
            film.Stato = FilmStatus.InCartellone;
            await _context.SaveChangesAsync();
        }

        return result;
    }

    private IQueryable<Show> BuildShowQuery(bool includeUnpublished, IReadOnlyCollection<int>? allowedCinemaIds = null)
    {
        var query = _context.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.SeatPrices)
            .AsNoTracking()
            .AsQueryable();

        if (!includeUnpublished)
        {
            query = query.Where(s => s.IsPublished);
        }

        if (allowedCinemaIds is not null)
        {
            if (allowedCinemaIds.Count == 0)
            {
                query = query.Where(_ => false);
            }
            else
            {
                query = query.Where(s => allowedCinemaIds.Contains(s.CinemaId));
            }
        }

        return query;
    }

    private static void ApplyPublicationState(Show show, Film film, bool? requestedIsPublished, DateTime? requestedPublishAtUtc)
    {
        var normalizedPublishAtUtc = UtcDateTime.EnsureUtc(requestedPublishAtUtc);
        var nowUtc = DateTime.UtcNow;

        if (requestedIsPublished == true)
        {
            show.IsPublished = true;
            show.PublishAtUtc = null;
            return;
        }

        if (requestedIsPublished == false)
        {
            show.IsPublished = false;
            show.PublishAtUtc = normalizedPublishAtUtc ?? ResolveDefaultPublishAtUtc(film);
            return;
        }

        if (normalizedPublishAtUtc.HasValue)
        {
            if (normalizedPublishAtUtc.Value <= nowUtc)
            {
                show.IsPublished = true;
                show.PublishAtUtc = null;
                return;
            }

            show.IsPublished = false;
            show.PublishAtUtc = normalizedPublishAtUtc;
            return;
        }

        if (film.Stato == FilmStatus.InArrivo)
        {
            show.IsPublished = false;
            show.PublishAtUtc = ResolveDefaultPublishAtUtc(film);
            return;
        }

        show.IsPublished = true;
        show.PublishAtUtc = null;
    }

    private static DateTime? ResolveDefaultPublishAtUtc(Film film)
    {
        return film.DataRilascio.HasValue
            ? UtcDateTime.StartOfDayUtc(film.DataRilascio.Value)
            : null;
    }

    private async Task EnsureShowCanBeUnpublishedAsync(int showId)
    {
        var hasCommercialActivity = await _context.Biglietti.AnyAsync(b => b.ShowId == showId)
            || await _context.Ordini.AnyAsync(o => o.ShowId == showId)
            || await _context.ShowPostiStato.AnyAsync(s => s.ShowId == showId);

        if (hasCommercialActivity)
        {
            throw new InvalidOperationException("Impossibile nascondere lo show: esistono hold, ordini o biglietti collegati.");
        }
    }
}
