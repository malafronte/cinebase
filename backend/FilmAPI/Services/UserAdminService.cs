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

        var rawItems = await query
            .OrderByDescending(u => u.DataRegistrazione)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.Nome,
                u.Cognome,
                u.Telefono,
                u.Ruolo,
                u.DataRegistrazione,
                u.IsDisabled,
                u.LocalCredentialsEnabled,
                u.AuthVersion,
                u.LastLoginAtUtc,
                u.LastLoginProvider,
                u.AnonymizedAtUtc,
                ExternalProviders = u.ExternalLogins
                    .Select(el => el.Provider.ToString())
                    .ToList()
            })
            .ToListAsync();

        var userIds = rawItems.Select(u => u.Id).ToList();

        var staffRows = await _context.UserCinemaAssignments
            .Where(a => userIds.Contains(a.UserId) && a.IsActive)
            .Include(a => a.Cinema)
            .Select(a => new { a.UserId, a.Cinema!.Nome })
            .ToListAsync();

        var staffLookup = staffRows
            .GroupBy(a => a.UserId)
            .ToDictionary(g => g.Key, g => new
            {
                Count = g.Count(),
                Names = string.Join(", ", g.Select(a => a.Nome))
            });

        var items = rawItems.Select(u => new AdminUserListItemDTO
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
            ExternalProviders = u.ExternalProviders,
            StaffAssignmentsCount = staffLookup.TryGetValue(u.Id, out var sd) ? sd.Count : 0,
            StaffAssignedCinemaNames = staffLookup.TryGetValue(u.Id, out var sn) ? sn.Names : null
        }).ToList();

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
            (targetRole != UserRole.PowerUser && targetRole != UserRole.Admin && targetRole != UserRole.CinemaStaff))
        {
            throw new InvalidOperationException("Ruolo target non valido. Usare PowerUser, Admin o CinemaStaff.");
        }

        var normalizedEmail = dto.Email.ToUpperInvariant();

        var existing = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
        if (existing is not null)
        {
            if (targetRole == UserRole.CinemaStaff && !existing.LocalCredentialsEnabled)
            {
                throw new InvalidOperationException("Esiste già un account con questa email, ma non ha una password locale. Usa l'azione 'Invia link setup password', poi assegna i cinema e cambia ruolo a CinemaStaff.");
            }

            throw new InvalidOperationException("Esiste già un account con questa email. Usa la promozione per cambiare ruolo.");
        }

        if (targetRole == UserRole.CinemaStaff)
        {
            var assignments = dto.Assignments ?? new List<CinemaStaffAssignmentUpsertDTO>();
            var activeAssignments = assignments.Where(a => a.IsActive).ToList();
            if (activeAssignments.Count == 0)
            {
                throw new InvalidOperationException("Per invitare un CinemaStaff è necessario fornire almeno una assegnazione cinema attiva.");
            }

            var hasAnyCapability = activeAssignments.Any(a => a.CanValidateTickets || a.CanTopUpCredit || a.CanManageShows);
            if (!hasAnyCapability)
            {
                throw new InvalidOperationException("Ogni assegnazione CinemaStaff deve avere almeno una capability attiva.");
            }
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

        if (targetRole == UserRole.CinemaStaff && dto.Assignments is not null)
        {
            foreach (var assignmentDto in dto.Assignments)
            {
                var cinema = await _context.Cinemas.FindAsync(assignmentDto.CinemaId)
                    ?? throw new InvalidOperationException($"Cinema con ID {assignmentDto.CinemaId} non trovato.");

                var assignment = new UserCinemaAssignment
                {
                    UserId = user.Id,
                    CinemaId = assignmentDto.CinemaId,
                    CanValidateTickets = assignmentDto.CanValidateTickets && assignmentDto.IsActive,
                    CanTopUpCredit = assignmentDto.CanTopUpCredit && assignmentDto.IsActive,
                    CanManageShows = assignmentDto.CanManageShows && assignmentDto.IsActive,
                    IsActive = assignmentDto.IsActive,
                    CreatedAtUtc = DateTime.UtcNow,
                    CreatedByUserId = requestingUserId,
                    Notes = assignmentDto.Notes
                };

                _context.UserCinemaAssignments.Add(assignment);
            }

            await _context.SaveChangesAsync();
        }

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
            .Include(u => u.CinemaAssignments.Where(a => a.IsActive))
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

        var isElevation = (newRole == UserRole.PowerUser || newRole == UserRole.Admin || newRole == UserRole.CinemaStaff)
            && (oldRole == UserRole.User);
        if (isElevation && !user.LocalCredentialsEnabled)
        {
            throw new InvalidOperationException("Impossibile promuovere un account senza password locale. Invia prima il link per impostare la password.");
        }

        if (newRole == UserRole.CinemaStaff && oldRole != UserRole.CinemaStaff)
        {
            var activeAssignments = await _context.UserCinemaAssignments
                .Where(a => a.UserId == userId && a.IsActive)
                .AnyAsync();

            if (!activeAssignments)
            {
                throw new InvalidOperationException("Per promuovere un utente a CinemaStaff è necessario assegnargli almeno un cinema con capability attive.");
            }
        }

        if (oldRole == UserRole.CinemaStaff && newRole != UserRole.CinemaStaff)
        {
            var assignments = await _context.UserCinemaAssignments
                .Where(a => a.UserId == userId && a.IsActive)
                .ToListAsync();

            var now = DateTime.UtcNow;
            foreach (var a in assignments)
            {
                a.IsActive = false;
                a.RevokedAtUtc = now;
                a.RevokedByUserId = requestingUserId;
            }
        }

        user.Ruolo = newRole;
        user.AuthVersion++;

        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync();
        var revokeNow = DateTime.UtcNow;
        foreach (var t in activeTokens)
        {
            t.RevokedAt = revokeNow;
        }

        var externalProviders = user.ExternalLogins
            .Select(el => el.Provider.ToString())
            .ToList();

        await _auditService.LogAsync("RoleChanged", userId, actorUserId: requestingUserId,
            ipAddress: null, userAgent: null,
            metadataJson: $"{{\"vecchio_ruolo\":\"{oldRole}\",\"nuovo_ruolo\":\"{newRole}\"}}");

        await _context.SaveChangesAsync();

        var activeStaffAssignmentCount = await _context.UserCinemaAssignments
            .CountAsync(a => a.UserId == userId && a.IsActive);
        var staffCinemaNames = await _context.UserCinemaAssignments
            .Where(a => a.UserId == userId && a.IsActive)
            .Include(a => a.Cinema)
            .Select(a => a.Cinema!.Nome)
            .ToListAsync();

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
            ExternalProviders = externalProviders,
            StaffAssignmentsCount = activeStaffAssignmentCount,
            StaffAssignedCinemaNames = string.Join(", ", staffCinemaNames)
        };
    }

    public async Task<AdminUserSecurityDTO?> GetUserSecurityAsync(int userId)
    {
        var user = await _context.Users
            .Include(u => u.ExternalLogins.Where(el => el.RevokedAtUtc == null))
            .Include(u => u.CinemaAssignments)
                .ThenInclude(a => a.Cinema)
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
            AnonymizedAtUtc = user.AnonymizedAtUtc,
            ExternalLogins = user.ExternalLogins.Select(el => new ExternalLoginInfoDTO
            {
                Provider = el.Provider.ToString(),
                ProviderTenantId = el.ProviderTenantId,
                LinkedAtUtc = el.LinkedAtUtc,
                LastLoginAtUtc = el.LastLoginAtUtc
            }).ToList(),
            StaffAssignments = user.CinemaAssignments.Select(a => new CinemaStaffAssignmentDTO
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
            }).ToList()
        };
    }

    public Task<List<AdminAssignableRoleDTO>> GetAssignableRolesAsync()
    {
        var roles = new[]
        {
            UserRole.User,
            UserRole.CinemaStaff,
            UserRole.PowerUser,
            UserRole.Admin
        }
            .Select(role => new AdminAssignableRoleDTO
            {
                Value = role.ToString(),
                Label = role switch
                {
                    UserRole.User => "User",
                    UserRole.CinemaStaff => "CinemaStaff",
                    UserRole.PowerUser => "PowerUser",
                    UserRole.Admin => "Admin",
                    _ => role.ToString()
                },
                RequiresCinemaAssignments = role == UserRole.CinemaStaff,
                CanInvite = role is UserRole.CinemaStaff or UserRole.PowerUser or UserRole.Admin,
                CanAssignExisting = true
            })
            .ToList();

        return Task.FromResult(roles);
    }

    public async Task<List<CinemaStaffAssignmentDTO>> GetUserCinemaAssignmentsAsync(int userId)
    {
        return await _context.UserCinemaAssignments
            .Include(a => a.Cinema)
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Cinema!.Citta).ThenBy(a => a.Cinema!.Nome)
            .Select(a => new CinemaStaffAssignmentDTO
            {
                Id = a.Id,
                UserId = a.UserId,
                CinemaId = a.CinemaId,
                CinemaNome = a.Cinema!.Nome,
                CinemaCitta = a.Cinema.Citta,
                CanValidateTickets = a.CanValidateTickets,
                CanTopUpCredit = a.CanTopUpCredit,
                CanManageShows = a.CanManageShows,
                IsActive = a.IsActive,
                CreatedAtUtc = a.CreatedAtUtc,
                UpdatedAtUtc = a.UpdatedAtUtc,
                RevokedAtUtc = a.RevokedAtUtc,
                Notes = a.Notes
            })
            .ToListAsync();
    }

    public async Task<List<CinemaStaffAssignmentDTO>> UpdateUserCinemaAssignmentsAsync(int userId, CinemaStaffAssignmentsUpdateDTO dto, int requestingUserId)
    {
        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("Utente non trovato");

        var now = DateTime.UtcNow;

        var incomingIds = dto.Assignments
            .Where(a => a.IsActive)
            .Select(a => a.CinemaId)
            .Distinct()
            .ToList();

        if (incomingIds.Count != dto.Assignments.Count(a => a.IsActive))
            throw new InvalidOperationException("Non sono ammesse assegnazioni duplicate per lo stesso cinema.");

        foreach (var assignmentDto in dto.Assignments)
        {
            var cinema = await _context.Cinemas.FindAsync(assignmentDto.CinemaId)
                ?? throw new InvalidOperationException($"Cinema con ID {assignmentDto.CinemaId} non trovato.");

            if (assignmentDto.IsActive && !assignmentDto.CanValidateTickets && !assignmentDto.CanTopUpCredit && !assignmentDto.CanManageShows)
                throw new InvalidOperationException($"L'assegnazione per il cinema {cinema.Nome} deve avere almeno una capability attiva.");
        }

        var existingAssignments = await _context.UserCinemaAssignments
            .Where(a => a.UserId == userId)
            .ToListAsync();

        foreach (var assignmentDto in dto.Assignments)
        {
            var existing = existingAssignments.FirstOrDefault(a => a.CinemaId == assignmentDto.CinemaId);

            if (existing is not null)
            {
                existing.CanValidateTickets = assignmentDto.IsActive && assignmentDto.CanValidateTickets;
                existing.CanTopUpCredit = assignmentDto.IsActive && assignmentDto.CanTopUpCredit;
                existing.CanManageShows = assignmentDto.IsActive && assignmentDto.CanManageShows;
                existing.IsActive = assignmentDto.IsActive;
                existing.UpdatedAtUtc = now;
                existing.UpdatedByUserId = requestingUserId;
                existing.Notes = assignmentDto.Notes;

                if (!assignmentDto.IsActive && existing.RevokedAtUtc is null)
                {
                    existing.RevokedAtUtc = now;
                    existing.RevokedByUserId = requestingUserId;
                }
                else if (assignmentDto.IsActive)
                {
                    existing.RevokedAtUtc = null;
                    existing.RevokedByUserId = null;
                }

                var metadata = $"{{\"cinemaId\":{assignmentDto.CinemaId},\"action\":\"updated\",\"canValidateTickets\":{existing.CanValidateTickets},\"canTopUpCredit\":{existing.CanTopUpCredit},\"canManageShows\":{existing.CanManageShows},\"isActive\":{existing.IsActive}}}";
                await _auditService.LogAsync(existing.RevokedAtUtc is not null && !assignmentDto.IsActive ? "CinemaStaffAssignmentRevoked" : "CinemaStaffAssignmentUpdated",
                    userId, actorUserId: requestingUserId, metadataJson: metadata);
            }
            else
            {
                var newAssignment = new UserCinemaAssignment
                {
                    UserId = userId,
                    CinemaId = assignmentDto.CinemaId,
                    CanValidateTickets = assignmentDto.IsActive && assignmentDto.CanValidateTickets,
                    CanTopUpCredit = assignmentDto.IsActive && assignmentDto.CanTopUpCredit,
                    CanManageShows = assignmentDto.IsActive && assignmentDto.CanManageShows,
                    IsActive = assignmentDto.IsActive,
                    CreatedAtUtc = now,
                    CreatedByUserId = requestingUserId,
                    Notes = assignmentDto.Notes
                };

                _context.UserCinemaAssignments.Add(newAssignment);

                var metadata = $"{{\"cinemaId\":{assignmentDto.CinemaId},\"action\":\"created\",\"canValidateTickets\":{newAssignment.CanValidateTickets},\"canTopUpCredit\":{newAssignment.CanTopUpCredit},\"canManageShows\":{newAssignment.CanManageShows}}}";
                await _auditService.LogAsync("CinemaStaffAssignmentCreated", userId, actorUserId: requestingUserId, metadataJson: metadata);
            }
        }

        if (user.Ruolo == UserRole.CinemaStaff)
        {
            var finalActiveCount = await _context.UserCinemaAssignments
                .CountAsync(a => a.UserId == userId && a.IsActive);

            if (finalActiveCount == 0)
            {
                throw new InvalidOperationException("Un utente CinemaStaff deve avere almeno una assegnazione cinema attiva.");
            }
        }

        user.AuthVersion++;

        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync();
        foreach (var t in activeTokens)
        {
            t.RevokedAt = now;
        }

        await _context.SaveChangesAsync();

        return await _context.UserCinemaAssignments
            .Include(a => a.Cinema)
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Cinema!.Citta).ThenBy(a => a.Cinema!.Nome)
            .Select(a => new CinemaStaffAssignmentDTO
            {
                Id = a.Id,
                UserId = a.UserId,
                CinemaId = a.CinemaId,
                CinemaNome = a.Cinema!.Nome,
                CinemaCitta = a.Cinema.Citta,
                CanValidateTickets = a.CanValidateTickets,
                CanTopUpCredit = a.CanTopUpCredit,
                CanManageShows = a.CanManageShows,
                IsActive = a.IsActive,
                CreatedAtUtc = a.CreatedAtUtc,
                UpdatedAtUtc = a.UpdatedAtUtc,
                RevokedAtUtc = a.RevokedAtUtc,
                Notes = a.Notes
            })
            .ToListAsync();
    }

    private static string GetFrontendBaseUrl()
    {
        return (Environment.GetEnvironmentVariable("FRONTEND_BASE_URL") ?? "http://localhost:5001").TrimEnd('/');
    }
}
