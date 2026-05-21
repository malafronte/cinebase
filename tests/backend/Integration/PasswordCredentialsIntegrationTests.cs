using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class PasswordCredentialsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PasswordCredentialsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<User> SeedUserAsync(FilmAPI.Data.FilmDbContext db, string email = "test@test.com", string password = "TestPass1", UserRole role = UserRole.User, bool? localCredentials = null, bool disabled = false)
    {
        var user = new User
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = localCredentials != false ? BCrypt.Net.BCrypt.HashPassword(password) : null,
            LocalCredentialsEnabled = localCredentials ?? true,
            EmailVerifiedAtUtc = localCredentials == false ? null : DateTime.UtcNow,
            Nome = "Test",
            Cognome = "User",
            Ruolo = role,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0,
            IsDisabled = disabled
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task PC1_ChangePassword_Success()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/change-password", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PC2_ChangePassword_WrongCurrentPassword()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "WrongPass1", NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/change-password", dto);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PC3_ChangePassword_SocialOnly_Rejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, localCredentials: false);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "Anything1", NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/change-password", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PC4_LoginWithOldPasswordAfterChange_Fails()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "NewPass2" };
        await client.PostAsJsonAsync("/auth/change-password", dto);

        var loginClient = _factory.CreateAnonymousClient();
        var loginDto = new LoginRequestDTO { Email = "test@test.com", Password = "TestPass1" };
        var loginResponse = await loginClient.PostAsJsonAsync("/auth/login", loginDto);

        Assert.Equal(HttpStatusCode.Unauthorized, loginResponse.StatusCode);
    }

    [Fact]
    public async Task PC5_LoginWithNewPasswordAfterChange_Success()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "NewPass2" };
        await client.PostAsJsonAsync("/auth/change-password", dto);

        var loginClient = _factory.CreateAnonymousClient();
        var loginDto = new LoginRequestDTO { Email = "test@test.com", Password = "NewPass2" };
        var loginResponse = await loginClient.PostAsJsonAsync("/auth/login", loginDto);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
    }

    [Fact]
    public async Task PC6_ChangePassword_RevokesRefreshTokens()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        // Login first to get a refresh token
        var loginClient = _factory.CreateAnonymousClient();
        var loginDto = new LoginRequestDTO { Email = "test@test.com", Password = "TestPass1", DeviceId = "test-device" };
        var loginResponse = await loginClient.PostAsJsonAsync("/auth/login", loginDto);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        // Change password
        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");
        var changeDto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "NewPass2" };
        await client.PostAsJsonAsync("/auth/change-password", changeDto);

        // Try to refresh with old token - should fail
        loginClient.DefaultRequestHeaders.Add("Origin", "http://localhost:5001");
        loginClient.DefaultRequestHeaders.Add("Referer", "http://localhost:5001/");
        var refreshDto = new RefreshTokenRequestDTO { DeviceId = "test-device" };
        var refreshResponse = await loginClient.PostAsJsonAsync("/auth/refresh", refreshDto);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task PC7_ChangePassword_IncrementsAuthVersion()
    {
        int authVersion = 0;
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db);
            authVersion = user.AuthVersion;
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "NewPass2" };
        await client.PostAsJsonAsync("/auth/change-password", dto);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var user = await db.Users.FindAsync(1);
        Assert.True(user!.AuthVersion > authVersion);
    }

    [Fact]
    public async Task PC8_ForgotPassword_ExistingEmail_ReturnsGenericMessage()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAnonymousClient();
        var dto = new ForgotPasswordRequestDTO { Email = "test@test.com" };
        var response = await client.PostAsJsonAsync("/auth/forgot-password", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Se l'indirizzo", body);
    }

    [Fact]
    public async Task PC9_ForgotPassword_NonExistentEmail_SameGenericMessage()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var dto = new ForgotPasswordRequestDTO { Email = "nonexistent@test.com" };
        var response = await client.PostAsJsonAsync("/auth/forgot-password", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Se l'indirizzo", body);
    }

    [Fact]
    public async Task PC10_ForgotPassword_DisabledUser_NoEmailSent()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, disabled: true);
        });

        _factory.AccountEmailService.Reset();

        var client = _factory.CreateAnonymousClient();
        var dto = new ForgotPasswordRequestDTO { Email = "test@test.com" };
        var response = await client.PostAsJsonAsync("/auth/forgot-password", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(_factory.AccountEmailService.SentEmails);
    }

    [Fact]
    public async Task PC11_ForgotPassword_SendsEmailWithCorrectUrl()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAnonymousClient();
        var dto = new ForgotPasswordRequestDTO { Email = "test@test.com" };
        await client.PostAsJsonAsync("/auth/forgot-password", dto);

        // Token is now created synchronously; wait for async email task
        await Task.Delay(200);

        var sent = _factory.AccountEmailService.SentEmails;
        Assert.NotEmpty(sent);
        Assert.Equal("test@test.com", sent[0].RecipientEmail);
        Assert.Contains("password/reimposta?token=", sent[0].ActionUrl!);
        Assert.Equal("PasswordReset", sent[0].Tipo);

        // Verify token exists in DB
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var tokens = await db.AccountActionTokens.Where(t => t.UserId == 1).ToListAsync();
        Assert.NotEmpty(tokens);
    }

    [Fact]
    public async Task PC12_ResetPassword_ValidToken_Success()
    {
        int userId = 0;
        string rawToken = "";
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db);
            userId = user.Id;
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            rawToken = await tokenService.CreateTokenAsync(userId, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        }

        var client = _factory.CreateAnonymousClient();
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/reset-password", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PC13_ResetPassword_LoginWithNewPassword()
    {
        int userId = 0;
        string rawToken = "";
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db);
            userId = user.Id;
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            rawToken = await tokenService.CreateTokenAsync(userId, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        }

        var client = _factory.CreateAnonymousClient();
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        await client.PostAsJsonAsync("/auth/reset-password", dto);

        var loginDto = new LoginRequestDTO { Email = "test@test.com", Password = "NewPass2" };
        var loginResponse = await client.PostAsJsonAsync("/auth/login", loginDto);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
    }

    [Fact]
    public async Task PC14_ResetPassword_ReusedToken_Rejected()
    {
        int userId = 0;
        string rawToken = "";
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db);
            userId = user.Id;
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            rawToken = await tokenService.CreateTokenAsync(userId, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        }

        var client = _factory.CreateAnonymousClient();
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        var response1 = await client.PostAsJsonAsync("/auth/reset-password", dto);
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);

        var response2 = await client.PostAsJsonAsync("/auth/reset-password", dto);
        Assert.Equal(HttpStatusCode.BadRequest, response2.StatusCode);
    }

    [Fact]
    public async Task PC15_ResetPassword_InvalidToken_Rejected()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var dto = new ResetPasswordRequestDTO { Token = "invalid-token-string", NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/reset-password", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PC16_ResetPassword_ExpiredToken_Rejected()
    {
        int userId = 0;
        string rawToken = "";
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db);
            userId = user.Id;
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            rawToken = await tokenService.CreateTokenAsync(userId, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMilliseconds(1), null, null);

            var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
            var stored = await db.AccountActionTokens.FirstAsync(t => t.UserId == userId);
            stored.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateAnonymousClient();
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/reset-password", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PC17_ResetPassword_RevokesRefreshTokens()
    {
        int userId = 0;
        string rawToken = "";
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, password: "OldPass1");
            userId = user.Id;
        });

        // Login to get refresh token
        var loginClient = _factory.CreateAnonymousClient();
        var loginDto = new LoginRequestDTO { Email = "test@test.com", Password = "OldPass1", DeviceId = "dev1" };
        var loginResponse = await loginClient.PostAsJsonAsync("/auth/login", loginDto);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        // Create reset token
        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            rawToken = await tokenService.CreateTokenAsync(userId, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        }

        // Reset password
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        await loginClient.PostAsJsonAsync("/auth/reset-password", dto);

        // Old refresh should be invalid
        loginClient.DefaultRequestHeaders.Add("Origin", "http://localhost:5001");
        loginClient.DefaultRequestHeaders.Add("Referer", "http://localhost:5001/");
        var refreshDto = new RefreshTokenRequestDTO { DeviceId = "dev1" };
        var refreshResponse = await loginClient.PostAsJsonAsync("/auth/refresh", refreshDto);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task PC18_ResetPassword_IncrementsAuthVersion()
    {
        int userId = 0;
        string rawToken = "";
        int initialAuth = 0;
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, password: "OldPass1");
            userId = user.Id;
            initialAuth = user.AuthVersion;
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            rawToken = await tokenService.CreateTokenAsync(userId, AccountActionTokenPurpose.PasswordReset, TimeSpan.FromMinutes(30), null, null);
        }

        var client = _factory.CreateAnonymousClient();
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        await client.PostAsJsonAsync("/auth/reset-password", dto);

        using var scope2 = _factory.Services.CreateScope();
        var db = scope2.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var user = await db.Users.FindAsync(userId);
        Assert.True(user!.AuthVersion > initialAuth);
    }

    [Fact]
    public async Task PC19_ResetPassword_SocialOnly_SetsPasswordAndEnablesCredentials()
    {
        int userId = 0;
        string rawToken = "";
        await _factory.ResetDatabaseAsync(async db =>
        {
            var user = await SeedUserAsync(db, password: "NoPass1", localCredentials: false);
            userId = user.Id;
            user.PasswordHash = null;
            await db.SaveChangesAsync();
        });

        // Forgot password for social-only user creates SetPassword token synchronously
        var client = _factory.CreateAnonymousClient();
        var forgotDto = new ForgotPasswordRequestDTO { Email = "test@test.com" };
        await client.PostAsJsonAsync("/auth/forgot-password", forgotDto);

        // Token is created synchronously now - read from DB
        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccountTokenService>();
            var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
            var storedToken = await db.AccountActionTokens
                .Where(t => t.UserId == userId && t.Purpose == AccountActionTokenPurpose.SetPassword)
                .OrderByDescending(t => t.CreatedAtUtc)
                .FirstOrDefaultAsync();
            Assert.NotNull(storedToken);

            // Wait for email
            await Task.Delay(200);
            var sent = _factory.AccountEmailService.SentEmails;
            Assert.NotEmpty(sent);
            Assert.Equal("SetPassword", sent[0].Tipo);

            var actionUrl = sent[0].ActionUrl!;
            var tokenStart = actionUrl.IndexOf("token=") + 6;
            rawToken = Uri.UnescapeDataString(actionUrl[tokenStart..]);
        }

        // Reset with SetPassword token
        var dto = new ResetPasswordRequestDTO { Token = rawToken, NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/reset-password", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify local credentials are now enabled
        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var user = await db2.Users.FindAsync(userId);
        Assert.True(user!.LocalCredentialsEnabled);
        Assert.NotNull(user.PasswordHash);
    }

    [Fact]
    public async Task PC20_ChangePassword_UnauthorizedAnonymous()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "NewPass2" };
        var response = await client.PostAsJsonAsync("/auth/change-password", dto);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PC21_RequestSetPassword_SendsEmail()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, localCredentials: false);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");
        var response = await client.PostAsync("/auth/set-password/request", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await Task.Delay(50);
        var sent = _factory.AccountEmailService.SentEmails;
        Assert.NotEmpty(sent);
        Assert.Equal("test@test.com", sent[0].RecipientEmail);
        Assert.Contains("password/reimposta?token=", sent[0].ActionUrl!);
        Assert.Equal("SetPassword", sent[0].Tipo);
    }

    [Fact]
    public async Task PC22_RequestSetPassword_UnauthorizedAnonymous()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsync("/auth/set-password/request", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PC23_GetAccountSecurity_ReturnsSecurityInfo()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");
        var response = await client.GetAsync("/auth/security/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var security = await response.Content.ReadFromJsonAsync<AccountSecurityDTO>();
        Assert.NotNull(security);
        Assert.True(security!.LocalCredentialsEnabled);
        Assert.False(security.IsDisabled);
    }

    [Fact]
    public async Task PC24_GetAccountSecurity_UnauthorizedAnonymous()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/auth/security/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PC25_ChangePassword_NewPasswordSameAsOld()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "TestPass1" };
        var response = await client.PostAsJsonAsync("/auth/change-password", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PC26_ChangePassword_WeakNewPassword()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAuthenticatedClient("User", userId: 1, email: "test@test.com");

        var dto = new ChangePasswordRequestDTO { CurrentPassword = "TestPass1", NewPassword = "short" };
        var response = await client.PostAsJsonAsync("/auth/change-password", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PC27_ForgotPassword_ExistingEmail_SendsEmail_NonEnumeration()
    {
        // Verify both cases return same status code and similar body structure
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAnonymousClient();

        var existsDto = new ForgotPasswordRequestDTO { Email = "test@test.com" };
        var existsResponse = await client.PostAsJsonAsync("/auth/forgot-password", existsDto);
        var existsBody = await existsResponse.Content.ReadAsStringAsync();

        var nonexistDto = new ForgotPasswordRequestDTO { Email = "nonexist@test.com" };
        var nonexistResponse = await client.PostAsJsonAsync("/auth/forgot-password", nonexistDto);
        var nonexistBody = await nonexistResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, existsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, nonexistResponse.StatusCode);
        Assert.Equal(existsBody, nonexistBody);
    }

    [Fact]
    public async Task PC28_ForgotPassword_CreatesTokenForExistingUser()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db);
        });

        var client = _factory.CreateAnonymousClient();
        var dto = new ForgotPasswordRequestDTO { Email = "test@test.com" };
        await client.PostAsJsonAsync("/auth/forgot-password", dto);

        // Token is created synchronously now
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var tokens = await db.AccountActionTokens.Where(t => t.UserId == 1).ToListAsync();
        Assert.NotEmpty(tokens);
    }
}
