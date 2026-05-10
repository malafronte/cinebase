namespace FilmAPI.DTO;

public class ShowCancellationPreviewItemDTO
{
    public int OrdineId { get; set; }
    public string CodiceOrdine { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? UserNome { get; set; }
    public int NumeroBiglietti { get; set; }
    public string StatoOrdine { get; set; } = string.Empty;
    public decimal ImportoCarta { get; set; }
    public decimal ImportoCredito { get; set; }
    public decimal TotaleLordo { get; set; }
    public bool HasValidatedTickets { get; set; }
    public bool HasPaymentIntent { get; set; }
    public string? PaymentIntentId { get; set; }
    public List<string> WarningReasons { get; set; } = new();
}

public class ShowCancellationPreviewDTO
{
    public int ShowId { get; set; }
    public string? FilmTitolo { get; set; }
    public string? CinemaNome { get; set; }
    public string? SalaNome { get; set; }
    public DateTime StartAtUtc { get; set; }
    public string ShowState { get; set; } = string.Empty;
    public bool CanCancel { get; set; }
    public List<string> BlockingReasons { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public int PaidOrdersCount { get; set; }
    public int PendingOrdersCount { get; set; }
    public int CheckoutInProgressOrdersCount { get; set; }
    public int IssuedTicketsCount { get; set; }
    public int ValidatedTicketsCount { get; set; }
    public decimal CardRefundTotal { get; set; }
    public decimal CreditRefundTotal { get; set; }
    public decimal TotalRefundAmount { get; set; }
    public int EmailRecipientsCount { get; set; }
    public int ManualReviewCount { get; set; }
    public List<string> ManualReviewReasons { get; set; } = new();
    public List<ShowCancellationPreviewItemDTO> Items { get; set; } = new();
}

public class ShowCancellationRequestDTO
{
    public string Reason { get; set; } = string.Empty;
    public string? PublicMessage { get; set; }
    public string? InternalNotes { get; set; }
    public bool ProcessRefundsNow { get; set; }
    public bool SendEmail { get; set; }
    public string? EmailSubject { get; set; }
    public string? EmailBody { get; set; }
    public bool ConfirmPaidTickets { get; set; }
}

public class ShowCancellationResultDTO
{
    public int CancellationId { get; set; }
    public string ShowState { get; set; } = string.Empty;
    public int TicketsCancelledCount { get; set; }
    public int OrdersCancelledCount { get; set; }
    public int RefundsPendingCount { get; set; }
    public int RefundsCompletedCount { get; set; }
    public int RefundsFailedCount { get; set; }
    public int EmailsSentCount { get; set; }
    public int EmailsFailedCount { get; set; }
    public int ManualReviewCount { get; set; }
    public List<string> Warnings { get; set; } = new();
}

public class ShowCancellationDetailDTO
{
    public int Id { get; set; }
    public int ShowId { get; set; }
    public string? FilmTitolo { get; set; }
    public string? CinemaNome { get; set; }
    public DateTime CancelledAtUtc { get; set; }
    public string CancelledByName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string? PublicMessage { get; set; }
    public string? InternalNotes { get; set; }
    public string RefundMode { get; set; } = string.Empty;
    public bool EmailRequested { get; set; }
    public string? EmailSubject { get; set; }
    public List<OrdineRefundDTO> Refunds { get; set; } = new();
    public int ManualReviewCount { get; set; }
}

public class OrdineRefundDTO
{
    public int Id { get; set; }
    public int OrdineId { get; set; }
    public string CodiceOrdine { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Metodo { get; set; } = string.Empty;
    public decimal ImportoCarta { get; set; }
    public decimal ImportoCredito { get; set; }
    public decimal ImportoTotale { get; set; }
    public string? StripeRefundId { get; set; }
    public string? StripeRefundStatus { get; set; }
    public string? FailureMessage { get; set; }
    public int RetryCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? LastAttemptAtUtc { get; set; }
    public bool EmailSent { get; set; }
    public string? EmailLastError { get; set; }
    public int EmailRetryCount { get; set; }
}

public class ManualRefundReviewListDTO
{
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public List<ManualRefundReviewItemDTO> Items { get; set; } = new();
}

public class ManualRefundReviewItemDTO
{
    public int ReviewId { get; set; }
    public int ShowCancellationId { get; set; }
    public int OrdineId { get; set; }
    public string CodiceOrdine { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? UserNome { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Resolution { get; set; }
    public string? ResolutionNotes { get; set; }
    public string? FilmTitolo { get; set; }
    public string? CinemaNome { get; set; }
    public DateTime ShowStartAtUtc { get; set; }
    public int TicketsIssuedCount { get; set; }
    public int TicketsValidatedCount { get; set; }
    public int TicketsCancelledCount { get; set; }
    public decimal CardAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? StripePaymentIntentId { get; set; }
    public string? StripeRefundId { get; set; }
    public string? StripeRefundStatus { get; set; }
    public string? FailureMessage { get; set; }
    public bool EmailSent { get; set; }
    public int? ReviewedByOperatorId { get; set; }
    public string? ReviewedByOperatorName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}

public class ResolveManualRefundReviewDTO
{
    public string Decision { get; set; } = string.Empty;
    public string? ResolutionNotes { get; set; }
    public bool SendEmail { get; set; }
}

public class ManualRefundReviewResultDTO
{
    public int ReviewId { get; set; }
    public string Decision { get; set; } = string.Empty;
    public string? RefundStatus { get; set; }
    public string? EmailStatus { get; set; }
    public List<string> Warnings { get; set; } = new();
}

public class ShowCancellationEmailDTO
{
    public int OrdineId { get; set; }
    public string CodiceOrdine { get; set; } = string.Empty;
    public string RecipientEmail { get; set; } = string.Empty;
    public string? RecipientNome { get; set; }
    public string FilmTitolo { get; set; } = string.Empty;
    public string CinemaNome { get; set; } = string.Empty;
    public string SalaNome { get; set; } = string.Empty;
    public DateTime StartAtUtc { get; set; }
    public List<string> TicketCodes { get; set; } = new();
    public int NumeroBiglietti { get; set; }
    public decimal ImportoCarta { get; set; }
    public decimal ImportoCredito { get; set; }
    public decimal ImportoTotale { get; set; }
    public string? RefundStatusMessage { get; set; }
    public string? PublicMessage { get; set; }
    public string? CustomSubject { get; set; }
    public string? CustomBody { get; set; }
}
