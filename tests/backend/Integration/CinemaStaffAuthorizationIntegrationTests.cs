using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;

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

        _factory.GoogleExternalAuth.UserInfoToReturn = new FilmAPI.Services.ExternalUserInfo("g-sub-staff", null, "staffsocial@test.com", "Staff Social", true);
        var noRedirectClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var stateResponse = await noRedirectClient.GetAsync("/api/auth/external/google/start?redirect=/account");
        var redirectUrl = stateResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("state=", redirectUrl);
        var state = System.Web.HttpUtility.ParseQueryString(new Uri(redirectUrl).Query)["state"];
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/google/callback?code=fake-code&state={state}");
        var errorRedirect = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(errorRedirect);
        Assert.Contains("error=", errorRedirect);
    }

    [Fact]
    public async Task CS3B_SocialLogin_RejectsCinemaStaff_Microsoft()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "staffmssocial@test.com", "TestPass1", UserRole.CinemaStaff);
        });

        _factory.MicrosoftExternalAuth.UserInfoToReturn = new FilmAPI.Services.ExternalUserInfo("ms-oid-staff", "9188040d-6c67-4c5b-b112-36a304b66dad", "staffmssocial@test.com", "Staff MS", true);
        var noRedirectClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var stateResponse = await noRedirectClient.GetAsync("/api/auth/external/microsoft/start?redirect=/account");
        var redirectUrl = stateResponse.Headers.Location?.ToString();
        Assert.NotNull(redirectUrl);
        Assert.Contains("state=", redirectUrl);
        var state = System.Web.HttpUtility.ParseQueryString(new Uri(redirectUrl).Query)["state"];
        Assert.NotNull(state);

        var callbackResponse = await noRedirectClient.GetAsync($"/auth/external/microsoft/callback?code=fake-code&state={state}");
        var errorRedirect = callbackResponse.Headers.Location?.ToString();
        Assert.NotNull(errorRedirect);
        Assert.Contains("error=", errorRedirect);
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

    [Fact]
    public async Task CS12_StaffOperationalCinemas_AnonymousReturns401()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.GetAsync("/staff/me/cinemas");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CS13_AdminUpdatesCinemaAssignments()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "admin@test.com", "Admin123!", UserRole.Admin);
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            await SeedCinemaAsync(db, "Cinema Uno", "Roma");
            await SeedCinemaAsync(db, "Cinema Due", "Milano");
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
        var dto = new CinemaStaffAssignmentsUpdateDTO
        {
            Assignments = new List<CinemaStaffAssignmentUpsertDTO>
            {
                new CinemaStaffAssignmentUpsertDTO
                {
                    CinemaId = 1,
                    CanValidateTickets = true,
                    CanTopUpCredit = true,
                    IsActive = true
                },
                new CinemaStaffAssignmentUpsertDTO
                {
                    CinemaId = 2,
                    CanValidateTickets = true,
                    CanManageShows = true,
                    IsActive = true
                }
            }
        };
        var response = await client.PutAsJsonAsync("/admin/utenti/2/cinema-assignments", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var readResponse = await client.GetAsync("/admin/utenti/2/cinema-assignments");
        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);
        var assignments = await readResponse.Content.ReadFromJsonAsync<List<CinemaStaffAssignmentDTO>>();
        Assert.NotNull(assignments);
        Assert.Equal(2, assignments.Count);
    }

    [Fact]
    public async Task CS14_AssignmentChange_RevokesSessionsAndIncrementsAuthVersion()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "admin@test.com", "Admin123!", UserRole.Admin);
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            await SeedCinemaAsync(db, "Cinema Uno", "Roma");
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
        var dto = new CinemaStaffAssignmentsUpdateDTO
        {
            Assignments = new List<CinemaStaffAssignmentUpsertDTO>
            {
                new CinemaStaffAssignmentUpsertDTO
                {
                    CinemaId = 1,
                    CanValidateTickets = true,
                    CanTopUpCredit = true,
                    CanManageShows = true,
                    IsActive = true
                }
            }
        };
        var response = await client.PutAsJsonAsync("/admin/utenti/2/cinema-assignments", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
        var updatedStaff = await db.Users.FindAsync(2);
        Assert.NotNull(updatedStaff);
        Assert.True(updatedStaff.AuthVersion > 0);
    }

    [Fact]
    public async Task CS15_StaffManagesShows_OnAuthorizedCinema()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaAsync(db, "Cinema Uno", "Roma");
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = staff.Id,
                CinemaId = 1,
                CanManageShows = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            db.Registi.Add(new FilmAPI.Model.Regista { Nome = "T", Cognome = "D" });
            await db.SaveChangesAsync();
            db.Films.Add(new FilmAPI.Model.Film { Titolo = "Test", Durata = 120, RegistaId = 1, CopertinaPath = "/media/test.jpg" });
            db.Sale.Add(new FilmAPI.Model.Sala { Nome = "S1", TipoSala = FilmAPI.Model.TipoSala.DueD, CinemaId = 1, Supplemento = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var response = await client.PostAsJsonAsync("/shows", new FilmAPI.DTO.ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(20),
            PrezzoBase = 10m
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CS16_StaffCannotManageShows_OnUnauthorizedCinema()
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
                CanManageShows = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            db.Registi.Add(new FilmAPI.Model.Regista { Nome = "T", Cognome = "D" });
            await db.SaveChangesAsync();
            db.Films.Add(new FilmAPI.Model.Film { Titolo = "Test", Durata = 120, RegistaId = 1, CopertinaPath = "/media/test.jpg" });
            db.Sale.Add(new FilmAPI.Model.Sala { Nome = "S2", TipoSala = FilmAPI.Model.TipoSala.DueD, CinemaId = 2, Supplemento = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var response = await client.PostAsJsonAsync("/shows", new FilmAPI.DTO.ShowCreateDTO
        {
            CinemaId = 2,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(20),
            PrezzoBase = 10m
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CS17_StaffCannotAccessFilmPost()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaAsync(db);
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = staff.Id,
                CinemaId = 1,
                CanManageShows = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            db.Registi.Add(new FilmAPI.Model.Regista { Nome = "T", Cognome = "D" });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var dto = new FilmAPI.DTO.FilmCreateDTO { Titolo = "New Film", Durata = 100, RegistaId = 1, CopertinaPath = "/media/new.jpg" };
        var response = await client.PostAsJsonAsync("/films", dto);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CS18_StaffCannotAccessCinemaPost()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaAsync(db, "Cinema Uno", "Roma");
            var staff = await SeedUserAsync(db, "staff@test.com", "TestPass1", UserRole.CinemaStaff);
            db.UserCinemaAssignments.Add(new UserCinemaAssignment
            {
                UserId = staff.Id,
                CinemaId = 1,
                CanManageShows = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAuthenticatedClient("CinemaStaff", userId: 1);
        var dto = new FilmAPI.DTO.CinemaCreateDTO { Nome = "New Cinema", Citta = "Roma", Indirizzo = "Via Nuova 1" };
        var response = await client.PostAsJsonAsync("/cinemas", dto);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CS19_StaffCanAccessProfile()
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
        var response = await client.GetAsync("/auth/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CS20_PowerUser_AccessGlobaleInvariato()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedUserAsync(db, "power@test.com", "Power123!", UserRole.PowerUser);
            await SeedCinemaAsync(db);
            db.Registi.Add(new FilmAPI.Model.Regista { Nome = "T", Cognome = "D" });
            await db.SaveChangesAsync();
            db.Films.Add(new FilmAPI.Model.Film { Titolo = "Test", Durata = 120, RegistaId = 1, CopertinaPath = "/media/test.jpg" });
            db.Sale.Add(new FilmAPI.Model.Sala { Nome = "S1", TipoSala = FilmAPI.Model.TipoSala.DueD, CinemaId = 1, Supplemento = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreatePowerUserClient(userId: 1);
        var filmResponse = await client.PostAsJsonAsync("/films", new FilmAPI.DTO.FilmCreateDTO { Titolo = "New Film", Durata = 100, RegistaId = 1, CopertinaPath = "/media/new.jpg" });
        Assert.Equal(HttpStatusCode.Created, filmResponse.StatusCode);

        var showResponse = await client.PostAsJsonAsync("/shows", new FilmAPI.DTO.ShowCreateDTO { CinemaId = 1, SalaId = 1, FilmId = 2, StartAtUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(20), PrezzoBase = 10m });
        Assert.Equal(HttpStatusCode.Created, showResponse.StatusCode);
    }
}
