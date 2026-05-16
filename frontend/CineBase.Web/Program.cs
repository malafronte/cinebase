using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;

var builder = WebApplication.CreateBuilder(args);
var backendBaseUrl = (builder.Configuration["CineBase:BackendBaseUrl"]
    ?? Environment.GetEnvironmentVariable("CINEBASE_BACKEND_BASE_URL")
    ?? "http://localhost:5000").TrimEnd('/');

if (!Uri.TryCreate(backendBaseUrl, UriKind.Absolute, out var backendBaseUri))
{
    throw new InvalidOperationException($"Backend base URL non valida: {backendBaseUrl}");
}

builder.Services.AddHttpClient("backend-api", client =>
    {
        client.BaseAddress = backendBaseUri;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

var app = builder.Build();
var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");

app.Use(async (context, next) =>
{
    if (TryGetLegacyPageRedirect(context.Request, out var redirectTo))
    {
        context.Response.Redirect(redirectTo, permanent: true);
        return;
    }

    await next();
});

app.UseStaticFiles();

app.MapMethods("/api/{**path}", ["GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS", "HEAD"], ProxyBackendRequestAsync);
app.MapMethods("/media/{**path}", ["GET", "HEAD"], ProxyBackendRequestAsync);
app.MapGet("/favicon.ico", () => Results.NoContent());
app.MapGet("/robots.txt", GetRobotsTxt);
app.MapGet("/sitemap.xml", GenerateSitemapAsync);

MapPages(
    new PageRoute("/", "index.html", true),
    new PageRoute("/programmazione", "programmazione.html", true),
    new PageRoute("/film", "scheda-film.html", false),
    new PageRoute("/film/{idSlug}", "scheda-film.html", true),
    new PageRoute("/cinema", "my-cinemas.html", true),
    new PageRoute("/cinema/{idSlug}", "my-cinemas.html", true),
    new PageRoute("/privacy", "privacy.html", true),
    new PageRoute("/cookie", "cookie.html", true),
    new PageRoute("/termini-e-condizioni", "termini-condizioni.html", true)
);

MapPages(
    new PageRoute("/accedi", "login.html", false),
    new PageRoute("/registrati", "registrazione.html", false),
    new PageRoute("/password/dimenticata", "recupera-password.html", false),
    new PageRoute("/password/reimposta", "reimposta-password.html", false),
    new PageRoute("/accesso/social/callback", "social-login-complete.html", false),
    new PageRoute("/account/cancellazione/conferma", "conferma-cancellazione.html", false),
    new PageRoute("/account", "profilo.html", false)
);

MapPages(
    new PageRoute("/prenotazione/posti", "acquista.html", false),
    new PageRoute("/prenotazione/posti/{showId}", "acquista.html", false),
    new PageRoute("/prenotazione/pagamento", "pagamento.html", false),
    new PageRoute("/prenotazione/pagamento/{orderId}", "pagamento.html", false),
    new PageRoute("/prenotazione/esito", "esito-acquisto.html", false),
    new PageRoute("/prenotazione/esito/{orderId}", "esito-acquisto.html", false)
);

MapPages(
    new PageRoute("/admin", "dashboard.html", false),
    new PageRoute("/admin/films", "films.html", false),
    new PageRoute("/admin/registi", "registi.html", false),
    new PageRoute("/admin/cinema", "cinemas.html", false),
    new PageRoute("/admin/shows", "shows.html", false),
    new PageRoute("/admin/categorie", "categorie.html", false),
    new PageRoute("/admin/sale", "sale.html", false),
    new PageRoute("/admin/credito/ricariche", "ricarica-credito.html", false),
    new PageRoute("/admin/biglietti/validazione", "validazione-biglietti.html", false),
    new PageRoute("/admin/utenti", "utenti.html", false),
    new PageRoute("/admin/rimborsi/revisioni", "refund-review.html", false)
);

app.Run();

void MapPage(PageRoute page)
{
    app.MapGet(page.Route, async (HttpContext context, IHttpClientFactory httpClientFactory, CancellationToken cancellationToken) =>
    {
        var renderedPage = await TryRenderSeoPageAsync(page, context, httpClientFactory, webRootPath, cancellationToken);
        ApplySeoHeaders(context, renderedPage?.Indexable ?? page.Indexable);

        if (renderedPage is not null)
        {
            return Results.Text(renderedPage.Value.Html, "text/html; charset=utf-8");
        }

        return Results.File(Path.Combine(webRootPath, page.FileName), "text/html; charset=utf-8");
    });
}

void MapPages(params PageRoute[] pages)
{
    foreach (var page in pages)
    {
        MapPage(page);
    }
}

static void ApplySeoHeaders(HttpContext context, bool indexable)
{
    var canonicalPath = GetCanonicalPath(context.Request.Path.Value);
    var canonicalUrl = $"{context.Request.Scheme}://{context.Request.Host}{canonicalPath}";
    context.Response.Headers["Link"] = $"<{canonicalUrl}>; rel=\"canonical\"";

    if (!indexable)
    {
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
}

static string GetCanonicalPath(string? path)
{
    var canonicalPath = string.IsNullOrWhiteSpace(path) ? "/" : path;
    if (canonicalPath.Length > 1 && canonicalPath.EndsWith('/'))
    {
        canonicalPath = canonicalPath.TrimEnd('/');
    }

    return canonicalPath;
}

static IResult GetRobotsTxt(HttpContext context)
{
    var sitemapUrl = $"{context.Request.Scheme}://{context.Request.Host}/sitemap.xml";
    var content = string.Join("\n",
    [
        "User-agent: *",
        "Allow: /",
        "Disallow: /api/",
        string.Empty,
        $"Sitemap: {sitemapUrl}"
    ]);

    return Results.Text(content, "text/plain; charset=utf-8");
}

static async Task<IResult> GenerateSitemapAsync(HttpContext context, IHttpClientFactory httpClientFactory, CancellationToken cancellationToken)
{
    var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}";
    var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        baseUrl + "/",
        baseUrl + "/programmazione",
        baseUrl + "/cinema",
        baseUrl + "/privacy",
        baseUrl + "/cookie",
        baseUrl + "/termini-e-condizioni"
    };

    var client = httpClientFactory.CreateClient("backend-api");

    try
    {
        foreach (var filmId in await FetchIdsAsync(client, "/api/films?page=1&pageSize=5000", cancellationToken))
        {
            urls.Add(baseUrl + "/film/" + Uri.EscapeDataString(filmId.ToString()));
        }
    }
    catch
    {
        // Keep the static sitemap available even if backend data is temporarily unavailable.
    }

    try
    {
        foreach (var cinemaId in await FetchIdsAsync(client, "/api/my-cinemas", cancellationToken))
        {
            urls.Add(baseUrl + "/cinema/" + Uri.EscapeDataString(cinemaId.ToString()));
        }
    }
    catch
    {
        // Keep the static sitemap available even if backend data is temporarily unavailable.
    }

    var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
    var document = new XDocument(
        new XDeclaration("1.0", "utf-8", null),
        new XElement(ns + "urlset",
            urls.OrderBy(url => url, StringComparer.OrdinalIgnoreCase)
                .Select(url => new XElement(ns + "url", new XElement(ns + "loc", url)))));

    var xml = (document.Declaration is null ? string.Empty : document.Declaration + "\n")
        + document.Root?.ToString() ?? string.Empty;

    return Results.Text(xml, "application/xml; charset=utf-8");
}

static async Task<List<int>> FetchIdsAsync(HttpClient client, string requestUri, CancellationToken cancellationToken)
{
    using var response = await client.GetAsync(requestUri, cancellationToken);
    response.EnsureSuccessStatusCode();

    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

    return ExtractIds(document.RootElement);
}

static List<int> ExtractIds(JsonElement root)
{
    IEnumerable<JsonElement> items = Enumerable.Empty<JsonElement>();

    if (root.ValueKind == JsonValueKind.Array)
    {
        items = root.EnumerateArray();
    }
    else if (root.ValueKind == JsonValueKind.Object)
    {
        if (root.TryGetProperty("items", out var pagedItems) && pagedItems.ValueKind == JsonValueKind.Array)
        {
            items = pagedItems.EnumerateArray();
        }
        else if (root.TryGetProperty("$values", out var values) && values.ValueKind == JsonValueKind.Array)
        {
            items = values.EnumerateArray();
        }
    }

    var ids = new List<int>();
    foreach (var item in items)
    {
        if (item.ValueKind == JsonValueKind.Object
            && item.TryGetProperty("id", out var idElement)
            && idElement.TryGetInt32(out var id))
        {
            ids.Add(id);
        }
    }

    return ids;
}

static async Task ProxyBackendRequestAsync(HttpContext context, IHttpClientFactory httpClientFactory)
{
    var client = httpClientFactory.CreateClient("backend-api");
    var targetUri = new Uri(client.BaseAddress!, context.Request.Path.ToUriComponent() + context.Request.QueryString.ToUriComponent());
    using var upstreamRequest = new HttpRequestMessage(new HttpMethod(context.Request.Method), targetUri);

    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        upstreamRequest.Content = new StreamContent(context.Request.Body);
    }

    foreach (var header in context.Request.Headers)
    {
        if (IsHopByHopHeader(header.Key)) continue;

        if (!upstreamRequest.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()) && upstreamRequest.Content is not null)
        {
            upstreamRequest.Content.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
        }
    }

    using var upstreamResponse = await client.SendAsync(upstreamRequest, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
    context.Response.StatusCode = (int)upstreamResponse.StatusCode;

    foreach (var header in upstreamResponse.Headers)
    {
        if (!IsHopByHopHeader(header.Key))
        {
            context.Response.Headers[header.Key] = header.Value.ToArray();
        }
    }

    foreach (var header in upstreamResponse.Content.Headers)
    {
        if (!IsHopByHopHeader(header.Key))
        {
            context.Response.Headers[header.Key] = header.Value.ToArray();
        }
    }

    context.Response.Headers.Remove("transfer-encoding");
    await upstreamResponse.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
}

static bool IsHopByHopHeader(string headerName)
{
    return string.Equals(headerName, "Connection", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Host", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Keep-Alive", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Proxy-Authenticate", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Proxy-Authorization", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "TE", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Trailer", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
        || string.Equals(headerName, "Upgrade", StringComparison.OrdinalIgnoreCase);
}

static bool TryGetLegacyPageRedirect(HttpRequest request, out string redirectTo)
{
    var path = (request.Path.Value ?? string.Empty).ToLowerInvariant();

    redirectTo = path switch
    {
        "/index.html" => WithQuery(request, "/"),
        "/programmazione.html" => WithQuery(request, "/programmazione"),
        "/scheda-film.html" => WithPathParameter(request, "id", "/film", "/film"),
        "/my-cinemas.html" => WithPathParameter(request, "IdCinema", "/cinema", "/cinema"),
        "/privacy.html" => WithQuery(request, "/privacy"),
        "/cookie.html" => WithQuery(request, "/cookie"),
        "/termini-condizioni.html" => WithQuery(request, "/termini-e-condizioni"),
        "/login.html" => WithQuery(request, "/accedi"),
        "/registrazione.html" => WithQuery(request, "/registrati"),
        "/recupera-password.html" => WithQuery(request, "/password/dimenticata"),
        "/reimposta-password.html" => WithQuery(request, "/password/reimposta"),
        "/social-login-complete.html" => WithQuery(request, "/accesso/social/callback"),
        "/conferma-cancellazione.html" => WithQuery(request, "/account/cancellazione/conferma"),
        "/profilo.html" => WithQuery(request, "/account"),
        "/acquista.html" => WithPathParameter(request, "showId", "/prenotazione/posti", "/prenotazione/posti"),
        "/pagamento.html" => WithPathParameter(request, "orderId", "/prenotazione/pagamento", "/prenotazione/pagamento"),
        "/esito-acquisto.html" => WithPathParameter(request, "orderId", "/prenotazione/esito", "/prenotazione/esito"),
        "/dashboard.html" => WithQuery(request, "/admin"),
        "/films.html" => WithQuery(request, "/admin/films"),
        "/registi.html" => WithQuery(request, "/admin/registi"),
        "/cinemas.html" => WithQuery(request, "/admin/cinema"),
        "/shows.html" => WithQuery(request, "/admin/shows"),
        "/categorie.html" => WithQuery(request, "/admin/categorie"),
        "/sale.html" => WithQuery(request, "/admin/sale"),
        "/ricarica-credito.html" => WithQuery(request, "/admin/credito/ricariche"),
        "/validazione-biglietti.html" => WithQuery(request, "/admin/biglietti/validazione"),
        "/utenti.html" => WithQuery(request, "/admin/utenti"),
        "/refund-review.html" => WithQuery(request, "/admin/rimborsi/revisioni"),
        _ => string.Empty
    };

    return redirectTo.Length > 0;
}

static string WithQuery(HttpRequest request, string targetPath)
{
    return targetPath + BuildQueryString(request);
}

static string WithPathParameter(HttpRequest request, string parameterName, string targetPrefix, string fallbackPath)
{
    var value = GetQueryValue(request, parameterName);
    if (string.IsNullOrWhiteSpace(value))
    {
        return fallbackPath + BuildQueryString(request);
    }

    return targetPrefix + "/" + Uri.EscapeDataString(value) + BuildQueryString(request, parameterName);
}

static string? GetQueryValue(HttpRequest request, string parameterName)
{
    foreach (var item in request.Query)
    {
        if (string.Equals(item.Key, parameterName, StringComparison.OrdinalIgnoreCase))
        {
            return item.Value.FirstOrDefault();
        }
    }

    return null;
}

static string BuildQueryString(HttpRequest request, params string[] excludedKeys)
{
    var excluded = new HashSet<string>(excludedKeys, StringComparer.OrdinalIgnoreCase);
    var queryParts = new List<string>();

    foreach (var item in request.Query)
    {
        if (excluded.Contains(item.Key)) continue;

        foreach (var value in item.Value)
        {
            queryParts.Add(Uri.EscapeDataString(item.Key) + "=" + Uri.EscapeDataString(value ?? string.Empty));
        }
    }

    return queryParts.Count == 0 ? string.Empty : "?" + string.Join("&", queryParts);
}

static async Task<RenderedPage?> TryRenderSeoPageAsync(PageRoute page, HttpContext context, IHttpClientFactory httpClientFactory, string webRootPath, CancellationToken cancellationToken)
{
    var routeValue = context.Request.RouteValues.TryGetValue("idSlug", out var idSlugValue)
        ? idSlugValue?.ToString()
        : null;

    if (string.Equals(page.FileName, "scheda-film.html", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(routeValue))
    {
        return await RenderFilmDetailPageAsync(context, httpClientFactory, webRootPath, routeValue, cancellationToken);
    }

    if (string.Equals(page.FileName, "my-cinemas.html", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(routeValue))
    {
        return await RenderCinemaDetailPageAsync(context, httpClientFactory, webRootPath, routeValue, cancellationToken);
    }

    return null;
}

static async Task<RenderedPage> RenderFilmDetailPageAsync(HttpContext context, IHttpClientFactory httpClientFactory, string webRootPath, string idSlug, CancellationToken cancellationToken)
{
    var template = await File.ReadAllTextAsync(Path.Combine(webRootPath, "scheda-film.html"), cancellationToken);
    template = ReplaceMarker(template, "<!-- SEO_PREFACE -->", string.Empty);

    var filmId = TryExtractLeadingInt(idSlug);
    if (filmId is null)
    {
        return new RenderedPage(template, false);
    }

    var client = httpClientFactory.CreateClient("backend-api");

    try
    {
        var film = await client.GetFromJsonAsync<FilmSeoPayload>($"/api/films/{filmId}/scheda", cancellationToken);
        if (film is null)
        {
            return new RenderedPage(template, false);
        }

        var canonicalUrl = BuildAbsoluteUrl(context, GetCanonicalPath(context.Request.Path.Value));
        var description = BuildFilmDescription(film);
        var imageUrl = ToAbsoluteAssetUrl(context, film.CopertinaPath);
        var prefaceHtml = BuildFilmPrefaceHtml(film, description);
        var structuredData = BuildFilmStructuredData(canonicalUrl, description, imageUrl, film);

        var html = template;
        html = ReplacePageTitle(html, $"{film.Titolo} | Trama, orari e spettacoli | CineBase");
        html = ReplaceMetaContent(html, "name", "description", description);
        html = ReplaceLinkHref(html, "canonical", canonicalUrl);
        html = ReplaceMetaContent(html, "property", "og:type", "video.movie");
        html = ReplaceMetaContent(html, "property", "og:title", $"{film.Titolo} | Trama, orari e spettacoli | CineBase");
        html = ReplaceMetaContent(html, "property", "og:description", description);
        html = ReplaceMetaContent(html, "property", "og:url", canonicalUrl);
        html = ReplaceMetaContent(html, "name", "twitter:card", string.IsNullOrWhiteSpace(imageUrl) ? "summary" : "summary_large_image");
        html = ReplaceMetaContent(html, "name", "twitter:title", $"{film.Titolo} | Trama, orari e spettacoli | CineBase");
        html = ReplaceMetaContent(html, "name", "twitter:description", description);
        html = ReplaceMetaContent(html, "property", "og:image", imageUrl ?? string.Empty);
        html = ReplaceMetaContent(html, "name", "twitter:image", imageUrl ?? string.Empty);
        html = ReplaceStructuredDataJson(html, SerializeStructuredData(structuredData));
        html = ReplaceMarker(html, "<!-- SEO_PREFACE -->", prefaceHtml);

        return new RenderedPage(html, true);
    }
    catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
    {
        return new RenderedPage(template, false);
    }
    catch
    {
        return new RenderedPage(template, true);
    }
}

static async Task<RenderedPage> RenderCinemaDetailPageAsync(HttpContext context, IHttpClientFactory httpClientFactory, string webRootPath, string idSlug, CancellationToken cancellationToken)
{
    var template = await File.ReadAllTextAsync(Path.Combine(webRootPath, "my-cinemas.html"), cancellationToken);
    template = ReplaceMarker(template, "<!-- SEO_PREFACE -->", string.Empty);

    var cinemaId = TryExtractLeadingInt(idSlug);
    if (cinemaId is null)
    {
        return new RenderedPage(template, false);
    }

    var client = httpClientFactory.CreateClient("backend-api");
    var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");

    try
    {
        var schedule = await client.GetFromJsonAsync<CinemaScheduleSeoPayload>($"/api/my-cinemas/{cinemaId}/schedule?date={today}", cancellationToken);
        if (schedule?.Cinema is null)
        {
            return new RenderedPage(template, false);
        }

        var canonicalUrl = BuildAbsoluteUrl(context, GetCanonicalPath(context.Request.Path.Value));
        var description = BuildCinemaDescription(schedule);
        var prefaceHtml = BuildCinemaPrefaceHtml(schedule, description);
        var structuredData = BuildCinemaStructuredData(canonicalUrl, description, schedule);

        var html = template;
        html = ReplacePageTitle(html, $"{schedule.Cinema.Nome} | Programmazione e sale | CineBase");
        html = ReplaceMetaContent(html, "name", "description", description);
        html = ReplaceLinkHref(html, "canonical", canonicalUrl);
        html = ReplaceMetaContent(html, "property", "og:title", $"{schedule.Cinema.Nome} | Programmazione e sale | CineBase");
        html = ReplaceMetaContent(html, "property", "og:description", description);
        html = ReplaceMetaContent(html, "property", "og:url", canonicalUrl);
        html = ReplaceMetaContent(html, "name", "twitter:title", $"{schedule.Cinema.Nome} | Programmazione e sale | CineBase");
        html = ReplaceMetaContent(html, "name", "twitter:description", description);
        html = ReplaceStructuredDataJson(html, SerializeStructuredData(structuredData));
        html = ReplaceMarker(html, "<!-- SEO_PREFACE -->", prefaceHtml);

        return new RenderedPage(html, true);
    }
    catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
    {
        return new RenderedPage(template, false);
    }
    catch
    {
        return new RenderedPage(template, true);
    }
}

static int? TryExtractLeadingInt(string? value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return null;
    }

    var decoded = Uri.UnescapeDataString(value);
    var digits = new string(decoded.TakeWhile(char.IsDigit).ToArray());
    if (digits.Length == 0)
    {
        return null;
    }

    return int.TryParse(digits, out var parsed) ? parsed : null;
}

static string BuildFilmDescription(FilmSeoPayload film)
{
    var summaryParts = new List<string>();
    var categories = (film.Categorie ?? []).Select(c => c.Nome).Where(n => !string.IsNullOrWhiteSpace(n)).Take(3).ToList();
    if (categories.Count > 0)
    {
        summaryParts.Add(string.Join(", ", categories));
    }

    if (film.Durata > 0)
    {
        summaryParts.Add($"{film.Durata} min");
    }

    var directorName = string.Join(' ', new[] { film.RegistaNome, film.RegistaCognome }.Where(v => !string.IsNullOrWhiteSpace(v))).Trim();
    if (!string.IsNullOrWhiteSpace(directorName))
    {
        summaryParts.Add($"regia di {directorName}");
    }

    if (!string.IsNullOrWhiteSpace(film.DescrizioneLunga))
    {
        return TruncateSeoText(film.DescrizioneLunga, 155);
    }

    if (summaryParts.Count > 0)
    {
        return $"Scopri {film.Titolo} su CineBase: {string.Join(" · ", summaryParts)}.";
    }

    return $"Consulta trama, cast e spettacoli di {film.Titolo} su CineBase.";
}

static string BuildCinemaDescription(CinemaScheduleSeoPayload schedule)
{
    var cinema = schedule.Cinema!;
    var location = string.Join(", ", new[] { cinema.Citta, cinema.Indirizzo }.Where(v => !string.IsNullOrWhiteSpace(v)));
    var filmsCount = schedule.Films?.Count ?? 0;

    if (filmsCount > 0)
    {
        return $"Scopri {filmsCount} film in programmazione al {cinema.Nome}{(string.IsNullOrWhiteSpace(location) ? string.Empty : $" a {location}")} con la rete CineBase.";
    }

    if (!string.IsNullOrWhiteSpace(location))
    {
        return $"Consulta sale, servizi e prossimi spettacoli del cinema {cinema.Nome} a {location} su CineBase.";
    }

    return $"Consulta sale, servizi e prossimi spettacoli del cinema {cinema.Nome} su CineBase.";
}

static string TruncateSeoText(string text, int maxLength)
{
    var normalized = string.Join(' ', (text ?? string.Empty).Split(['\r', '\n', '\t', ' '], StringSplitOptions.RemoveEmptyEntries));
    if (normalized.Length <= maxLength)
    {
        return normalized;
    }

    return normalized[..Math.Max(0, maxLength - 1)].TrimEnd() + "…";
}

static string BuildFilmPrefaceHtml(FilmSeoPayload film, string description)
{
    var badges = new List<string>();
    if (film.Durata > 0)
    {
        badges.Add($"<span class=\"inline-flex items-center gap-1 rounded-full bg-brand-surface-container px-3 py-1 text-xs font-medium text-brand-on-surface\"><i class=\"fa-regular fa-clock\"></i>{film.Durata} min</span>");
    }

    foreach (var category in (film.Categorie ?? []).Select(c => c.Nome).Where(n => !string.IsNullOrWhiteSpace(n)).Take(3))
    {
        badges.Add($"<span class=\"inline-flex items-center rounded-full bg-brand-surface-container px-3 py-1 text-xs font-medium text-brand-on-surface\">{HtmlEncode(category)}</span>");
    }

    return $"""
      <section id=\"seo-film-preface\" class=\"card-elevated mb-6 p-6\">
        <p class=\"mb-2 text-xs uppercase tracking-[0.24em] text-brand-on-surface-variant\">Scheda film CineBase</p>
        <h1 class=\"mb-3 text-2xl font-bold text-brand-on-surface md:text-3xl\">{HtmlEncode(film.Titolo)}</h1>
        <p class=\"max-w-3xl text-sm leading-relaxed text-brand-on-surface-variant md:text-base\">{HtmlEncode(description)}</p>
        {(badges.Count == 0 ? string.Empty : $"<div class=\"mt-4 flex flex-wrap gap-2\">{string.Join(string.Empty, badges)}</div>")}
      </section>
""";
}

static string BuildCinemaPrefaceHtml(CinemaScheduleSeoPayload schedule, string description)
{
    var cinema = schedule.Cinema!;
    var chips = new List<string>();
    if (!string.IsNullOrWhiteSpace(cinema.Citta))
    {
        chips.Add($"<span class=\"inline-flex items-center gap-1 rounded-full bg-brand-surface-container px-3 py-1 text-xs font-medium text-brand-on-surface\"><i class=\"fa-solid fa-location-dot\"></i>{HtmlEncode(cinema.Citta)}</span>");
    }

    if (schedule.Films?.Count > 0)
    {
        chips.Add($"<span class=\"inline-flex items-center rounded-full bg-brand-surface-container px-3 py-1 text-xs font-medium text-brand-on-surface\">{schedule.Films.Count} film visibili oggi</span>");
    }

    return $"""
      <section id=\"seo-cinema-preface\" class=\"card-elevated mb-6 p-6\">
        <p class=\"mb-2 text-xs uppercase tracking-[0.24em] text-brand-on-surface-variant\">Cinema della rete CineBase</p>
        <h1 class=\"mb-3 text-2xl font-bold text-brand-on-surface md:text-3xl\">{HtmlEncode(cinema.Nome)}</h1>
        <p class=\"max-w-3xl text-sm leading-relaxed text-brand-on-surface-variant md:text-base\">{HtmlEncode(description)}</p>
        {(chips.Count == 0 ? string.Empty : $"<div class=\"mt-4 flex flex-wrap gap-2\">{string.Join(string.Empty, chips)}</div>")}
      </section>
""";
}

static object BuildFilmStructuredData(string canonicalUrl, string description, string? imageUrl, FilmSeoPayload film)
{
    var directorName = string.Join(' ', new[] { film.RegistaNome, film.RegistaCognome }.Where(v => !string.IsNullOrWhiteSpace(v))).Trim();
    var genres = (film.Categorie ?? []).Select(c => c.Nome).Where(n => !string.IsNullOrWhiteSpace(n)).ToArray();

    return new Dictionary<string, object?>
    {
        ["@context"] = "https://schema.org",
        ["@type"] = "Movie",
        ["name"] = film.Titolo,
        ["description"] = description,
        ["url"] = canonicalUrl,
        ["image"] = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl,
        ["duration"] = film.Durata > 0 ? $"PT{film.Durata}M" : null,
        ["datePublished"] = film.DataRilascio?.ToString("yyyy-MM-dd"),
        ["director"] = string.IsNullOrWhiteSpace(directorName)
            ? null
            : new Dictionary<string, object?>
            {
                ["@type"] = "Person",
                ["name"] = directorName
            },
        ["genre"] = genres.Length == 0 ? null : genres
    };
}

static object BuildCinemaStructuredData(string canonicalUrl, string description, CinemaScheduleSeoPayload schedule)
{
    var cinema = schedule.Cinema!;

    return new Dictionary<string, object?>
    {
        ["@context"] = "https://schema.org",
        ["@type"] = "MovieTheater",
        ["name"] = cinema.Nome,
        ["description"] = description,
        ["url"] = canonicalUrl,
        ["telephone"] = string.IsNullOrWhiteSpace(cinema.Telefono) ? null : cinema.Telefono,
        ["address"] = new Dictionary<string, object?>
        {
            ["@type"] = "PostalAddress",
            ["streetAddress"] = string.IsNullOrWhiteSpace(cinema.Indirizzo) ? null : cinema.Indirizzo,
            ["addressLocality"] = string.IsNullOrWhiteSpace(cinema.Citta) ? null : cinema.Citta,
            ["addressCountry"] = "IT"
        }
    };
}

static string SerializeStructuredData(object structuredData)
{
    return JsonSerializer.Serialize(structuredData, new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    });
}

static string ReplaceMarker(string html, string marker, string replacement)
{
    return html.Replace(marker, replacement, StringComparison.Ordinal);
}

static string ReplacePageTitle(string html, string title)
{
    return ReplaceBetween(html, "<title>", "</title>", HtmlEncode(title));
}

static string ReplaceLinkHref(string html, string relValue, string href)
{
    var prefix = $"<link rel=\"{relValue}\" href=\"";
    return ReplaceAttributeValue(html, prefix, HtmlAttributeEncode(href));
}

static string ReplaceMetaContent(string html, string attributeName, string attributeValue, string content)
{
    var prefix = $"<meta {attributeName}=\"{attributeValue}\" content=\"";
    return ReplaceAttributeValue(html, prefix, HtmlAttributeEncode(content));
}

static string ReplaceStructuredDataJson(string html, string json)
{
    var startTag = "<script id=\"seo-structured-data\" type=\"application/ld+json\">";
    var startIndex = html.IndexOf(startTag, StringComparison.Ordinal);
    if (startIndex < 0)
    {
        return html;
    }

    startIndex += startTag.Length;
    var endIndex = html.IndexOf("</script>", startIndex, StringComparison.Ordinal);
    if (endIndex < 0)
    {
        return html;
    }

    return html[..startIndex] + Environment.NewLine + json + Environment.NewLine + "  " + html[endIndex..];
}

static string ReplaceBetween(string html, string startToken, string endToken, string replacement)
{
    var startIndex = html.IndexOf(startToken, StringComparison.Ordinal);
    if (startIndex < 0)
    {
        return html;
    }

    startIndex += startToken.Length;
    var endIndex = html.IndexOf(endToken, startIndex, StringComparison.Ordinal);
    if (endIndex < 0)
    {
        return html;
    }

    return html[..startIndex] + replacement + html[endIndex..];
}

static string ReplaceAttributeValue(string html, string prefix, string replacement)
{
    var startIndex = html.IndexOf(prefix, StringComparison.Ordinal);
    if (startIndex < 0)
    {
        return html;
    }

    startIndex += prefix.Length;
    var endIndex = html.IndexOf('"', startIndex);
    if (endIndex < 0)
    {
        return html;
    }

    return html[..startIndex] + replacement + html[endIndex..];
}

static string BuildAbsoluteUrl(HttpContext context, string path)
{
    return $"{context.Request.Scheme}://{context.Request.Host}{path}";
}

static string? ToAbsoluteAssetUrl(HttpContext context, string? assetPath)
{
    var normalized = NormalizeAssetPath(assetPath);
    if (string.IsNullOrWhiteSpace(normalized))
    {
        return null;
    }

    if (Uri.TryCreate(normalized, UriKind.Absolute, out var absoluteUri))
    {
        return absoluteUri.ToString();
    }

    return BuildAbsoluteUrl(context, normalized);
}

static string? NormalizeAssetPath(string? assetPath)
{
    if (string.IsNullOrWhiteSpace(assetPath))
    {
        return null;
    }

    if (assetPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || assetPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || assetPath.StartsWith("/", StringComparison.Ordinal))
    {
        return assetPath;
    }

    return assetPath.Contains('/') ? assetPath : "/media/" + assetPath;
}

static string HtmlEncode(string value) => WebUtility.HtmlEncode(value);

static string HtmlAttributeEncode(string value) => WebUtility.HtmlEncode(value);

readonly record struct PageRoute(string Route, string FileName, bool Indexable);
readonly record struct RenderedPage(string Html, bool Indexable);

sealed class FilmSeoPayload
{
    public int Id { get; init; }
    public string Titolo { get; init; } = string.Empty;
    public string? CopertinaPath { get; init; }
    public int Durata { get; init; }
    public DateOnly? DataRilascio { get; init; }
    public string? DescrizioneLunga { get; init; }
    public string? RegistaNome { get; init; }
    public string? RegistaCognome { get; init; }
    public List<CategorySeoPayload> Categorie { get; init; } = [];
}

sealed class CategorySeoPayload
{
    public string Nome { get; init; } = string.Empty;
}

sealed class CinemaScheduleSeoPayload
{
    public CinemaSeoPayload? Cinema { get; init; }
    public List<CinemaScheduleFilmSeoItem> Films { get; init; } = [];
}

sealed class CinemaSeoPayload
{
    public int Id { get; init; }
    public string Nome { get; init; } = string.Empty;
    public string Citta { get; init; } = string.Empty;
    public string Indirizzo { get; init; } = string.Empty;
    public string? Telefono { get; init; }
}

sealed class CinemaScheduleFilmSeoItem
{
    public int FilmId { get; init; }
    public string Titolo { get; init; } = string.Empty;
}
