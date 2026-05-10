using System.ComponentModel.DataAnnotations;

namespace FilmAPI.DTO;

public class UserAdminDTO
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string Cognome { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string Ruolo { get; set; } = string.Empty;
    public DateTime DataRegistrazione { get; set; }
}

public class AdminUserListItemDTO
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string Cognome { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string Ruolo { get; set; } = string.Empty;
    public DateTime DataRegistrazione { get; set; }
    public bool IsDisabled { get; set; }
    public bool LocalCredentialsEnabled { get; set; }
    public int AuthVersion { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    public string? LastLoginProvider { get; set; }
    public DateTime? AnonymizedAtUtc { get; set; }
    public List<string> ExternalProviders { get; set; } = new();
}

public class AdminUserPagedResultDTO
{
    public List<AdminUserListItemDTO> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
}

public class CreateAdminUserInviteDTO
{
    [Required]
    [EmailAddress]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Nome { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Cognome { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(PowerUser|Admin)$")]
    public string Ruolo { get; set; } = string.Empty;
}

public class AdminUserSecurityDTO
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string Cognome { get; set; } = string.Empty;
    public string Ruolo { get; set; } = string.Empty;
    public bool IsDisabled { get; set; }
    public bool LocalCredentialsEnabled { get; set; }
    public bool MustChangePassword { get; set; }
    public int AuthVersion { get; set; }
    public DateTime? PasswordChangedAtUtc { get; set; }
    public DateTime? EmailVerifiedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    public string? LastLoginProvider { get; set; }
    public DateTime DataRegistrazione { get; set; }
    public DateTime? AnonymizedAtUtc { get; set; }
    public List<ExternalLoginInfoDTO> ExternalLogins { get; set; } = new();
}

public class UpdateRuoloDTO
{
    [Required]
    [RegularExpression("^(User|PowerUser|Admin)$")]
    public string NuovoRuolo { get; set; } = string.Empty;
}
