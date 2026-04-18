namespace FilmAPI.DTO;

public class PayOrdineRequestDTO
{
    public string MetodoPagamento { get; set; } = string.Empty;
    public decimal? ImportoCreditoRichiesto { get; set; }
    public string? IdempotencyKey { get; set; }
}

public class PayOrdineResponseDTO
{
    public string StatoPagamento { get; set; } = string.Empty;
    public bool RequiresCardAction { get; set; }
    public string? Messaggio { get; set; }
    public string? StripePaymentIntentId { get; set; }
    public string? StripeClientSecret { get; set; }
    public OrdineSummaryDTO Ordine { get; set; } = new();
}
