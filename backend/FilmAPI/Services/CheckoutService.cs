using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class CheckoutService : ICheckoutService
{
    private readonly FilmDbContext _db;

    public CheckoutService(FilmDbContext db)
    {
        _db = db;
    }

    public async Task<OrdineSummaryDTO> CreateOrdineAsync(int userId, CreateOrdineRequestDTO dto)
    {
        if (string.IsNullOrWhiteSpace(dto.HoldToken))
            throw new ArgumentException("HoldToken obbligatorio.");

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var statiHold = await _db.ShowPostiStato
            .Include(sps => sps.Show!)
            .ThenInclude(s => s!.Sala)
            .Include(sps => sps.Show!)
            .ThenInclude(s => s!.Film)
            .Include(sps => sps.Show!)
            .ThenInclude(s => s!.Cinema)
            .Where(sps => sps.HoldToken == dto.HoldToken && sps.UserId == userId && sps.Stato == ShowPostoState.Hold)
            .ToListAsync();

        if (statiHold.Count == 0)
            throw new InvalidOperationException("Hold non trovato, scaduto o non appartiene all'utente.");

        var now = DateTime.UtcNow;
        var primoStato = statiHold[0];
        if (primoStato.ScadeAtUtc <= now)
            throw new InvalidOperationException("Hold scaduto.");

        var show = primoStato.Show!;

        var existingOrdine = await _db.Ordini
            .FirstOrDefaultAsync(o => o.HoldToken == dto.HoldToken && o.UserId == userId && o.Stato == OrdineState.Pending);

        if (existingOrdine != null)
        {
            await transaction.CommitAsync();
            return MapToSummary(existingOrdine, show);
        }

        if (!string.IsNullOrWhiteSpace(dto.IdempotencyKey))
        {
            var existingByIdempotency = await _db.Ordini
                .FirstOrDefaultAsync(o => o.IdempotencyKey == dto.IdempotencyKey && o.UserId == userId);

            if (existingByIdempotency != null)
            {
                await transaction.CommitAsync();
                return MapToSummary(existingByIdempotency, show);
            }
        }

        var prezzoPerPosto = show.PrezzoBase + show.SupplementoSala;
        var numeroBiglietti = statiHold.Count;
        var totaleLordo = prezzoPerPosto * numeroBiglietti;

        var codiceOrdine = $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8]}";

        var ordine = new Ordine
        {
            CodiceOrdine = codiceOrdine,
            UserId = userId,
            ShowId = show.Id,
            CinemaId = show.CinemaId,
            SalaId = show.SalaId,
            FilmId = show.FilmId,
            HoldToken = dto.HoldToken,
            NumeroBiglietti = numeroBiglietti,
            TotaleLordo = totaleLordo,
            ImportoCredito = 0,
            ImportoCarta = totaleLordo,
            IdempotencyKey = dto.IdempotencyKey,
            Stato = OrdineState.Pending,
            CreatedAtUtc = now
        };

        _db.Ordini.Add(ordine);
        await _db.SaveChangesAsync();

        foreach (var stato in statiHold)
        {
            stato.OrdineId = ordine.Id;
            stato.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return MapToSummary(ordine, show);
    }

    public async Task<List<OrdineSummaryDTO>> GetOrdiniByUserAsync(int userId)
    {
        var ordini = await _db.Ordini
            .Include(o => o.Show!)
            .ThenInclude(s => s!.Film)
            .Include(o => o.Show!)
            .ThenInclude(s => s!.Cinema)
            .Include(o => o.Show!)
            .ThenInclude(s => s!.Sala)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync();

        return ordini.Select(o => MapToSummary(o, o.Show!)).ToList();
    }

    public async Task<OrdineSummaryDTO?> GetOrdineByIdAsync(int orderId, int userId)
    {
        var ordine = await _db.Ordini
            .Include(o => o.Show!)
            .ThenInclude(s => s!.Film)
            .Include(o => o.Show!)
            .ThenInclude(s => s!.Cinema)
            .Include(o => o.Show!)
            .ThenInclude(s => s!.Sala)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

        if (ordine == null)
            return null;

        return MapToSummary(ordine, ordine.Show!);
    }

    private static OrdineSummaryDTO MapToSummary(Ordine ordine, Show show)
    {
        return new OrdineSummaryDTO
        {
            Id = ordine.Id,
            CodiceOrdine = ordine.CodiceOrdine,
            ShowId = ordine.ShowId,
            FilmTitolo = show.Film?.Titolo ?? string.Empty,
            CinemaNome = show.Cinema?.Nome ?? string.Empty,
            SalaNome = show.Sala?.Nome ?? $"Sala {show.Sala?.NumeroProgressivo}",
            StartAtUtc = show.StartAtUtc,
            NumeroBiglietti = ordine.NumeroBiglietti,
            TotaleLordo = ordine.TotaleLordo,
            ImportoCredito = ordine.ImportoCredito,
            ImportoCarta = ordine.ImportoCarta,
            Stato = ordine.Stato.ToString(),
            CreatedAtUtc = ordine.CreatedAtUtc,
            PaidAtUtc = ordine.PaidAtUtc
        };
    }
}
