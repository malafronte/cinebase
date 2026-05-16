var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();
var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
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
    "/refund-review.html"
};

app.Use(async (context, next) =>
{
    if (removedLegacyPagePaths.Contains(context.Request.Path.Value ?? string.Empty))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});

app.UseStaticFiles();

app.MapGet("/favicon.ico", () => Results.NoContent());

MapPages(
    new PageRoute("/", "index.html"),
    new PageRoute("/programmazione", "programmazione.html"),
    new PageRoute("/film/{idSlug}", "scheda-film.html"),
    new PageRoute("/cinema", "my-cinemas.html"),
    new PageRoute("/cinema/{idSlug}", "my-cinemas.html"),
    new PageRoute("/privacy", "privacy.html"),
    new PageRoute("/cookie", "cookie.html"),
    new PageRoute("/termini-e-condizioni", "termini-condizioni.html"),
    new PageRoute("/accedi", "login.html"),
    new PageRoute("/registrati", "registrazione.html"),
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
    new PageRoute("/admin/rimborsi/revisioni", "refund-review.html")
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

readonly record struct PageRoute(string Route, string FileName);
