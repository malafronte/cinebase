namespace FilmAPI.Services;

internal static class FrontendEnvironment
{
    private const string DefaultFrontendPublicBaseUrl = "http://localhost:5001";
    private static readonly string[] DefaultCorsAllowedOrigins =
    [
        "http://localhost:5001",
        "http://127.0.0.1:5001"
    ];

    public static string GetFrontendPublicBaseUrl()
    {
        return NormalizeFrontendPublicBaseUrl(Environment.GetEnvironmentVariable("FRONTEND_PUBLIC_BASE_URL"))
            ?? DefaultFrontendPublicBaseUrl;
    }

    public static string BuildFrontendUrl(string relativePath)
    {
        var trimmedPath = relativePath?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedPath))
        {
            return GetFrontendPublicBaseUrl();
        }

        if (Uri.TryCreate(trimmedPath, UriKind.Absolute, out var absoluteUri) && IsSupportedScheme(absoluteUri))
        {
            return trimmedPath.TrimEnd('/');
        }

        var baseUri = new Uri(GetFrontendPublicBaseUrl().TrimEnd('/') + "/", UriKind.Absolute);
        return new Uri(baseUri, trimmedPath.TrimStart('/')).ToString().TrimEnd('/');
    }

    public static string[] GetAllowedCorsOrigins()
    {
        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddOriginsFromList(Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS"), origins);

        if (origins.Count == 0)
        {
            foreach (var origin in DefaultCorsAllowedOrigins)
            {
                origins.Add(origin);
            }
        }

        return origins.ToArray();
    }

    private static void AddOriginsFromList(string? rawOrigins, HashSet<string> origins)
    {
        if (string.IsNullOrWhiteSpace(rawOrigins))
        {
            return;
        }

        foreach (var item in rawOrigins.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (TryNormalizeOrigin(item, out var origin))
            {
                origins.Add(origin);
            }
        }
    }

    private static string? NormalizeFrontendPublicBaseUrl(string? rawUrl)
    {
        if (!Uri.TryCreate(rawUrl?.Trim(), UriKind.Absolute, out var uri) || !IsSupportedScheme(uri))
        {
            return null;
        }

        var builder = new UriBuilder(uri)
        {
            Query = string.Empty,
            Fragment = string.Empty
        };

        return builder.Uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    private static bool TryNormalizeOrigin(string? rawUrl, out string origin)
    {
        origin = string.Empty;

        if (!Uri.TryCreate(rawUrl?.Trim(), UriKind.Absolute, out var uri) || !IsSupportedScheme(uri))
        {
            return false;
        }

        origin = uri.GetLeftPart(UriPartial.Authority);
        return true;
    }

    private static bool IsSupportedScheme(Uri uri)
    {
        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }
}
