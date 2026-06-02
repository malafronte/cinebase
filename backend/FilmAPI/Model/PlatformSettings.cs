using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FilmAPI.Model;

public class PlatformSettings
{
    [Key]
    public int Id { get; set; }

    [Required]
    [Column(TypeName = "decimal(10,2)")]
    public decimal DefaultBaseTicketPrice { get; set; } = 8.50m;

    [Required]
    public int DefaultBufferMinutes { get; set; } = 15;

    [Required]
    [Column(TypeName = "decimal(5,2)")]
    public decimal VipSurchargePercent { get; set; } = 20m;

    [Required]
    [Column(TypeName = "decimal(5,2)")]
    public decimal AccessDiscountPercent { get; set; } = 20m;

    public int RegistiRecentiGiorni { get; set; } = 30;

    public int ShowPurchaseLockMinutes { get; set; } = 0;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
