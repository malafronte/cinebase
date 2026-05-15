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

MapPages(
    ("/", "index.html"),
    ("/programmazione", "programmazione.html"),
    ("/film", "scheda-film.html"),
    ("/film/{idSlug}", "scheda-film.html"),
    ("/cinema", "my-cinemas.html"),
    ("/cinema/{idSlug}", "my-cinemas.html"),
    ("/privacy", "privacy.html"),
    ("/cookie", "cookie.html"),
    ("/termini-e-condizioni", "termini-condizioni.html")
);

MapPages(
    ("/accedi", "login.html"),
    ("/registrati", "registrazione.html"),
    ("/password/dimenticata", "recupera-password.html"),
    ("/password/reimposta", "reimposta-password.html"),
    ("/accesso/social/callback", "social-login-complete.html"),
    ("/account/cancellazione/conferma", "conferma-cancellazione.html"),
    ("/account", "profilo.html")
);

MapPages(
    ("/prenotazione/posti", "acquista.html"),
    ("/prenotazione/posti/{showId}", "acquista.html"),
    ("/prenotazione/pagamento", "pagamento.html"),
    ("/prenotazione/pagamento/{orderId}", "pagamento.html"),
    ("/prenotazione/esito", "esito-acquisto.html"),
    ("/prenotazione/esito/{orderId}", "esito-acquisto.html")
);

MapPages(
    ("/admin", "dashboard.html"),
    ("/admin/films", "films.html"),
    ("/admin/registi", "registi.html"),
    ("/admin/cinema", "cinemas.html"),
    ("/admin/shows", "shows.html"),
    ("/admin/categorie", "categorie.html"),
    ("/admin/sale", "sale.html"),
    ("/admin/credito/ricariche", "ricarica-credito.html"),
    ("/admin/biglietti/validazione", "validazione-biglietti.html"),
    ("/admin/utenti", "utenti.html"),
    ("/admin/rimborsi/revisioni", "refund-review.html")
);

app.Run();

void MapPage(string route, string fileName)
{
    app.MapGet(route, () => Results.File(Path.Combine(webRootPath, fileName), "text/html; charset=utf-8"));
}

void MapPages(params (string Route, string FileName)[] pages)
{
    foreach (var (route, fileName) in pages)
    {
        MapPage(route, fileName);
    }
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
