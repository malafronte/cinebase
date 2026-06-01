using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CineBase.Web.Endpoints;

internal static class FilmDetailEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints, string webRootPath)
    {
        endpoints.MapMethods("/film/{idSlug}", ["GET", "HEAD"], async (string idSlug, HttpContext context) =>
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
    }

    private static async Task<string> InjectFilmOpenGraphTags(string html, int filmId, HttpContext context)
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

    private static string BuildOpenGraphDescription(string? description, string title)
    {
        if (string.IsNullOrWhiteSpace(description))
            return $"Scopri trama, cast e prossimi spettacoli di {title} nella rete cinema CineBase.";

        if (description.Length <= 200) return description;

        var truncated = description[..197];
        var lastSpace = truncated.LastIndexOf(' ');
        if (lastSpace > 150) truncated = truncated[..lastSpace];
        return truncated + "...";
    }

    private static string ReplaceMetaContent(string html, string pattern, string replacement)
    {
        return Regex.Replace(html, pattern, replacement, RegexOptions.CultureInvariant);
    }

    private static string EscapeHtmlAttribute(string value)
    {
        return value.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private static string ResolveMediaUrl(string mediaBaseUrl, string path)
    {
        if (path.StartsWith("/media/") && mediaBaseUrl.EndsWith("/media"))
            return $"{mediaBaseUrl[..^6]}{path}";

        return $"{mediaBaseUrl}{path}";
    }
}
