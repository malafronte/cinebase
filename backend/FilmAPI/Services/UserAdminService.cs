using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class UserAdminService : IUserAdminService
{
    private readonly FilmDbContext _context;
    private readonly IAccountTokenService _tokenService;
    private readonly IAccountEmailService _emailService;
    private readonly IUserSecurityAuditService _auditService;

    public UserAdminService(
        FilmDbContext context,
        IAccountTokenService tokenService,
        IAccountEmailService emailService,
        IUserSecurityAuditService auditService)
    {
        _context = context;
        _tokenService = tokenService;
        _emailService = emailService;
        _auditService = auditService;
    }

    public async Task<List<UserAdminDTO>> GetAllUsersAsync()
    {
        return await _context.Users
            .Select(u => new UserAdminDTO
            {
                Id = u.Id,
                Email = u.Email,
                Nome = u.Nome,
                Cognome = u.Cognome,
                Telefono = u.Telefono,
                Ruolo = u.Ruolo.ToString(),
                DataRegistrazione = u.DataRegistrazione
            })
            .ToListAsync();
    }

    public async Task<AdminUserPagedResultDTO> GetUsersPagedAsync(int page, int pageSize, string? search, string? role)
    {
        var query = _context.Users
            .Include(u => u.ExternalLogins.Where(el => el.RevokedAtUtc == null))
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                (u.Email != null && u.Email.Contains(term)) ||
                (u.Nome != null && u.Nome.Contains(term)) ||
                (u.Cognome != null && u.Cognome.Contains(term)) ||
                (u.NormalizedEmail != null && u.NormalizedEmail.Contains(term.ToUpperInvariant())));
        }

        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<UserRole>(role, out var parsedRole))
        {
            query = query.Where(u => u.Ruolo == parsedRole);
        }

        var totalCount = await query.CountAsync();

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var items = await query
            .OrderByDescending(u => u.DataRegistrazione)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new AdminUserListItemDTO
            {
                Id = u.Id,
                Email = u.Email,
                Nome = u.Nome,
                Cognome = u.Cognome,
                Telefono = u.Telefono,
                Ruolo = u.Ruolo.ToString(),
                DataRegistrazione = u.DataRegistrazione,
                IsDisabled = u.IsDisabled,
                LocalCredentialsEnabled = u.LocalCredentialsEnabled,
                AuthVersion = u.AuthVersion,
                LastLoginAtUtc = u.LastLoginAtUtc,
                LastLoginProvider = u.LastLoginProvider,
                AnonymizedAtUtc = u.AnonymizedAtUtc,
                ExternalProviders = u.ExternalLogins
                    .Select(el => el.Provider.ToString())
                    .ToList()
            })
            .ToListAsync();

        return new AdminUserPagedResultDTO
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<AdminUserListItemDTO> CreateInviteAsync(CreateAdminUserInviteDTO dto, int requestingUserId, TokenCreationContext context)
    {
        if (!Enum.TryParse<UserRole>(dto.Ruolo, out var targetRole) ||
            (targetRole != UserRole.PowerUser && targetRole != UserRole.Admin))
        {
            throw new InvalidOperationException("Ruolo target non valido. Usare PowerUser o Admin.");
        }

        var normalizedEmail = dto.Email.ToUpperInvariant();

        var existing = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
        if (existing is not null)
        {
            throw new InvalidOperationException("Esiste già un account con questa email. Usa la promozione per cambiare ruolo.");
        }

        var user = new User
        {
            Email = dto.Email,
            NormalizedEmail = normalizedEmail,
            Nome = dto.Nome,
            Cognome = dto.Cognome,
            Ruolo = targetRole,
            PasswordHash = null,
            LocalCredentialsEnabled = false,
            MustChangePassword = true,
            IsDisabled = true,
            AuthVersion = 0,
            DataRegistrazione = DateTime.UtcNow
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var ttl = TimeSpan.FromHours(int.Parse(Environment.GetEnvironmentVariable("ADMIN_INVITE_TOKEN_TTL_HOURS") ?? "24"));
        var rawToken = await _tokenService.CreateTokenAsync(user.Id, AccountActionTokenPurpose.AdminInvite, ttl, requestingUserId, context);

        var frontendUrl = GetFrontendBaseUrl();
        var inviteUrl = $"{frontendUrl}/reimposta-password.html?token={Uri.EscapeDataString(rawToken)}";

        await _auditService.LogAsync("AdminInviteCreated", user.Id, actorUserId: requestingUserId,
            ipAddress: context.RequestIp, userAgent: context.UserAgent, metadataJson: $"{{\"ruolo\":\"{targetRole}\"}}");

        _ = Task.Run(async () =>
        {
            try
            {
                await _emailService.SendAdminInviteAsync(user.Email, $"{user.Nome} {user.Cognome}", inviteUrl, targetRole.ToString());
            }
            catch { }
        });

        return new AdminUserListItemDTO
        {
            Id = user.Id,
            Email = user.Email,
            Nome = user.Nome,
            Cognome = user.Cognome,
            Ruolo = user.Ruolo.ToString(),
            DataRegistrazione = user.DataRegistrazione,
            IsDisabled = user.IsDisabled,
            LocalCredentialsEnabled = user.LocalCredentialsEnabled,
            AuthVersion = user.AuthVersion,
            AnonymizedAtUtc = user.AnonymizedAtUtc
        };
    }

    public async Task SendPasswordSetupAsync(int userId, int requestingUserId, TokenCreationContext context)
    {
        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var ttl = TimeSpan.FromMinutes(int.Parse(Environment.GetEnvironmentVariable("SET_PASSWORD_TOKEN_TTL_MINUTES") ?? "60"));
        var rawToken = await _tokenService.CreateTokenAsync(user.Id, AccountActionTokenPurpose.SetPassword, ttl, requestingUserId, context);

        var frontendUrl = GetFrontendBaseUrl();
        var setupUrl = $"{frontendUrl}/reimposta-password.html?token={Uri.EscapeDataString(rawToken)}";

        await _auditService.LogAsync("SetPasswordRequested", userId, actorUserId: requestingUserId,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);

        _ = Task.Run(async () =>
        {
            try
            {
                await _emailService.SendSetPasswordAsync(user.Email, $"{user.Nome} {user.Cognome}", setupUrl);
            }
            catch { }
        });
    }

    public async Task<AdminUserListItemDTO?> UpdateUserRoleAsync(int userId, UpdateRuoloDTO dto, int requestingUserId)
    {
        var user = await _context.Users
            .Include(u => u.ExternalLogins.Where(el => el.RevokedAtUtc == null))
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null) return null;

        if (!Enum.TryParse<UserRole>(dto.NuovoRuolo, out var newRole))
        {
            throw new InvalidOperationException("Ruolo non valido");
        }

        var oldRole = user.Ruolo;

        if (oldRole == newRole)
            throw new InvalidOperationException("Il ruolo è già quello corrente");

        if (user.IsDisabled)
            throw new InvalidOperationException("Impossibile modificare il ruolo di un account disabilitato");

        if (user.AnonymizedAtUtc is not null)
            throw new InvalidOperationException("Impossibile modificare il ruolo di un account cancellato");

        if (oldRole == UserRole.Admin && newRole != UserRole.Admin)
        {
            var adminCount = await _context.Users.CountAsync(u => u.Ruolo == UserRole.Admin);
            if (adminCount <= 1)
            {
                throw new InvalidOperationException("Non è possibile degradare l'ultimo admin");
            }
        }

        var isElevation = (newRole == UserRole.PowerUser || newRole == UserRole.Admin) && oldRole == UserRole.User;
        if (isElevation && !user.LocalCredentialsEnabled)
        {
            throw new InvalidOperationException("Impossibile promuovere un account senza password locale. Invia prima il link per impostare la password.");
        }

        user.Ruolo = newRole;
        user.AuthVersion++;

        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var t in activeTokens)
        {
            t.RevokedAt = now;
        }

        var externalProviders = user.ExternalLogins
            .Select(el => el.Provider.ToString())
            .ToList();

        await _auditService.LogAsync("RoleChanged", userId, actorUserId: requestingUserId,
            ipAddress: null, userAgent: null,
            metadataJson: $"{{\"vecchio_ruolo\":\"{oldRole}\",\"nuovo_ruolo\":\"{newRole}\"}}");

        await _context.SaveChangesAsync();

        return new AdminUserListItemDTO
        {
            Id = user.Id,
            Email = user.Email,
            Nome = user.Nome,
            Cognome = user.Cognome,
            Telefono = user.Telefono,
            Ruolo = user.Ruolo.ToString(),
            DataRegistrazione = user.DataRegistrazione,
            IsDisabled = user.IsDisabled,
            LocalCredentialsEnabled = user.LocalCredentialsEnabled,
            AuthVersion = user.AuthVersion,
            LastLoginAtUtc = user.LastLoginAtUtc,
            LastLoginProvider = user.LastLoginProvider,
            AnonymizedAtUtc = user.AnonymizedAtUtc,
            ExternalProviders = externalProviders
        };
    }

    public async Task<AdminUserSecurityDTO?> GetUserSecurityAsync(int userId)
    {
        var user = await _context.Users
            .Include(u => u.ExternalLogins.Where(el => el.RevokedAtUtc == null))
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null) return null;

        return new AdminUserSecurityDTO
        {
            Id = user.Id,
            Email = user.Email,
            Nome = user.Nome,
            Cognome = user.Cognome,
            Ruolo = user.Ruolo.ToString(),
            IsDisabled = user.IsDisabled,
            LocalCredentialsEnabled = user.LocalCredentialsEnabled,
            MustChangePassword = user.MustChangePassword,
            AuthVersion = user.AuthVersion,
            PasswordChangedAtUtc = user.PasswordChangedAtUtc,
            EmailVerifiedAtUtc = user.EmailVerifiedAtUtc,
            LastLoginAtUtc = user.LastLoginAtUtc,
            LastLoginProvider = user.LastLoginProvider,
            DataRegistrazione = user.DataRegistrazione,
            ExternalLogins = user.ExternalLogins.Select(el => new ExternalLoginInfoDTO
            {
                Provider = el.Provider.ToString(),
                ProviderTenantId = el.ProviderTenantId,
                LinkedAtUtc = el.LinkedAtUtc,
                LastLoginAtUtc = el.LastLoginAtUtc
            }).ToList()
        };
    }

    private static string GetFrontendBaseUrl()
    {
        return (Environment.GetEnvironmentVariable("FRONTEND_BASE_URL") ?? "http://localhost:5001").TrimEnd('/');
    }
}
