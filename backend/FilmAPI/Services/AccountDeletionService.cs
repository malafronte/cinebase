using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class AccountDeletionService : IAccountDeletionService
{
    private readonly FilmDbContext _context;
    private readonly IAccountTokenService _tokenService;
    private readonly IAccountEmailService _emailService;
    private readonly IUserSecurityAuditService _auditService;

    public AccountDeletionService(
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

    public async Task<UserDataExportDTO> ExportUserDataAsync(int userId)
    {
        var user = await _context.Users
            .Include(u => u.Ordini)
            .Include(u => u.Biglietti)
                .ThenInclude(b => b.Show)
                .ThenInclude(s => s!.Film)
            .Include(u => u.Biglietti)
                .ThenInclude(b => b.SalaPosto)
            .Include(u => u.Biglietti)
                .ThenInclude(b => b.Ordine)
                .ThenInclude(o => o!.Cinema)
            .Include(u => u.ExternalLogins.Where(el => el.RevokedAtUtc == null))
            .Include(u => u.CinemaAssignments)
                .ThenInclude(a => a.Cinema)
            .FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var movimentiCredito = await _context.MovimentiCredito
            .Where(mc => mc.UserId == userId)
            .OrderByDescending(mc => mc.CreatedAtUtc)
            .ToListAsync();

        var dto = new UserDataExportDTO
        {
            Profile = new UserProfileExportDTO
            {
                Id = user.Id,
                Email = user.Email,
                Nome = user.Nome,
                Cognome = user.Cognome,
                Telefono = user.Telefono,
                Ruolo = user.Ruolo.ToString(),
                DataRegistrazione = user.DataRegistrazione
            },
            Security = new AccountSecurityDTO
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
            },
            Ordini = user.Ordini.Select(o => new OrdineExportDTO
            {
                Id = o.Id,
                CodiceOrdine = o.CodiceOrdine,
                Stato = o.Stato.ToString(),
                TotaleLordo = o.TotaleLordo,
                ImportoCredito = o.ImportoCredito,
                ImportoCarta = o.ImportoCarta,
                CreatedAtUtc = o.CreatedAtUtc,
                IsAnnullato = o.Stato == OrdineState.Cancelled || o.Stato == OrdineState.Expired
            }).OrderByDescending(o => o.CreatedAtUtc).ToList(),
            Biglietti = user.Biglietti
                .OrderByDescending(b => b.Show != null ? b.Show.StartAtUtc : DateTime.MinValue)
                .Select(b => new BigliettoExportDTO
            {
                Id = b.Id,
                CodiceBiglietto = b.CodiceBiglietto,
                FilmTitolo = b.Show?.Film?.Titolo ?? "",
                CinemaNome = b.Ordine?.Cinema?.Nome ?? "",
                StartAtUtc = b.Show?.StartAtUtc ?? DateTime.MinValue,
                Settore = b.SalaPosto?.Settore ?? "",
                Fila = b.SalaPosto?.Fila ?? 0,
                Numero = b.SalaPosto?.Numero ?? 0,
                PrezzoTotale = b.PrezzoTotale,
                Stato = b.Stato.ToString(),
                ValidatoAtUtc = b.ValidatoAtUtc
            }).ToList(),
            Credito = movimentiCredito.Select(mc => new MovimentoCreditoExportDTO
            {
                Id = mc.Id,
                Tipo = mc.Tipo.ToString(),
                Importo = mc.Importo,
                SaldoPre = mc.SaldoPre,
                SaldoPost = mc.SaldoPost,
                CreatedAtUtc = mc.CreatedAtUtc,
                Note = mc.Note
            }).ToList(),
            ExternalLogins = user.ExternalLogins.Select(el => new ExternalLoginExportDTO
            {
                Provider = el.Provider.ToString(),
                ProviderTenantId = el.ProviderTenantId,
                EmailAtLogin = el.EmailAtLogin,
                LinkedAtUtc = el.LinkedAtUtc,
                LastLoginAtUtc = el.LastLoginAtUtc
            }).ToList(),
            CinemaStaffAssignments = user.CinemaAssignments.Select(a => new CinemaStaffAssignmentDTO
            {
                Id = a.Id,
                UserId = a.UserId,
                CinemaId = a.CinemaId,
                CinemaNome = a.Cinema?.Nome ?? string.Empty,
                CinemaCitta = a.Cinema?.Citta ?? string.Empty,
                CanValidateTickets = a.CanValidateTickets,
                CanTopUpCredit = a.CanTopUpCredit,
                CanManageShows = a.CanManageShows,
                IsActive = a.IsActive,
                CreatedAtUtc = a.CreatedAtUtc,
                UpdatedAtUtc = a.UpdatedAtUtc,
                RevokedAtUtc = a.RevokedAtUtc,
                Notes = a.Notes
            }).ToList(),
            RichiestoIl = DateTime.UtcNow,
            Formato = "JSON"
        };

        await _auditService.LogAsync("UserDataExported", userId, actorUserId: userId);

        return dto;
    }

    public async Task RequestDeletionAsync(int userId, TokenCreationContext context)
    {
        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        if (user.AnonymizedAtUtc is not null)
            throw new InvalidOperationException("Account già cancellato");

        var ttl = TimeSpan.FromMinutes(GetDeletionTokenTtlMinutes());
        var rawToken = await _tokenService.CreateTokenAsync(user.Id, AccountActionTokenPurpose.DeleteAccount, ttl, null, context);

        var frontendUrl = GetFrontendBaseUrl();
        var confirmUrl = $"{frontendUrl}/conferma-cancellazione.html?token={Uri.EscapeDataString(rawToken)}";

        await _auditService.LogAsync("AccountDeletionRequested", userId, actorUserId: userId,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);

        _ = Task.Run(async () =>
        {
            try
            {
                await _emailService.SendAccountDeletionConfirmationAsync(user.Email, $"{user.Nome} {user.Cognome}", confirmUrl);
            }
            catch { }
        });
    }

    public async Task ConfirmDeletionAsync(string token, TokenCreationContext context)
    {
        var entity = await _tokenService.ConsumeTokenAsync(token, AccountActionTokenPurpose.DeleteAccount);
        if (entity is null)
            throw new InvalidOperationException("Token non valido, scaduto o già utilizzato");

        var user = await _context.Users
            .Include(u => u.ExternalLogins)
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.Id == entity.UserId)
            ?? throw new InvalidOperationException("Utente non trovato");

        if (user.AnonymizedAtUtc is not null)
            throw new InvalidOperationException("Account già cancellato");

        await AnonymizeUserInternalAsync(user, user.Id);

        await _auditService.LogAsync("AccountAnonymized", user.Id, actorUserId: user.Id,
            ipAddress: context.RequestIp, userAgent: context.UserAgent);

        await _context.SaveChangesAsync();
    }

    public async Task AdminDeleteUserAsync(int targetUserId, int requestingUserId, TokenCreationContext context)
    {
        var target = await _context.Users
            .Include(u => u.ExternalLogins)
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.Id == targetUserId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var requestingUser = await _context.Users.FindAsync(requestingUserId)
            ?? throw new InvalidOperationException("Admin non trovato");

        if (requestingUser.Ruolo != UserRole.Admin)
            throw new UnauthorizedAccessException("Solo gli amministratori possono cancellare account");

        if (target.AnonymizedAtUtc is not null)
            throw new InvalidOperationException("L'account è già stato cancellato");

        if (target.Ruolo == UserRole.Admin && targetUserId != requestingUserId)
        {
            var adminCount = await _context.Users.CountAsync(u => u.Ruolo == UserRole.Admin && u.AnonymizedAtUtc == null);
            if (adminCount <= 1)
                throw new InvalidOperationException("Non è possibile cancellare l'ultimo admin");
        }

        if (targetUserId == requestingUserId)
        {
            var adminCount = await _context.Users.CountAsync(u => u.Ruolo == UserRole.Admin && u.AnonymizedAtUtc == null);
            if (adminCount <= 1)
                throw new InvalidOperationException("Non puoi cancellare il tuo account: sei l'ultimo admin");
        }

        await AnonymizeUserInternalAsync(target, requestingUserId);

        await _auditService.LogAsync("AdminDeletedUser", targetUserId, actorUserId: requestingUserId,
            ipAddress: context.RequestIp, userAgent: context.UserAgent,
            metadataJson: $"{{\"email\":\"{target.Email}\",\"ruolo\":\"{target.Ruolo}\"}}");

        await _context.SaveChangesAsync();
    }

    public async Task<UserDataExportDTO> AdminExportUserDataAsync(int targetUserId, int requestingUserId)
    {
        var requestingUser = await _context.Users.FindAsync(requestingUserId)
            ?? throw new InvalidOperationException("Admin non trovato");

        if (requestingUser.Ruolo != UserRole.Admin)
            throw new UnauthorizedAccessException("Solo gli amministratori possono esportare dati");

        var export = await ExportUserDataAsync(targetUserId);

        await _auditService.LogAsync("UserDataExported", targetUserId, actorUserId: requestingUserId);

        return export;
    }

    public async Task AdminToggleDisableAsync(int targetUserId, int requestingUserId, bool disable)
    {
        var target = await _context.Users.FindAsync(targetUserId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var requestingUser = await _context.Users.FindAsync(requestingUserId)
            ?? throw new InvalidOperationException("Admin non trovato");

        if (requestingUser.Ruolo != UserRole.Admin)
            throw new UnauthorizedAccessException("Solo gli amministratori possono gestire gli account");

        if (target.AnonymizedAtUtc is not null)
            throw new InvalidOperationException("Impossibile modificare un account già cancellato");

        if (disable && target.Ruolo == UserRole.Admin)
        {
            var adminCount = await _context.Users.CountAsync(u => u.Ruolo == UserRole.Admin && !u.IsDisabled && u.AnonymizedAtUtc == null);
            if (adminCount <= 1)
                throw new InvalidOperationException("Non è possibile disabilitare l'ultimo admin attivo");
        }

        target.IsDisabled = disable;
        if (disable)
        {
            target.AuthVersion++;
            var activeTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == targetUserId && rt.RevokedAt == null)
                .ToListAsync();
            var now = DateTime.UtcNow;
            foreach (var t in activeTokens) t.RevokedAt = now;
        }

        var eventType = disable ? "AccountDisabled" : "AccountEnabled";
        await _auditService.LogAsync(eventType, targetUserId, actorUserId: requestingUserId);

        await _context.SaveChangesAsync();
    }

    private async Task AnonymizeUserInternalAsync(User user, int actorUserId)
    {
        var userId = user.Id;

        var showPostoStati = await _context.ShowPostiStato
            .Where(sps => sps.UserId == userId)
            .ToListAsync();
        _context.ShowPostiStato.RemoveRange(showPostoStati);

        var createdTokens = await _context.AccountActionTokens
            .Where(t => t.CreatedByUserId == userId)
            .ToListAsync();
        foreach (var t in createdTokens)
            t.CreatedByUserId = null;

        var validatedBiglietti = await _context.Biglietti
            .Where(b => b.ValidatoDaUserId == userId)
            .ToListAsync();
        foreach (var b in validatedBiglietti)
            b.ValidatoDaUserId = null;

        var creditiOperati = await _context.MovimentiCredito
            .Where(mc => mc.OperatoreUserId == userId)
            .ToListAsync();
        foreach (var mc in creditiOperati)
            mc.OperatoreUserId = null;

        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var t in activeTokens) t.RevokedAt = now;

        _context.UserExternalLogins.RemoveRange(user.ExternalLogins);

        user.Email = $"deleted_{userId}@anonymous.invalid";
        user.NormalizedEmail = $"DELETED_{userId}@ANONYMOUS.INVALID";
        user.Nome = "Utente";
        user.Cognome = "Anonimo";
        user.Telefono = null;
        user.PasswordHash = null;
        user.LocalCredentialsEnabled = false;
        user.IsDisabled = true;
        user.AnonymizedAtUtc = DateTime.UtcNow;
        user.AuthVersion++;
        user.MustChangePassword = false;
        user.CinemaPreferitoId = null;
        user.CreditoResiduo = 0;

        var staffAssignments = await _context.UserCinemaAssignments
            .Where(a => a.UserId == userId && a.IsActive)
            .ToListAsync();
        foreach (var a in staffAssignments)
        {
            a.IsActive = false;
            a.RevokedAtUtc = DateTime.UtcNow;
            a.RevokedByUserId = actorUserId;
        }
    }

    private static int GetDeletionTokenTtlMinutes()
    {
        return int.Parse(Environment.GetEnvironmentVariable("ACCOUNT_DELETION_TOKEN_TTL_MINUTES") ?? "60");
    }

    private static string GetFrontendBaseUrl()
    {
        return (Environment.GetEnvironmentVariable("FRONTEND_BASE_URL") ?? "http://localhost:5001").TrimEnd('/');
    }
}
