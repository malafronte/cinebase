using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FilmAPI.Services;

public partial class AuthService : IAuthService
{
    private readonly FilmDbContext _context;
    private readonly IAccountTokenService _tokenService;
    private readonly IAccountEmailService _emailService;
    private readonly IUserSecurityAuditService _auditService;
    private readonly JwtAuthSettings _jwtSettings;
    private const string DefaultDeviceId = "web-default";

    public AuthService(
        FilmDbContext context,
        IAccountTokenService tokenService,
        IAccountEmailService emailService,
        IUserSecurityAuditService auditService,
        JwtAuthSettings jwtSettings)
    {
        _context = context;
        _tokenService = tokenService;
        _emailService = emailService;
        _auditService = auditService;
        _jwtSettings = jwtSettings;
    }

    public async Task<RegisterResponseDTO> RegisterAsync(RegisterRequestDTO dto, TokenCreationContext context)
    {
        ValidateNewPassword(dto.Password);

        var email = dto.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();

        var exists = await _context.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail);
        if (exists)
        {
            throw new InvalidOperationException("Email già registrata");
        }

        var now = DateTime.UtcNow;
        var privacyVersion = Environment.GetEnvironmentVariable("PRIVACY_POLICY_VERSION") ?? "2026-05-10-draft-01";
        var termsVersion = Environment.GetEnvironmentVariable("TERMS_CONDITIONS_VERSION") ?? "2026-05-10-draft-01";

        if (!dto.AcceptedPrivacyPolicy)
        {
            throw new InvalidOperationException("Devi accettare l'Informativa Privacy per registrarti");
        }

        if (!dto.AcceptedTerms)
        {
            throw new InvalidOperationException("Devi accettare i Termini e Condizioni per registrarti");
        }

        var user = new User
        {
            Email = email,
            NormalizedEmail = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            Nome = dto.Nome,
            Cognome = dto.Cognome,
            Telefono = dto.Telefono,
            Ruolo = UserRole.User,
            DataRegistrazione = now,
            PrivacyPolicyVersion = privacyVersion,
            PrivacyPolicyAcceptedAtUtc = now,
            TermsAcceptedVersion = termsVersion,
            TermsAcceptedAtUtc = now
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        await SendEmailVerificationAsync(user, context, "EmailVerificationRequested");
        await _auditService.LogAsync("LocalUserRegistered", user.Id, actorUserId: user.Id,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);

        return new RegisterResponseDTO
        {
            Email = user.Email,
            RequiresEmailVerification = true,
            Message = "Ti abbiamo inviato un link di verifica. Conferma la tua email per attivare l'account."
        };
    }

    public async Task<AuthResponseDTO> LoginAsync(LoginRequestDTO dto)
    {
        var normalizedEmail = dto.Email.Trim().ToUpperInvariant();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
        if (user is null)
            throw new UnauthorizedAccessException("Credenziali non valide");

        if (user.IsDisabled || user.AnonymizedAtUtc is not null || !user.LocalCredentialsEnabled || user.PasswordHash == null)
            throw new UnauthorizedAccessException("Credenziali non valide");

        if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
        {
            throw new UnauthorizedAccessException("Credenziali non valide");
        }

        if (user.EmailVerifiedAtUtc is null)
            throw new EmailVerificationRequiredException("Verifica la tua email prima di accedere. Ti possiamo inviare un nuovo link di conferma.");

        user.LastLoginAtUtc = DateTime.UtcNow;
        user.LastLoginProvider = "Local";

        var accessToken = GenerateAccessToken(user);
        var (refreshToken, rawRefreshToken) = await GenerateRefreshTokenAsync(user.Id, dto.DeviceId);
        await _context.SaveChangesAsync();

        return new AuthResponseDTO
        {
            AccessToken = accessToken,
            RefreshToken = rawRefreshToken,
            ExpiresAt = refreshToken.ExpiresAt,
            User = MapUserInfo(user)
        };
    }

    public async Task VerifyEmailAsync(string token, TokenCreationContext context)
    {
        var entity = await _tokenService.ConsumeTokenAsync(token, AccountActionTokenPurpose.EmailVerification);
        if (entity is null)
            throw new InvalidOperationException("Token non valido, scaduto o già utilizzato");

        var user = await _context.Users.FindAsync(entity.UserId)
            ?? throw new InvalidOperationException("Utente non trovato");

        if (user.IsDisabled || user.AnonymizedAtUtc is not null)
            throw new InvalidOperationException("Account non disponibile");

        if (user.EmailVerifiedAtUtc is null)
        {
            user.EmailVerifiedAtUtc = DateTime.UtcNow;
        }

        await _auditService.LogAsync("EmailVerified", user.Id, actorUserId: user.Id,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);
        await _context.SaveChangesAsync();
    }

    public async Task ResendEmailVerificationAsync(string email, TokenCreationContext context)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);

        if (user is null || user.IsDisabled || user.AnonymizedAtUtc is not null || !user.LocalCredentialsEnabled)
            return;

        if (user.EmailVerifiedAtUtc is not null)
            return;

        await SendEmailVerificationAsync(user, context, "EmailVerificationResent");
    }

    public async Task<AuthResponseDTO> RefreshAsync(string refreshToken, string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedAccessException("Refresh token non valido o scaduto");
        }

        var normalizedDeviceId = NormalizeDeviceId(deviceId);
        var storedToken = await FindRefreshTokenAsync(refreshToken, normalizedDeviceId, includeUser: true);

        if (storedToken is null || !storedToken.IsActive)
        {
            throw new UnauthorizedAccessException("Refresh token non valido o scaduto");
        }

        storedToken.RevokedAt = DateTime.UtcNow;

        var (newRefreshToken, rawRefreshToken) = await GenerateRefreshTokenAsync(storedToken.UserId, normalizedDeviceId);
        var accessToken = GenerateAccessToken(storedToken.User!);

        await _context.SaveChangesAsync();

        return new AuthResponseDTO
        {
            AccessToken = accessToken,
            RefreshToken = rawRefreshToken,
            ExpiresAt = newRefreshToken.ExpiresAt,
            User = MapUserInfo(storedToken.User!)
        };
    }

    public async Task<bool> LogoutAsync(string refreshToken, string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return false;
        }

        var normalizedDeviceId = NormalizeDeviceId(deviceId);
        var storedToken = await FindRefreshTokenAsync(refreshToken, normalizedDeviceId, includeUser: false);

        if (storedToken is null)
        {
            return false;
        }

        storedToken.RevokedAt ??= DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<UserInfoDTO?> GetUserByIdAsync(int id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user is null) return null;

        return MapUserInfo(user);
    }

    private string GenerateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("role", user.Ruolo.ToString()),
            new Claim("nome", user.Nome),
            new Claim("auth_version", user.AuthVersion.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<(RefreshToken Token, string RawToken)> GenerateRefreshTokenAsync(int userId, string? deviceId)
    {
        var normalizedDeviceId = NormalizeDeviceId(deviceId);
        var now = DateTime.UtcNow;

        var activeTokensForDevice = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.DeviceId == normalizedDeviceId && rt.RevokedAt == null && rt.ExpiresAt > now)
            .ToListAsync();

        foreach (var token in activeTokensForDevice)
        {
            token.RevokedAt = now;
        }

        var rawRefreshToken = RefreshTokenProtector.GenerateRawToken();

        var refreshToken = new RefreshToken
        {
            Token = RefreshTokenProtector.HashToken(rawRefreshToken),
            UserId = userId,
            DeviceId = normalizedDeviceId,
            ExpiresAt = now.AddDays(_jwtSettings.RefreshTokenExpiryDays),
            CreatedAt = now
        };

        _context.RefreshTokens.Add(refreshToken);
        return (refreshToken, rawRefreshToken);
    }

    private async Task<RefreshToken?> FindRefreshTokenAsync(string refreshToken, string normalizedDeviceId, bool includeUser)
    {
        var hashedRefreshToken = RefreshTokenProtector.HashToken(refreshToken);

        IQueryable<RefreshToken> query = _context.RefreshTokens;
        if (includeUser)
        {
            query = query.Include(rt => rt.User);
        }

        var storedToken = await query.FirstOrDefaultAsync(rt =>
            rt.DeviceId == normalizedDeviceId
            && (rt.Token == hashedRefreshToken || rt.Token == refreshToken));

        if (storedToken is not null && !string.Equals(storedToken.Token, hashedRefreshToken, StringComparison.Ordinal))
        {
            storedToken.Token = hashedRefreshToken;
        }

        return storedToken;
    }

    private static string NormalizeDeviceId(string? deviceId)
    {
        return string.IsNullOrWhiteSpace(deviceId)
            ? DefaultDeviceId
            : deviceId.Trim();
    }

    public async Task ChangePasswordAsync(int userId, ChangePasswordRequestDTO dto)
    {
        var user = await _context.Users.FindAsync(userId)
            ?? throw new UnauthorizedAccessException("Utente non trovato");

        if (!user.LocalCredentialsEnabled || user.PasswordHash == null)
            throw new InvalidOperationException("L'account non ha una password locale. Usa il link per impostare la password.");

        if (!BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
            throw new UnauthorizedAccessException("La password attuale non è corretta");

        ValidateNewPassword(dto.NewPassword);

        if (BCrypt.Net.BCrypt.Verify(dto.NewPassword, user.PasswordHash))
            throw new InvalidOperationException("La nuova password non può essere uguale a quella attuale");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        user.PasswordChangedAtUtc = DateTime.UtcNow;
        user.MustChangePassword = false;
        user.AuthVersion++;

        await RevokeAllUserRefreshTokensAsync(userId);

        await _auditService.LogAsync("PasswordChanged", userId, userId);
        await _context.SaveChangesAsync();

        _ = Task.Run(() => _emailService.SendPasswordChangedAsync(user.Email, $"{user.Nome} {user.Cognome}"));
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequestDTO dto, TokenCreationContext context)
    {
        var normalizedEmail = dto.Email.Trim().ToUpperInvariant();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);

        if (user is null || user.IsDisabled || user.AnonymizedAtUtc is not null)
            return;

        var purpose = user.LocalCredentialsEnabled
            ? AccountActionTokenPurpose.PasswordReset
            : AccountActionTokenPurpose.SetPassword;

        var ttl = TimeSpan.FromMinutes(GetTokenTtlMinutes(purpose));
        var rawToken = await _tokenService.CreateTokenAsync(user.Id, purpose, ttl, null, context);

        var resetUrl = FrontendEnvironment.BuildFrontendUrl($"/password/reimposta?token={Uri.EscapeDataString(rawToken)}");

        await _auditService.LogAsync("PasswordResetRequested", user.Id, actorUserId: user.Id,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);

        _ = Task.Run(async () =>
        {
            try
            {
                if (purpose == AccountActionTokenPurpose.SetPassword)
                    await _emailService.SendSetPasswordAsync(user.Email, $"{user.Nome} {user.Cognome}", resetUrl);
                else
                    await _emailService.SendPasswordResetAsync(user.Email, $"{user.Nome} {user.Cognome}", resetUrl);
            }
            catch
            {
            }
        });
    }

    public async Task ResetPasswordAsync(ResetPasswordRequestDTO dto, TokenCreationContext context)
    {
        ValidateNewPassword(dto.NewPassword);

        var entity = await _tokenService.ConsumeTokenAsync(dto.Token, AccountActionTokenPurpose.PasswordReset)
                     ?? await _tokenService.ConsumeTokenAsync(dto.Token, AccountActionTokenPurpose.SetPassword)
                     ?? await _tokenService.ConsumeTokenAsync(dto.Token, AccountActionTokenPurpose.AdminInvite);

        if (entity is null)
            throw new InvalidOperationException("Token non valido, scaduto o già utilizzato");

        var user = await _context.Users.FindAsync(entity.UserId)
            ?? throw new InvalidOperationException("Utente non trovato");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        user.LocalCredentialsEnabled = true;
        user.PasswordChangedAtUtc = DateTime.UtcNow;
        user.MustChangePassword = false;
        user.IsDisabled = false;
        user.EmailVerifiedAtUtc ??= DateTime.UtcNow;
        user.AuthVersion++;

        await RevokeAllUserRefreshTokensAsync(entity.UserId);

        var eventType = entity.Purpose == AccountActionTokenPurpose.AdminInvite
            ? "AdminUserCreated"
            : "PasswordResetCompleted";

        await _auditService.LogAsync(eventType, entity.UserId, actorUserId: entity.UserId,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);
        await _context.SaveChangesAsync();
    }

    public async Task RequestSetPasswordAsync(int userId, TokenCreationContext context)
    {
        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var ttl = TimeSpan.FromMinutes(GetTokenTtlMinutes(AccountActionTokenPurpose.SetPassword));
        var rawToken = await _tokenService.CreateTokenAsync(user.Id, AccountActionTokenPurpose.SetPassword, ttl, null, context);

        var setupUrl = FrontendEnvironment.BuildFrontendUrl($"/password/reimposta?token={Uri.EscapeDataString(rawToken)}");

        await _emailService.SendSetPasswordAsync(user.Email, $"{user.Nome} {user.Cognome}", setupUrl);
        await _auditService.LogAsync("SetPasswordRequested", userId, actorUserId: userId,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);
    }

    public async Task<AccountSecurityDTO> GetAccountSecurityAsync(int userId)
    {
        var user = await _context.Users
            .Include(u => u.ExternalLogins.Where(el => el.RevokedAtUtc == null))
            .FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        return new AccountSecurityDTO
        {
            LocalCredentialsEnabled = user.LocalCredentialsEnabled,
            PasswordChangedAtUtc = user.PasswordChangedAtUtc,
            MustChangePassword = user.MustChangePassword,
            AuthVersion = user.AuthVersion,
            IsDisabled = user.IsDisabled,
            AnonymizedAtUtc = user.AnonymizedAtUtc,
            EmailVerifiedAtUtc = user.EmailVerifiedAtUtc,
            LastLoginAtUtc = user.LastLoginAtUtc,
            LastLoginProvider = user.LastLoginProvider,
            ExternalLogins = user.ExternalLogins.Select(el => new ExternalLoginInfoDTO
            {
                Provider = el.Provider.ToString(),
                ProviderTenantId = el.ProviderTenantId,
                LinkedAtUtc = el.LinkedAtUtc,
                LastLoginAtUtc = el.LastLoginAtUtc
            }).ToList()
        };
    }

    public async Task AcceptLegalDocumentsAsync(int userId)
    {
        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var now = DateTime.UtcNow;
        var privacyVersion = Environment.GetEnvironmentVariable("PRIVACY_POLICY_VERSION") ?? "2026-05-10-draft-01";
        var termsVersion = Environment.GetEnvironmentVariable("TERMS_CONDITIONS_VERSION") ?? "2026-05-10-draft-01";

        user.PrivacyPolicyVersion = privacyVersion;
        user.PrivacyPolicyAcceptedAtUtc = now;
        user.TermsAcceptedVersion = termsVersion;
        user.TermsAcceptedAtUtc = now;

        await _auditService.LogAsync("LegalDocumentsAccepted", userId,
            actorUserId: userId,
            metadataJson: $"{{\"privacyVersion\":\"{privacyVersion}\",\"termsVersion\":\"{termsVersion}\"}}");

        await _context.SaveChangesAsync();
    }

    private async Task RevokeAllUserRefreshTokensAsync(int userId)
    {
        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var t in activeTokens)
        {
            t.RevokedAt = now;
        }
    }

    private static int GetTokenTtlMinutes(AccountActionTokenPurpose purpose)
    {
        return purpose switch
        {
            AccountActionTokenPurpose.EmailVerification => int.Parse(Environment.GetEnvironmentVariable("EMAIL_VERIFICATION_TOKEN_TTL_MINUTES") ?? "1440"),
            AccountActionTokenPurpose.PasswordReset => int.Parse(Environment.GetEnvironmentVariable("PASSWORD_RESET_TOKEN_TTL_MINUTES") ?? "30"),
            AccountActionTokenPurpose.SetPassword => int.Parse(Environment.GetEnvironmentVariable("SET_PASSWORD_TOKEN_TTL_MINUTES") ?? "60"),
            AccountActionTokenPurpose.AdminInvite => int.Parse(Environment.GetEnvironmentVariable("ADMIN_INVITE_TOKEN_TTL_HOURS") ?? "24") * 60,
            AccountActionTokenPurpose.DeleteAccount => int.Parse(Environment.GetEnvironmentVariable("ACCOUNT_DELETION_TOKEN_TTL_MINUTES") ?? "60"),
            _ => 30
        };
    }

    private async Task SendEmailVerificationAsync(User user, TokenCreationContext context, string auditEventType)
    {
        var ttl = TimeSpan.FromMinutes(GetTokenTtlMinutes(AccountActionTokenPurpose.EmailVerification));
        var rawToken = await _tokenService.CreateTokenAsync(user.Id, AccountActionTokenPurpose.EmailVerification, ttl, null, context);
        var verificationUrl = FrontendEnvironment.BuildFrontendUrl($"/account/verifica-email?token={Uri.EscapeDataString(rawToken)}");

        await _auditService.LogAsync(auditEventType, user.Id, actorUserId: user.Id,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);

        _ = Task.Run(async () =>
        {
            try
            {
                await _emailService.SendEmailVerificationAsync(user.Email, $"{user.Nome} {user.Cognome}", verificationUrl);
            }
            catch
            {
            }
        });
    }

    public static void ValidateNewPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new InvalidOperationException("La password deve contenere almeno 8 caratteri");

        if (!UpperCaseRegex().IsMatch(password))
            throw new InvalidOperationException("La password deve contenere almeno una lettera maiuscola");

        if (!LowerCaseRegex().IsMatch(password))
            throw new InvalidOperationException("La password deve contenere almeno una lettera minuscola");

        if (!DigitRegex().IsMatch(password))
            throw new InvalidOperationException("La password deve contenere almeno un numero");
    }

    [GeneratedRegex(@"[A-Z]")]
    private static partial Regex UpperCaseRegex();

    [GeneratedRegex(@"[a-z]")]
    private static partial Regex LowerCaseRegex();

    [GeneratedRegex(@"[0-9]")]
    private static partial Regex DigitRegex();

    private static UserInfoDTO MapUserInfo(User user)
    {
        return new UserInfoDTO
        {
            Id = user.Id,
            Email = user.Email,
            Nome = user.Nome,
            Cognome = user.Cognome,
            Telefono = user.Telefono,
            Ruolo = user.Ruolo.ToString(),
            DataRegistrazione = user.DataRegistrazione
        };
    }
}
