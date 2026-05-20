using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class AccountTokenIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AccountTokenIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<User> SeedUserAsync(FilmAPI.Data.FilmDbContext db, string email = "test@test.com", string password = "TestPass1", UserRole role = UserRole.User, bool localCredentials = true)
    {
        var user = new User
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = localCredentials ? BCrypt.Net.BCrypt.HashPassword(password) : null,
            LocalCredentialsEnabled = localCredentials,
            EmailVerifiedAtUtc = localCredentials ? DateTime.UtcNow : null,
            Nome = "Test",
            Cognome = "User",
            Ruolo = role,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0,
            IsDisabled = false
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task T1_CreateToken_StoresHashNotInPlaintext()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, new TokenCreationContext("127.0.0.1", "test-agent"));

        var storedToken = await db.AccountActionTokens.FirstAsync(t => t.UserId == 1);
        Assert.NotEqual(rawToken, storedToken.TokenHash);
        Assert.Equal(AccountTokenService.HashToken(rawToken), storedToken.TokenHash);
    }

    [Fact]
    public async Task T2_ValidateToken_ValidBeforeExpiry()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        var result = await service.ValidateTokenAsync(rawToken, AccountActionTokenPurpose.PasswordReset);

        Assert.NotNull(result);
        Assert.Equal(1, result!.UserId);
        Assert.Null(result.UsedAtUtc);
    }

    [Fact]
    public async Task T3_ValidateToken_WrongPurpose()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        var result = await service.ValidateTokenAsync(rawToken, AccountActionTokenPurpose.SetPassword);

        Assert.Null(result);
    }

    [Fact]
    public async Task T4_ValidateToken_InvalidTokenString()
    {
        await _factory.ResetDatabaseAsync();

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var result = await service.ValidateTokenAsync("invalid-token", AccountActionTokenPurpose.PasswordReset);
        Assert.Null(result);
    }

    [Fact]
    public async Task T5_ValidateToken_EmptyToken()
    {
        await _factory.ResetDatabaseAsync();

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var result = await service.ValidateTokenAsync("", AccountActionTokenPurpose.PasswordReset);
        Assert.Null(result);

        result = await service.ValidateTokenAsync(null!, AccountActionTokenPurpose.PasswordReset);
        Assert.Null(result);
    }

    [Fact]
    public async Task T6_ValidateToken_ExpiredTokenRejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMilliseconds(1), null, null);

        // Force expire by updating DB directly
        var storedToken = await db.AccountActionTokens.FirstAsync(t => t.UserId == 1);
        storedToken.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        var result = await service.ValidateTokenAsync(rawToken, AccountActionTokenPurpose.PasswordReset);
        Assert.Null(result);
    }

    [Fact]
    public async Task T7_ConsumeToken_SuccessOnce()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);

        var consumed = await service.ConsumeTokenAsync(rawToken, AccountActionTokenPurpose.PasswordReset);
        Assert.NotNull(consumed);
        Assert.NotNull(consumed!.UsedAtUtc);
        Assert.Equal(1, consumed.UserId);
    }

    [Fact]
    public async Task T8_ConsumeToken_UsedTokenRejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);

        await service.ConsumeTokenAsync(rawToken, AccountActionTokenPurpose.PasswordReset);
        var secondAttempt = await service.ConsumeTokenAsync(rawToken, AccountActionTokenPurpose.PasswordReset);

        Assert.Null(secondAttempt);
    }

    [Fact]
    public async Task T9_CreateToken_RevokesExistingTokensSamePurpose()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        var token1 = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        var token2 = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);

        var result1 = await service.ValidateTokenAsync(token1, AccountActionTokenPurpose.PasswordReset);
        Assert.Null(result1);

        var result2 = await service.ValidateTokenAsync(token2, AccountActionTokenPurpose.PasswordReset);
        Assert.NotNull(result2);
    }

    [Fact]
    public async Task T10_CreateToken_DifferentPurposeUnaffected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var resetToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        var setupToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.SetPassword, TimeSpan.FromMinutes(60), null, null);

        var resetResult = await service.ValidateTokenAsync(resetToken, AccountActionTokenPurpose.PasswordReset);
        Assert.NotNull(resetResult);

        var setupResult = await service.ValidateTokenAsync(setupToken, AccountActionTokenPurpose.SetPassword);
        Assert.NotNull(setupResult);
    }

    [Fact]
    public async Task T11_RevokeActiveTokens_ClearsTokens()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var token = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);

        await service.RevokeActiveTokensAsync(1, AccountActionTokenPurpose.PasswordReset);
        var result = await service.ValidateTokenAsync(token, AccountActionTokenPurpose.PasswordReset);

        Assert.Null(result);
    }

    [Fact]
    public async Task T12_CreateToken_WithActorUserId()
    {
        int actorId = 0;
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
            var actor = await SeedUserAsync(db, "actor@test.com", "TestPass1", UserRole.Admin);
            actorId = actor.Id;
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        await service.CreateTokenAsync(1, AccountActionTokenPurpose.AdminInvite, TimeSpan.FromHours(24), actorId, null);

        var storedToken = await db.AccountActionTokens.FirstAsync(t => t.UserId == 1);
        Assert.Equal(actorId, storedToken.CreatedByUserId);
    }

    [Fact]
    public async Task T13_CreateToken_WithContext()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, new TokenCreationContext("192.168.1.1", "Mozilla/5.0"));

        var storedToken = await db.AccountActionTokens.FirstAsync(t => t.UserId == 1);
        Assert.Equal("192.168.1.1", storedToken.RequestIp);
        Assert.Equal("Mozilla/5.0", storedToken.UserAgent);
    }

    [Fact]
    public async Task T14_CreateToken_ReturnsDifferentTokens()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();

        var token1 = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        var token2 = await service.CreateTokenAsync(1, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);

        Assert.NotEqual(token1, token2);
    }

    [Fact]
    public async Task T15_CreateToken_WithAdminInvitePurpose()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        var rawToken = await service.CreateTokenAsync(1, AccountActionTokenPurpose.AdminInvite, TimeSpan.FromHours(24), null, null);
        var storedToken = await db.AccountActionTokens.FirstAsync(t => t.UserId == 1);

        Assert.Equal(AccountActionTokenPurpose.AdminInvite, storedToken.Purpose);
        Assert.True(storedToken.ExpiresAtUtc > DateTime.UtcNow.AddHours(23));
        Assert.NotNull(await service.ValidateTokenAsync(rawToken, AccountActionTokenPurpose.AdminInvite));
    }

    [Fact]
    public async Task E1_AccountEmail_SendEmailVerification_CorrectUrl()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        var verificationUrl = "http://localhost:5001/account/verifica-email?token=abc123";
        var result = await emailService.SendEmailVerificationAsync("test@test.com", "Test User", verificationUrl);

        Assert.True(result.Success);
        var sent = _factory.AccountEmailService.SentEmails;
        Assert.Single(sent);
        Assert.Equal("test@test.com", sent[0].RecipientEmail);
        Assert.Equal("Test User", sent[0].RecipientName);
        Assert.Equal(verificationUrl, sent[0].ActionUrl);
        Assert.Equal("EmailVerification", sent[0].Tipo);
    }

    [Fact]
    public async Task E2_AccountEmail_SendPasswordReset_CorrectUrl()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        var resetUrl = "http://localhost:5001/password/reimposta?token=abc123";
        var result = await emailService.SendPasswordResetAsync("test@test.com", "Test User", resetUrl);

        Assert.True(result.Success);
        var sent = _factory.AccountEmailService.SentEmails;
        Assert.Single(sent);
        Assert.Equal("test@test.com", sent[0].RecipientEmail);
        Assert.Equal("Test User", sent[0].RecipientName);
        Assert.Equal(resetUrl, sent[0].ActionUrl);
        Assert.Equal("PasswordReset", sent[0].Tipo);
    }

    [Fact]
    public async Task E3_AccountEmail_SendSetPassword_CorrectUrl()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        var setupUrl = "http://localhost:5001/password/reimposta?token=xyz789";
        var result = await emailService.SendSetPasswordAsync("user@test.com", "User Name", setupUrl);

        Assert.True(result.Success);
        var sent = _factory.AccountEmailService.SentEmails;
        Assert.Single(sent);
        Assert.Equal("user@test.com", sent[0].RecipientEmail);
        Assert.Equal(setupUrl, sent[0].ActionUrl);
        Assert.Equal("SetPassword", sent[0].Tipo);
    }

    [Fact]
    public async Task E4_AccountEmail_SendAdminInvite_CorrectUrl()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        var inviteUrl = "http://localhost:5001/password/reimposta?token=inv123";
        var result = await emailService.SendAdminInviteAsync("admin@test.com", "Admin User", inviteUrl, "Admin");

        Assert.True(result.Success);
        var sent = _factory.AccountEmailService.SentEmails;
        Assert.Single(sent);
        Assert.Equal("admin@test.com", sent[0].RecipientEmail);
        Assert.Equal(inviteUrl, sent[0].ActionUrl);
        Assert.Equal("AdminInvite", sent[0].Tipo);
        Assert.Contains("Admin", sent[0].Subject);
    }

    [Fact]
    public async Task E5_AccountEmail_SendPasswordChanged()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        var result = await emailService.SendPasswordChangedAsync("test@test.com", "Test User");

        Assert.True(result.Success);
        var sent = _factory.AccountEmailService.SentEmails;
        Assert.Single(sent);
        Assert.Equal("test@test.com", sent[0].RecipientEmail);
        Assert.Equal("PasswordChanged", sent[0].Tipo);
        Assert.Null(sent[0].ActionUrl);
    }

    [Fact]
    public async Task E6_AccountEmail_ForceFailure()
    {
        await _factory.ResetDatabaseAsync();

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        _factory.AccountEmailService.ForceFailure = true;
        _factory.AccountEmailService.FailureMessage = "Test force failure";

        var result = await emailService.SendPasswordResetAsync("test@test.com", "Test", "http://localhost/url");

        Assert.False(result.Success);
        Assert.Equal("Test force failure", result.ErrorMessage);
        Assert.Empty(_factory.AccountEmailService.SentEmails);
    }

    [Fact]
    public async Task E7_AccountEmail_MultipleEmailsTracked()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IAccountEmailService>();

        await emailService.SendEmailVerificationAsync("user1@test.com", "User1", "http://localhost/1");
        await emailService.SendPasswordResetAsync("user2@test.com", "User2", "http://localhost/2");
        await emailService.SendSetPasswordAsync("user3@test.com", "User3", "http://localhost/3");
        await emailService.SendAdminInviteAsync("user4@test.com", "User4", "http://localhost/4", "PowerUser");

        var sent = _factory.AccountEmailService.SentEmails;
        Assert.Equal(4, sent.Count);
        Assert.Equal("user1@test.com", sent[0].RecipientEmail);
        Assert.Equal("user2@test.com", sent[1].RecipientEmail);
        Assert.Equal("user3@test.com", sent[2].RecipientEmail);
        Assert.Equal("user4@test.com", sent[3].RecipientEmail);
    }

    [Fact]
    public async Task R1_RedirectUrlValidator_ValidPaths()
    {
        Assert.True(RedirectUrlValidator.IsValidInternalRedirect("/account"));
        Assert.True(RedirectUrlValidator.IsValidInternalRedirect("/accedi?foo=bar"));
        Assert.True(RedirectUrlValidator.IsValidInternalRedirect("/admin/utenti"));
        Assert.True(RedirectUrlValidator.IsValidInternalRedirect("/password/reimposta?token=abc"));
    }

    [Fact]
    public async Task R2_RedirectUrlValidator_RejectsExternal()
    {
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect("https://evil.com"));
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect("//evil.com"));
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect("http://localhost:5001/account"));
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect("ftp://example.com"));
    }

    [Fact]
    public async Task R3_RedirectUrlValidator_RejectsEmpty()
    {
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect(null));
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect(""));
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect("   "));
    }

    [Fact]
    public async Task R4_RedirectUrlValidator_RejectsBackslashDouble()
    {
        Assert.False(RedirectUrlValidator.IsValidInternalRedirect("\\\\evil.com\\path"));
    }

    [Fact]
    public async Task R5_RedirectUrlValidator_Normalize()
    {
        Assert.Equal("/account", RedirectUrlValidator.Normalize("/account"));
        Assert.Null(RedirectUrlValidator.Normalize("https://evil.com"));
        Assert.Null(RedirectUrlValidator.Normalize(null));
    }

    [Fact]
    public async Task A1_UserSecurityAudit_LogsEvent()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var auditService = scope.ServiceProvider.GetRequiredService<IUserSecurityAuditService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        await auditService.LogAsync("PasswordResetRequested", 1, null, null, "127.0.0.1", "test-agent", "{\"key\":\"value\"}");

        var logs = await db.UserSecurityAuditLogs.ToListAsync();
        Assert.Single(logs);
        Assert.Equal("PasswordResetRequested", logs[0].EventType);
        Assert.Equal(1, logs[0].UserId);
        Assert.Equal("127.0.0.1", logs[0].IpAddress);
        Assert.Equal("test-agent", logs[0].UserAgent);
        Assert.Equal("{\"key\":\"value\"}", logs[0].MetadataJson);
        Assert.True(logs[0].CreatedAtUtc > DateTime.UtcNow.AddSeconds(-10));
    }

    [Fact]
    public async Task A2_UserSecurityAudit_LogsWithActor()
    {
        int actorId = 0;
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
            var actor = await SeedUserAsync(db, "actor@test.com", "TestPass1", UserRole.Admin);
            actorId = actor.Id;
        });

        using var scope = _factory.Services.CreateScope();
        var auditService = scope.ServiceProvider.GetRequiredService<IUserSecurityAuditService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        await auditService.LogAsync("RoleChanged", 1, actorId, null, null, null, null);

        var log = await db.UserSecurityAuditLogs.FirstAsync();
        Assert.Equal(1, log.UserId);
        Assert.Equal(actorId, log.ActorUserId);
    }

    [Fact]
    public async Task A3_UserSecurityAudit_LogsWithProvider()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        using var scope = _factory.Services.CreateScope();
        var auditService = scope.ServiceProvider.GetRequiredService<IUserSecurityAuditService>();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();

        await auditService.LogAsync("ExternalLoginSucceeded", 1, null, "Google", "10.0.0.1", null, null);

        var log = await db.UserSecurityAuditLogs.FirstAsync();
        Assert.Equal("Google", log.Provider);
        Assert.Equal("ExternalLoginSucceeded", log.EventType);
    }
}
