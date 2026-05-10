using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IShowCancellationService
{
    Task<ShowCancellationPreviewDTO> PreviewCancellationAsync(int showId, int actorUserId, UserRole actorRole);
    Task<ShowCancellationResultDTO> CancelShowAsync(int showId, ShowCancellationRequestDTO request, int actorUserId, UserRole actorRole);
    Task<ShowCancellationResultDTO> ProcessRefundsAsync(int cancellationId, int actorUserId, UserRole actorRole);
    Task<ShowCancellationResultDTO> RetryFailedRefundsAsync(int cancellationId, int actorUserId, UserRole actorRole);
    Task<ShowCancellationResultDTO> RetryFailedEmailsAsync(int cancellationId, int actorUserId, UserRole actorRole);
    Task<ShowCancellationDetailDTO?> GetCancellationAsync(int cancellationId);
    Task<ManualRefundReviewListDTO> GetManualReviewsAsync(int? showCancellationId, string? reasonCode, string? status, string? search, int page, int pageSize, int actorUserId, UserRole actorRole);
    Task<ManualRefundReviewResultDTO> ResolveManualReviewAsync(int reviewId, ResolveManualRefundReviewDTO request, int actorUserId, UserRole actorRole);
}
