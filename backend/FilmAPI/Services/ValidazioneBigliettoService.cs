using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class ValidazioneBigliettoService : IValidazioneBigliettoService
{
    private readonly FilmDbContext _db;
    private readonly IBigliettoService _bigliettoService;

    public ValidazioneBigliettoService(FilmDbContext db, IBigliettoService bigliettoService)
    {
        _db = db;
        _bigliettoService = bigliettoService;
    }

    public Task<TicketValidationLookupDTO?> GetTicketByCodeAsync(string code)
    {
        return _bigliettoService.GetTicketValidationLookupAsync(code);
    }

    public async Task<TicketValidationResultDTO> ValidateAsync(int operatorUserId, TicketValidationRequestDTO request)
    {
        if (operatorUserId <= 0)
            throw new ArgumentException("Operatore non valido.");

        if (request.CinemaId <= 0)
            throw new ArgumentException("CinemaId non valido.");

        var normalizedCode = NormalizeCode(request.CodiceBiglietto);

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var ticket = await _db.Biglietti
            .Include(b => b.Ordine)
            .Include(b => b.Show)
            .FirstOrDefaultAsync(b => b.CodiceBiglietto.ToUpper() == normalizedCode);

        if (ticket is null)
            throw new KeyNotFoundException("Biglietto non trovato.");

        var ticketCinemaId = ticket.Show?.CinemaId ?? ticket.Ordine?.CinemaId ?? 0;
        if (ticketCinemaId != request.CinemaId)
            throw new InvalidOperationException("Il biglietto appartiene a un cinema diverso da quello operativo selezionato.");

        if (ticket.Stato == BigliettoState.Cancelled)
            throw new InvalidOperationException("Il biglietto risulta annullato e non puo essere validato.");

        if (ticket.Show?.State == ShowState.Cancelled)
            throw new InvalidOperationException("Lo spettacolo di questo biglietto è stato annullato e non può essere validato.");

        if (ticket.Stato == BigliettoState.Validated || ticket.ValidatoAtUtc.HasValue)
            throw new InvalidOperationException("Il biglietto risulta gia validato.");

        ticket.Stato = BigliettoState.Validated;
        ticket.ValidatoAtUtc = DateTime.UtcNow;
        ticket.ValidatoDaUserId = operatorUserId;
        ticket.ValidatoCinemaId = request.CinemaId;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        var lookup = await _bigliettoService.GetTicketValidationLookupAsync(ticket.CodiceBiglietto)
            ?? throw new KeyNotFoundException("Biglietto non trovato.");

        return new TicketValidationResultDTO
        {
            Success = true,
            Message = "Biglietto validato con successo.",
            Ticket = lookup
        };
    }

    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("CodiceBiglietto obbligatorio.");

        return code.Trim().ToUpperInvariant();
    }
}
