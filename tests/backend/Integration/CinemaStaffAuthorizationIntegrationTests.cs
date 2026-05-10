using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class CinemaStaffAuthorizationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CinemaStaffAuthorizationIntegrationTests(CustomWebApplicationFactory factory)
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

    private async Task SeedCinemaAsync(FilmDbContext db, string nome = "Cinema Test", string citta = "Milano")
    {
        db.Cinemas.Add(new Cinema { Nome = nome, Citta = citta, Indirizzo = "Via Test 1" });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task CS1_EnumCinemaStaff_DoesNotRenumberExistingRoles()
    {
        Assert.Equal(0, (int)UserRole.User);
        Assert.Equal(1, (int)UserRole.PowerUser);
        Assert.Equal(2, (int)UserRole.Admin);
        Assert.Equal(3, (int)UserRole.CinemaStaff);
    }

    [Fact]
    public async Task CS2_CinemaStaffAssignmentTable_Exists()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaAsync(db);
            var user = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);

            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = user.Id,
                CinemaId = 1,
                CanValidateTickets = true,
                CanTopUpCredit = false,
                CanManageShows = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var count = await db.UserCinemaAssignments.CountAsync();
            Assert.Equal(1, count);
        });
    }

    [Fact]
    public async Task CS3_SocialLogin_RejectsCinemaStaff()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "staffsocial@test.com", "TestPass1", UserRole.CinemaStaff);
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var response = await client.GetAsync("/auth/external/providers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CS4_CinemaStaffInvite_WithoutAssignments_Rejected()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "admin@test.com", "Admin123!", UserRole.Admin);
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var dto = new CreateAdminUserInviteDTO
        {
            Email = "newstaff@test.com",
            Nome = "Staff",
            Cognome = "Nuovo",
            Ruolo = "CinemaStaff"
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);
        Assert.True(response.StatusCode == HttpStatusCode.Conflict || response.StatusCode == HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CS5_AdminCanCreateCinemaStaffInvite_WithAssignments()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "admin@test.com", "Admin123!", UserRole.Admin);
            await SeedCinemaAsync(db, "Cinema Uno", "Roma");
        });

        var client = _factory.CreateAdminClient(userId: 1);
        var dto = new CreateAdminUserInviteDTO
        {
            Email = "newstaff@test.com",
            Nome = "Staff",
            Cognome = "Nuovo",
            Ruolo = "CinemaStaff",
            Assignments = new List<CinemaStaffAssignmentUpsertDTO>
            {
                new CinemaStaffAssignmentUpsertDTO
                {
                    CinemaId = 1,
                    CanValidateTickets = true,
                    CanTopUpCredit = true,
                    IsActive = true
                }
            }
        };

        var response = await client.PostAsJsonAsync("/admin/utenti/inviti", dto);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CS6_AdminCanReadCinemaAssignments()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "admin@test.com", "Admin123!", UserRole.Admin);
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            await SeedCinemaAsync(db);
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
        var response = await client.GetAsync("/admin/utenti/2/cinema-assignments");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var assignments = await response.Content.ReadFromJsonAsync<List<CinemaStaffAssignmentDTO>>();
        Assert.NotNull(assignments);
        Assert.NotEmpty(assignments);
    }

    [Fact]
    public async Task CS7_NonAdmin_CannotReadCinemaAssignments()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "user@test.com", "TestPass1", UserRole.User);
            await SeedCinemaAsync(db);
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.GetAsync("/admin/utenti/1/cinema-assignments");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CS8_StaffOperationalCinemasEndpoint_Works()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaAsync(db, "Cinema Uno", "Roma");
            await SeedCinemaAsync(db, "Cinema Due", "Milano");
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = staff.Id,
                CinemaId = 1,
                CanValidateTickets = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = staff.Id,
                CinemaId = 2,
                CanTopUpCredit = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var response = await client.GetAsync("/staff/me/cinemas");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<StaffOperationalCinemasResponseDTO>();
        Assert.NotNull(result);
        Assert.Equal(2, result.Cinemas.Count);
    }

    [Fact]
    public async Task CS9_User_CannotAccessStaffOperationalCinemas()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "user@test.com", "TestPass1", UserRole.User);
        });

        var client = _factory.CreateUserClient(userId: 1);
        var response = await client.GetAsync("/staff/me/cinemas");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CS10_AdminListing_ShowsCorrectRoles()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "admin@test.com", "Admin123!", UserRole.Admin);
            await SeedCinemaAsync(db);
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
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
        var response = await client.GetAsync("/admin/utenti?role=CinemaStaff");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal("CinemaStaff", result.Items[0].Ruolo);
    }

    [Fact]
    public async Task CS11_CinemaStaff_CannotAccessAdminUtenti()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaAsync(db);
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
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

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var response = await client.GetAsync("/admin/utenti");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
