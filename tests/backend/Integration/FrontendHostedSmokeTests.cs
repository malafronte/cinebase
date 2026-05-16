using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;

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
    [InlineData("/index.html", "/")]
    [InlineData("/programmazione.html", "/programmazione")]
    [InlineData("/login.html", "/accedi")]
    [InlineData("/registrazione.html", "/registrati")]
    [InlineData("/profilo.html", "/account")]
    [InlineData("/dashboard.html", "/admin")]
    public async Task FE3_LegacyStaticPages_RedirectToCanonical(string legacyPath, string expectedTarget)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync(legacyPath);

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(expectedTarget, response.Headers.Location?.ToString());
    }

    [Theory]
    [InlineData("/scheda-film.html?id=42&cinema=7", "/film/42?cinema=7")]
    [InlineData("/my-cinemas.html?IdCinema=9&foo=bar", "/cinema/9?foo=bar")]
    [InlineData("/acquista.html?showId=88", "/prenotazione/posti/88")]
    [InlineData("/pagamento.html?orderId=123&retry=true", "/prenotazione/pagamento/123?retry=true")]
    [InlineData("/esito-acquisto.html?orderId=456&success=true", "/prenotazione/esito/456?success=true")]
    public async Task FE4_LegacyDynamicPages_PromoteQueryToCanonicalPath(string legacyPath, string expectedTarget)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync(legacyPath);

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(expectedTarget, response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task FE5_RobotsTxt_And_Sitemap_AreHostedAndCoherent()
    {
        var client = _factory.CreateClient();

        var robotsResponse = await client.GetAsync("/robots.txt");
        robotsResponse.EnsureSuccessStatusCode();
        var robotsText = await robotsResponse.Content.ReadAsStringAsync();
        Assert.Contains("User-agent: *", robotsText);
        Assert.Contains("Disallow: /api/", robotsText);
        Assert.Contains("Sitemap: http://localhost/sitemap.xml", robotsText);

        var sitemapResponse = await client.GetAsync("/sitemap.xml");
        sitemapResponse.EnsureSuccessStatusCode();
        var sitemapText = await sitemapResponse.Content.ReadAsStringAsync();
        Assert.Contains("<loc>http://localhost/</loc>", sitemapText);
        Assert.Contains("<loc>http://localhost/programmazione</loc>", sitemapText);
        Assert.Contains("<loc>http://localhost/cinema</loc>", sitemapText);
        Assert.Contains("<loc>http://localhost/film/42</loc>", sitemapText);
        Assert.Contains("<loc>http://localhost/cinema/7</loc>", sitemapText);
    }

    [Fact]
    public async Task FE6_IndexableAndNoindexPages_ExposeExpectedSeoHeaders()
    {
        var client = _factory.CreateClient();

        var publicResponse = await client.GetAsync("/programmazione");
        publicResponse.EnsureSuccessStatusCode();
        Assert.Equal("<http://localhost/programmazione>; rel=\"canonical\"", publicResponse.Headers.GetValues("Link").Single());
        Assert.False(publicResponse.Headers.Contains("X-Robots-Tag"));

        var protectedResponse = await client.GetAsync("/account");
        protectedResponse.EnsureSuccessStatusCode();
        Assert.Equal("<http://localhost/account>; rel=\"canonical\"", protectedResponse.Headers.GetValues("Link").Single());
        Assert.Equal("noindex, nofollow", protectedResponse.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    public async Task FE7_FilmDetail_HostedSeoEnrichment_IsPresentInInitialHtml()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/film/42-blade-runner");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<title>Blade Runner | Trama, orari e spettacoli | CineBase</title>", html);
        Assert.Contains("<meta name=\"description\" content=\"Neo-noir sci-fi ambientato a Los Angeles", html);
        Assert.Contains("<link rel=\"canonical\" href=\"http://localhost/film/42-blade-runner\"", html);
        Assert.Contains("<meta property=\"og:url\" content=\"http://localhost/film/42-blade-runner\"", html);
        Assert.Contains("<script id=\"seo-structured-data\" type=\"application/ld+json\">", html);
        Assert.Contains("\"@type\":\"Movie\"", html);
        Assert.Contains("Blade Runner", html);
    }

    [Fact]
    public async Task FE8_CinemaDetail_HostedSeoEnrichment_IsPresentInInitialHtml()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/cinema/7-cinebase-milano-centro");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<title>CineBase Milano Centro | Programmazione e sale | CineBase</title>", html);
        Assert.Contains("<link rel=\"canonical\" href=\"http://localhost/cinema/7-cinebase-milano-centro\"", html);
        Assert.Contains("<meta property=\"og:url\" content=\"http://localhost/cinema/7-cinebase-milano-centro\"", html);
        Assert.Contains("CineBase Milano Centro", html);
        Assert.Contains("\"@type\":\"MovieTheater\"", html);
    }

    [Fact]
    public async Task FE9_RuntimeProxies_Api_And_Media_SameOriginRequests()
    {
        var client = _factory.CreateClient();

        var apiResponse = await client.GetAsync("/api/config/frontend");
        apiResponse.EnsureSuccessStatusCode();
        var config = await apiResponse.Content.ReadFromJsonAsync<FrontendRuntimeConfigPayload>();
        Assert.NotNull(config);
        Assert.Equal("2026-05-16-phase-9", config.Legal.PrivacyPolicyVersion);

        var mediaResponse = await client.GetAsync("/media/posters/blade-runner.jpg");
        mediaResponse.EnsureSuccessStatusCode();
        Assert.Equal("image/jpeg", mediaResponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task FE10_EdgeArtifacts_ClassifyResidualDualModeGaps_WithoutFalseParity()
    {
        var redirects = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "_redirects"));
        var readme = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "README.md"));
        var manifest = await File.ReadAllTextAsync(Path.Combine(_repoRoot, "frontend", "CineBase.Web", "edge", "routes-manifest.json"));

        Assert.Contains("Query to path promotion for legacy detail routes remains an ASP.NET Core feature.", redirects);
        Assert.Contains("/scheda-film.html /film 301", redirects);
        Assert.Contains("/pagamento.html /prenotazione/pagamento 301", redirects);

        Assert.Contains("perdono l'enrichment SEO server-assisted", readme);
        Assert.Contains("robots.txt` e `sitemap.xml` sono ancora generati dal frontend hosted ASP.NET Core", readme);
        Assert.Contains("redirect verso il path canonico base con query preservata", readme);

        Assert.Contains("ASP.NET Core promotes legacy query parameters to path segments", manifest);
        Assert.Contains("Server-assisted metadata for /film/{id} and /cinema/{id} stay available only in hosted mode", manifest);
        Assert.Contains("robots.txt and sitemap.xml are still generated by the hosted frontend", manifest);
    }
}

public sealed class FrontendWebApplicationFactory : WebApplicationFactory<CineBase.Web.FrontendAssemblyMarker>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.UseContentRoot(GetFrontendProjectPath());
        builder.UseWebRoot("wwwroot");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IHttpMessageHandlerBuilderFilter>();
            services.AddSingleton<IHttpMessageHandlerBuilderFilter, FrontendBackendStubHttpMessageHandlerBuilderFilter>();
        });
    }

    private static string GetFrontendProjectPath()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "frontend", "CineBase.Web"));
    }
}

public sealed class FrontendBackendStubHttpMessageHandlerBuilderFilter : IHttpMessageHandlerBuilderFilter
{
    public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next)
    {
        return builder =>
        {
            next(builder);
            builder.PrimaryHandler = new FrontendBackendStubHttpMessageHandler();
        };
    }
}

public sealed class FrontendBackendStubHttpMessageHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        var query = request.RequestUri?.Query ?? string.Empty;

        if (string.Equals(path, "/api/config/frontend", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Json(HttpStatusCode.OK, """
                {
                  "stripePublishableKey": "pk_test_frontend",
                  "legal": {
                    "privacyPolicyVersion": "2026-05-16-phase-9",
                    "termsConditionsVersion": "2026-05-16-phase-9",
                    "cookiePolicyVersion": "2026-05-16-phase-9",
                    "dpoEnabled": true
                  }
                }
                """));
        }

        if (string.Equals(path, "/api/films", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Json(HttpStatusCode.OK, """
                {
                  "items": [
                    { "id": 42 },
                    { "id": 84 }
                  ],
                  "totalCount": 2,
                  "page": 1,
                  "pageSize": 5000,
                  "totalPages": 1
                }
                """));
        }

        if (string.Equals(path, "/api/my-cinemas", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Json(HttpStatusCode.OK, """
                [
                  { "id": 7, "nome": "CineBase Milano Centro" },
                  { "id": 9, "nome": "CineBase Roma Nord" }
                ]
                """));
        }

        if (string.Equals(path, "/api/films/42/scheda", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Json(HttpStatusCode.OK, """
                {
                  "id": 42,
                  "titolo": "Blade Runner",
                  "copertinaPath": "/media/posters/blade-runner.jpg",
                  "durata": 117,
                  "dataRilascio": "1982-06-25",
                  "descrizioneLunga": "Neo-noir sci-fi ambientato a Los Angeles, tra replicanti, pioggia e indagini in un futuro decadente.",
                  "registaNome": "Ridley",
                  "registaCognome": "Scott",
                  "categorie": [
                    { "nome": "Fantascienza" },
                    { "nome": "Thriller" }
                  ]
                }
                """));
        }

        if (string.Equals(path, "/api/my-cinemas/7/schedule", StringComparison.OrdinalIgnoreCase) && query.Contains("date="))
        {
            return Task.FromResult(Json(HttpStatusCode.OK, """
                {
                  "cinema": {
                    "id": 7,
                    "nome": "CineBase Milano Centro",
                    "citta": "Milano",
                    "indirizzo": "Via Torino 15",
                    "telefono": "021234567"
                  },
                  "films": [
                    { "filmId": 42, "titolo": "Blade Runner" },
                    { "filmId": 99, "titolo": "Alien" }
                  ]
                }
                """));
        }

        if (string.Equals(path, "/media/posters/blade-runner.jpg", StringComparison.OrdinalIgnoreCase))
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xD9])
            };
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return Task.FromResult(response);
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent($"Unhandled stub request: {path}{query}")
        });
    }

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string json)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };
    }
}

public sealed class FrontendRuntimeConfigPayload
{
    public string StripePublishableKey { get; set; } = string.Empty;
    public FrontendRuntimeConfigLegalPayload Legal { get; set; } = new();
}

public sealed class FrontendRuntimeConfigLegalPayload
{
    public string PrivacyPolicyVersion { get; set; } = string.Empty;
    public string TermsConditionsVersion { get; set; } = string.Empty;
    public string CookiePolicyVersion { get; set; } = string.Empty;
    public bool DpoEnabled { get; set; }
}
