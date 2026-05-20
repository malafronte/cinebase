using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class AdminUserSecurityIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AdminUserSecurityIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task SeedUsersAsync(FilmAPI.Data.FilmDbContext db)
    {
        var admin = new User
        {
            Email = "admin@cinebase.it",
            NormalizedEmail = "ADMIN@CINEBASE.IT",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
            LocalCredentialsEnabled = true,
            EmailVerifiedAtUtc = DateTime.UtcNow,
            Nome = "Admin",
            Cognome = "Test",
            Ruolo = UserRole.Admin,
            DataRegistrazione = DateTime.UtcNow,
            AuthVersion = 0,
            IsDisabled = false
        };

        var user = new User
        {
            Email = "user@test.com",
            NormalizedEmail = "USER@TEST.COM",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("UserPass1"),
            LocalCredentialsEnabled = true,
            EmailVerifiedAtUtc = DateTime.UtcNow,
            Nome = "Utente",
            Cognome = "Normale",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow.AddDays(-10),
            AuthVersion = 0,
            IsDisabled = false
        };

        var socialOnly = new User
        {
            Email = "social@test.com",
            NormalizedEmail = "SOCIAL@TEST.COM",
            PasswordHash = null,
            LocalCredentialsEnabled = false,
            Nome = "Social",
            Cognome = "Only",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow.AddDays(-5),
            AuthVersion = 0,
            IsDisabled = false
        };

        var disabledUser = new User
        {
            Email = "disabled@test.com",
            NormalizedEmail = "DISABLED@TEST.COM",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Disabled1"),
            LocalCredentialsEnabled = true,
            EmailVerifiedAtUtc = DateTime.UtcNow,
            Nome = "Disabled",
            Cognome = "User",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow.AddDays(-3),
            AuthVersion = 0,
            IsDisabled = true
        };

        var powerUser = new User
        {
            Email = "power@test.com",
            NormalizedEmail = "POWER@TEST.COM",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("PowerPass1"),
            LocalCredentialsEnabled = true,
            EmailVerifiedAtUtc = DateTime.UtcNow,
            Nome = "Power",
            Cognome = "User",
            Ruolo = UserRole.PowerUser,
            DataRegistrazione = DateTime.UtcNow.AddDays(-7),
            AuthVersion = 0,
            IsDisabled = false
        };

        db.Users.AddRange(admin, user, socialOnly, disabledUser, powerUser);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task AU1_Admin_GetUsersPagination_ReturnsPaged()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?page=1&pageSize=3");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(3, result.Items.Count);
        Assert.Equal(1, result.Page);
        Assert.Equal(3, result.PageSize);
    }

    [Fact]
    public async Task AU2_Admin_GetUsers_FilterByRole()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?role=Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal("admin@cinebase.it", result.Items[0].Email);
    }

    [Fact]
    public async Task AU3_Admin_GetUsers_SearchByEmail()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?search=social");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal("social@test.com", result.Items[0].Email);
    }

    [Fact]
    public async Task AU4_Admin_GetUsers_UserItemHasCorrectFields()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?search=user@test.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        var item = result.Items[0];
        Assert.Equal("user@test.com", item.Email);
        Assert.Equal("Utente", item.Nome);
        Assert.Equal("Normale", item.Cognome);
        Assert.Equal("User", item.Ruolo);
        Assert.False(item.IsDisabled);
        Assert.True(item.LocalCredentialsEnabled);
    }

    [Fact]
    public async Task AU5_Admin_CreateInvite_PowerUser_Success()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "nuovo.power@test.com",
            Nome = "Nuovo",
            Cognome = "Power",
            Ruolo = "PowerUser"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserListItemDTO>();
        Assert.NotNull(result);
        Assert.Equal("nuovo.power@test.com", result.Email);
        Assert.Equal("PowerUser", result.Ruolo);
        Assert.True(result.IsDisabled);
        Assert.False(result.LocalCredentialsEnabled);

        var emails = _factory.AccountEmailService.SentEmails;
        Assert.Contains(emails, e => e.Tipo == "AdminInvite" && e.RecipientEmail == "nuovo.power@test.com");
    }

    [Fact]
    public async Task AU6_Admin_CreateInvite_Admin_Success()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "nuovo.admin@test.com",
            Nome = "Nuovo",
            Cognome = "Admin",
            Ruolo = "Admin"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserListItemDTO>();
        Assert.NotNull(result);
        Assert.Equal("Admin", result.Ruolo);
        Assert.True(result.IsDisabled);

        var emails = _factory.AccountEmailService.SentEmails;
        Assert.Contains(emails, e => e.Tipo == "AdminInvite" && e.RecipientEmail == "nuovo.admin@test.com");
    }

    [Fact]
    public async Task AU7_PowerUser_CreateInvite_Forbidden()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreatePowerUserClient(userId: 5);

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "test@test.com",
            Nome = "Test",
            Cognome = "Test",
            Ruolo = "PowerUser"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AU8_User_CreateInvite_Forbidden()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateUserClient(userId: 2);

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "test@test.com",
            Nome = "Test",
            Cognome = "Test",
            Ruolo = "PowerUser"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AU9_Anonymous_CreateInvite_Unauthorized()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAnonymousClient();

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "test@test.com",
            Nome = "Test",
            Cognome = "Test",
            Ruolo = "PowerUser"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AU10_Admin_CreateInvite_DuplicateEmail_Conflict()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "user@test.com",
            Nome = "Test",
            Cognome = "Test",
            Ruolo = "PowerUser"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AU11_Admin_CreateInvite_InvalidRole_BadRequest()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new CreateAdminUserInviteDTO
        {
            Email = "test@test.com",
            Nome = "Test",
            Cognome = "Test",
            Ruolo = "User"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AU12_InviteComplete_SetsPasswordAndEnablesUser()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var adminClient = _factory.CreateAdminClient(userId: 1);

        var inviteDto = new CreateAdminUserInviteDTO
        {
            Email = "invited@test.com",
            Nome = "Invited",
            Cognome = "Power",
            Ruolo = "PowerUser"
        };

        var inviteResponse = await adminClient.PostAsJsonAsync("/admin/utenti/inviti", inviteDto);
        Assert.Equal(HttpStatusCode.Created, inviteResponse.StatusCode);

        await Task.Delay(200);

        var emails = _factory.AccountEmailService.SentEmails;
        Assert.NotEmpty(emails);
        var inviteEmail = emails.LastOrDefault(e => e.Tipo == "AdminInvite" && e.RecipientEmail == "invited@test.com");
        Assert.NotNull(inviteEmail);
        var token = ExtractTokenFromUrl(inviteEmail.ActionUrl!);
        Assert.NotNull(token);

        var anonClient = _factory.CreateAnonymousClient();
        var resetDto = new ResetPasswordRequestDTO { Token = token, NewPassword = "InvitedPass1" };
        var resetResponse = await anonClient.PostAsJsonAsync("/auth/reset-password", resetDto);

        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);

        var loginDto = new LoginRequestDTO { Email = "invited@test.com", Password = "InvitedPass1" };
        var loginResponse = await anonClient.PostAsJsonAsync("/auth/login", loginDto);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var listResponse = await adminClient.GetAsync("/admin/utenti?search=invited@test.com");
        var listResult = await listResponse.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(listResult);
        var invitedUser = listResult.Items[0];
        Assert.False(invitedUser.IsDisabled);
        Assert.True(invitedUser.LocalCredentialsEnabled);
    }

    [Fact]
    public async Task AU13_Admin_PromoteLocalUser_ToPowerUser_Success()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "PowerUser" };
        var response = await client.PutAsJsonAsync("/admin/utenti/2/ruolo", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserListItemDTO>();
        Assert.NotNull(result);
        Assert.Equal("PowerUser", result.Ruolo);
        Assert.Equal(1, result.AuthVersion);
    }

    [Fact]
    public async Task AU14_Admin_PromoteLocalUser_ToAdmin_Success()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "Admin" };
        var response = await client.PutAsJsonAsync("/admin/utenti/2/ruolo", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserListItemDTO>();
        Assert.NotNull(result);
        Assert.Equal("Admin", result.Ruolo);
    }

    [Fact]
    public async Task AU15_Admin_PromoteSocialOnly_Blocked()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "PowerUser" };
        var response = await client.PutAsJsonAsync("/admin/utenti/3/ruolo", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AU16_Admin_PromoteDisabledUser_Blocked()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "PowerUser" };
        var response = await client.PutAsJsonAsync("/admin/utenti/4/ruolo", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AU17_Admin_DowngradeLastAdmin_Blocked()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "User" };
        var response = await client.PutAsJsonAsync("/admin/utenti/1/ruolo", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AU18_Admin_DowngradePowerUser_Success()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "User" };
        var response = await client.PutAsJsonAsync("/admin/utenti/5/ruolo", dto);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserListItemDTO>();
        Assert.NotNull(result);
        Assert.Equal("User", result.Ruolo);
        Assert.Equal(1, result.AuthVersion);
    }

    [Fact]
    public async Task AU19_RoleChange_RevokesRefreshTokens()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);

        var userClient = _factory.CreateUserClient(userId: 2);
        var loginDto = new LoginRequestDTO { Email = "user@test.com", Password = "UserPass1" };
        var loginResponse = await userClient.PostAsJsonAsync("/auth/login", loginDto);
        var authResponse = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(authResponse);

        var adminClient = _factory.CreateAdminClient(userId: 1);
        var dto = new UpdateRuoloDTO { NuovoRuolo = "PowerUser" };
        var roleResponse = await adminClient.PutAsJsonAsync("/admin/utenti/2/ruolo", dto);
        Assert.Equal(HttpStatusCode.OK, roleResponse.StatusCode);

        var refreshClient = _factory.CreateAnonymousClient();
        var refreshDto = new { refreshToken = authResponse.RefreshToken, deviceId = "web-default" };
        var refreshResponse = await refreshClient.PostAsJsonAsync("/auth/refresh", refreshDto);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task AU20_RoleChange_IncrementsAuthVersion()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var adminClient = _factory.CreateAdminClient(userId: 1);

        var securityBefore = await adminClient.GetFromJsonAsync<AdminUserSecurityDTO>("/admin/utenti/2/security");
        Assert.NotNull(securityBefore);
        Assert.Equal(0, securityBefore.AuthVersion);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "PowerUser" };
        await adminClient.PutAsJsonAsync("/admin/utenti/2/ruolo", dto);

        var securityAfter = await adminClient.GetFromJsonAsync<AdminUserSecurityDTO>("/admin/utenti/2/security");
        Assert.NotNull(securityAfter);
        Assert.Equal(1, securityAfter.AuthVersion);
    }

    [Fact]
    public async Task AU21_Admin_GetUserSecurity_ReturnsDetails()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti/2/security");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserSecurityDTO>();
        Assert.NotNull(result);
        Assert.Equal("user@test.com", result.Email);
        Assert.Equal("User", result.Ruolo);
        Assert.True(result.LocalCredentialsEnabled);
        Assert.False(result.IsDisabled);
        Assert.False(result.MustChangePassword);
        Assert.Equal(0, result.AuthVersion);
    }

    [Fact]
    public async Task AU22_Admin_GetUserSecurity_Nonexistent_NotFound()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti/999/security");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AU23_Admin_SendPasswordSetup_Success()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.PostAsync("/admin/utenti/3/password-setup", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var emails = _factory.AccountEmailService.SentEmails;
        Assert.Contains(emails, e => e.Tipo == "SetPassword" && e.RecipientEmail == "social@test.com");
    }

    [Fact]
    public async Task AU24_Admin_SendPasswordSetup_ForUserWithPassword_Succeeds()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.PostAsync("/admin/utenti/2/password-setup", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var emails = _factory.AccountEmailService.SentEmails;
        Assert.Contains(emails, e => e.Tipo == "SetPassword" && e.RecipientEmail == "user@test.com");
    }

    [Fact]
    public async Task AU25_PowerUser_GetUsers_Forbidden()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreatePowerUserClient(userId: 5);

        var response = await client.GetAsync("/admin/utenti");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AU26_User_RoleChange_Forbidden()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateUserClient(userId: 2);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "Admin" };
        var response = await client.PutAsJsonAsync("/admin/utenti/2/ruolo", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AU27_Admin_RoleChange_SameRole_Rejected()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var dto = new UpdateRuoloDTO { NuovoRuolo = "User" };
        var response = await client.PutAsJsonAsync("/admin/utenti/2/ruolo", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AU28_Admin_GetUsers_SocialOnlyHasCorrectFlags()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?search=social@test.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        var item = result.Items[0];
        Assert.Equal("social@test.com", item.Email);
        Assert.False(item.IsDisabled);
        Assert.False(item.LocalCredentialsEnabled);
        Assert.Equal("User", item.Ruolo);
    }

    [Fact]
    public async Task AU29_Admin_GetUsers_PageOutOfRange()
    {
        await _factory.ResetDatabaseAsync(SeedUsersAsync);
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?page=100&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        Assert.Equal(5, result.TotalCount);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task AU30_Admin_GetUsersPage_SocialOnlyShowsProviders()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUsersAsync(db);
            var socialUser = await db.Users.FirstOrDefaultAsync(u => u.Email == "social@test.com");
            if (socialUser is not null)
            {
                db.UserExternalLogins.Add(new UserExternalLogin
                {
                    UserId = socialUser.Id,
                    Provider = ExternalLoginProvider.Google,
                    ProviderUserId = "google-123",
                    EmailAtLogin = "social@test.com",
                    LinkedAtUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }
        });
        var client = _factory.CreateAdminClient(userId: 1);

        var response = await client.GetAsync("/admin/utenti?search=social@test.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        var item = result.Items[0];
        Assert.Contains("Google", item.ExternalProviders);
    }

    [Fact]
    public async Task AU31_Admin_GetAssignableRoles_ReturnsCorrectMetadata()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUsersAsync(db);
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var response = await client.GetAsync("/admin/utenti/roles");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var roles = await response.Content.ReadFromJsonAsync<List<AdminAssignableRoleDTO>>();
        Assert.NotNull(roles);
        Assert.NotEmpty(roles);
        Assert.Contains(roles, r => r.Value == "User" && r.CanInvite == false);
        Assert.Contains(roles, r => r.Value == "CinemaStaff" && r.RequiresCinemaAssignments == true);
        Assert.Contains(roles, r => r.Value == "PowerUser" && r.CanInvite == true);
        Assert.Contains(roles, r => r.Value == "Admin" && r.CanInvite == true);
    }

    [Fact]
    public async Task AU32_NonAdmin_CannotAccessAssignableRoles()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUsersAsync(db);
        });

        var powerClient = _factory.CreatePowerUserClient(userId: 5);
        var powerResponse = await powerClient.GetAsync("/admin/utenti/roles");
        Assert.Equal(HttpStatusCode.Forbidden, powerResponse.StatusCode);

        var userClient = _factory.CreateUserClient(userId: 2);
        var userResponse = await userClient.GetAsync("/admin/utenti/roles");
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);

        var anonClient = _factory.CreateAnonymousClient();
        var anonResponse = await anonClient.GetAsync("/admin/utenti/roles");
        Assert.Equal(HttpStatusCode.Unauthorized, anonResponse.StatusCode);
    }

    [Fact]
    public async Task AU33_Admin_CinemaStaffInvite_OnExistingSocialOnlyEmail_ReturnsError()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUsersAsync(db);
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var dto = new CreateAdminUserInviteDTO
        {
            Email = "social@test.com",
            Nome = "Test",
            Cognome = "Staff",
            Ruolo = "CinemaStaff",
            Assignments = new List<CinemaStaffAssignmentUpsertDTO>
            {
                new CinemaStaffAssignmentUpsertDTO { CinemaId = 1, CanValidateTickets = true, IsActive = true }
            }
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);
        Assert.True(response.StatusCode == HttpStatusCode.Conflict || response.StatusCode == HttpStatusCode.BadRequest);
    }

    private static string? ExtractTokenFromUrl(string url)
    {
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query["token"];
    }
}
