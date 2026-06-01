using System.Text;
using System.Text.RegularExpressions;

namespace CineBase.Web.Middleware;

internal sealed class OpenGraphUrlResolverMiddleware
{
    private readonly RequestDelegate _next;

    public OpenGraphUrlResolverMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var originalBody = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;

        await _next(context);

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
    }

    private static string ResolveOpenGraphUrls(string html, string baseUrl)
    {
        var pattern = new Regex(@"(<(?:meta property=""og:(?:image|url)""|meta name=""twitter:image"")\s+content="")(/[^""]*)("")",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return pattern.Replace(html, $"$1{baseUrl}$2$3");
    }
}

internal static class OpenGraphUrlResolverMiddlewareExtensions
{
    public static IApplicationBuilder UseOpenGraphUrlResolver(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<OpenGraphUrlResolverMiddleware>();
    }
}
