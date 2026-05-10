using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FilmAPI.Model;

public class ShowCancellation
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int ShowId { get; set; }

    [ForeignKey(nameof(ShowId))]
    public Show? Show { get; set; }

    [Required]
    public DateTime CancelledAtUtc { get; set; }

    [Required]
    public int CancelledByUserId { get; set; }

    [ForeignKey(nameof(CancelledByUserId))]
    public User? CancelledByUser { get; set; }

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? PublicMessage { get; set; }

    [MaxLength(1000)]
    public string? InternalNotes { get; set; }

    [Required]
    [MaxLength(40)]
    public string RefundMode { get; set; } = string.Empty;

    [Required]
    public bool EmailRequested { get; set; }

    [MaxLength(200)]
    public string? EmailSubject { get; set; }

    [MaxLength(4000)]
    public string? EmailBody { get; set; }

    [Required]
    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<OrdineRefund> Refunds { get; set; } = new List<OrdineRefund>();
    public ICollection<ManualRefundReview> ManualReviews { get; set; } = new List<ManualRefundReview>();
}
