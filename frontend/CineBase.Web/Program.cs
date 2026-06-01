using CineBase.Web.Endpoints;
using CineBase.Web.Middleware;
using CineBase.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var runtimeConfigPath = "/js/runtime-config.js";
var runtimeConfigCacheControl = "public, max-age=0, must-revalidate";
var runtimeConfigScript = RuntimeConfigService.BuildRuntimeConfigScript(webRootPath, builder.Configuration);

app.UseOpenGraphUrlResolver();

app.UseSecurityHeaders(
    SecurityPolicyDefaults.EnforcedContentSecurityPolicy,
    SecurityPolicyDefaults.PermissionsPolicy,
    SecurityPolicyDefaults.RemovedLegacyPagePaths,
    runtimeConfigPath,
    runtimeConfigCacheControl,
    runtimeConfigScript);

app.UseStaticFiles();

app.MapGet("/favicon.ico", () => Results.NoContent());
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

FilmDetailEndpoint.Map(app, webRootPath);

app.MapPages(webRootPath,
    new PageRoute("/", "index.html"),
    new PageRoute("/programmazione", "programmazione.html"),
    new PageRoute("/cinema", "my-cinemas.html"),
    new PageRoute("/cinema/{idSlug}", "my-cinemas.html"),
    new PageRoute("/privacy", "privacy.html"),
    new PageRoute("/cookie", "cookie.html"),
    new PageRoute("/termini-e-condizioni", "termini-condizioni.html"),
    new PageRoute("/accedi", "login.html"),
    new PageRoute("/registrati", "registrazione.html"),
    new PageRoute("/account/verifica-email", "conferma-email.html"),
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
    new PageRoute("/admin/rimborsi/revisioni", "refund-review.html"),
    new PageRoute("/admin/settings", "settings.html")
);

app.Run();
