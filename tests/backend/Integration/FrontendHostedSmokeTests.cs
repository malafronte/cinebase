using System.Net;
using System.Net.Http;
using System.Text.Json;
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
        _repoRoot = TestRepoPaths.GetRepoRoot();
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
    public async Task FE10_EdgeRecipes_Document_DirectBackend_And_PreviewNoIndex()
    {
        var readme = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "README.md"));
        var manifest = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "routes-manifest.json"));
        var redirects = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "_redirects"));
        var headers = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "_headers"));
        var vercelJson = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "vercel.json"));
        var generator = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "prepare-edge-deploy.mjs"));

        Assert.Contains("host minimale per sviluppo e smoke test", readme);
        Assert.Contains("non espone più proxy `/api/*` e `/media/*`", readme);
        Assert.Contains("prepare-edge-deploy.mjs", readme);
        Assert.Contains("topologia canonica di prodotto", readme);
        Assert.Contains("preview `noindex`", readme);
        Assert.Contains("runtime-config.js", readme);
        Assert.DoesNotContain("FASE 7: riallineerà", readme);

        Assert.Contains("Committed _redirects, _headers and vercel.json are production direct-backend examples", manifest);
        Assert.Contains("Preview deploys are noindex by default", manifest);
        Assert.Contains("\"deploymentMode\": \"direct-backend\"", manifest);
        Assert.Contains("\"generatorScript\": \"prepare-edge-deploy.mjs\"", manifest);
        Assert.Contains("\"edge-rewrite\": {", manifest);
        Assert.Contains("\"xRobotsTag\": \"noindex, nofollow\"", manifest);
        Assert.DoesNotContain("will be revisited in FASE 7", manifest);

        Assert.DoesNotContain("backend.example.com", redirects);
        Assert.Contains("/film/* /scheda-film.html 200", redirects);
        Assert.Contains("/js/runtime-config.js", headers);
        Assert.Contains("Cache-Control: public, max-age=0, must-revalidate", headers);
        Assert.DoesNotContain("X-Robots-Tag", headers);

        Assert.Contains("Disallow: /", generator);
        Assert.Contains("X-Robots-Tag", generator);
        Assert.Contains("edge-rewrite", generator);
        Assert.Contains("direct-backend", generator);

        using var vercelDocument = JsonDocument.Parse(vercelJson);
        var rewriteSources = new List<string?>();
        foreach (var rewrite in vercelDocument.RootElement.GetProperty("rewrites").EnumerateArray())
        {
            rewriteSources.Add(rewrite.GetProperty("source").GetString());
        }

        Assert.DoesNotContain("/api/:path*", rewriteSources);
        Assert.DoesNotContain("/media/:path*", rewriteSources);
    }
}

internal static class TestRepoPaths
{
    public static string GetRepoRoot()
    {
        var environmentOverride = Environment.GetEnvironmentVariable("CINEBASE_REPO_ROOT");
        if (!string.IsNullOrWhiteSpace(environmentOverride))
        {
            var normalizedOverride = Path.GetFullPath(environmentOverride);
            if (LooksLikeRepoRoot(normalizedOverride))
            {
                return normalizedOverride;
            }
        }

        foreach (var startPath in GetCandidateStartPaths())
        {
            var resolved = TryFindRepoRoot(startPath);
            if (resolved is not null)
            {
                return resolved;
            }
        }

        throw new DirectoryNotFoundException("Unable to resolve the repository root for integration tests.");
    }

    public static string GetFrontendProjectPath()
    {
        return Path.Combine(GetRepoRoot(), "frontend", "CineBase.Web");
    }

    private static IEnumerable<string> GetCandidateStartPaths()
    {
        var currentDirectory = Directory.GetCurrentDirectory();
        if (!string.IsNullOrWhiteSpace(currentDirectory))
        {
            yield return currentDirectory;
        }

        if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
        {
            yield return AppContext.BaseDirectory;
        }
    }

    private static string? TryFindRepoRoot(string startPath)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(startPath));
        while (directory is not null)
        {
            if (LooksLikeRepoRoot(directory.FullName))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static bool LooksLikeRepoRoot(string candidatePath)
    {
        return File.Exists(Path.Combine(candidatePath, "frontend", "CineBase.Web", "CineBase.Web.csproj"))
            && File.Exists(Path.Combine(candidatePath, "tests", "backend", "FilmAPI.Tests.csproj"));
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
        return TestRepoPaths.GetFrontendProjectPath();
    }
}
