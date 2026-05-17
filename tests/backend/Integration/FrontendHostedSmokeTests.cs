using System.Net;
using System.Net.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace FilmAPI.Tests.Integration;

public class FrontendHostedSmokeTests : IClassFixture<FrontendWebApplicationFactory>
{
    private readonly FrontendWebApplicationFactory _factory;
    private readonly string _repoRoot;

    public FrontendHostedSmokeTests(FrontendWebApplicationFactory factory)
    {
        _factory = factory;
        _repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/programmazione")]
    [InlineData("/cinema")]
    [InlineData("/accedi")]
    [InlineData("/registrati")]
    public async Task FE1_PublicRoutes_Return200(string path)
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html; charset=utf-8", response.Content.Headers.ContentType?.ToString());
    }

    [Fact]
    public async Task FE2_ProtectedRoutes_ReturnHtmlShell_ForClientSideGuarding()
    {
        var client = _factory.CreateClient();

        var accountResponse = await client.GetAsync("/account");
        var adminResponse = await client.GetAsync("/admin");

        Assert.Equal(HttpStatusCode.OK, accountResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.Equal("text/html; charset=utf-8", accountResponse.Content.Headers.ContentType?.ToString());
        Assert.Equal("text/html; charset=utf-8", adminResponse.Content.Headers.ContentType?.ToString());
    }

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/programmazione.html")]
    [InlineData("/login.html")]
    [InlineData("/registrazione.html")]
    [InlineData("/profilo.html")]
    [InlineData("/dashboard.html")]
    public async Task FE3_LegacyStaticPages_Return404(string legacyPath)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync(legacyPath);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/scheda-film.html?id=42&cinema=7")]
    [InlineData("/my-cinemas.html?IdCinema=9&foo=bar")]
    [InlineData("/acquista.html?showId=88")]
    [InlineData("/pagamento.html?orderId=123&retry=true")]
    [InlineData("/esito-acquisto.html?orderId=456&success=true")]
    public async Task FE4_LegacyDynamicPages_Return404(string legacyPath)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync(legacyPath);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/film")]
    [InlineData("/prenotazione/posti")]
    [InlineData("/prenotazione/pagamento")]
    [InlineData("/prenotazione/esito")]
    public async Task FE5_IncompleteDynamicRoutes_Return404(string path)
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task FE6_HostedFrontend_DoesNotExpose_Proxy_Or_RequestTimeSeoEndpoints()
    {
        var client = _factory.CreateClient();

        foreach (var path in new[] { "/api/config/frontend", "/media/posters/blade-runner.jpg", "/robots.txt", "/sitemap.xml" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task FE7_FilmDetail_ReturnsStaticShell_WithoutHostedSeoEnrichment()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/film/42-blade-runner");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<title>Scheda film | Trama, orari e spettacoli | CineBase</title>", html);
        Assert.Contains("<link rel=\"canonical\" href=\"/film\">", html);
        Assert.Contains("<!-- SEO_PREFACE -->", html);
        Assert.DoesNotContain("Blade Runner | Trama, orari e spettacoli | CineBase", html);
    }

    [Fact]
    public async Task FE8_CinemaDetail_ReturnsStaticShell_WithoutHostedSeoEnrichment()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/cinema/7-cinebase-milano-centro");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<title>Cinema CineBase | Sale, servizi e programmazione</title>", html);
        Assert.Contains("<link rel=\"canonical\" href=\"/cinema\">", html);
        Assert.Contains("<!-- SEO_PREFACE -->", html);
        Assert.DoesNotContain("CineBase Milano Centro | Programmazione e sale | CineBase", html);
    }

    [Fact]
    public async Task FE9_StaticAssets_And_Partials_RemainAvailable_ForLocalSmoke()
    {
        var client = _factory.CreateClient();

        var runtimeConfigResponse = await client.GetAsync("/js/runtime-config.js");
        runtimeConfigResponse.EnsureSuccessStatusCode();
        var runtimeConfig = await runtimeConfigResponse.Content.ReadAsStringAsync();
        Assert.Contains("window.CineBaseRuntimeConfig", runtimeConfig);
        Assert.Contains("apiBaseUrl: 'http://localhost:5000/api'", runtimeConfig);
        Assert.Contains("mediaBaseUrl: 'http://localhost:5000/media'", runtimeConfig);
        Assert.Contains("deploymentMode: 'direct-backend'", runtimeConfig);
        Assert.DoesNotContain("same-origin-proxy", runtimeConfig);

        var partialResponse = await client.GetAsync("/components/navbar-landing.html");
        partialResponse.EnsureSuccessStatusCode();
        var partialHtml = await partialResponse.Content.ReadAsStringAsync();
        Assert.Contains("Programmazione", partialHtml);
    }

    [Fact]
    public async Task FE10_EdgeNotes_DoNotClaimHostedProxyOrHostedSeoRuntime()
    {
        var readme = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "README.md"));
        var manifest = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "routes-manifest.json"));

        Assert.Contains("host minimale per sviluppo e smoke test", readme);
        Assert.Contains("non espone più proxy `/api/*` e `/media/*`", readme);
        Assert.Contains("prerender detail devono arrivare da artefatti statici/build-time", readme);
        Assert.Contains("http://localhost:5000/api", readme);
        Assert.Contains("deploymentMode: 'edge-rewrite'", readme);

        Assert.Contains("Hosted frontend is now a minimal static host", manifest);
        Assert.Contains("build-time prerender is introduced", manifest);
        Assert.Contains("\"deploymentMode\": \"direct-backend\"", manifest);
        Assert.Contains("\"edge-rewrite\": {", manifest);
        Assert.DoesNotContain("Server-assisted metadata for /film/{id} and /cinema/{id} stay available only in hosted mode", manifest);
        Assert.DoesNotContain("robots.txt and sitemap.xml are still generated by the hosted frontend", manifest);
        Assert.DoesNotContain("same-origin-proxy", manifest);
    }
}

public sealed class FrontendWebApplicationFactory : WebApplicationFactory<CineBase.Web.FrontendAssemblyMarker>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.UseContentRoot(GetFrontendProjectPath());
        builder.UseWebRoot("wwwroot");
    }

    private static string GetFrontendProjectPath()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "frontend", "CineBase.Web"));
    }
}
