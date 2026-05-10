using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FilmAPI.Model;

public class OrdineRefund
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int ShowCancellationId { get; set; }

    [ForeignKey(nameof(ShowCancellationId))]
    public ShowCancellation? ShowCancellation { get; set; }

    [Required]
    public int OrdineId { get; set; }

    [ForeignKey(nameof(OrdineId))]
    public Ordine? Ordine { get; set; }

    [Required]
    public int UserId { get; set; }

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    [Required]
    public RefundStatus Status { get; set; }

    [Required]
    [MaxLength(30)]
    public string Metodo { get; set; } = string.Empty;

    [Required]
    [Column(TypeName = "decimal(10,2)")]
    public decimal ImportoCarta { get; set; }

    [Required]
    [Column(TypeName = "decimal(10,2)")]
    public decimal ImportoCredito { get; set; }

    [Required]
    [Column(TypeName = "decimal(10,2)")]
    public decimal ImportoTotale { get; set; }

    [MaxLength(120)]
    public string? StripePaymentIntentId { get; set; }

    [MaxLength(120)]
    public string? StripeRefundId { get; set; }

    [MaxLength(40)]
    public string? StripeRefundStatus { get; set; }

    public int? CreditRefundMovementId { get; set; }

    [ForeignKey(nameof(CreditRefundMovementId))]
    public MovimentoCredito? CreditRefundMovement { get; set; }

    [MaxLength(1000)]
    public string? FailureMessage { get; set; }

    [Required]
    public int RetryCount { get; set; }

    [Required]
    public DateTime CreatedAtUtc { get; set; }

    public DateTime? ProcessedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public DateTime? LastAttemptAtUtc { get; set; }

    [Required]
    public int CreatedByUserId { get; set; }

    [ForeignKey(nameof(CreatedByUserId))]
    public User? CreatedByUser { get; set; }

    public DateTime? EmailSentAtUtc { get; set; }

    [MaxLength(1000)]
    public string? EmailLastError { get; set; }

    public int EmailRetryCount { get; set; }
}
