namespace CineBase.Web.Services;

internal static class SecurityPolicyDefaults
{
    public static readonly string EnforcedContentSecurityPolicy = string.Join("; ", new[]
    {
        "default-src 'self'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'",
        "object-src 'none'",
        "script-src 'self'",
        "style-src 'self'",
        "style-src-attr 'none'",
        "font-src 'self' data:",
        "img-src 'self' data: blob: http: https:",
        "connect-src 'self' http: https:",
        "frame-src 'self' https://www.youtube-nocookie.com https://player.vimeo.com",
        "media-src 'self' http: https:",
        "manifest-src 'self'",
        "script-src-attr 'none'"
    });

    public const string PermissionsPolicy = "geolocation=(self), camera=(self), microphone=(), payment=()";

    public static readonly HashSet<string> RemovedLegacyPagePaths = new(StringComparer.OrdinalIgnoreCase)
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
        "/conferma-email.html",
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
        "/refund-review.html",
        "/settings.html"
    };
}
