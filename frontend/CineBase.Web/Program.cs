using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();
var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var runtimeConfigPath = "/js/runtime-config.js";
var runtimeConfigCacheControl = "public, max-age=0, must-revalidate";
var runtimeConfigTemplatePath = Path.Combine(webRootPath, "js", "runtime-config.js");
var runtimeConfigScript = BuildRuntimeConfigScript(
    File.ReadAllText(runtimeConfigTemplatePath),
    builder.Configuration["API_BASE_URL"],
    builder.Configuration["MEDIA_BASE_URL"],
    builder.Configuration["DEPLOYMENT_MODE"],
    builder.Configuration["SHOW_DISCLAIMER"]);
var enforcedContentSecurityPolicy = string.Join("; ", new[]
{
    "default-src 'self'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
    "object-src 'none'",
    "script-src 'self'",
    "style-src 'self'",
    "style-src-attr 'none'",
    "font-src 'self' data:",
    "img-src 'self' data: blob: http: https:",
    "connect-src 'self' http: https:",
    "frame-src 'self' https://www.youtube-nocookie.com https://player.vimeo.com",
    "media-src 'self' http: https:",
    "manifest-src 'self'",
    "script-src-attr 'none'"
});
var reportOnlyContentSecurityPolicy = enforcedContentSecurityPolicy;
var permissionsPolicy = "geolocation=(self), camera=(self), microphone=(), payment=()";
var removedLegacyPagePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "/index.html",
    "/programmazione.html",
    "/scheda-film.html",
    "/my-cinemas.html",
    "/privacy.html",
    "/cookie.html",
    "/termini-condizioni.html",
    "/login.html",
    "/registrazione.html",
    "/conferma-email.html",
    "/recupera-password.html",
    "/reimposta-password.html",
    "/social-login-complete.html",
    "/conferma-cancellazione.html",
    "/profilo.html",
    "/acquista.html",
    "/pagamento.html",
    "/esito-acquisto.html",
    "/dashboard.html",
    "/films.html",
    "/registi.html",
    "/cinemas.html",
    "/shows.html",
    "/categorie.html",
    "/sale.html",
    "/ricarica-credito.html",
    "/validazione-biglietti.html",
    "/utenti.html",
    "/refund-review.html",
    "/settings.html"
};

app.Use(async (context, next) =>
{
    var originalBody = context.Response.Body;
    using var buffer = new MemoryStream();
    context.Response.Body = buffer;

    await next();

    buffer.Seek(0, SeekOrigin.Begin);
    if (context.Response.ContentType?.StartsWith("text/html") == true)
    {
        var html = await new StreamReader(buffer).ReadToEndAsync();
        var scheme = context.Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? context.Request.Scheme;
        var baseUrl = $"{scheme}://{context.Request.Host}";
        html = ResolveOpenGraphUrls(html, baseUrl);
        var bytes = Encoding.UTF8.GetBytes(html);
        context.Response.ContentLength = bytes.Length;
        context.Response.Body = originalBody;
        await context.Response.Body.WriteAsync(bytes);
    }
    else
    {
        await buffer.CopyToAsync(originalBody);
        context.Response.Body = originalBody;
    }
});

app.Use(async (context, next) =>
{
    ApplySecurityHeaders(context);

    if (string.Equals(context.Request.Path.Value, runtimeConfigPath, StringComparison.OrdinalIgnoreCase))
    {
        await WriteRuntimeConfigAsync(context, runtimeConfigScript);
        return;
    }

    if (removedLegacyPagePaths.Contains(context.Request.Path.Value ?? string.Empty))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});

app.UseStaticFiles();

app.MapGet("/favicon.ico", () => Results.NoContent());
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

app.MapMethods("/film/{idSlug}", ["GET", "HEAD"], async (string idSlug, HttpContext context) =>
{
    var filePath = Path.Combine(webRootPath, "scheda-film.html");
    if (!File.Exists(filePath))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var html = await File.ReadAllTextAsync(filePath);

    var filmIdMatch = Regex.Match(idSlug, @"^(\d+)", RegexOptions.CultureInvariant);
    if (filmIdMatch.Success && int.TryParse(filmIdMatch.Groups[1].Value, out var filmId))
    {
        try
        {
            html = await InjectFilmOpenGraphTags(html, filmId, context);
        }
        catch
        {
        }
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync(html);
});

MapPages(
    new PageRoute("/", "index.html"),
    new PageRoute("/programmazione", "programmazione.html"),
    new PageRoute("/cinema", "my-cinemas.html"),
    new PageRoute("/cinema/{idSlug}", "my-cinemas.html"),
    new PageRoute("/privacy", "privacy.html"),
    new PageRoute("/cookie", "cookie.html"),
    new PageRoute("/termini-e-condizioni", "termini-condizioni.html"),
    new PageRoute("/accedi", "login.html"),
    new PageRoute("/registrati", "registrazione.html"),
    new PageRoute("/account/verifica-email", "conferma-email.html"),
    new PageRoute("/password/dimenticata", "recupera-password.html"),
    new PageRoute("/password/reimposta", "reimposta-password.html"),
    new PageRoute("/accesso/social/callback", "social-login-complete.html"),
    new PageRoute("/account/cancellazione/conferma", "conferma-cancellazione.html"),
    new PageRoute("/account", "profilo.html"),
    new PageRoute("/prenotazione/posti/{showId}", "acquista.html"),
    new PageRoute("/prenotazione/pagamento/{orderId}", "pagamento.html"),
    new PageRoute("/prenotazione/esito/{orderId}", "esito-acquisto.html"),
    new PageRoute("/admin", "dashboard.html"),
    new PageRoute("/admin/films", "films.html"),
    new PageRoute("/admin/registi", "registi.html"),
    new PageRoute("/admin/cinema", "cinemas.html"),
    new PageRoute("/admin/shows", "shows.html"),
    new PageRoute("/admin/categorie", "categorie.html"),
    new PageRoute("/admin/sale", "sale.html"),
    new PageRoute("/admin/credito/ricariche", "ricarica-credito.html"),
    new PageRoute("/admin/biglietti/validazione", "validazione-biglietti.html"),
    new PageRoute("/admin/utenti", "utenti.html"),
    new PageRoute("/admin/rimborsi/revisioni", "refund-review.html"),
    new PageRoute("/admin/settings", "settings.html")
);

app.Run();

void MapPages(params PageRoute[] pages)
{
    foreach (var page in pages)
    {
        var filePath = Path.Combine(webRootPath, page.FileName);
        if (!File.Exists(filePath))
        {
            throw new InvalidOperationException($"Pagina frontend non trovata: {page.FileName}");
        }

        app.MapMethods(page.Route, ["GET", "HEAD"], () => Results.File(filePath, "text/html; charset=utf-8"));
    }
}

void ApplySecurityHeaders(HttpContext context)
{
    var headers = context.Response.Headers;
    headers["Content-Security-Policy"] = enforcedContentSecurityPolicy;
    headers["Content-Security-Policy-Report-Only"] = reportOnlyContentSecurityPolicy;
    headers["X-Frame-Options"] = "DENY";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = permissionsPolicy;

    if (string.Equals(context.Request.Path.Value, runtimeConfigPath, StringComparison.OrdinalIgnoreCase))
    {
        headers["Cache-Control"] = runtimeConfigCacheControl;
    }
}

async Task WriteRuntimeConfigAsync(HttpContext context, string script)
{
    context.Response.ContentType = "application/javascript; charset=utf-8";
    context.Response.ContentLength = Encoding.UTF8.GetByteCount(script);

    if (HttpMethods.IsHead(context.Request.Method))
    {
        return;
    }

    await context.Response.WriteAsync(script);
}

static string BuildRuntimeConfigScript(string template, string? rawApiBaseUrl, string? rawMediaBaseUrl, string? rawDeploymentMode, string? rawShowDisclaimer)
{
    var deploymentMode = NormalizeDeploymentMode(rawDeploymentMode);
    var apiBaseUrl = NormalizeBaseUrl(rawApiBaseUrl, deploymentMode == "edge-rewrite" ? "/api" : "http://localhost:5000/api");
    var mediaBaseUrl = NormalizeBaseUrl(rawMediaBaseUrl, deploymentMode == "edge-rewrite" ? "/media" : "http://localhost:5000/media");
    var defaultDirectApiBaseUrl = IsAbsoluteUrl(apiBaseUrl) ? apiBaseUrl : "http://localhost:5000/api";
    var defaultDirectMediaBaseUrl = IsAbsoluteUrl(mediaBaseUrl) ? mediaBaseUrl : "http://localhost:5000/media";
    var showDisclaimer = string.Equals(rawShowDisclaimer?.Trim(), "true", StringComparison.OrdinalIgnoreCase) ? "true" : "false";

    var output = ReplaceOrThrow(template, @"^\s*apiBaseUrl:\s*'.*',\s*$", $"  apiBaseUrl: '{EscapeJsString(apiBaseUrl)}',", "apiBaseUrl");
    output = ReplaceOrThrow(output, @"^\s*mediaBaseUrl:\s*'.*',\s*$", $"  mediaBaseUrl: '{EscapeJsString(mediaBaseUrl)}',", "mediaBaseUrl");
    output = ReplaceOrThrow(output, @"^\s*showDisclaimer:\s*'.*',\s*$", $"  showDisclaimer: '{EscapeJsString(showDisclaimer)}',", "showDisclaimer");
    output = ReplaceOrThrow(output, @"^\s*deploymentMode:\s*'.*'\s*$", $"  deploymentMode: '{EscapeJsString(deploymentMode)}'", "deploymentMode");
    output = ReplaceOrThrow(output, @"^\s*var DEFAULT_DIRECT_API_BASE_URL = '.*';\s*$", $"  var DEFAULT_DIRECT_API_BASE_URL = '{EscapeJsString(defaultDirectApiBaseUrl)}';", "defaultDirectApiBaseUrl");
    output = ReplaceOrThrow(output, @"^\s*var DEFAULT_DIRECT_MEDIA_BASE_URL = '.*';\s*$", $"  var DEFAULT_DIRECT_MEDIA_BASE_URL = '{EscapeJsString(defaultDirectMediaBaseUrl)}';", "defaultDirectMediaBaseUrl");

    return output;
}

static string ReplaceOrThrow(string source, string pattern, string replacement, string label)
{
    var regex = new Regex(pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant);
    if (!regex.IsMatch(source))
    {
        throw new InvalidOperationException($"Impossibile generare runtime-config.js: placeholder '{label}' non trovato.");
    }

    return regex.Replace(source, replacement, 1);
}

static string NormalizeDeploymentMode(string? value)
{
    return string.Equals(value?.Trim(), "edge-rewrite", StringComparison.OrdinalIgnoreCase)
        ? "edge-rewrite"
        : "direct-backend";
}

static string NormalizeBaseUrl(string? value, string fallback)
{
    var resolved = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    if (resolved.Length > 1 && resolved.EndsWith('/'))
    {
        resolved = resolved[..^1];
    }

    if (!IsAbsoluteUrl(resolved) && !resolved.StartsWith('/'))
    {
        resolved = "/" + resolved;
    }

    return resolved;
}

static bool IsAbsoluteUrl(string value)
{
    return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

static string EscapeJsString(string value)
{
    return value.Replace("\\", "\\\\").Replace("'", "\\'");
}

async Task<string> InjectFilmOpenGraphTags(string html, int filmId, HttpContext context)
{
    var config = context.RequestServices.GetRequiredService<IConfiguration>();
    var apiBaseUrl = (config["API_BASE_URL"] ?? "http://localhost:5000/api").TrimEnd('/');
    var mediaBaseUrl = (config["MEDIA_BASE_URL"] ?? "http://localhost:5000").TrimEnd('/');

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    var apiUrl = $"{apiBaseUrl}/films/{filmId}/scheda";
    var response = await http.GetAsync(apiUrl);

    if (!response.IsSuccessStatusCode) return html;

    var json = await response.Content.ReadAsStringAsync();
    using var doc = JsonDocument.Parse(json);
    var root = doc.RootElement;

    var titolo = root.GetProperty("titolo").GetString() ?? "";
    var descrizioneLunga = root.TryGetProperty("descrizioneLunga", out var dl) ? dl.GetString() : null;
    var copertinaPath = root.TryGetProperty("copertinaPath", out var cp) ? cp.GetString() : null;

    var ogTitle = $"{titolo} | Trama, orari e spettacoli | CineBase";
    var ogDescription = BuildOpenGraphDescription(descrizioneLunga, titolo);
    var ogUrl = $"https://{context.Request.Host}{context.Request.Path}{context.Request.QueryString}";
    var ogImage = !string.IsNullOrWhiteSpace(copertinaPath)
        ? ResolveMediaUrl(mediaBaseUrl, copertinaPath)
        : $"https://{context.Request.Host}/img/og-default.png";

    html = ReplaceMetaContent(html, @"<meta property=""og:type"" content=""[^""]*"">",
        $"<meta property=\"og:type\" content=\"video.movie\">");
    html = ReplaceMetaContent(html, @"<meta property=""og:title"" content=""[^""]*"">",
        $"<meta property=\"og:title\" content=\"{EscapeHtmlAttribute(ogTitle)}\">");
    html = ReplaceMetaContent(html, @"<meta property=""og:description"" content=""[^""]*"">",
        $"<meta property=\"og:description\" content=\"{EscapeHtmlAttribute(ogDescription)}\">");
    html = ReplaceMetaContent(html, @"<meta property=""og:url"" content=""[^""]*"">",
        $"<meta property=\"og:url\" content=\"{EscapeHtmlAttribute(ogUrl)}\">");
    html = ReplaceMetaContent(html, @"<meta property=""og:image"" content=""[^""]*"">",
        $"<meta property=\"og:image\" content=\"{EscapeHtmlAttribute(ogImage)}\">");
    html = ReplaceMetaContent(html, @"<meta name=""twitter:title"" content=""[^""]*"">",
        $"<meta name=\"twitter:title\" content=\"{EscapeHtmlAttribute(ogTitle)}\">");
    html = ReplaceMetaContent(html, @"<meta name=""twitter:description"" content=""[^""]*"">",
        $"<meta name=\"twitter:description\" content=\"{EscapeHtmlAttribute(ogDescription)}\">");
    html = ReplaceMetaContent(html, @"<meta name=""twitter:image"" content=""[^""]*"">",
        $"<meta name=\"twitter:image\" content=\"{EscapeHtmlAttribute(ogImage)}\">");
    html = ReplaceMetaContent(html, @"<meta name=""twitter:card"" content=""[^""]*"">",
        @"<meta name=""twitter:card"" content=""summary_large_image"">");
    html = ReplaceMetaContent(html, @"<title>[^<]*</title>",
        $"<title>{EscapeHtmlAttribute(ogTitle)}</title>");
    html = ReplaceMetaContent(html, @"<meta name=""description"" content=""[^""]*"">",
        $"<meta name=\"description\" content=\"{EscapeHtmlAttribute(ogDescription)}\">");

    return html;
}

string BuildOpenGraphDescription(string? description, string title)
{
    if (string.IsNullOrWhiteSpace(description))
        return $"Scopri trama, cast e prossimi spettacoli di {title} nella rete cinema CineBase.";

    if (description.Length <= 200) return description;

    var truncated = description[..197];
    var lastSpace = truncated.LastIndexOf(' ');
    if (lastSpace > 150) truncated = truncated[..lastSpace];
    return truncated + "...";
}

string ReplaceMetaContent(string html, string pattern, string replacement)
{
    return Regex.Replace(html, pattern, replacement, RegexOptions.CultureInvariant);
}

string EscapeHtmlAttribute(string value)
{
    return value.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");
}

string ResolveMediaUrl(string mediaBaseUrl, string path)
{
    if (path.StartsWith("/media/") && mediaBaseUrl.EndsWith("/media"))
        return $"{mediaBaseUrl[..^6]}{path}";

    return $"{mediaBaseUrl}{path}";
}

string ResolveOpenGraphUrls(string html, string baseUrl)
{
    var pattern = new Regex(@"(<(?:meta property=""og:(?:image|url)""|meta name=""twitter:image"")\s+content="")(/[^""]*)("")",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    return pattern.Replace(html, $"$1{baseUrl}$2$3");
}

readonly record struct PageRoute(string Route, string FileName);
