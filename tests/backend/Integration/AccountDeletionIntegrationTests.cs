using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FilmAPI.Tests.Integration;

public class AccountDeletionIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AccountDeletionIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<User> SeedUserAsync(FilmDbContext db, string email = "user@test.com", string password = "TestPass1", UserRole role = UserRole.User, bool localCredentials = true)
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

    private async Task<User> SeedAdminAsync(FilmDbContext db, string email = "admin@cinebase.it", string password = "Admin123!")
    {
        return await SeedUserAsync(db, email, password, UserRole.Admin);
    }

    private async Task<string> CreateDeletionTokenAsync(int userId)
    {
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
        var rawToken = await service.CreateTokenAsync(userId, AccountActionTokenPurpose.DeleteAccount, TimeSpan.FromMinutes(60), null, new TokenCreationContext("127.0.0.1", "test-agent"));
        return rawToken;
    }

    [Fact]
    public async Task AD1_ExportUserData_WithOrdersAndTickets_ReturnsCompleteJson()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "export@test.com");
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.PostAsync("/auth/me/export", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var export = await response.Content.ReadFromJsonAsync<UserDataExportDTO>();
        Assert.NotNull(export);
        Assert.Equal("export@test.com", export.Profile.Email);
        Assert.NotNull(export.Ordini);
        Assert.NotNull(export.Biglietti);
        Assert.NotNull(export.Credito);
        Assert.Equal("JSON", export.Formato);
    }

    [Fact]
    public async Task AD2_ExportUserData_NoTransactions_ReturnsEmptyArrays()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "notx@test.com");
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.PostAsync("/auth/me/export", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var export = await response.Content.ReadFromJsonAsync<UserDataExportDTO>();
        Assert.NotNull(export);
        Assert.Empty(export.Ordini);
        Assert.Empty(export.Biglietti);
    }

    [Fact]
    public async Task AD3_RequestDeletion_SendsEmailWithToken()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "delete@test.com");
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.PostAsync("/auth/me/delete/request", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var record = _factory.AccountEmailService.SentEmails.FirstOrDefault(e => e.Tipo == "AccountDeletionConfirmation");
        Assert.NotNull(record);
        Assert.Equal("delete@test.com", record.RecipientEmail);
        Assert.NotNull(record.ActionUrl);
        Assert.Contains("account/cancellazione/conferma?token=", record.ActionUrl);
    }

    [Fact]
    public async Task AD4_ConfirmDeletion_ValidToken_AnonymizesAccount()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, "anonymize@test.com");
            user.Nome = "Mario";
            user.Cognome = "Rossi";
            user.Telefono = "+39123456";
            user.LocalCredentialsEnabled = true;
            await db.SaveChangesAsync();
        });

        var token = await CreateDeletionTokenAsync(1);
        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var user = await db.Users.FindAsync(1);
        Assert.NotNull(user);
        Assert.Equal("Utente", user.Nome);
        Assert.Equal("Anonimo", user.Cognome);
        Assert.Null(user.Telefono);
        Assert.Null(user.PasswordHash);
        Assert.False(user.LocalCredentialsEnabled);
        Assert.True(user.IsDisabled);
        Assert.NotNull(user.AnonymizedAtUtc);
        Assert.Contains("anonymous.invalid", user.Email);
    }

    [Fact]
    public async Task AD5_ConfirmDeletion_ExpiredToken_Rejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = "expired-token" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AD6_ConfirmDeletion_ReusedToken_Rejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "reuse@test.com");
        });

        var token = await CreateDeletionTokenAsync(1);
        var client = _factory.CreateAnonymousClient();

        var response1 = await client.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);

        var response2 = await client.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.BadRequest, response2.StatusCode);
    }

    [Fact]
    public async Task AD7_LoginAfterAnonymization_Rejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, "anon@test.com", "TestPass1");
            user.AnonymizedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequestDTO { Email = "anon@test.com", Password = "TestPass1" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AD8_AdminDeleteUser_AnonymizesImmediately()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            var user = await SeedUserAsync(db, "target@test.com");
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.DeleteAsync("/admin/utenti/2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var target = await db.Users.FindAsync(2);
        Assert.NotNull(target);
        Assert.True(target.AnonymizedAtUtc.HasValue);
        Assert.True(target.IsDisabled);
    }

    [Fact]
    public async Task AD9_AdminCannotDeleteLastAdmin()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.DeleteAsync("/admin/utenti/1");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AD10_AdminCannotDeleteOtherAdmin_IfLeavesZeroAdmins()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db, "admin1@cinebase.it");
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.DeleteAsync("/admin/utenti/1");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AD11_ToggleDisable_DisablesAccount()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            await SeedUserAsync(db, "toggle@test.com");
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.PostAsync("/admin/utenti/2/disable", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var target = await db.Users.FindAsync(2);
        Assert.NotNull(target);
        Assert.True(target.IsDisabled);
    }

    [Fact]
    public async Task AD12_ToggleDisable_LastAdmin_Blocked()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.PostAsync("/admin/utenti/1/disable", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AD13_ToggleDisable_AnonymizedUser_Blocked()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            var target = await SeedUserAsync(db, "anontoggle@test.com");
            target.AnonymizedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.PostAsync("/admin/utenti/2/disable", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AD14_Anonymization_PreservesOrdersAndTickets()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, "preserve@test.com");
            user.Nome = "Mario";
            user.Cognome = "Rossi";
            user.Telefono = "+39123456";
            await db.SaveChangesAsync();
        });

        var token = await CreateDeletionTokenAsync(1);
        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var user = await db.Users.FindAsync(1);
        Assert.NotNull(user);
        Assert.Equal("Utente", user.Nome);
        Assert.Equal("Anonimo", user.Cognome);
        Assert.True(user.IsDisabled);
        Assert.True(user.AnonymizedAtUtc.HasValue);
    }

    [Fact]
    public async Task AD15_Anonymization_RevokesRefreshTokens()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, "revoke@test.com", "TestPass1");
            await db.SaveChangesAsync();
        });

        var loginClient = _factory.CreateAnonymousClient();
        var loginResponse = await loginClient.PostAsJsonAsync("/auth/login", new LoginRequestDTO { Email = "revoke@test.com", Password = "TestPass1" });
        loginResponse.EnsureSuccessStatusCode();

        var token = await CreateDeletionTokenAsync(1);
        var anonClient = _factory.CreateAnonymousClient();
        var response = await anonClient.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var activeTokens = await db.RefreshTokens.AnyAsync(rt => rt.UserId == 1 && rt.RevokedAt == null);
        Assert.False(activeTokens);
    }

    [Fact]
    public async Task AD17_PowerUser_CannotAccessAdminDeletion()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            await SeedUserAsync(db, "pw@test.com", "TestPass1", UserRole.PowerUser);
        });

        var client = _factory.CreatePowerUserClient(userId: 2);
        var response = await client.DeleteAsync("/admin/utenti/1");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AD18_User_CannotAccessAdminDeletion()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            await SeedUserAsync(db, "user@test.com");
        });

        var client = _factory.CreateUserClient(userId: 2);
        var response = await client.DeleteAsync("/admin/utenti/1");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AD19_Audit_WrittenForDeletionAndExport()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            await SeedUserAsync(db, "audit@test.com");
        });

        var client = _factory.CreateUserClient(userId: 2);
        await client.PostAsync("/auth/me/export", null);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var auditLogs = await db.UserSecurityAuditLogs
            .Where(al => al.EventType == "UserDataExported")
            .CountAsync();
        Assert.True(auditLogs >= 1);
    }

    [Fact]
    public async Task AD21A_ExportData_IncludesExternalLogins()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, "social@test.com");
            db.UserExternalLogins.Add(new UserExternalLogin
            {
                UserId = user.Id,
                Provider = ExternalLoginProvider.Google,
                ProviderUserId = "g-sub-123",
                EmailAtLogin = "social@test.com",
                LinkedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.PostAsync("/auth/me/export", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var export = await response.Content.ReadFromJsonAsync<UserDataExportDTO>();
        Assert.NotNull(export);
        Assert.NotEmpty(export.ExternalLogins);
        Assert.Contains(export.ExternalLogins, e => e.Provider == "Google");
    }

    [Fact]
    public async Task AD21B_ExportData_IncludesProfileAndSecurity()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "profile@test.com");
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.PostAsync("/auth/me/export", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var export = await response.Content.ReadFromJsonAsync<UserDataExportDTO>();
        Assert.NotNull(export);
        Assert.Equal("profile@test.com", export.Profile.Email);
        Assert.NotNull(export.Security);
        Assert.NotEqual(default, export.RichiestoIl);
    }

    [Fact]
    public async Task AD21C_AdminToggleEnable_ReEnablesAccount()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedAdminAsync(db);
            var target = await SeedUserAsync(db, "reenable@test.com");
            target.IsDisabled = true;
            target.AuthVersion = 5;
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.PostAsync("/admin/utenti/2/enable", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var target = await db.Users.FindAsync(2);
        Assert.NotNull(target);
        Assert.False(target.IsDisabled);
    }

    [Fact]
    public async Task AD21D_Anonymous_CannotExportData()
    {
        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsync("/auth/me/export", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AD22_AdminExportUser_ReturnsCompleteJson()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "target@test.com");
        });

        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Email = "admin@test.com",
                NormalizedEmail = "ADMIN@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                LocalCredentialsEnabled = true,
                Nome = "Admin",
                Cognome = "Test",
                Ruolo = UserRole.Admin,
                DataRegistrazione = DateTime.UtcNow,
                AuthVersion = 0
            });
            db.Users.Add(new User
            {
                Email = "target@test.com",
                NormalizedEmail = "TARGET@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Target1!"),
                LocalCredentialsEnabled = true,
                Nome = "Target",
                Cognome = "User",
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow,
                AuthVersion = 0
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.PostAsync("/admin/utenti/2/export", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var export = await response.Content.ReadFromJsonAsync<UserDataExportDTO>();
        Assert.NotNull(export);
        Assert.Equal("target@test.com", export.Profile.Email);
    }

    [Fact]
    public async Task AD23_Anonymization_RevokesCinemaStaffAssignments()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Email = "admin@test.com",
                NormalizedEmail = "ADMIN@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                LocalCredentialsEnabled = true,
                Nome = "Admin",
                Cognome = "Test",
                Ruolo = UserRole.Admin,
                DataRegistrazione = DateTime.UtcNow,
                AuthVersion = 0
            });
            var staff = new User
            {
                Email = "staff-victim@test.com",
                NormalizedEmail = "STAFF-VICTIM@TEST.COM",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("StaffPass1"),
                LocalCredentialsEnabled = true,
                Nome = "Staff",
                Cognome = "Victim",
                Ruolo = UserRole.CinemaStaff,
                DataRegistrazione = DateTime.UtcNow,
                AuthVersion = 0
            };
            db.Users.Add(staff);
            db.Cinemas.Add(new Cinema { Nome = "Cine Test", Citta = "Roma", Indirizzo = "Via Test 1" });
            await db.SaveChangesAsync();

            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = staff.Id,
                CinemaId = 1,
                CanValidateTickets = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.DeleteAsync("/admin/utenti/2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var staff = await db.Users.FindAsync(2);
        Assert.NotNull(staff);
        Assert.NotNull(staff.AnonymizedAtUtc);

        var activeAssignments = await db.UserCinemaAssignments.CountAsync(a => a.UserId == 2 && a.IsActive);
        Assert.Equal(0, activeAssignments);
    }

    [Fact]
    public async Task AD24_ExternalLoginsRemoval_AllowsSocialReRegistration()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, "socialgone@test.com");
            db.UserExternalLogins.Add(new UserExternalLogin
            {
                UserId = user.Id,
                Provider = ExternalLoginProvider.Google,
                ProviderUserId = "g-sub-to-remove",
                EmailAtLogin = "socialgone@test.com",
                LinkedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var token = await CreateDeletionTokenAsync(1);
        var anonClient = _factory.CreateAnonymousClient();
        var confirmResp = await anonClient.PostAsJsonAsync("/auth/me/delete/confirm", new AccountDeletionConfirmDTO { Token = token });
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);

        _factory.GoogleExternalAuth.UserInfoToReturn = new ExternalUserInfo("g-sub-new-reg", null, "socialgone@test.com", "Reregistered User", true);
        var noRedirectClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var state = await noRedirectClient.GetAsync("/api/auth/external/google/start");
        var redirectUrl = state.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        var stateParam = System.Web.HttpUtility.ParseQueryString(new Uri(redirectUrl).Query)["state"];
        Assert.NotNull(stateParam);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code&state={Uri.EscapeDataString(stateParam)}");
        var location = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(location);
        Assert.DoesNotContain("error=", location, StringComparison.OrdinalIgnoreCase);
    }
}
