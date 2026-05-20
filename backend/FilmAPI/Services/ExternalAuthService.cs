using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FilmAPI.Services;

public class ExternalAuthService : IExternalAuthService
{
    private readonly FilmDbContext _context;
    private readonly IUserSecurityAuditService _auditService;
    private readonly IExternalAuthProvider _googleProvider;
    private readonly IExternalAuthProvider _microsoftProvider;
    private readonly string _jwtSecret;
    private readonly string _jwtIssuer;
    private readonly string _jwtAudience;
    private readonly int _accessTokenExpiryMinutes;
    private readonly int _refreshTokenExpiryDays;
    private readonly int _stateTtlMinutes;
    private readonly int _exchangeTtlMinutes;
    private const string DefaultDeviceId = "web-default";

    public ExternalAuthService(
        FilmDbContext context,
        IUserSecurityAuditService auditService,
        IEnumerable<IExternalAuthProvider> providers)
    {
        _context = context;
        _auditService = auditService;
        var providerList = providers.ToList();
        _googleProvider = providerList.First(p => p.Provider == ExternalLoginProvider.Google);
        _microsoftProvider = providerList.First(p => p.Provider == ExternalLoginProvider.Microsoft);

        _jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET") ?? "SuperSecretKeyForCineBaseJWTAuth2026!";
        _jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "CineBaseAPI";
        _jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "CineBaseWeb";
        _accessTokenExpiryMinutes = int.Parse(Environment.GetEnvironmentVariable("JWT_ACCESS_TOKEN_EXPIRY_MINUTES") ?? "15");
        _refreshTokenExpiryDays = int.Parse(Environment.GetEnvironmentVariable("JWT_REFRESH_TOKEN_EXPIRY_DAYS") ?? "7");
        _stateTtlMinutes = int.Parse(Environment.GetEnvironmentVariable("AUTH_EXTERNAL_STATE_TTL_MINUTES") ?? "10");
        _exchangeTtlMinutes = int.Parse(Environment.GetEnvironmentVariable("AUTH_EXTERNAL_EXCHANGE_TTL_MINUTES") ?? "2");
    }

    public List<ExternalProviderDTO> GetProviders()
    {
        var list = new List<ExternalProviderDTO>();

        if (IsGoogleConfigured())
        {
                list.Add(new ExternalProviderDTO
                {
                    Provider = "Google",
                    DisplayName = "Google",
                    AuthorizationUrl = FrontendEnvironment.BuildFrontendUrl("/api/auth/external/google/start")
                });
        }

        if (IsMicrosoftConfigured())
        {
                list.Add(new ExternalProviderDTO
                {
                    Provider = "Microsoft",
                    DisplayName = "Microsoft",
                    AuthorizationUrl = FrontendEnvironment.BuildFrontendUrl("/api/auth/external/microsoft/start")
                });
        }

        return list;
    }

    public async Task<string> StartAsync(ExternalLoginProvider provider, string? redirectPath, TokenCreationContext? context)
    {
        var authProvider = ResolveProvider(provider);
        var state = GenerateRandomString(32);
        var nonce = GenerateRandomString(32);
        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);

        redirectPath = RedirectUrlValidator.Normalize(redirectPath) ?? "/account";

        var stateEntity = new ExternalAuthState
        {
            Provider = provider,
            StateHash = HashString(state),
            CodeVerifier = codeVerifier,
            Nonce = nonce,
            RedirectPath = redirectPath,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(_stateTtlMinutes),
            RequestIp = context?.RequestIp,
            UserAgent = context?.UserAgent
        };

        _context.ExternalAuthStates.Add(stateEntity);
        await _context.SaveChangesAsync();

        return authProvider.BuildAuthorizationUrl(state, codeChallenge, nonce);
    }

    public async Task<ExternalCallbackResult> HandleCallbackAsync(ExternalLoginProvider provider, string code, string state)
    {
        var authProvider = ResolveProvider(provider);
        var stateHash = HashString(state);

        var stateEntity = await _context.ExternalAuthStates
            .FirstOrDefaultAsync(s => s.StateHash == stateHash && s.Provider == provider);

        if (stateEntity is null)
            throw new InvalidOperationException("Sessione di autenticazione non valida o già utilizzata.");

        if (stateEntity.ConsumedAtUtc is not null)
            throw new InvalidOperationException("Sessione di autenticazione già consumata.");

        if (stateEntity.ExpiresAtUtc < DateTime.UtcNow)
            throw new InvalidOperationException("Sessione di autenticazione scaduta.");

        ExternalUserInfo userInfo;
        try
        {
            userInfo = await authProvider.ExchangeCodeAsync(code, stateEntity.CodeVerifier, stateEntity.Nonce);
        }
        catch (Exception ex)
        {
            await _auditService.LogAsync("ExternalLoginRejectedDomain", null,
                provider: provider.ToString(),
                ipAddress: stateEntity.RequestIp,
                userAgent: stateEntity.UserAgent,
                metadataJson: System.Text.Json.JsonSerializer.Serialize(new { error = ex.Message }));

            throw;
        }

        stateEntity.ConsumedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        var user = await FindOrCreateUserAsync(provider, userInfo, stateEntity);

        var exchangeCode = await CreateExchangeCodeAsync(user.Id, provider, stateEntity.RedirectPath);

        var redirectUrl = FrontendEnvironment.BuildFrontendUrl($"/accesso/social/callback?code={Uri.EscapeDataString(exchangeCode)}&redirect={Uri.EscapeDataString(stateEntity.RedirectPath)}");

        return new ExternalCallbackResult(exchangeCode, redirectUrl);
    }

    public async Task<AuthResponseDTO> ExchangeCodeAsync(string exchangeCode, string? deviceId)
    {
        var codeHash = HashString(exchangeCode);

        var exchangeEntity = await _context.ExternalAuthExchangeCodes
            .Include(e => e.User)
            .FirstOrDefaultAsync(e => e.CodeHash == codeHash);

        if (exchangeEntity is null)
            throw new InvalidOperationException("Codice di scambio non valido.");

        if (exchangeEntity.ConsumedAtUtc is not null)
            throw new InvalidOperationException("Codice di scambio già utilizzato.");

        if (exchangeEntity.ExpiresAtUtc < DateTime.UtcNow)
            throw new InvalidOperationException("Codice di scambio scaduto.");

        exchangeEntity.ConsumedAtUtc = DateTime.UtcNow;

        var user = exchangeEntity.User!;
        user.LastLoginAtUtc = DateTime.UtcNow;
        user.LastLoginProvider = exchangeEntity.Provider.ToString();

        var externalLogin = await _context.UserExternalLogins
            .FirstOrDefaultAsync(el => el.UserId == user.Id && el.Provider == exchangeEntity.Provider && el.RevokedAtUtc == null);

        if (externalLogin is not null)
            externalLogin.LastLoginAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var accessToken = GenerateAccessToken(user);
        var refreshToken = await GenerateRefreshTokenAsync(user.Id, deviceId);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync("ExternalLoginSucceeded", user.Id, actorUserId: user.Id,
            provider: exchangeEntity.Provider.ToString());

        var currentPrivacyVersion = Environment.GetEnvironmentVariable("PRIVACY_POLICY_VERSION") ?? "2026-05-10-draft-01";
        var currentTermsVersion = Environment.GetEnvironmentVariable("TERMS_CONDITIONS_VERSION") ?? "2026-05-10-draft-01";
        var requiresAcceptance = user.PrivacyPolicyVersion != currentPrivacyVersion
            || user.TermsAcceptedVersion != currentTermsVersion;

        return new AuthResponseDTO
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken.Token,
            ExpiresAt = refreshToken.ExpiresAt,
            User = MapUserInfo(user),
            RequiresLegalAcceptance = requiresAcceptance
        };
    }

    private async Task<User> FindOrCreateUserAsync(ExternalLoginProvider provider, ExternalUserInfo userInfo, ExternalAuthState state)
    {
        var existingLogin = await _context.UserExternalLogins
            .Include(el => el.User)
            .FirstOrDefaultAsync(el => el.Provider == provider
                && el.ProviderUserId == userInfo.ProviderUserId
                && el.RevokedAtUtc == null);

        if (existingLogin is not null)
        {
            var existingUser = existingLogin.User!;

            if (existingUser.IsDisabled)
                throw new InvalidOperationException("Account disabilitato. Contatta l'amministratore.");

            if (existingUser.AnonymizedAtUtc is not null)
                throw new InvalidOperationException("Account non trovato. Contatta l'amministratore.");

            if (existingUser.Ruolo != UserRole.User)
            {
                await _auditService.LogAsync("ExternalLoginRejectedElevatedRole", existingUser.Id,
                    provider: provider.ToString(),
                    ipAddress: state.RequestIp,
                    userAgent: state.UserAgent);
                throw new InvalidOperationException("Questo account richiede l'accesso con password locale. Gli account con ruoli elevati non possono usare il login social.");
            }

            existingUser.LastLoginAtUtc = DateTime.UtcNow;
            existingUser.LastLoginProvider = provider.ToString();
            existingLogin.LastLoginAtUtc = DateTime.UtcNow;

            if (existingUser.ExternalLogins.Any())
                existingLogin.EmailAtLogin = userInfo.Email;

            await _auditService.LogAsync("ExternalLoginSucceeded", existingUser.Id,
                actorUserId: existingUser.Id,
                provider: provider.ToString(),
                ipAddress: state.RequestIp,
                userAgent: state.UserAgent);

            return existingUser;
        }

        User? user = null;
        var isLinking = false;

        if (!string.IsNullOrWhiteSpace(userInfo.Email))
        {
            var normalizedEmail = userInfo.Email.ToUpperInvariant();
            user = await _context.Users
                .Include(u => u.ExternalLogins)
                .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
        }

        if (user is not null)
        {
            if (user.IsDisabled)
                throw new InvalidOperationException("Account disabilitato. Contatta l'amministratore.");

            if (user.AnonymizedAtUtc is not null)
                throw new InvalidOperationException("Account non trovato. Contatta l'amministratore.");

            if (user.Ruolo != UserRole.User)
            {
                await _auditService.LogAsync("ExternalLoginRejectedElevatedRole", user.Id,
                    provider: provider.ToString(),
                    ipAddress: state.RequestIp,
                    userAgent: state.UserAgent);
                throw new InvalidOperationException("Questo account richiede l'accesso con password locale. Gli account con ruoli elevati non possono usare il login social.");
            }

            isLinking = true;

            if (userInfo.EmailVerified && user.EmailVerifiedAtUtc is null)
            {
                user.EmailVerifiedAtUtc = DateTime.UtcNow;
            }
        }

        if (user is null)
        {
            var name = userInfo.Name ?? userInfo.Email.Split('@')[0];
            var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var nome = parts.Length > 0 ? parts[0] : name;
            var cognome = parts.Length > 1 ? parts[1] : "Utente";

            user = new User
            {
                Email = userInfo.Email,
                NormalizedEmail = userInfo.Email.ToUpperInvariant(),
                Nome = nome,
                Cognome = cognome,
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow,
                LocalCredentialsEnabled = false,
                EmailVerifiedAtUtc = userInfo.EmailVerified ? DateTime.UtcNow : null,
                LastLoginAtUtc = DateTime.UtcNow,
                LastLoginProvider = provider.ToString(),
                PrivacyPolicyVersion = Environment.GetEnvironmentVariable("PRIVACY_POLICY_VERSION") ?? "2026-05-10-draft-01",
                PrivacyPolicyAcceptedAtUtc = DateTime.UtcNow,
                TermsAcceptedVersion = Environment.GetEnvironmentVariable("TERMS_CONDITIONS_VERSION") ?? "2026-05-10-draft-01",
                TermsAcceptedAtUtc = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync("ExternalLoginSucceeded", user.Id,
                actorUserId: user.Id,
                provider: provider.ToString(),
                ipAddress: state.RequestIp,
                userAgent: state.UserAgent);
        }
        else
        {
            user.LastLoginAtUtc = DateTime.UtcNow;
            user.LastLoginProvider = provider.ToString();

            await _auditService.LogAsync("ExternalLoginLinked", user.Id,
                actorUserId: user.Id,
                provider: provider.ToString(),
                ipAddress: state.RequestIp,
                userAgent: state.UserAgent);
        }

        var newLogin = new UserExternalLogin
        {
            UserId = user.Id,
            Provider = provider,
            ProviderUserId = userInfo.ProviderUserId,
            ProviderTenantId = userInfo.ProviderTenantId,
            EmailAtLogin = userInfo.Email,
            LinkedAtUtc = isLinking ? DateTime.UtcNow : user.DataRegistrazione,
            LastLoginAtUtc = DateTime.UtcNow
        };

        _context.UserExternalLogins.Add(newLogin);
        await _context.SaveChangesAsync();

        return user;
    }

    private async Task<string> CreateExchangeCodeAsync(int userId, ExternalLoginProvider provider, string redirectPath)
    {
        var rawCode = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("/", "_").Replace("+", "-").Replace("=", "");

        var entity = new ExternalAuthExchangeCode
        {
            UserId = userId,
            CodeHash = HashString(rawCode),
            RedirectPath = redirectPath,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(_exchangeTtlMinutes),
            Provider = provider
        };

        _context.ExternalAuthExchangeCodes.Add(entity);
        await _context.SaveChangesAsync();

        return rawCode;
    }

    private string GenerateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSecret));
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
            issuer: _jwtIssuer,
            audience: _jwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_accessTokenExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<RefreshToken> GenerateRefreshTokenAsync(int userId, string? deviceId)
    {
        var normalizedDeviceId = string.IsNullOrWhiteSpace(deviceId) ? DefaultDeviceId : deviceId.Trim();

        var activeTokensForDevice = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.DeviceId == normalizedDeviceId && rt.RevokedAt == null && rt.ExpiresAt > DateTime.UtcNow)
            .ToListAsync();

        foreach (var token in activeTokensForDevice)
            token.RevokedAt = DateTime.UtcNow;

        var refreshToken = new RefreshToken
        {
            Token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
            UserId = userId,
            DeviceId = normalizedDeviceId,
            ExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenExpiryDays),
            CreatedAt = DateTime.UtcNow
        };

        _context.RefreshTokens.Add(refreshToken);
        return refreshToken;
    }

    private IExternalAuthProvider ResolveProvider(ExternalLoginProvider provider)
    {
        return provider switch
        {
            ExternalLoginProvider.Google => _googleProvider,
            ExternalLoginProvider.Microsoft => _microsoftProvider,
            _ => throw new ArgumentException($"Provider non supportato: {provider}")
        };
    }

    private static string GenerateRandomString(int byteCount)
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(byteCount))
            .Replace("/", "_").Replace("+", "-").Replace("=", "");
    }

    private static string GenerateCodeVerifier()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("/", "_").Replace("+", "-").Replace("=", "");
    }

    private static string GenerateCodeChallenge(string codeVerifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Convert.ToBase64String(hash)
            .Replace("/", "_").Replace("+", "-").Replace("=", "");
    }

    private static string HashString(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(hash);
    }

    private static bool IsGoogleConfigured()
    {
        var clientId = Environment.GetEnvironmentVariable("GOOGLE_OAUTH_CLIENT_ID");
        return !string.IsNullOrWhiteSpace(clientId) && clientId != "<google_client_id>";
    }

    private static bool IsMicrosoftConfigured()
    {
        var clientId = Environment.GetEnvironmentVariable("MICROSOFT_OAUTH_CLIENT_ID");
        return !string.IsNullOrWhiteSpace(clientId) && clientId != "<microsoft_client_id>";
    }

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
