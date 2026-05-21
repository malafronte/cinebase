namespace FilmAPI.Services;

internal static class AuthRequestGuard
{
    public static bool HasAllowedOriginOrReferer(HttpContext context)
    {
        if (HttpMethods.IsOptions(context.Request.Method))
        {
            return true;
        }

        return IsAllowedOrigin(context.Request.Headers.Origin)
            || IsAllowedOrigin(context.Request.Headers.Referer);
    }

    private static bool IsAllowedOrigin(string? candidate)
    {
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var origin = uri.GetLeftPart(UriPartial.Authority);
        return FrontendEnvironment.GetAllowedCorsOrigins().Contains(origin, StringComparer.OrdinalIgnoreCase);
    }
}
