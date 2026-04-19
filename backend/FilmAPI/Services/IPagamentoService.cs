using FilmAPI.DTO;

namespace FilmAPI.Services;

public interface IPagamentoService
{
    Task<PayOrdineResponseDTO> PayOrdineAsync(int userId, int orderId, PayOrdineRequestDTO dto, string? idempotencyKey);
    Task<OrdineSummaryDTO> CancelPendingOrdineAsync(int userId, int orderId);
    Task HandleStripeWebhookAsync(string payload, string? signatureHeader);
}
