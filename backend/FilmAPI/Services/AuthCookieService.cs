using Microsoft.AspNetCore.Http;

namespace FilmAPI.Services;

internal static class AuthCookieService
{
    public const string RefreshTokenCookieName = "cinebase_refresh";
    private const string RefreshTokenCookiePath = "/api/auth";

    public static void AppendRefreshTokenCookie(HttpContext context, string refreshToken, DateTime expiresAtUtc)
    {
        context.Response.Cookies.Append(
            RefreshTokenCookieName,
            refreshToken,
            BuildCookieOptions(context, expiresAtUtc));
    }

    public static void ExpireRefreshTokenCookie(HttpContext context)
    {
        context.Response.Cookies.Delete(
            RefreshTokenCookieName,
            BuildCookieOptions(context, DateTime.UtcNow.AddDays(-1)));
    }

    public static string? ReadRefreshToken(HttpContext context)
    {
        return context.Request.Cookies.TryGetValue(RefreshTokenCookieName, out var value)
            ? value
            : null;
    }

    private static CookieOptions BuildCookieOptions(HttpContext context, DateTime expiresAtUtc)
    {
        var environment = context.RequestServices.GetService<IHostEnvironment>();
        var isDevelopment = environment?.IsDevelopment() == true;

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = !isDevelopment,
            SameSite = SameSiteMode.Strict,
            Path = RefreshTokenCookiePath,
            Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc))
        };
    }
}
