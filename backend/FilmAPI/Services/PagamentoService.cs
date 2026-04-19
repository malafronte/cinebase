using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FilmAPI.Services;

public class PagamentoService : IPagamentoService
{
    private readonly FilmDbContext _db;
    private readonly IStripePaymentGateway _stripeGateway;
    private readonly ICreditoService _creditoService;
    private readonly ICheckoutService _checkoutService;
    private readonly IBigliettoService _bigliettoService;
    private readonly IPdfService _pdfService;
    private readonly IEmailService _emailService;
    private readonly ILogger<PagamentoService> _logger;

    public PagamentoService(
        FilmDbContext db,
        IStripePaymentGateway stripeGateway,
        ICreditoService creditoService,
        ICheckoutService checkoutService,
        IBigliettoService bigliettoService,
        IPdfService pdfService,
        IEmailService emailService,
        ILogger<PagamentoService> logger)
    {
        _db = db;
        _stripeGateway = stripeGateway;
        _creditoService = creditoService;
        _checkoutService = checkoutService;
        _bigliettoService = bigliettoService;
        _pdfService = pdfService;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<PayOrdineResponseDTO> PayOrdineAsync(int userId, int orderId, PayOrdineRequestDTO dto, string? idempotencyKey)
    {
        var metodo = NormalizePaymentMethod(dto.MetodoPagamento);
        var ordine = await LoadOrderAsync(orderId);

        if (ordine is null || ordine.UserId != userId)
            throw new KeyNotFoundException("Ordine non trovato.");

        if (ordine.Stato == OrdineState.Paid)
        {
            await TrySendOrderTicketsEmailAsync(ordine.Id);
            return new PayOrdineResponseDTO
            {
                StatoPagamento = "Paid",
                Ordine = await GetOrderSummaryAsync(ordine.Id, ordine.UserId),
                StripePaymentIntentId = ordine.StripePaymentIntentId
            };
        }

        if (ordine.Stato != OrdineState.Pending)
            throw new InvalidOperationException("L'ordine non e pagabile nello stato corrente.");

        var holdStates = await LoadOrderHoldStatesAsync(ordine.Id);
        ValidateHoldStatesForPendingPayment(ordine, holdStates);

        var total = CalculateTotal(ordine.Show!, holdStates.Count);
        var split = ComputePaymentSplit(metodo, total, ordine.User!.CreditoResiduo, dto.ImportoCreditoRichiesto);

        if (!string.IsNullOrWhiteSpace(ordine.StripePaymentIntentId)
            && (ordine.ImportoCarta != split.ImportoCarta || ordine.ImportoCredito != split.ImportoCredito))
        {
            throw new InvalidOperationException("Esiste gia un tentativo di pagamento carta per questo ordine con uno split diverso.");
        }

        ordine.TotaleLordo = total;
        ordine.NumeroBiglietti = holdStates.Count;
        ordine.ImportoCredito = split.ImportoCredito;
        ordine.ImportoCarta = split.ImportoCarta;
        await _db.SaveChangesAsync();

        if (split.ImportoCarta == 0)
        {
            await FinalizePaidOrderAsync(ordine.Id, null);
            await TrySendOrderTicketsEmailAsync(ordine.Id);
            return new PayOrdineResponseDTO
            {
                StatoPagamento = "Paid",
                Ordine = await GetOrderSummaryAsync(ordine.Id, ordine.UserId)
            };
        }

        StripePaymentIntentSnapshot paymentIntent;
        if (string.IsNullOrWhiteSpace(ordine.StripePaymentIntentId))
        {
            paymentIntent = await _stripeGateway.CreatePaymentIntentAsync(
                new StripeCreatePaymentIntentRequest
                {
                    OrderId = ordine.Id,
                    OrderCode = ordine.CodiceOrdine,
                    UserId = ordine.UserId,
                    ShowId = ordine.ShowId,
                    Amount = split.ImportoCarta
                },
                BuildStripeIdempotencyKey(orderId, idempotencyKey));

            ordine.StripePaymentIntentId = paymentIntent.Id;
            await _db.SaveChangesAsync();
        }
        else
        {
            paymentIntent = await _stripeGateway.GetPaymentIntentAsync(ordine.StripePaymentIntentId);
        }

        if (IsSucceeded(paymentIntent.Status))
        {
            await FinalizePaidOrderAsync(ordine.Id, paymentIntent.Id);
            await TrySendOrderTicketsEmailAsync(ordine.Id);
            return new PayOrdineResponseDTO
            {
                StatoPagamento = "Paid",
                Ordine = await GetOrderSummaryAsync(ordine.Id, ordine.UserId),
                StripePaymentIntentId = paymentIntent.Id
            };
        }

        if (IsCanceled(paymentIntent.Status))
        {
            ordine.Stato = OrdineState.Cancelled;
            await _db.SaveChangesAsync();

            return new PayOrdineResponseDTO
            {
                StatoPagamento = paymentIntent.Status,
                Messaggio = "Il pagamento carta risulta annullato.",
                StripePaymentIntentId = paymentIntent.Id,
                Ordine = await GetOrderSummaryAsync(ordine.Id, ordine.UserId)
            };
        }

        return new PayOrdineResponseDTO
        {
            StatoPagamento = paymentIntent.Status,
            RequiresCardAction = true,
            Messaggio = "Confermare il pagamento carta con Stripe e richiamare l'endpoint per la finalizzazione.",
            StripePaymentIntentId = paymentIntent.Id,
            StripeClientSecret = paymentIntent.ClientSecret,
            Ordine = await GetOrderSummaryAsync(ordine.Id, ordine.UserId)
        };
    }

    public async Task HandleStripeWebhookAsync(string payload, string? signatureHeader)
    {
        var stripeEvent = _stripeGateway.ParseWebhookEvent(payload, signatureHeader);
        var paymentIntentId = stripeEvent.PaymentIntent.Id;

        var orderId = TryGetOrderId(stripeEvent.PaymentIntent.Metadata);
        var ordine = orderId.HasValue
            ? await LoadOrderAsync(orderId.Value)
            : await _db.Ordini
                .Include(o => o.User)
                .Include(o => o.Show)
                .FirstOrDefaultAsync(o => o.StripePaymentIntentId == paymentIntentId);

        if (ordine is null)
            return;

        switch (stripeEvent.EventType)
        {
            case "payment_intent.succeeded":
                await FinalizePaidOrderAsync(ordine.Id, paymentIntentId);
                await TrySendOrderTicketsEmailAsync(ordine.Id);
                break;

            case "payment_intent.payment_failed":
                if (ordine.Stato == OrdineState.Pending)
                {
                    ordine.Stato = OrdineState.Failed;
                    await _db.SaveChangesAsync();
                }
                break;

            case "payment_intent.canceled":
                if (ordine.Stato == OrdineState.Pending)
                {
                    ordine.Stato = OrdineState.Cancelled;
                    await _db.SaveChangesAsync();
                }
                break;
        }
    }

    public async Task<OrdineSummaryDTO> CancelPendingOrdineAsync(int userId, int orderId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var ordine = await _db.Ordini
            .Include(o => o.Show!)
                .ThenInclude(s => s!.Film)
            .Include(o => o.Show!)
                .ThenInclude(s => s!.Cinema)
            .Include(o => o.Show!)
                .ThenInclude(s => s!.Sala)
            .Include(o => o.Biglietti)
                .ThenInclude(b => b.SalaPosto)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

        if (ordine is null)
            throw new KeyNotFoundException("Ordine non trovato.");

        if (ordine.Stato == OrdineState.Paid)
            throw new InvalidOperationException("L'ordine e gia stato pagato e non puo essere annullato da questa schermata.");

        if (ordine.Stato != OrdineState.Pending)
            throw new InvalidOperationException("L'ordine non e annullabile nello stato corrente.");

        var holdStates = await _db.ShowPostiStato
            .Where(s => s.OrdineId == orderId)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var holdState in holdStates)
        {
            _db.ShowPostiStato.Remove(holdState);
        }

        ordine.Stato = OrdineState.Cancelled;
        ordine.StripePaymentIntentId = null;
        ordine.ImportoCarta = 0m;
        ordine.ImportoCredito = 0m;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetOrderSummaryAsync(orderId, userId)
            ?? throw new KeyNotFoundException("Ordine non trovato dopo annullamento.");
    }

    private async Task FinalizePaidOrderAsync(int orderId, string? paymentIntentId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var ordine = await _db.Ordini
            .Include(o => o.User)
            .Include(o => o.Show)
            .ThenInclude(s => s!.Sala)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (ordine is null)
            throw new KeyNotFoundException("Ordine non trovato.");

        if (ordine.Stato == OrdineState.Paid)
        {
            await transaction.CommitAsync();
            return;
        }

        if (ordine.Stato != OrdineState.Pending)
            throw new InvalidOperationException("L'ordine non puo essere finalizzato nello stato corrente.");

        var holdStates = await _db.ShowPostiStato
            .Include(s => s.SalaPosto)
            .Where(s => s.OrdineId == orderId)
            .OrderBy(s => s.SalaPostoId)
            .ToListAsync();

        ValidateHoldStatesForFinalization(ordine, holdStates);

        var now = DateTime.UtcNow;
        var total = CalculateTotal(ordine.Show!, holdStates.Count);
        ordine.TotaleLordo = total;
        ordine.NumeroBiglietti = holdStates.Count;
        ordine.StripePaymentIntentId ??= paymentIntentId;

        if (ordine.ImportoCredito > 0)
        {
            await _creditoService.ApplyOrderDebitAsync(
                ordine.UserId,
                ordine.Id,
                ordine.ImportoCredito,
                $"Addebito credito per ordine {ordine.CodiceOrdine}");
        }

        foreach (var holdState in holdStates)
        {
            holdState.Stato = ShowPostoState.Sold;
            holdState.HoldToken = null;
            holdState.ScadeAtUtc = null;
            holdState.UpdatedAtUtc = now;
            holdState.OrdineId = ordine.Id;
        }

        ordine.Stato = OrdineState.Paid;
        ordine.PaidAtUtc ??= now;

        await _bigliettoService.EmitTicketsForOrderAsync(ordine.Id);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task TrySendOrderTicketsEmailAsync(int orderId)
    {
        var ordine = await _db.Ordini
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (ordine is null || ordine.Stato != OrdineState.Paid || ordine.TicketEmailSentAtUtc.HasValue)
            return;

        try
        {
            var ticketDocument = await _bigliettoService.GetOrderTicketDocumentAsync(orderId);
            var pdfBytes = _pdfService.GenerateOrderTicketsPdf(ticketDocument);
            var fileName = $"biglietti-{ticketDocument.CodiceOrdine}.pdf";
            var result = await _emailService.SendOrderTicketsAsync(ticketDocument, pdfBytes, fileName);

            if (result.Success)
            {
                ordine.TicketEmailSentAtUtc = result.SentAtUtc ?? DateTime.UtcNow;
                ordine.TicketEmailLastError = null;
            }
            else
            {
                ordine.TicketEmailLastError = TruncateEmailError(result.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invio email ticket fallito per ordine {OrderId}", orderId);
            ordine.TicketEmailLastError = TruncateEmailError(ex.Message);
        }

        await _db.SaveChangesAsync();
    }

    private async Task<OrdineSummaryDTO> GetOrderSummaryAsync(int orderId, int userId)
    {
        return await _checkoutService.GetOrdineByIdAsync(orderId, userId)
            ?? throw new KeyNotFoundException("Ordine non trovato.");
    }

    private async Task<Ordine?> LoadOrderAsync(int orderId)
    {
        return await _db.Ordini
            .Include(o => o.User)
            .Include(o => o.Show)
            .ThenInclude(s => s!.Sala)
            .FirstOrDefaultAsync(o => o.Id == orderId);
    }

    private async Task<List<ShowPostoStato>> LoadOrderHoldStatesAsync(int orderId)
    {
        return await _db.ShowPostiStato
            .Include(s => s.SalaPosto)
            .Where(s => s.OrdineId == orderId)
            .OrderBy(s => s.SalaPostoId)
            .ToListAsync();
    }

    private static string NormalizePaymentMethod(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return normalized switch
        {
            "carta" or "card" => "card",
            "credito" or "credit" => "credit",
            "misto" or "mixed" => "mixed",
            _ => throw new ArgumentException("MetodoPagamento non supportato. Usare Carta, Credito o Misto.")
        };
    }

    private static (decimal ImportoCredito, decimal ImportoCarta) ComputePaymentSplit(string metodo, decimal total, decimal availableCredit, decimal? requestedCredit)
    {
        return metodo switch
        {
            "card" => (0m, total),
            "credit" => availableCredit >= total
                ? (total, 0m)
                : throw new InvalidOperationException("Credito insufficiente per completare il pagamento."),
            "mixed" => ComputeMixedSplit(total, availableCredit, requestedCredit),
            _ => throw new ArgumentException("MetodoPagamento non supportato.")
        };
    }

    private static (decimal ImportoCredito, decimal ImportoCarta) ComputeMixedSplit(decimal total, decimal availableCredit, decimal? requestedCredit)
    {
        if (!requestedCredit.HasValue)
            throw new ArgumentException("ImportoCreditoRichiesto obbligatorio per il pagamento misto.");

        var credit = decimal.Round(requestedCredit.Value, 2, MidpointRounding.AwayFromZero);
        if (credit <= 0 || credit >= total)
            throw new ArgumentException("ImportoCreditoRichiesto deve essere maggiore di zero e inferiore al totale ordine.");

        if (availableCredit < credit)
            throw new InvalidOperationException("Credito insufficiente per completare il pagamento misto.");

        return (credit, total - credit);
    }

    private static void ValidateHoldStatesForPendingPayment(Ordine ordine, List<ShowPostoStato> holdStates)
    {
        if (holdStates.Count == 0)
            throw new InvalidOperationException("Ordine privo di posti in hold associati.");

        var now = DateTime.UtcNow;
        foreach (var holdState in holdStates)
        {
            if (holdState.UserId != ordine.UserId)
                throw new InvalidOperationException("I posti in hold non appartengono all'utente dell'ordine.");

            if (holdState.Stato == ShowPostoState.Sold)
                continue;

            if (holdState.Stato != ShowPostoState.Hold || holdState.ScadeAtUtc <= now)
                throw new InvalidOperationException("Uno o piu posti in hold non sono piu validi per il pagamento.");
        }
    }

    private static void ValidateHoldStatesForFinalization(Ordine ordine, List<ShowPostoStato> holdStates)
    {
        ValidateHoldStatesForPendingPayment(ordine, holdStates);
    }

    private static decimal CalculateTotal(Show show, int numberOfSeats)
    {
        return (TicketPriceNormalizer.NormalizeUnitPrice(show.PrezzoBase)
            + TicketPriceNormalizer.NormalizeUnitPrice(show.SupplementoSala)) * numberOfSeats;
    }

    private static bool IsSucceeded(string? status)
    {
        return string.Equals(status, "succeeded", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCanceled(string? status)
    {
        return string.Equals(status, "canceled", StringComparison.OrdinalIgnoreCase);
    }

    private static int? TryGetOrderId(Dictionary<string, string> metadata)
    {
        if (metadata.TryGetValue("orderId", out var orderIdRaw) && int.TryParse(orderIdRaw, out var orderId))
            return orderId;

        return null;
    }

    private static string BuildStripeIdempotencyKey(int orderId, string? idempotencyKey)
    {
        return string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"checkout-order-{orderId}"
            : $"checkout-order-{orderId}-{idempotencyKey.Trim()}";
    }

    private static string? TruncateEmailError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return "Invio email non riuscito.";

        var normalized = error.Trim();
        return normalized.Length <= 1000 ? normalized : normalized[..1000];
    }
}
