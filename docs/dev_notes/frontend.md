# Frontend - CineBase.Web

## Panoramica

Il frontend di CineBase è un'applicazione **multi-page statica** servita da un host ASP.NET Core minimale (`CineBase.Web`). È composto da pagine HTML, JavaScript vanilla, e Tailwind CSS. L'architettura è **API-first**: il frontend comunica esclusivamente con la REST API di FilmAPI.

## Tecnologie

- **ASP.NET Core 10** (host minimale, solo static files + middleware)
- **Vanilla JavaScript** (nessun framework SPA come React/Vue/Angular)
- **Tailwind CSS 3.4** per lo styling
- **Chart.js 4.4** per i grafici della dashboard admin
- **Font Awesome 7.2** per le icone
- **Inter** come font tipografico

## Entry point e routing

### `Program.cs` (frontend)

L'host ASP.NET Core mappa tutti i percorsi URL a pagine HTML statiche in `wwwroot/`. Il routing è gestito da `PageRoute`:

```
/                        → index.html
/programmazione          → programmazione.html
/cinema                  → my-cinemas.html
/cinema/{idSlug}         → my-cinemas.html
/accedi                  → login.html
/registrati              → registrazione.html
/account                 → profilo.html
/prenotazione/posti/{showId}  → acquista.html
/prenotazione/pagamento/{orderId} → pagamento.html
/prenotazione/esito/{orderId}    → esito-acquisto.html
/admin                   → dashboard.html
/admin/films             → films.html
...                      (18 pagine admin totali)
```

La scheda film (`/film/{idSlug}`) è gestita da `FilmDetailEndpoint` che serve `scheda-film.html`.

### Middleware

1. **`SecurityHeadersMiddleware`** — Inietta header di sicurezza:
   - `Content-Security-Policy` (CSP) con policy enforce
   - `Permissions-Policy`
   - Rimozione header legacy (`X-Powered-By`, `Server`)
2. **`OpenGraphUrlResolverMiddleware`** — Inietta tag Open Graph per SEO/Social sharing

## Pagine

### Pagine pubbliche (7)
| Pagina | File HTML | Descrizione |
|---|---|---|
| Home | `index.html` | Landing page con carosello film |
| Programmazione | `programmazione.html` | Ricerca e sfoglia programmazione |
| Cinema | `my-cinemas.html` | Lista e dettaglio cinema |
| Scheda film | `scheda-film.html` | Dettaglio film |
| Privacy | `privacy.html` | Informativa privacy |
| Cookie | `cookie.html` | Cookie policy |
| Termini | `termini-condizioni.html` | Termini e condizioni |

### Autenticazione (7)
| Pagina | File HTML |
|---|---|
| Login | `login.html` |
| Registrazione | `registrazione.html` |
| Verifica email | `conferma-email.html` |
| Password dimenticata | `recupera-password.html` |
| Reimposta password | `reimposta-password.html` |
| Social login callback | `social-login-complete.html` |
| Conferma cancellazione | `conferma-cancellazione.html` |

### Area utente (4)
| Pagina | File HTML |
|---|---|
| Profilo | `profilo.html` |
| Scelta posto | `acquista.html` |
| Pagamento | `pagamento.html` |
| Esito acquisto | `esito-acquisto.html` |

### Admin (11 pagine HTML, 18 route)
| Pagina | File HTML | Accesso |
|---|---|---|
| Dashboard | `dashboard.html` | Admin, PowerUser |
| Gestione film | `films.html` | Admin, PowerUser |
| Gestione registi | `registi.html` | Admin, PowerUser |
| Gestione cinema | `cinemas.html` | Admin, PowerUser |
| Gestione show | `shows.html` | Admin, PowerUser, CinemaStaff |
| Gestione categorie | `categorie.html` | Admin, PowerUser |
| Gestione sale | `sale.html` | Admin, PowerUser |
| Ricarica credito | `ricarica-credito.html` | Admin, PowerUser, CinemaStaff |
| Validazione biglietti | `validazione-biglietti.html` | Admin, PowerUser, CinemaStaff |
| Gestione utenti | `utenti.html` | Admin, PowerUser |
| Revisione rimborsi | `refund-review.html` | Admin, PowerUser, CinemaStaff |
| Impostazioni | `settings.html` | Admin |

## File JavaScript

### Script globali (caricati in ogni pagina)

| File | Linee | Descrizione |
|---|---|---|
| `runtime-config.js` | 145 | Configurazione runtime dinamica: risolve `apiBaseUrl` e `mediaBaseUrl` in base alla `deploymentMode`. Supporta due modalità: `direct-backend` (URL assoluto) e `edge-rewrite` (URL relativo). Espone `window.CineBaseRuntime` con metodi `getApiBaseUrl()`, `buildApiUrl()`, `buildMediaUrl()`. |
| `routes.js` | 250 | Routing client-side: definisce nomi canonici per ogni rotta (`Routes.NAMES`), percorsi (`Routes.PATHS`), parametri URL, e funzioni per slug generation (`Regista`, `Cinema`, `Film`). |
| `auth.js` | 431 | Gestione autenticazione: login, registrazione, refresh token, logout. Access token in memoria (`Auth._accessToken`), refresh token in cookie HTTP-only. Device ID in localStorage. Espone `Auth` globale con tutti i metodi di autenticazione. Deduplica le richieste di refresh concorrenti. |
| `api.js` | 726 | Client API centralizzato: 80+ funzioni per endpoint API. Intercetta i 401 e tenta automaticamente il refresh token prima di ritentare la richiesta. Gestisce l'header `Authorization: Bearer`, deduplica refresh concorrenti, e include il controllo `RouteGuard` per le aree admin. |
| `route-guard.js` | 335 | Controllo accessi client-side: verifica permessi basati sul ruolo prima di renderizzare la pagina. Definisce la mappa `PAGE_PERMISSIONS` che associa ogni rotta ai ruoli necessari. Reindirizza a login con redirect se non autorizzato. |
| `navbar.js` | 293 | Barra di navigazione reattiva: link attivo, stato autenticazione, menu utente, toggle tema chiaro/scuro. Si aggiorna automaticamente all'evento `auth:changed`. |
| `theme.js` | — | Toggle tema chiaro/scuro con persistenza in localStorage |
| `utils.js` | — | Utility generali (formattazione date, valute, manipolazione DOM) |
| `seo.js` | — | Gestione meta tag SEO (title, description, canonical, OG) |
| `cookie-banner.js` | — | Banner consenso cookie GDPR |
| `disclaimer-banner.js` | — | Banner disclaimer per ambienti di sviluppo/preview |
| `date-rail.js` | — | Selettore date per la programmazione |
| `legal-config.js` | — | Versioni documenti legali dal backend |
| `template-loader.js` | — | Caricamento template HTML riutilizzabili |
| `geolocation-preferences.js` | — | Preferenze geolocalizzazione utente |
| `form-handlers.js` | — | Utility per form submission |

### Script per pagina (`js/pages/`)

Ogni pagina HTML carica un file JavaScript specifico in `js/pages/`. I principali:

| File | Pagina associata |
|---|---|
| `home.js` | `index.html` |
| `programmazione.js` | `programmazione.html` |
| `scheda-film.js` | `scheda-film.html` |
| `my-cinemas.js` | `my-cinemas.html` |
| `login.js` | `login.html` |
| `registrazione.js` | `registrazione.html` |
| `profilo.js` | `profilo.html` |
| `acquista.js` | `acquista.html` (scelta posto) |
| `pagamento.js` | `pagamento.html` |
| `esito-acquisto.js` | `esito-acquisto.html` |
| `dashboard.js` | `dashboard.html` (admin) |
| `films.js` | `films.html` (admin) |
| `shows.js` | `shows.html` (admin) |
| `validazione-biglietti.js` | `validazione-biglietti.html` (admin) |
| `utenti.js` | `utenti.html` (admin) |

## Configurazione runtime dinamica

Il frontend non ha configurazioni hardcoded per gli URL del backend. All'avvio, l'host ASP.NET Core modifica `runtime-config.js` iniettando i valori configurati via variabili d'ambiente (`API_BASE_URL`, `MEDIA_BASE_URL`, `DEPLOYMENT_MODE`). Questo permette allo stesso identico artefatto di funzionare:

- In **locale** con `http://localhost:5000/api`
- In **Docker Compose** con `http://localhost:5000/api`
- In **Azure ACA** con `https://api.cinebase.it/api`

## Ciclo di vita della pagina

1. Il browser carica l'HTML statico
2. `runtime-config.js` inizializza `CineBaseRuntime` con gli URL corretti
3. `auth.js` tenta il refresh automatico se l'utente ha una sessione salvata
4. `route-guard.js` verifica i permessi per la pagina corrente
5. Lo script specifico della pagina (`js/pages/*.js`) inizializza l'interfaccia e carica i dati dall'API
6. `navbar.js` aggiorna la barra di navigazione in base allo stato di autenticazione

## Deploy su piattaforme edge (Vercel/Cloudflare)

Grazie all'architettura API-first con `runtime-config.js` dinamico, le stesse pagine HTML/JS/CSS possono essere deployate su Vercel o Cloudflare Workers. In modalità `edge-rewrite`, un edge worker intercetta le richieste a `/api/*` e le inoltra al backend, permettendo al frontend di usare URL relativi (`/api/*`) senza CORS cross-origin.
