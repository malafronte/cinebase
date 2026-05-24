using System.Net;
using System.Net.Http.Json;
using FilmAPI.DTO;
using FilmAPI.Services;

namespace FilmAPI.Tests.Integration;

public class TmdbIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public TmdbIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TM1_SearchTmdb_WithQuery_ReturnsResults()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/tmdb/search?query=matrix");

        response.EnsureSuccessStatusCode();
        var results = await response.Content.ReadFromJsonAsync<List<TmdbSearchResultDTO>>();
        Assert.NotNull(results);
        Assert.NotEmpty(results);
        Assert.Equal(3, results.Count);
        Assert.Contains(results, r => r.TmdbId == 550 && r.Titolo == "Fight Club");
        Assert.Contains(results, r => r.TmdbId == 680 && r.Titolo == "Pulp Fiction");
        Assert.Contains(results, r => r.TmdbId == 155 && r.Titolo == "Il Cavaliere Oscuro");
        Assert.All(results, r => Assert.True(r.Anno.HasValue));
    }

    [Fact]
    public async Task TM2_SearchTmdb_WithShortQuery_Returns400()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/tmdb/search?query=a");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TM2b_SearchTmdb_WithEmptyQuery_Returns400()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/tmdb/search?query=");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TM3_ImportTmdb_CreatesFilmWithMetadata()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();
        var response = await client.PostAsync("/tmdb/import/550", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.True(film.Id > 0);
        Assert.Equal("Fight Club", film.Titolo);
        Assert.Equal("InCartellone", film.Stato);
        Assert.Equal(550, film.TmdbId);
        Assert.NotNull(film.DescrizioneLunga);
        Assert.NotEmpty(film.DescrizioneLunga!);
        Assert.Equal("Brad Pitt, Edward Norton, Helena Bonham Carter, Meat Loaf, Jared Leto", film.CastText);
        Assert.Equal("David", film.RegistaNome);
        Assert.Equal("Fincher", film.RegistaCognome);

        var locationHeader = response.Headers.Location;
        Assert.NotNull(locationHeader);
        Assert.EndsWith($"/films/{film.Id}", locationHeader!.ToString());
    }

    [Fact]
    public async Task TM4_ImportTmdb_Duplicate_Returns409()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();

        var firstResponse = await client.PostAsync("/tmdb/import/550", null);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var secondResponse = await client.PostAsync("/tmdb/import/550", null);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);

        var body = await secondResponse.Content.ReadAsStringAsync();
        Assert.Contains("già presente", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TM5_ImportTmdb_Anonymous_Returns401()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAnonymousClient();
        var response = await client.PostAsync("/tmdb/import/550", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TM6_ImportTmdb_StandardUser_Returns403()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateUserClient();
        var response = await client.PostAsync("/tmdb/import/550", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TM7a_ImportTmdb_Admin_Returns201()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();
        var response = await client.PostAsync("/tmdb/import/680", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("Pulp Fiction", film.Titolo);
        Assert.Equal(680, film.TmdbId);
        Assert.Equal("InCartellone", film.Stato);
        Assert.Equal("Quentin", film.RegistaNome);
        Assert.Equal("Tarantino", film.RegistaCognome);
    }

    [Fact]
    public async Task TM7b_ImportTmdb_PowerUser_Returns201()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreatePowerUserClient();
        var response = await client.PostAsync("/tmdb/import/550", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var film = await response.Content.ReadFromJsonAsync<FilmDTO>();
        Assert.NotNull(film);
        Assert.Equal("Fight Club", film.Titolo);
    }

    [Fact]
    public async Task TM7c_SearchTmdb_PowerUser_ReturnsResults()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreatePowerUserClient();
        var response = await client.GetAsync("/tmdb/search?query=fight");

        response.EnsureSuccessStatusCode();
        var results = await response.Content.ReadFromJsonAsync<List<TmdbSearchResultDTO>>();
        Assert.NotNull(results);
        Assert.NotEmpty(results);
    }

    [Fact]
    public async Task TM7d_GetTmdbMovie_Admin_ReturnsPreview()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateAdminClient();
        var response = await client.GetAsync("/tmdb/movie/550");

        response.EnsureSuccessStatusCode();
        var preview = await response.Content.ReadFromJsonAsync<TmdbMoviePreviewDTO>();
        Assert.NotNull(preview);
        Assert.Equal(550, preview.TmdbId);
        Assert.Equal("Fight Club", preview.Titolo);
        Assert.Equal(1999, preview.Anno);
        Assert.Equal("David Fincher", preview.Regista);
        Assert.NotEmpty(preview.GenereNomi);
        Assert.Contains("Drammatico", preview.GenereNomi);
        Assert.NotNull(preview.Trama);
        Assert.Equal(139, preview.Durata);
    }
}
