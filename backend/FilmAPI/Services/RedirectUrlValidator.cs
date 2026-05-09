using System.Text.RegularExpressions;

namespace FilmAPI.Services;

public static class RedirectUrlValidator
{
    private static readonly Regex InternalPathPattern = new(@"^/(?![/\\])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValidInternalRedirect(string? redirect)
    {
        if (string.IsNullOrWhiteSpace(redirect))
            return false;

        return InternalPathPattern.IsMatch(redirect)
            && !redirect.Contains("://", StringComparison.OrdinalIgnoreCase)
            && !redirect.Contains("\\\\", StringComparison.Ordinal);
    }

    public static string? Normalize(string? redirect)
    {
        if (string.IsNullOrWhiteSpace(redirect))
            return null;

        return IsValidInternalRedirect(redirect) ? redirect : null;
    }
}
