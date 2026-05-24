using System.Net;
using System.Net.Http.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Tests.Integration;

public class RegistaIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public RegistaIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static async Task SeedRegistiAsync(FilmDbContext db)
    {
        db.Registi.AddRange(
            new Regista { Id = 1, Nome = "Christopher", Cognome = "Nolan", Nazionalita = "Regno Unito", CreatedAtUtc = new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc) },
            new Regista { Id = 2, Nome = "Quentin", Cognome = "Tarantino", Nazionalita = "USA", CreatedAtUtc = new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Regista { Id = 3, Nome = "Greta", Cognome = "Gerwig", Nazionalita = "USA", CreatedAtUtc = new DateTime(2024, 12, 10, 0, 0, 0, DateTimeKind.Utc) },
            new Regista { Id = 4, Nome = "Paolo", Cognome = "Sorrentino", Nazionalita = "Italia", CreatedAtUtc = new DateTime(2025, 1, 20, 0, 0, 0, DateTimeKind.Utc) }
        );

        db.Films.AddRange(
            new Film { Id = 1, Titolo = "Inception", Durata = 148, RegistaId = 1, Stato = FilmStatus.InCartellone, DataProduzione = new DateTime(2010, 7, 16, 0, 0, 0, DateTimeKind.Utc) },
            new Film { Id = 2, Titolo = "Interstellar", Durata = 169, RegistaId = 1, Stato = FilmStatus.InCartellone, DataProduzione = new DateTime(2014, 11, 7, 0, 0, 0, DateTimeKind.Utc) },
            new Film { Id = 3, Titolo = "Pulp Fiction", Durata = 154, RegistaId = 2, Stato = FilmStatus.FuoriCartellone, DataProduzione = new DateTime(1994, 10, 14, 0, 0, 0, DateTimeKind.Utc) },
            new Film { Id = 4, Titolo = "Barbie", Durata = 114, RegistaId = 3, Stato = FilmStatus.InCartellone, DataProduzione = new DateTime(2023, 7, 21, 0, 0, 0, DateTimeKind.Utc) },
            new Film { Id = 5, Titolo = "Dune 3", Durata = 180, RegistaId = 1, Stato = FilmStatus.InArrivo, DataProduzione = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc) },
            new Film { Id = 6, Titolo = "La Grande Bellezza 2", Durata = 142, RegistaId = 4, Stato = FilmStatus.InArrivo, DataProduzione = new DateTime(2026, 9, 15, 0, 0, 0, DateTimeKind.Utc) }
        );

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task RG1_GetPaged_WithFilmStatoInCartellone_ReturnsOnlyInCartelloneRegisti()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&filmStato=InCartellone");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(2, payload.TotalCount);
        Assert.Equal(2, payload.Items.Count);
        Assert.All(payload.Items, r => Assert.True(r.FilmCount > 0));
        Assert.Contains(payload.Items, r => r.Id == 1);
        Assert.Contains(payload.Items, r => r.Id == 3);
        Assert.DoesNotContain(payload.Items, r => r.Id == 2);
        Assert.DoesNotContain(payload.Items, r => r.Id == 4);
    }

    [Fact]
    public async Task RG2_GetPaged_WithSortRecenti_ReturnsByCreatedAtUtcDesc()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&sort=recenti");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(4, payload.TotalCount);
        Assert.Equal(4, payload.Items.Count);

        for (var i = 0; i < payload.Items.Count - 1; i++)
        {
            var curr = payload.Items[i];
            var next = payload.Items[i + 1];
            Assert.True(curr.Id == 4 || next.Id != 4 || i == 0,
                $"Item at index {i} (Id={curr.Id}) should have higher CreatedAtUtc than index {i + 1} (Id={next.Id})");
        }
    }

    [Fact]
    public async Task RG3_GetPaged_WithSortNomeAZ_ReturnsAlphabetical()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&sort=nome_az");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(4, payload.TotalCount);

        var surnames = payload.Items.Select(r => r.Cognome + " " + r.Nome).ToList();
        for (var i = 0; i < surnames.Count - 1; i++)
            Assert.True(string.Compare(surnames[i], surnames[i + 1], StringComparison.Ordinal) <= 0,
                $"'{surnames[i]}' should come before '{surnames[i + 1]}'");
    }

    [Fact]
    public async Task RG4_GetPaged_WithSortPiuFilm_ReturnsByFilmCountDesc()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&sort=piu_film");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(4, payload.TotalCount);

        Assert.Equal(1, payload.Items[0].Id);
        Assert.Equal(3, payload.Items[0].FilmCount);

        for (var i = 0; i < payload.Items.Count - 1; i++)
            Assert.True(payload.Items[i].FilmCount >= payload.Items[i + 1].FilmCount,
                $"Index {i} FilmCount={payload.Items[i].FilmCount} should be >= index {i + 1} FilmCount={payload.Items[i + 1].FilmCount}");
    }

    [Fact]
    public async Task RG5_GetPaged_WithFilmStatoAndSort_Combined()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&filmStato=InCartellone&sort=nome_az");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(2, payload.TotalCount);

        var surnames = payload.Items.Select(r => r.Cognome + " " + r.Nome).ToList();
        for (var i = 0; i < surnames.Count - 1; i++)
            Assert.True(string.Compare(surnames[i], surnames[i + 1], StringComparison.Ordinal) <= 0);

        Assert.All(payload.Items, r => Assert.True(r.FilmCount > 0));
    }

    [Fact]
    public async Task RG6_GetPaged_WithSearchAndFilmStato_Combined()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&search=nol&filmStato=InCartellone");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal("Nolan", payload.Items[0].Cognome);
    }

    [Fact]
    public async Task RG7_GetRegistaFilms_ReturnsFilmList()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi/1/films");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var films = await response.Content.ReadFromJsonAsync<List<FilmDTO>>();
        Assert.NotNull(films);
        Assert.Equal(3, films.Count);
        Assert.Contains(films, f => f.Titolo == "Inception" && f.Stato == "InCartellone");
        Assert.Contains(films, f => f.Titolo == "Interstellar" && f.Stato == "InCartellone");
        Assert.Contains(films, f => f.Titolo == "Dune 3" && f.Stato == "InArrivo");
    }

    [Fact]
    public async Task RG8_GetPaged_FilmCount_MatchesRealCount()
    {
        await _factory.ResetDatabaseAsync(SeedRegistiAsync);
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&sort=piu_film");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);

        var nolan = payload.Items.First(r => r.Id == 1);
        Assert.Equal(3, nolan.FilmCount);

        var tarantino = payload.Items.First(r => r.Id == 2);
        Assert.Equal(1, tarantino.FilmCount);

        var gerwig = payload.Items.First(r => r.Id == 3);
        Assert.Equal(1, gerwig.FilmCount);

        var sorrentino = payload.Items.First(r => r.Id == 4);
        Assert.Equal(1, sorrentino.FilmCount);
    }

    [Fact]
    public async Task RG9_NoRegistiInCartelloneForStatus_ReturnsEmpty()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Registi.Add(new Regista { Id = 1, Nome = "Test", Cognome = "Solo InArrivo", Nazionalita = "IT", CreatedAtUtc = DateTime.UtcNow });
            db.Films.Add(new Film { Id = 1, Titolo = "Film InArrivo", Durata = 120, RegistaId = 1, Stato = FilmStatus.InArrivo, DataProduzione = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) });
            await db.SaveChangesAsync();
        });
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/registi?page=1&pageSize=10&filmStato=InCartellone");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<RegistaPagedResultDTO>();
        Assert.NotNull(payload);
        Assert.Equal(0, payload.TotalCount);
        Assert.Empty(payload.Items);
    }
}
