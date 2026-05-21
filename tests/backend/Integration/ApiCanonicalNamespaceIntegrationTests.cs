using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class ApiCanonicalNamespaceIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ApiCanonicalNamespaceIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task API1_Login_Refresh_And_Me_WorkUnderApiNamespace()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDTO
        {
            Email = "api-auth@test.com",
            Password = "Password123!",
            Nome = "Api",
            Cognome = "Auth",
            AcceptedPrivacyPolicy = true,
            AcceptedTerms = true
        });
        registerResponse.EnsureSuccessStatusCode();
        var registerPayload = await registerResponse.Content.ReadFromJsonAsync<RegisterResponseDTO>();
        Assert.NotNull(registerPayload);
        Assert.True(registerPayload.RequiresEmailVerification);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
            var user = await db.Users.FirstAsync(u => u.Email == "api-auth@test.com");
            user.EmailVerifiedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDTO
        {
            Email = "api-auth@test.com",
            Password = "Password123!"
        });
        loginResponse.EnsureSuccessStatusCode();
        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        var loginPayload = JsonSerializer.Deserialize<AuthResponseDTO>(loginBody, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        Assert.NotNull(loginPayload);
        Assert.Equal("api-auth@test.com", loginPayload.User.Email);
        Assert.DoesNotContain("refreshToken", loginBody, StringComparison.OrdinalIgnoreCase);

        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5001");
        client.DefaultRequestHeaders.Add("Referer", "http://localhost:5001/");
        var refreshResponse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequestDTO
        {
            DeviceId = "web-default"
        });
        refreshResponse.EnsureSuccessStatusCode();
        var refreshPayload = await refreshResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(refreshPayload);
        Assert.NotEmpty(refreshPayload.AccessToken);

        var meClient = _factory.CreateAuthenticatedClient("User", userId: loginPayload.User.Id, email: loginPayload.User.Email, nome: loginPayload.User.Nome);
        var meResponse = await meClient.GetAsync("/api/auth/me");
        meResponse.EnsureSuccessStatusCode();
        var mePayload = await meResponse.Content.ReadFromJsonAsync<UserInfoDTO>();
        Assert.NotNull(mePayload);
        Assert.Equal(loginPayload.User.Email, mePayload.Email);
    }

    [Fact]
    public async Task API2_ExternalExchange_WorksUnderApiNamespace()
    {
        await _factory.ResetDatabaseAsync();
        _factory.GoogleExternalAuth.UserInfoToReturn = new ExternalUserInfo("api-google-sub", null, "api-social@test.com", "Api Social", true);

        var noRedirectClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var startResponse = await noRedirectClient.GetAsync("/api/auth/external/google/start?redirect=/account");
        Assert.Equal(HttpStatusCode.Redirect, startResponse.StatusCode);
        var state = ExtractQueryParam(startResponse.Headers.Location?.ToString(), "state");
        Assert.False(string.IsNullOrWhiteSpace(state));

        var callbackResponse = await noRedirectClient.GetAsync($"/api/auth/external/google/callback?code=fake-auth-code&state={Uri.EscapeDataString(state!)}");
        Assert.Equal(HttpStatusCode.Redirect, callbackResponse.StatusCode);
        var exchangeCode = ExtractQueryParam(callbackResponse.Headers.Location?.ToString(), "code");
        Assert.False(string.IsNullOrWhiteSpace(exchangeCode));

        var exchangeClient = _factory.CreateAnonymousClient();
        var exchangeResponse = await exchangeClient.PostAsJsonAsync("/api/auth/external/exchange", new ExternalExchangeRequestDTO
        {
            Code = exchangeCode!
        });
        exchangeResponse.EnsureSuccessStatusCode();

        var payload = await exchangeResponse.Content.ReadFromJsonAsync<AuthResponseDTO>();
        Assert.NotNull(payload);
        Assert.Equal("api-social@test.com", payload.User.Email);
    }

    [Fact]
    public async Task API3_Films_Cinemas_And_Shows_AreReachableUnderApiNamespace()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var regista = new Regista { Nome = "Api", Cognome = "Director", Nazionalita = "IT" };
            db.Registi.Add(regista);
            await db.SaveChangesAsync();

            var film = new Film
            {
                Titolo = "Film API",
                DataProduzione = new DateTime(2024, 1, 1),
                RegistaId = regista.Id,
                Durata = 110,
                CopertinaPath = "/media/api-film.jpg"
            };
            db.Films.Add(film);

            var cinema = new Cinema
            {
                Nome = "Cinema API",
                Indirizzo = "Via API 1",
                Citta = "Milano"
            };
            db.Cinemas.Add(cinema);
            await db.SaveChangesAsync();

            var sala = new Sala
            {
                CinemaId = cinema.Id,
                NumeroProgressivo = 1,
                TipoSala = TipoSala.DueD,
                Nome = "Sala API",
                Supplemento = 0,
                IsAttiva = true
            };
            db.Sale.Add(sala);
            await db.SaveChangesAsync();

            db.Shows.Add(new Show
            {
                CinemaId = cinema.Id,
                SalaId = sala.Id,
                FilmId = film.Id,
                StartAtUtc = DateTime.UtcNow.AddDays(1),
                DurataMinutiSnapshot = film.Durata,
                PrezzoBase = 10m,
                SupplementoSala = 0m
            });
        });

        var anonClient = _factory.CreateAnonymousClient();

        var filmsResponse = await anonClient.GetAsync("/api/films");
        filmsResponse.EnsureSuccessStatusCode();
        var films = await filmsResponse.Content.ReadFromJsonAsync<List<FilmDTO>>();
        Assert.NotNull(films);
        Assert.Contains(films, film => film.Titolo == "Film API");

        var cinemasResponse = await anonClient.GetAsync("/api/cinemas");
        cinemasResponse.EnsureSuccessStatusCode();
        var cinemas = await cinemasResponse.Content.ReadFromJsonAsync<List<CinemaDTO>>();
        Assert.NotNull(cinemas);
        Assert.Contains(cinemas, cinema => cinema.Nome == "Cinema API");

        var showsResponse = await anonClient.GetAsync("/api/shows");
        showsResponse.EnsureSuccessStatusCode();
        var shows = await showsResponse.Content.ReadFromJsonAsync<List<ShowDTO>>();
        Assert.NotNull(shows);
        Assert.Contains(shows, show => show.FilmTitolo == "Film API");
    }

    [Fact]
    public async Task API4_Checkout_And_Profilo_WorkUnderApiNamespace()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
            db.Cinemas.Add(cinema);
            await db.SaveChangesAsync();

            var sala = new Sala
            {
                CinemaId = cinema.Id,
                NumeroProgressivo = 1,
                TipoSala = TipoSala.DueD,
                Nome = "Sala 1",
                Supplemento = 0,
                IsAttiva = true
            };
            db.Sale.Add(sala);
            await db.SaveChangesAsync();

            db.SalaPosti.AddRange(
                new SalaPosto { SalaId = sala.Id, Settore = "PLATEA", Fila = 1, Numero = 1, IsAttivo = true },
                new SalaPosto { SalaId = sala.Id, Settore = "PLATEA", Fila = 1, Numero = 2, IsAttivo = true });
            await db.SaveChangesAsync();

            var regista = new Regista { Nome = "Test", Cognome = "Regista" };
            db.Registi.Add(regista);
            await db.SaveChangesAsync();

            var film = new Film
            {
                Titolo = "Film Test",
                Durata = 120,
                RegistaId = regista.Id,
                DataProduzione = new DateTime(2024, 1, 1)
            };
            db.Films.Add(film);

            db.Users.Add(new User
            {
                Id = 1,
                Email = "user1@checkout.com",
                NormalizedEmail = "USER1@CHECKOUT.COM",
                PasswordHash = "hash",
                Nome = "User",
                Cognome = "One",
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow,
                CreditoResiduo = 0
            });
            await db.SaveChangesAsync();

            db.Shows.Add(new Show
            {
                CinemaId = cinema.Id,
                SalaId = sala.Id,
                FilmId = film.Id,
                StartAtUtc = DateTime.UtcNow.AddHours(2),
                DurataMinutiSnapshot = 120,
                PrezzoBase = 10m,
                SupplementoSala = 0m
            });
        });

        var client = _factory.CreateUserClient(1);

        var profileResponse = await client.GetAsync("/api/profilo");
        profileResponse.EnsureSuccessStatusCode();
        var profile = await profileResponse.Content.ReadFromJsonAsync<UserInfoDTO>();
        Assert.NotNull(profile);
        Assert.Equal("user1@checkout.com", profile.Email);

        var holdResponse = await client.PostAsJsonAsync("/api/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = [1]
        });
        holdResponse.EnsureSuccessStatusCode();
        var hold = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(hold);
        Assert.NotEmpty(hold.HoldToken);

        var orderResponse = await client.PostAsJsonAsync("/api/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = hold.HoldToken
        });
        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);
        Assert.Equal("/api/checkout/orders/1", orderResponse.Headers.Location?.ToString());
        var order = await orderResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(order);
        Assert.Equal(1, order.Id);
    }

    [Fact]
    public async Task API5_AdminUsers_AreReachableUnderApiNamespace()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.AddRange(
                new User
                {
                    Id = 1,
                    Email = "admin@cinebase.it",
                    NormalizedEmail = "ADMIN@CINEBASE.IT",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                    LocalCredentialsEnabled = true,
                    Nome = "Admin",
                    Cognome = "Test",
                    Ruolo = UserRole.Admin,
                    DataRegistrazione = DateTime.UtcNow,
                    AuthVersion = 0,
                    IsDisabled = false
                },
                new User
                {
                    Id = 2,
                    Email = "user@test.com",
                    NormalizedEmail = "USER@TEST.COM",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("UserPass1"),
                    LocalCredentialsEnabled = true,
                    Nome = "Utente",
                    Cognome = "Normale",
                    Ruolo = UserRole.User,
                    DataRegistrazione = DateTime.UtcNow.AddDays(-1),
                    AuthVersion = 0,
                    IsDisabled = false
                });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateAdminClient(userId: 1);

        var listResponse = await client.GetAsync("/api/admin/utenti?page=1&pageSize=10");
        listResponse.EnsureSuccessStatusCode();
        var list = await listResponse.Content.ReadFromJsonAsync<AdminUserPagedResultDTO>();
        Assert.NotNull(list);
        Assert.Equal(2, list.TotalCount);

        var rolesResponse = await client.GetAsync("/api/admin/utenti/roles");
        rolesResponse.EnsureSuccessStatusCode();
        var roles = await rolesResponse.Content.ReadFromJsonAsync<List<AdminAssignableRoleDTO>>();
        Assert.NotNull(roles);
        Assert.Contains(roles, role => role.Value == "Admin");
    }

    [Fact]
    public async Task API6_Created_Resources_ReturnCanonicalApiLocationHeaders()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Id = 1,
                Email = "admin@test.com",
                NormalizedEmail = "ADMIN@TEST.COM",
                PasswordHash = "hash",
                Nome = "Admin",
                Cognome = "Test",
                Ruolo = UserRole.Admin,
                DataRegistrazione = DateTime.UtcNow,
                LocalCredentialsEnabled = true
            });

            var regista = new Regista { Id = 1, Nome = "Ridley", Cognome = "Scott", Nazionalita = "UK" };
            db.Registi.Add(regista);

            var cinema = new Cinema { Id = 1, Nome = "Cinema Uno", Citta = "Roma", Indirizzo = "Via Uno" };
            db.Cinemas.Add(cinema);
            await db.SaveChangesAsync();

            var sala = new Sala
            {
                Id = 1,
                CinemaId = cinema.Id,
                NumeroProgressivo = 1,
                TipoSala = TipoSala.DueD,
                Nome = "Sala 1",
                Supplemento = 0,
                IsAttiva = true
            };
            db.Sale.Add(sala);
            await db.SaveChangesAsync();
        });

        var adminClient = _factory.CreateAdminClient(userId: 1);
        var powerClient = _factory.CreatePowerUserClient(userId: 1);

        var filmResponse = await powerClient.PostAsJsonAsync("/api/films", new FilmCreateDTO
        {
            Titolo = "Blade Runner",
            DataProduzione = new DateTime(1982, 6, 25),
            RegistaId = 1,
            Durata = 117,
            CopertinaPath = "/media/blade-runner.jpg"
        });
        Assert.Equal(HttpStatusCode.Created, filmResponse.StatusCode);
        Assert.Equal("/api/films/1", filmResponse.Headers.Location?.ToString());

        var cinemaResponse = await adminClient.PostAsJsonAsync("/api/cinemas", new CinemaCreateDTO
        {
            Nome = "Cinema Due",
            Citta = "Milano",
            Indirizzo = "Via Due"
        });
        Assert.Equal(HttpStatusCode.Created, cinemaResponse.StatusCode);
        Assert.Equal("/api/cinemas/2", cinemaResponse.Headers.Location?.ToString());

        var showResponse = await powerClient.PostAsJsonAsync("/api/shows", new ShowCreateDTO
        {
            CinemaId = 1,
            SalaId = 1,
            FilmId = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(1),
            PrezzoBase = 10m
        });
        Assert.Equal(HttpStatusCode.Created, showResponse.StatusCode);
        Assert.Equal("/api/shows/1", showResponse.Headers.Location?.ToString());

        var inviteResponse = await adminClient.PostAsJsonAsync("/api/admin/utenti/inviti", new CreateAdminUserInviteDTO
        {
            Email = "nuovo-admin@test.com",
            Nome = "Nuovo",
            Cognome = "Admin",
            Ruolo = "Admin"
        });
        Assert.Equal(HttpStatusCode.Created, inviteResponse.StatusCode);
        Assert.Equal("/api/admin/utenti/2", inviteResponse.Headers.Location?.ToString());
    }

    [Fact]
    public async Task API7_MediaUpload_WorksUnderCanonicalApiNamespace()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "PowerUser");
        client.DefaultRequestHeaders.Add("X-Test-UserId", "1");

        using var content = CreateCoverUploadContent();
        var response = await client.PostAsync("/api/media/covers", content);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<MediaUploadResultDTO>();
        Assert.NotNull(payload);
        Assert.StartsWith("/media/covers/", payload.Path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task API8_LegacyRootAliases_AreRemoved_ButTechnicalRootCallbacksRemain()
    {
        await _factory.ResetDatabaseAsync();

        var rawClient = _factory.CreateClient();

        var loginResponse = await rawClient.PostAsJsonAsync("/auth/login", new LoginRequestDTO
        {
            Email = "nobody@test.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.NotFound, loginResponse.StatusCode);

        var configResponse = await rawClient.GetAsync("/config/frontend");
        Assert.Equal(HttpStatusCode.NotFound, configResponse.StatusCode);

        var filmsResponse = await rawClient.GetAsync("/films");
        Assert.Equal(HttpStatusCode.NotFound, filmsResponse.StatusCode);

        using var legacyContent = CreateCoverUploadContent();
        var mediaUploadResponse = await rawClient.PostAsync("/media/covers", legacyContent);
        Assert.Equal(HttpStatusCode.NotFound, mediaUploadResponse.StatusCode);

        var noRedirectClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        var callbackResponse = await noRedirectClient.GetAsync("/auth/external/google/callback?code=fake-auth-code&state=invalid-state");
        Assert.Equal(HttpStatusCode.Redirect, callbackResponse.StatusCode);
    }

    private static MultipartFormDataContent CreateCoverUploadContent()
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent([137, 80, 78, 71]);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        content.Add(fileContent, "file", "cover.png");
        return content;
    }

    private static string? ExtractQueryParam(string? url, string paramName)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query[paramName];
    }
}
