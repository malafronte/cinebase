using System.Text.Json;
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

app.MapMethods("/api/{**path}", ["GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS", "HEAD"], ProxyApiRequestAsync);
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
    app.MapGet(page.Route, (HttpContext context) =>
    {
        ApplySeoHeaders(context, page.Indexable);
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
    var canonicalPath = context.Request.Path.HasValue ? context.Request.Path.Value! : "/";
    if (canonicalPath.Length > 1 && canonicalPath.EndsWith('/'))
    {
        canonicalPath = canonicalPath.TrimEnd('/');
    }

    var canonicalUrl = $"{context.Request.Scheme}://{context.Request.Host}{canonicalPath}";
    context.Response.Headers["Link"] = $"<{canonicalUrl}>; rel=\"canonical\"";

    if (!indexable)
    {
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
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

static async Task ProxyApiRequestAsync(HttpContext context, IHttpClientFactory httpClientFactory)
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

readonly record struct PageRoute(string Route, string FileName, bool Indexable);
