namespace FilmAPI.DTO;

public record TokenCreationContext(string? RequestIp, string? UserAgent);

public class ForgotPasswordRequestDTO
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequestDTO
{
    [System.ComponentModel.DataAnnotations.Required]
    public string Token { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(8)]
    public string NewPassword { get; set; } = string.Empty;
}

public class ChangePasswordRequestDTO
{
    [System.ComponentModel.DataAnnotations.Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(8)]
    public string NewPassword { get; set; } = string.Empty;
}

public class SetPasswordRequestDTO
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(8)]
    public string NewPassword { get; set; } = string.Empty;
}

public class AccountSecurityDTO
{
    public bool LocalCredentialsEnabled { get; set; }
    public DateTime? PasswordChangedAtUtc { get; set; }
    public bool MustChangePassword { get; set; }
    public int AuthVersion { get; set; }
    public bool IsDisabled { get; set; }
    public DateTime? AnonymizedAtUtc { get; set; }
    public DateTime? EmailVerifiedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    public string? LastLoginProvider { get; set; }
    public List<ExternalLoginInfoDTO> ExternalLogins { get; set; } = new();
}

public class ExternalLoginInfoDTO
{
    public string Provider { get; set; } = string.Empty;
    public string? ProviderTenantId { get; set; }
    public DateTime LinkedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}
