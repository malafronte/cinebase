using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FilmAPI.Model;

public class ManualRefundReview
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
    [MaxLength(80)]
    public string ReasonCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string Status { get; set; } = string.Empty;

    [MaxLength(40)]
    public string? Resolution { get; set; }

    [MaxLength(1000)]
    public string? ResolutionNotes { get; set; }

    [Required]
    public DateTime CreatedAtUtc { get; set; }

    [Required]
    public int CreatedByUserId { get; set; }

    [ForeignKey(nameof(CreatedByUserId))]
    public User? CreatedByUser { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public int? ReviewedByUserId { get; set; }

    [ForeignKey(nameof(ReviewedByUserId))]
    public User? ReviewedByUser { get; set; }

    public int? ReviewedByOperatorId { get; set; }

    [ForeignKey(nameof(ReviewedByOperatorId))]
    public User? ReviewedByOperator { get; set; }
}
