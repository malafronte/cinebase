using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class SeatHoldService : ISeatHoldService
{
    private readonly FilmDbContext _db;
    private readonly TimeSpan _holdTtl;
    private const int MaxSeatsPerOrder = 10;

    public SeatHoldService(FilmDbContext db, IConfiguration? configuration = null)
    {
        _db = db;
        var holdTtlMinutes = configuration != null
            ? int.Parse(configuration["HOLD_TTL_MINUTES"] ?? "10")
            : 10;
        _holdTtl = TimeSpan.FromMinutes(holdTtlMinutes);
    }

    private async Task ValidateShowNotLockedAsync(Show show)
    {
        var settings = await _db.PlatformSettings.FindAsync(1);
        var lockMinutes = settings?.ShowPurchaseLockMinutes ?? 0;
        var now = DateTime.UtcNow;
        var lockAfter = show.StartAtUtc.AddMinutes(lockMinutes);
        if (now > lockAfter)
            throw new InvalidOperationException("Lo spettacolo non è più acquistabile.");
    }

    public async Task<SeatMapDTO> GetSeatMapAsync(int showId, int userId)
    {
        var now = DateTime.UtcNow;

        await CleanupExpiredHoldsForShowAsync(showId);
        var holdContext = await NormalizeCurrentUserHoldContextAsync(showId, userId, now);

        var show = await _db.Shows
            .Include(s => s.Sala)
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.SeatPrices)
            .FirstOrDefaultAsync(s => s.Id == showId);

        if (show == null)
            throw new InvalidOperationException("Show non trovato.");

        if (show.State == ShowState.Cancelled)
            throw new InvalidOperationException("Lo spettacolo è stato annullato. Non è possibile visualizzare o prenotare posti.");

        if (!show.IsPublished)
            throw new InvalidOperationException("Lo spettacolo non è ancora pubblico.");

        if (show.Sala == null)
            throw new InvalidOperationException("Dati sala non caricati per questo show.");

        if (!show.Sala.IsAttiva)
            throw new InvalidOperationException("La sala di questo show non è più attiva.");

        if (show.Film == null)
            throw new InvalidOperationException("Dati film non caricati per questo show.");

        if (show.Film.Stato == FilmStatus.FuoriCartellone)
            throw new InvalidOperationException("Questo film non è più in cartellone.");

        await ValidateShowNotLockedAsync(show);

        var posti = await _db.SalaPosti
            .Where(p => p.SalaId == show.SalaId && p.IsAttivo)
            .ToListAsync();

        var stati = await _db.ShowPostiStato
            .Where(sps => sps.ShowId == showId)
            .ToListAsync();

        var statiDict = stati.ToDictionary(sps => sps.SalaPostoId);

        var priceByCategory = BuildPriceByCategory(show);
        var supplemento = TicketPriceNormalizer.NormalizeUnitPrice(show.SupplementoSala);

        var seatInfos = new List<SeatInfoDTO>();
        DateTime? myScadeAtUtc = holdContext.ScadeAtUtc;

        foreach (var posto in posti)
        {
            var status = SeatStatus.Available;

            if (statiDict.TryGetValue(posto.Id, out var stato))
            {
                if (stato.Stato == ShowPostoState.Sold)
                {
                    status = SeatStatus.Sold;
                }
                else if (stato.Stato == ShowPostoState.Hold)
                {
                    if (stato.ScadeAtUtc <= now)
                    {
                        status = SeatStatus.Available;
                    }
                    else if (stato.UserId == userId)
                    {
                        status = SeatStatus.HeldByMe;
                        if (stato.ScadeAtUtc.HasValue)
                        {
                            myScadeAtUtc = !myScadeAtUtc.HasValue || stato.ScadeAtUtc.Value > myScadeAtUtc.Value
                                ? stato.ScadeAtUtc.Value
                                : myScadeAtUtc;
                        }
                    }
                    else
                    {
                        status = SeatStatus.HeldByOther;
                    }
                }
            }

            var categoriaPrezzo = priceByCategory.GetValueOrDefault(posto.SeatCategory, 0m);
            var prezzoTotalePosto = categoriaPrezzo + supplemento;

            seatInfos.Add(new SeatInfoDTO
            {
                SalaPostoId = posto.Id,
                Settore = posto.Settore,
                SeatCategory = posto.SeatCategory.ToString(),
                Fila = posto.Fila,
                Numero = posto.Numero,
                IsWheelchair = posto.IsWheelchair,
                Stato = status,
                PrezzoBase = categoriaPrezzo,
                SupplementoSala = supplemento,
                PrezzoTotale = prezzoTotalePosto
            });
        }

        var seatPrices = seatInfos.Select(seat => seat.PrezzoTotale).ToList();
        var prezzoMinimo = seatPrices.Count > 0 ? seatPrices.Min() : 0m;
        var prezzoMassimo = seatPrices.Count > 0 ? seatPrices.Max() : 0m;

        return new SeatMapDTO
        {
            ShowId = showId,
            FilmTitolo = show.Film!.Titolo,
            CinemaNome = show.Cinema!.Nome,
            SalaNome = show.Sala!.Nome ?? $"Sala {show.Sala.NumeroProgressivo}",
            StartAtUtc = UtcDateTime.EnsureUtc(show.StartAtUtc),
            PrezzoBase = TicketPriceNormalizer.NormalizeUnitPrice(show.PrezzoBase),
            SupplementoSala = supplemento,
            PrezzoMinimo = prezzoMinimo,
            PrezzoMassimo = prezzoMassimo,
            HoldToken = holdContext.HoldToken,
            ScadeAtUtc = UtcDateTime.EnsureUtc(myScadeAtUtc),
            OrdineAttivoId = holdContext.ActiveOrderId,
            OrdineAttivoStato = holdContext.ActiveOrderState,
            Posti = seatInfos
        };
    }

    public async Task<SeatHoldResponseDTO> CreateHoldAsync(int showId, int userId, List<int> salaPostoIds)
    {
        var requestedSeatIds = salaPostoIds
            .Distinct()
            .ToList();

        if (requestedSeatIds.Count == 0)
            throw new ArgumentException("Nessun posto selezionato.");

        if (requestedSeatIds.Count > MaxSeatsPerOrder)
            throw new ArgumentException($"Massimo {MaxSeatsPerOrder} posti per ordine.");

        var now = DateTime.UtcNow;
        var expiresAt = now.Add(_holdTtl);

        await using var transaction = await _db.Database.BeginTransactionAsync();

        await CleanupExpiredHoldsForShowAsync(showId);

        var show = await _db.Shows
            .Include(s => s.Sala)
            .Include(s => s.Film)
            .Include(s => s.SeatPrices)
            .FirstOrDefaultAsync(s => s.Id == showId);

        if (show == null)
            throw new InvalidOperationException("Show non trovato.");

        if (show.State == ShowState.Cancelled)
            throw new InvalidOperationException("Lo spettacolo è stato annullato. Non è possibile prenotare posti.");

        if (!show.IsPublished)
            throw new InvalidOperationException("Lo spettacolo non è ancora pubblico.");

        if (show.Sala == null)
            throw new InvalidOperationException("Dati sala non caricati per questo show.");

        if (!show.Sala.IsAttiva)
            throw new InvalidOperationException("La sala di questo show non è più attiva.");

        if (show.Film == null)
            throw new InvalidOperationException("Dati film non caricati per questo show.");

        if (show.Film.Stato == FilmStatus.FuoriCartellone)
            throw new InvalidOperationException("Questo film non è più in cartellone.");

        await ValidateShowNotLockedAsync(show);

        var existingUserHolds = await _db.ShowPostiStato
            .Where(sps => sps.ShowId == showId
                && sps.UserId == userId
                && sps.Stato == ShowPostoState.Hold
                && sps.ScadeAtUtc > now)
            .OrderByDescending(sps => sps.UpdatedAtUtc)
            .ThenByDescending(sps => sps.Id)
            .ToListAsync();

        var activeOrderIds = existingUserHolds
            .Where(sps => sps.OrdineId.HasValue)
            .Select(sps => sps.OrdineId!.Value)
            .Distinct()
            .ToList();

        if (activeOrderIds.Count > 0)
        {
            var activeOrderExists = await _db.Ordini.AnyAsync(o => activeOrderIds.Contains(o.Id)
                && o.UserId == userId
                && (o.Stato == OrdineState.Pending || o.Stato == OrdineState.CheckoutInProgress));

            if (activeOrderExists)
            {
                throw new InvalidOperationException("Esiste già un ordine in corso per questi posti. Riprendi o annulla l'ordine prima di modificare la selezione.");
            }
        }

        var postiValidi = await _db.SalaPosti
            .Where(p => requestedSeatIds.Contains(p.Id) && p.SalaId == show.SalaId && p.IsAttivo)
            .ToListAsync();

        if (postiValidi.Count != requestedSeatIds.Count)
            throw new ArgumentException("Uno o piu posti non appartengono alla sala dello show o non sono attivi.");

        var statiEsistenti = await _db.ShowPostiStato
            .Where(sps => sps.ShowId == showId && requestedSeatIds.Contains(sps.SalaPostoId))
            .ToListAsync();

        var conflitti = new List<string>();
        var postiDaAcquisire = new List<int>();

        foreach (var postoId in requestedSeatIds)
        {
            var esistente = statiEsistenti.FirstOrDefault(sps => sps.SalaPostoId == postoId);
            if (esistente != null)
            {
                if (esistente.Stato == ShowPostoState.Sold)
                {
                    conflitti.Add($"Posto {postoId} gia venduto.");
                }
                else if (esistente.Stato == ShowPostoState.Hold)
                {
                    if (esistente.ScadeAtUtc > now)
                    {
                        if (esistente.UserId == userId)
                        {
                            postiDaAcquisire.Add(postoId);
                        }
                        else
                        {
                            conflitti.Add($"Posto {postoId} gia prenotato da altro utente.");
                        }
                    }
                    else
                    {
                        postiDaAcquisire.Add(postoId);
                    }
                }
            }
            else
            {
                postiDaAcquisire.Add(postoId);
            }
        }

        var requestedSeatIdSet = requestedSeatIds.ToHashSet();
        var userHoldsToRelease = existingUserHolds
            .Where(sps => !requestedSeatIdSet.Contains(sps.SalaPostoId))
            .ToList();

        if (userHoldsToRelease.Count > 0)
        {
            _db.ShowPostiStato.RemoveRange(userHoldsToRelease);
        }

        if (conflitti.Count > 0)
        {
            await transaction.RollbackAsync();
            return new SeatHoldResponseDTO
            {
                HoldToken = string.Empty,
                ScadeAtUtc = expiresAt,
                SalaPostoIds = new List<int>(),
                Conflitti = conflitti
            };
        }

        var holdToken = existingUserHolds
            .Select(sps => sps.HoldToken)
            .FirstOrDefault(token => !string.IsNullOrWhiteSpace(token))
            ?? $"{userId}_{showId}_{Guid.NewGuid():N}";
        var priceByCategory = BuildPriceByCategory(show);
        var supplemento = TicketPriceNormalizer.NormalizeUnitPrice(show.SupplementoSala);
        var postiById = postiValidi.ToDictionary(p => p.Id);

        foreach (var postoId in postiDaAcquisire)
        {
            var posto = postiById.GetValueOrDefault(postoId);
            var categoriaPrezzo = posto != null
                ? priceByCategory.GetValueOrDefault(posto.SeatCategory, 0m)
                : 0m;
            var prezzoTotalePosto = categoriaPrezzo + supplemento;

            var stato = statiEsistenti.FirstOrDefault(sps => sps.SalaPostoId == postoId);
            if (stato == null)
            {
                stato = new ShowPostoStato
                {
                    ShowId = showId,
                    SalaPostoId = postoId,
                    UserId = userId,
                    Stato = ShowPostoState.Hold,
                    HoldToken = holdToken,
                    ScadeAtUtc = expiresAt,
                    UpdatedAtUtc = now,
                    SeatCategorySnapshot = posto?.SeatCategory,
                    PrezzoBaseSnapshot = categoriaPrezzo,
                    SupplementoSalaSnapshot = supplemento,
                    PrezzoTotaleSnapshot = prezzoTotalePosto
                };
                _db.ShowPostiStato.Add(stato);
            }
            else
            {
                stato.UserId = userId;
                stato.Stato = ShowPostoState.Hold;
                stato.HoldToken = holdToken;
                stato.ScadeAtUtc = expiresAt;
                stato.UpdatedAtUtc = now;
                stato.SeatCategorySnapshot = posto?.SeatCategory;
                stato.PrezzoBaseSnapshot = categoriaPrezzo;
                stato.SupplementoSalaSnapshot = supplemento;
                stato.PrezzoTotaleSnapshot = prezzoTotalePosto;
            }
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return new SeatHoldResponseDTO
        {
            HoldToken = holdToken,
            ScadeAtUtc = expiresAt,
            SalaPostoIds = requestedSeatIds,
            Conflitti = new List<string>()
        };
    }

    public async Task<SeatHoldResponseDTO> RefreshHoldAsync(string holdToken, int userId)
    {
        var now = DateTime.UtcNow;
        var newExpiresAt = now.Add(_holdTtl);

        var stati = await _db.ShowPostiStato
            .Where(sps => sps.HoldToken == holdToken && sps.UserId == userId && sps.Stato == ShowPostoState.Hold)
            .ToListAsync();

        if (stati.Count == 0)
            throw new InvalidOperationException("Hold non trovato o scaduto.");

        foreach (var stato in stati)
        {
            stato.ScadeAtUtc = newExpiresAt;
            stato.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync();

        return new SeatHoldResponseDTO
        {
            HoldToken = holdToken,
            ScadeAtUtc = newExpiresAt,
            SalaPostoIds = stati.Select(s => s.SalaPostoId).ToList(),
            Conflitti = new List<string>()
        };
    }

    public async Task<bool> ReleaseHoldAsync(string holdToken, int userId)
    {
        var stati = await _db.ShowPostiStato
            .Where(sps => sps.HoldToken == holdToken && sps.UserId == userId && sps.Stato == ShowPostoState.Hold)
            .ToListAsync();

        if (stati.Count == 0)
            return false;

        _db.ShowPostiStato.RemoveRange(stati);
        await _db.SaveChangesAsync();

        return true;
    }

    public async Task<int> CleanupExpiredHoldsAsync()
    {
        var now = DateTime.UtcNow;
        var expired = await _db.ShowPostiStato
            .Where(sps => sps.Stato == ShowPostoState.Hold && sps.ScadeAtUtc <= now)
            .ToListAsync();

        if (expired.Count > 0)
        {
            _db.ShowPostiStato.RemoveRange(expired);
            await _db.SaveChangesAsync();
        }

        return expired.Count;
    }

    private async Task CleanupExpiredHoldsForShowAsync(int showId)
    {
        var now = DateTime.UtcNow;
        var expired = await _db.ShowPostiStato
            .Where(sps => sps.ShowId == showId && sps.Stato == ShowPostoState.Hold && sps.ScadeAtUtc <= now)
            .ToListAsync();

        if (expired.Count > 0)
        {
            _db.ShowPostiStato.RemoveRange(expired);
            await _db.SaveChangesAsync();
        }
    }

    private async Task<SeatMapHoldContext> NormalizeCurrentUserHoldContextAsync(int showId, int userId, DateTime now)
    {
        var myActiveHolds = await _db.ShowPostiStato
            .Where(sps => sps.ShowId == showId
                && sps.UserId == userId
                && sps.Stato == ShowPostoState.Hold
                && sps.ScadeAtUtc > now)
            .OrderByDescending(sps => sps.UpdatedAtUtc)
            .ThenByDescending(sps => sps.Id)
            .ToListAsync();

        if (myActiveHolds.Count == 0)
        {
            return new SeatMapHoldContext(null, null, null, null);
        }

        var activeOrderIds = myActiveHolds
            .Where(sps => sps.OrdineId.HasValue)
            .Select(sps => sps.OrdineId!.Value)
            .Distinct()
            .ToList();

        Ordine? activeOrder = null;
        if (activeOrderIds.Count > 0)
        {
            activeOrder = await _db.Ordini
                .Where(o => activeOrderIds.Contains(o.Id)
                    && o.UserId == userId
                    && (o.Stato == OrdineState.Pending || o.Stato == OrdineState.CheckoutInProgress))
                .OrderByDescending(o => o.CreatedAtUtc)
                .FirstOrDefaultAsync();
        }

        var hasChanges = false;
        string? canonicalHoldToken;
        DateTime? canonicalExpiresAt;

        if (activeOrder is not null)
        {
            canonicalHoldToken = activeOrder.HoldToken;

            var orderedHoldStates = myActiveHolds
                .Where(sps => sps.OrdineId == activeOrder.Id)
                .ToList();

            var strayHoldStates = myActiveHolds
                .Where(sps => sps.OrdineId != activeOrder.Id)
                .ToList();

            if (strayHoldStates.Count > 0)
            {
                _db.ShowPostiStato.RemoveRange(strayHoldStates);
                hasChanges = true;
            }

            canonicalExpiresAt = orderedHoldStates.Count > 0
                ? orderedHoldStates.Max(sps => sps.ScadeAtUtc)
                : null;

            foreach (var holdState in orderedHoldStates)
            {
                if (!string.Equals(holdState.HoldToken, canonicalHoldToken, StringComparison.Ordinal))
                {
                    holdState.HoldToken = canonicalHoldToken;
                    hasChanges = true;
                }
            }
        }
        else
        {
            canonicalHoldToken = myActiveHolds
                .Select(sps => sps.HoldToken)
                .FirstOrDefault(token => !string.IsNullOrWhiteSpace(token))
                ?? $"{userId}_{showId}_{Guid.NewGuid():N}";

            canonicalExpiresAt = myActiveHolds.Max(sps => sps.ScadeAtUtc);

            foreach (var holdState in myActiveHolds)
            {
                if (!string.Equals(holdState.HoldToken, canonicalHoldToken, StringComparison.Ordinal))
                {
                    holdState.HoldToken = canonicalHoldToken;
                    hasChanges = true;
                }

                if (canonicalExpiresAt.HasValue && holdState.ScadeAtUtc != canonicalExpiresAt)
                {
                    holdState.ScadeAtUtc = canonicalExpiresAt;
                    hasChanges = true;
                }
            }
        }

        if (hasChanges)
        {
            await _db.SaveChangesAsync();
        }

        return new SeatMapHoldContext(
            canonicalHoldToken,
            canonicalExpiresAt,
            activeOrder?.Id,
            activeOrder?.Stato.ToString());
    }

    private static Dictionary<SeatCategory, decimal> BuildPriceByCategory(Show show)
    {
        return ShowSeatPricingPolicy.BuildResolvedPriceMap(show.SeatPrices, show.PrezzoBase)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    private sealed record SeatMapHoldContext(
        string? HoldToken,
        DateTime? ScadeAtUtc,
        int? ActiveOrderId,
        string? ActiveOrderState);
}
