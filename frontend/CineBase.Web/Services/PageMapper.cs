namespace CineBase.Web.Services;

internal static class PageMapper
{
    public static void MapPages(this IEndpointRouteBuilder endpoints, string webRootPath, params PageRoute[] pages)
    {
        foreach (var page in pages)
        {
            var filePath = Path.Combine(webRootPath, page.FileName);
            if (!File.Exists(filePath))
            {
                throw new InvalidOperationException($"Pagina frontend non trovata: {page.FileName}");
            }

            endpoints.MapMethods(page.Route, ["GET", "HEAD"], () => Results.File(filePath, "text/html; charset=utf-8"));
        }
    }
}

internal readonly record struct PageRoute(string Route, string FileName);
