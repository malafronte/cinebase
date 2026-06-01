using System.Text;

namespace CineBase.Web.Middleware;

internal sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _enforcedContentSecurityPolicy;
    private readonly string _permissionsPolicy;
    private readonly HashSet<string> _removedLegacyPagePaths;
    private readonly string _runtimeConfigPath;
    private readonly string _runtimeConfigCacheControl;
    private readonly string _runtimeConfigScript;

    public SecurityHeadersMiddleware(
        RequestDelegate next,
        string enforcedContentSecurityPolicy,
        string permissionsPolicy,
        HashSet<string> removedLegacyPagePaths,
        string runtimeConfigPath,
        string runtimeConfigCacheControl,
        string runtimeConfigScript)
    {
        _next = next;
        _enforcedContentSecurityPolicy = enforcedContentSecurityPolicy;
        _permissionsPolicy = permissionsPolicy;
        _removedLegacyPagePaths = removedLegacyPagePaths;
        _runtimeConfigPath = runtimeConfigPath;
        _runtimeConfigCacheControl = runtimeConfigCacheControl;
        _runtimeConfigScript = runtimeConfigScript;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ApplySecurityHeaders(context);

        if (string.Equals(context.Request.Path.Value, _runtimeConfigPath, StringComparison.OrdinalIgnoreCase))
        {
            await WriteRuntimeConfigAsync(context);
            return;
        }

        if (_removedLegacyPagePaths.Contains(context.Request.Path.Value ?? string.Empty))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await _next(context);
    }

    private void ApplySecurityHeaders(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["Content-Security-Policy"] = _enforcedContentSecurityPolicy;

        headers["X-Frame-Options"] = "DENY";
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = _permissionsPolicy;

        if (string.Equals(context.Request.Path.Value, _runtimeConfigPath, StringComparison.OrdinalIgnoreCase))
        {
            headers["Cache-Control"] = _runtimeConfigCacheControl;
        }
    }

    private async Task WriteRuntimeConfigAsync(HttpContext context)
    {
        context.Response.ContentType = "application/javascript; charset=utf-8";
        context.Response.ContentLength = Encoding.UTF8.GetByteCount(_runtimeConfigScript);

        if (HttpMethods.IsHead(context.Request.Method))
        {
            return;
        }

        await context.Response.WriteAsync(_runtimeConfigScript);
    }
}

internal static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(
        this IApplicationBuilder builder,
        string enforcedContentSecurityPolicy,
        string permissionsPolicy,
        HashSet<string> removedLegacyPagePaths,
        string runtimeConfigPath,
        string runtimeConfigCacheControl,
        string runtimeConfigScript)
    {
        return builder.UseMiddleware<SecurityHeadersMiddleware>(
            enforcedContentSecurityPolicy,
            permissionsPolicy,
            removedLegacyPagePaths,
            runtimeConfigPath,
            runtimeConfigCacheControl,
            runtimeConfigScript);
    }
}
