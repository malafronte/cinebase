using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FilmAPI.Model;

public class User
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string NormalizedEmail { get; set; } = string.Empty;

    public string? PasswordHash { get; set; }

    [Required]
    public bool LocalCredentialsEnabled { get; set; } = true;

    public DateTime? EmailVerifiedAtUtc { get; set; }

    public DateTime? PasswordChangedAtUtc { get; set; }

    [Required]
    public bool MustChangePassword { get; set; } = false;

    [Required]
    public int AuthVersion { get; set; } = 0;

    public DateTime? LastLoginAtUtc { get; set; }

    [MaxLength(30)]
    public string? LastLoginProvider { get; set; }

    [Required]
    public bool IsDisabled { get; set; } = false;

    public DateTime? AnonymizedAtUtc { get; set; }

    [MaxLength(50)]
    public string? PrivacyPolicyVersion { get; set; }

    public DateTime? PrivacyPolicyAcceptedAtUtc { get; set; }

    [MaxLength(50)]
    public string? TermsAcceptedVersion { get; set; }

    public DateTime? TermsAcceptedAtUtc { get; set; }

    [Required]
    [MaxLength(100)]
    public string Nome { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Cognome { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? Telefono { get; set; }

    [Required]
    public UserRole Ruolo { get; set; }

    [Required]
    public DateTime DataRegistrazione { get; set; }

    public int? CinemaPreferitoId { get; set; }

    [ForeignKey(nameof(CinemaPreferitoId))]
    public Cinema? CinemaPreferito { get; set; }

    [Required]
    [Column(TypeName = "decimal(10,2)")]
    public decimal CreditoResiduo { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<Ordine> Ordini { get; set; } = new List<Ordine>();
    public ICollection<Biglietto> Biglietti { get; set; } = new List<Biglietto>();
    public ICollection<UserExternalLogin> ExternalLogins { get; set; } = new List<UserExternalLogin>();
    public ICollection<AccountActionToken> AccountActionTokens { get; set; } = new List<AccountActionToken>();
    public ICollection<UserSecurityAuditLog> SecurityAuditLogs { get; set; } = new List<UserSecurityAuditLog>();
    public ICollection<UserCinemaAssignment> CinemaAssignments { get; set; } = new List<UserCinemaAssignment>();
}
