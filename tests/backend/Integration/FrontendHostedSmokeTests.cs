using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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
        Assert.Contains("prerenderizza `/film/{idSlug}` e `/cinema/{idSlug}`", readme);
        Assert.Contains("genera `robots.txt` e `sitemap.xml`", readme);
        Assert.Contains("runtime-config.js", readme);
        Assert.DoesNotContain("FASE 8: introdurrà", readme);

        Assert.Contains("Committed _redirects, _headers and vercel.json are production direct-backend examples", manifest);
        Assert.Contains("Preview deploys are noindex by default", manifest);
        Assert.Contains("\"deploymentMode\": \"direct-backend\"", manifest);
        Assert.Contains("\"generatorScript\": \"prepare-edge-deploy.mjs\"", manifest);
        Assert.Contains("\"prerenderOutputDirectory\": \"/_prerender/\"", manifest);
        Assert.Contains("\"seoArtifacts\": {", manifest);
        Assert.Contains("\"edge-rewrite\": {", manifest);
        Assert.Contains("\"xRobotsTag\": \"noindex, nofollow\"", manifest);
        Assert.Contains("\"mode\": \"prerender-build-time\"", manifest);
        Assert.DoesNotContain("static-template-awaiting-prerender", manifest);

        Assert.DoesNotContain("backend.example.com", redirects);
        Assert.Contains("/film/* /scheda-film.html 200", redirects);
        Assert.Contains("/js/runtime-config.js", headers);
        Assert.Contains("Cache-Control: public, max-age=0, must-revalidate", headers);
        Assert.DoesNotContain("X-Robots-Tag", headers);

        Assert.Contains("Disallow: /", generator);
        Assert.Contains("X-Robots-Tag", generator);
        Assert.Contains("edge-rewrite", generator);
        Assert.Contains("direct-backend", generator);
        Assert.Contains("frontend-origin", generator);
        Assert.Contains("sitemap.xml", generator);
        Assert.Contains("_prerender", generator);

        using var vercelDocument = JsonDocument.Parse(vercelJson);
        var rewriteSources = new List<string?>();
        foreach (var rewrite in vercelDocument.RootElement.GetProperty("rewrites").EnumerateArray())
        {
            rewriteSources.Add(rewrite.GetProperty("source").GetString());
        }

        Assert.DoesNotContain("/api/:path*", rewriteSources);
        Assert.DoesNotContain("/media/:path*", rewriteSources);
    }

    [Fact]
    public async Task FE11_PrepareEdgeDeploy_GeneratesSeoArtifacts_And_PreregeneratedDetails()
    {
        await using var mockApi = await EdgeSeoMockApi.StartAsync();
        var tempDirectory = Directory.CreateTempSubdirectory("cinebase-edge-seo-");

        try
        {
            var productionOutput = Path.Combine(tempDirectory.FullName, "vercel-production");
            await RunNodeProcessAsync(
                _repoRoot,
                Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "prepare-edge-deploy.mjs"),
                "--provider", "vercel",
                "--topology", "direct-backend",
                "--environment", "production",
                "--backend-origin", mockApi.BaseUrl,
                "--frontend-origin", "https://www.cinebase.example",
                "--output-dir", productionOutput);

            var robots = await File.ReadAllTextAsync(Path.Combine(productionOutput, "robots.txt"));
            var sitemap = await File.ReadAllTextAsync(Path.Combine(productionOutput, "sitemap.xml"));
            var filmHtml = await File.ReadAllTextAsync(Path.Combine(productionOutput, "_prerender", "film", "42-blade-runner.html"));
            var cinemaHtml = await File.ReadAllTextAsync(Path.Combine(productionOutput, "_prerender", "cinema", "7-cinebase-milano-centro.html"));
            var programmazioneHtml = await File.ReadAllTextAsync(Path.Combine(productionOutput, "programmazione.html"));
            var prerenderManifest = await File.ReadAllTextAsync(Path.Combine(productionOutput, "_prerender-manifest.json"));
            var runtimeConfig = await File.ReadAllTextAsync(Path.Combine(productionOutput, "js", "runtime-config.js"));
            var vercelJson = await File.ReadAllTextAsync(Path.Combine(productionOutput, "vercel.json"));

            Assert.Contains("Allow: /", NormalizeLineEndings(robots));
            Assert.Contains("Disallow: /api/", NormalizeLineEndings(robots));
            Assert.Contains("Disallow: /_prerender/", NormalizeLineEndings(robots));
            Assert.Contains("Sitemap: https://www.cinebase.example/sitemap.xml", NormalizeLineEndings(robots));

            Assert.Contains("https://www.cinebase.example/programmazione", sitemap);
            Assert.Contains("https://www.cinebase.example/film/42-blade-runner", sitemap);
            Assert.Contains("https://www.cinebase.example/cinema/7-cinebase-milano-centro", sitemap);

            Assert.Contains("id=\"seo-film-preface\"", filmHtml);
            Assert.Contains("Blade Runner", filmHtml);
            Assert.Contains("https://www.cinebase.example/film/42-blade-runner", filmHtml);
            Assert.Contains($"apiBaseUrl: '{mockApi.BaseUrl}/api'", runtimeConfig);
            Assert.Contains($"{mockApi.BaseUrl}/media/posters/blade-runner.jpg", filmHtml);
            Assert.Contains("\"@type\":\"Movie\"", filmHtml);

            Assert.Contains("id=\"seo-cinema-preface\"", cinemaHtml);
            Assert.Contains("CineBase Milano Centro", cinemaHtml);
            Assert.Contains("https://www.cinebase.example/cinema/7-cinebase-milano-centro", cinemaHtml);
            Assert.Contains("\"@type\":\"MovieTheater\"", cinemaHtml);

            Assert.Contains("<meta name=\"x-cinebase-site-origin\" content=\"https://www.cinebase.example\">", programmazioneHtml);
            Assert.Contains("<link rel=\"canonical\" href=\"https://www.cinebase.example/programmazione\">", programmazioneHtml);

            Assert.Contains("\"canonicalPath\": \"/film/42-blade-runner\"", prerenderManifest);
            Assert.Contains("\"destinationPath\": \"/_prerender/cinema/7-cinebase-milano-centro.html\"", prerenderManifest);

            using (var vercelDocument = JsonDocument.Parse(vercelJson))
            {
                var rewriteMap = vercelDocument.RootElement.GetProperty("rewrites")
                    .EnumerateArray()
                    .ToDictionary(
                        rewrite => rewrite.GetProperty("source").GetString() ?? string.Empty,
                        rewrite => rewrite.GetProperty("destination").GetString() ?? string.Empty);

                Assert.Equal("/_prerender/film/42-blade-runner.html", rewriteMap["/film/42-blade-runner"]);
                Assert.Equal("/_prerender/cinema/7-cinebase-milano-centro.html", rewriteMap["/cinema/7-cinebase-milano-centro"]);
            }

            var previewOutput = Path.Combine(tempDirectory.FullName, "cloudflare-preview");
            await RunNodeProcessAsync(
                _repoRoot,
                Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "prepare-edge-deploy.mjs"),
                "--provider", "cloudflare",
                "--topology", "edge-rewrite",
                "--environment", "preview",
                "--backend-origin", mockApi.BaseUrl,
                "--frontend-origin", "https://www.cinebase.example",
                "--output-dir", previewOutput);

            var previewRobots = await File.ReadAllTextAsync(Path.Combine(previewOutput, "robots.txt"));
            var previewHeaders = await File.ReadAllTextAsync(Path.Combine(previewOutput, "_headers"));
            var previewFilmHtml = await File.ReadAllTextAsync(Path.Combine(previewOutput, "_prerender", "film", "42-blade-runner.html"));

            Assert.Equal("User-agent: *\nDisallow: /\n", NormalizeLineEndings(previewRobots));
            Assert.False(File.Exists(Path.Combine(previewOutput, "sitemap.xml")));
            Assert.Contains("X-Robots-Tag: noindex, nofollow", previewHeaders);
            Assert.Contains("<meta name=\"x-cinebase-force-robots\" content=\"noindex, nofollow\">", previewFilmHtml);
            Assert.Contains("<meta name=\"robots\" content=\"noindex, nofollow\">", previewFilmHtml);
            Assert.Contains("<link rel=\"canonical\" href=\"https://www.cinebase.example/film/42-blade-runner\">", previewFilmHtml);
        }
        finally
        {
            tempDirectory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task FE12_AdminFilmsShell_RemovesDeadExport_And_UsesRealStatLabels()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/admin/films");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("fa-download", html);
        Assert.DoesNotContain("Valutazione Media", html);
        Assert.DoesNotContain(">Genres<", html);
        Assert.Contains("In uscita", html);
        Assert.Contains("Con trailer", html);
        Assert.Contains("Categorie attive", html);
    }

    [Fact]
    public async Task FE13_PrepareEdgeDeploy_CoversRemainingProviderTopologyMatrix()
    {
        await using var mockApi = await EdgeSeoMockApi.StartAsync();
        var tempDirectory = Directory.CreateTempSubdirectory("cinebase-edge-matrix-");

        try
        {
            var cloudflareProductionOutput = Path.Combine(tempDirectory.FullName, "cloudflare-production");
            await RunNodeProcessAsync(
                _repoRoot,
                Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "prepare-edge-deploy.mjs"),
                "--provider", "cloudflare",
                "--topology", "direct-backend",
                "--environment", "production",
                "--backend-origin", mockApi.BaseUrl,
                "--frontend-origin", "https://www.cinebase.example",
                "--output-dir", cloudflareProductionOutput);

            var cloudflareRuntimeConfig = await File.ReadAllTextAsync(Path.Combine(cloudflareProductionOutput, "js", "runtime-config.js"));
            var cloudflareRedirects = await File.ReadAllTextAsync(Path.Combine(cloudflareProductionOutput, "_redirects"));
            var cloudflareHeaders = NormalizeLineEndings(await File.ReadAllTextAsync(Path.Combine(cloudflareProductionOutput, "_headers")));
            var cloudflareHeaderLines = cloudflareHeaders.Split('\n', StringSplitOptions.None);

            Assert.Contains($"apiBaseUrl: '{mockApi.BaseUrl}/api'", cloudflareRuntimeConfig);
            Assert.Contains($"mediaBaseUrl: '{mockApi.BaseUrl}/media'", cloudflareRuntimeConfig);
            Assert.Contains("deploymentMode: 'direct-backend'", cloudflareRuntimeConfig);
            Assert.DoesNotContain(mockApi.BaseUrl, cloudflareRedirects);
            Assert.DoesNotContain("/api/*", cloudflareRedirects);
            Assert.DoesNotContain("/media/*", cloudflareRedirects);
            Assert.Contains("/film/42-blade-runner /_prerender/film/42-blade-runner.html 200", cloudflareRedirects);
            Assert.Contains("/_prerender/*\n  X-Robots-Tag: noindex, nofollow", cloudflareHeaders);
            Assert.DoesNotContain("/*", cloudflareHeaderLines);

            var vercelPreviewOutput = Path.Combine(tempDirectory.FullName, "vercel-preview");
            await RunNodeProcessAsync(
                _repoRoot,
                Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "prepare-edge-deploy.mjs"),
                "--provider", "vercel",
                "--topology", "edge-rewrite",
                "--environment", "preview",
                "--backend-origin", mockApi.BaseUrl,
                "--frontend-origin", "https://www.cinebase.example",
                "--output-dir", vercelPreviewOutput);

            var vercelRuntimeConfig = await File.ReadAllTextAsync(Path.Combine(vercelPreviewOutput, "js", "runtime-config.js"));
            var vercelPreviewRobots = await File.ReadAllTextAsync(Path.Combine(vercelPreviewOutput, "robots.txt"));
            var vercelJson = await File.ReadAllTextAsync(Path.Combine(vercelPreviewOutput, "vercel.json"));
            var vercelRewrites = GetVercelRewriteMap(vercelJson);
            var vercelHeaders = GetVercelHeadersBySource(vercelJson);

            Assert.Contains("apiBaseUrl: '/api'", vercelRuntimeConfig);
            Assert.Contains("mediaBaseUrl: '/media'", vercelRuntimeConfig);
            Assert.Contains("deploymentMode: 'edge-rewrite'", vercelRuntimeConfig);
            Assert.Equal("User-agent: *\nDisallow: /\n", NormalizeLineEndings(vercelPreviewRobots));
            Assert.False(File.Exists(Path.Combine(vercelPreviewOutput, "sitemap.xml")));
            Assert.Equal($"{mockApi.BaseUrl}/api/:path*", vercelRewrites["/api/:path*"]);
            Assert.Equal($"{mockApi.BaseUrl}/media/:path*", vercelRewrites["/media/:path*"]);
            Assert.Equal("/_prerender/film/42-blade-runner.html", vercelRewrites["/film/42-blade-runner"]);
            Assert.Equal("noindex, nofollow", vercelHeaders["/(.*)"]["X-Robots-Tag"]);
        }
        finally
        {
            tempDirectory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task FE14_SourceGuards_BlockLegacyProxyAndRootAliasRegression()
    {
        var frontendProgram = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "Program.cs"));
        var backendProgram = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "backend", "FilmAPI", "Program.cs"));
        var runtimeConfig = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "wwwroot", "js", "runtime-config.js"));
        var routes = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "wwwroot", "js", "routes.js"));

        Assert.DoesNotContain("BackendBaseUrl", frontendProgram);
        Assert.DoesNotContain("/api/{**path}", frontendProgram);
        Assert.DoesNotContain("/media/{**path}", frontendProgram);
        Assert.DoesNotContain("robots.txt", frontendProgram);
        Assert.DoesNotContain("sitemap.xml", frontendProgram);

        Assert.Contains("var api = app.MapGroup(\"/api\")", backendProgram);
        Assert.DoesNotContain("app.MapRegistiEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapFilmsEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapCinemasEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapMediaEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapCategorieEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapAuthEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapProfiloEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapProgrammazioneEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapShowsEndpoints();", backendProgram);
        Assert.DoesNotContain("app.MapGet(\"/config/frontend\"", backendProgram);
        Assert.Contains("app.MapExternalAuthCallbackEndpoints();", backendProgram);
        Assert.Contains("app.MapPagamentoEndpoints();", backendProgram);

        Assert.DoesNotContain("same-origin-proxy", runtimeConfig);
        Assert.DoesNotContain("LEGACY_TO_NAME", routes);
        Assert.DoesNotContain("NAME_TO_LEGACY", routes);
        Assert.DoesNotContain("toCanonicalUrl", routes);
    }

    private static async Task RunNodeProcessAsync(string workingDirectory, string scriptPath, params string[] arguments)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "node",
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        process.StartInfo.ArgumentList.Add(scriptPath);
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        Assert.True(process.ExitCode == 0, $"Node process failed with exit code {process.ExitCode}.{Environment.NewLine}STDOUT:{Environment.NewLine}{stdout}{Environment.NewLine}STDERR:{Environment.NewLine}{stderr}");
    }

    private static string NormalizeLineEndings(string value)
    {
        return value.Replace("\r\n", "\n");
    }

    private static Dictionary<string, string> GetVercelRewriteMap(string vercelJson)
    {
        using var document = JsonDocument.Parse(vercelJson);
        return document.RootElement.GetProperty("rewrites")
            .EnumerateArray()
            .ToDictionary(
                rewrite => rewrite.GetProperty("source").GetString() ?? string.Empty,
                rewrite => rewrite.GetProperty("destination").GetString() ?? string.Empty);
    }

    private static Dictionary<string, Dictionary<string, string>> GetVercelHeadersBySource(string vercelJson)
    {
        using var document = JsonDocument.Parse(vercelJson);
        return document.RootElement.GetProperty("headers")
            .EnumerateArray()
            .ToDictionary(
                header => header.GetProperty("source").GetString() ?? string.Empty,
                header => header.GetProperty("headers")
                    .EnumerateArray()
                    .ToDictionary(
                        entry => entry.GetProperty("key").GetString() ?? string.Empty,
                        entry => entry.GetProperty("value").GetString() ?? string.Empty));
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

internal sealed class EdgeSeoMockApi : IAsyncDisposable
{
    private readonly WebApplication _app;

    private EdgeSeoMockApi(WebApplication app, string baseUrl)
    {
        _app = app;
        BaseUrl = baseUrl;
    }

    public string BaseUrl { get; }

    public static async Task<EdgeSeoMockApi> StartAsync()
    {
        var port = GetAvailablePort();
        var baseUrl = $"http://127.0.0.1:{port}";

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(baseUrl);

        var app = builder.Build();

        app.MapGet("/api/programmazione/films", () => Results.Json(new
        {
            Items = new[]
            {
                new
                {
                    Id = 42,
                    Titolo = "Blade Runner",
                    CopertinaPath = "/media/posters/blade-runner.jpg",
                    Durata = 117,
                    Categorie = new[]
                    {
                        new { Id = 1, Nome = "Fantascienza" }
                    },
                    DataRilascio = "1982-06-25",
                    InUscita = false,
                    ShowCountNext7Days = 4,
                    DisponibileNelCinemaSelezionato = true,
                    ProssimoShowNelCinemaSelezionato = "2026-05-17T18:30:00Z"
                }
            },
            Page = 1,
            PageSize = 100,
            TotalCount = 1,
            TotalPages = 1,
            HasNextPage = false,
            HasPreviousPage = false
        }));

        app.MapGet("/api/films/42/scheda", () => Results.Json(new
        {
            Id = 42,
            Titolo = "Blade Runner",
            CopertinaPath = "/media/posters/blade-runner.jpg",
            FilmatoPath = "https://youtu.be/gCcx85zbxz4",
            Durata = 117,
            DataProduzione = "1982-06-25T00:00:00Z",
            DataRilascio = "1982-06-25",
            DescrizioneLunga = "Un cacciatore di replicanti torna in servizio per dare la caccia a un gruppo di androidi ribelli nascosti a Los Angeles.",
            CastText = "Harrison Ford, Rutger Hauer, Sean Young",
            CastList = new[] { "Harrison Ford", "Rutger Hauer", "Sean Young" },
            Categorie = new[]
            {
                new { Id = 1, Nome = "Fantascienza" },
                new { Id = 2, Nome = "Thriller" }
            },
            RegistaNome = "Ridley",
            RegistaCognome = "Scott",
            CinemaSelezionato = new
            {
                Id = 7,
                Nome = "CineBase Milano Centro",
                Citta = "Milano",
                Indirizzo = "Via Roma 1",
                Telefono = "021234567",
                CodiceLocale = "MIL-CENTRO"
            },
            ShowCalendar = new[]
            {
                new
                {
                    Data = "2026-05-17",
                    GruppiPerTipoSala = new[]
                    {
                        new
                        {
                            TipoSala = "2D",
                            Shows = new[]
                            {
                                new
                                {
                                    ShowId = 501,
                                    StartAtUtc = "2026-05-17T18:30:00Z",
                                    PrezzoBase = 9.50m,
                                    SupplementoSala = 0m,
                                    SalaId = 3,
                                    SalaNome = "Sala 3",
                                    SalaNumeroProgressivo = 3
                                }
                            }
                        }
                    }
                },
                new
                {
                    Data = "2026-05-18",
                    GruppiPerTipoSala = new[]
                    {
                        new
                        {
                            TipoSala = "2D",
                            Shows = new[]
                            {
                                new
                                {
                                    ShowId = 502,
                                    StartAtUtc = "2026-05-18T20:45:00Z",
                                    PrezzoBase = 9.50m,
                                    SupplementoSala = 0m,
                                    SalaId = 3,
                                    SalaNome = "Sala 3",
                                    SalaNumeroProgressivo = 3
                                }
                            }
                        }
                    }
                }
            }
        }));

        app.MapGet("/api/my-cinemas", () => Results.Json(new[]
        {
            new
            {
                Id = 7,
                Nome = "CineBase Milano Centro",
                Citta = "Milano",
                Indirizzo = "Via Roma 1",
                TipologieSalePresenti = new[] { "2D", "3D" },
                DistanzaKm = 1.2
            }
        }));

        app.MapGet("/api/my-cinemas/7/schedule", () => Results.Json(new
        {
            Cinema = new
            {
                Id = 7,
                Nome = "CineBase Milano Centro",
                Citta = "Milano",
                Indirizzo = "Via Roma 1",
                Telefono = "021234567",
                CodiceLocale = "MIL-CENTRO"
            },
            Data = "2026-05-17",
            Films = new[]
            {
                new
                {
                    FilmId = 42,
                    Titolo = "Blade Runner",
                    CopertinaPath = "/media/posters/blade-runner.jpg",
                    DescrizioneEstratto = "Fantascienza noir tra replicanti e memoria.",
                    GruppiPerTipoSala = new[]
                    {
                        new
                        {
                            TipoSala = "2D",
                            Shows = new[]
                            {
                                new
                                {
                                    ShowId = 501,
                                    StartAtUtc = "2026-05-17T18:30:00Z",
                                    SalaId = 3,
                                    SalaNome = "Sala 3",
                                    SalaNumeroProgressivo = 3
                                }
                            }
                        }
                    }
                }
            }
        }));

        await app.StartAsync();
        return new EdgeSeoMockApi(app, baseUrl);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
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
