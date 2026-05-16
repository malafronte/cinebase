namespace FilmAPI.Endpoints;

internal static class EndpointRouteLocation
{
    public static string BuildCreatedLocation(HttpContext context, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return relativePath;
        }

        var normalizedPath = relativePath.StartsWith('/') ? relativePath : "/" + relativePath;
        if (normalizedPath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedPath, "/api", StringComparison.OrdinalIgnoreCase))
        {
            return normalizedPath;
        }

        return context.Request.Path.StartsWithSegments("/api", out _)
            ? "/api" + normalizedPath
            : normalizedPath;
    }
}
