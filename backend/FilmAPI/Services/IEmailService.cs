using FilmAPI.DTO;

namespace FilmAPI.Services;

public class EmailSendResult
{
    public bool Success { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? ErrorMessage { get; set; }
}

public interface IEmailService
{
    Task<EmailSendResult> SendOrderTicketsAsync(OrdineTicketDocumentDTO orderDocument, byte[] pdfBytes, string fileName, CancellationToken cancellationToken = default);
    Task<EmailSendResult> SendShowCancellationAsync(ShowCancellationEmailDTO emailDto, CancellationToken cancellationToken = default);
}
