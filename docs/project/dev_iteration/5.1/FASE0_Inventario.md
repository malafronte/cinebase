# FASE 0 — Preflight, Baseline e Inventario Rotte

Data: 2026-05-14
Stato: **Completata**

---

## 0.1 Baseline Build e Test

| Comando | Esito |
| --- | --- |
| `dotnet build backend/FilmAPI/FilmAPI.csproj` | **OK** (0w/0e) |
| `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` | **OK** (0w/0e) |
| `dotnet build tests/backend/FilmAPI.Tests.csproj` | **OK** (0w/0e) |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **398/398 PASS, 0 FAIL, 0 SKIP** (33s) |
| `node --check` (api.js, auth.js, route-guard.js, template-loader.js, admin-shell.js, navbar.js) | **OK** |

**Baseline fissata: 398 test, build pulita, sintassi JS verificata.**

---

## 0.2 Inventario Pagine HTML (28 file)

### 0.2.1 Superfici pubbliche (13)

| # | File | Ruolo richiesto | JS pagina principale | Query params | Hash section | Contenuto |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | `index.html` | Nessuno (pubblica) | `home.js` | `?cinema=`, `?data=` | — | Mostly client-rendered (fetch film) |
| 2 | `programmazione.html` | Nessuno (pubblica) | `programmazione.js` | `?cinema=`, `?film=` | — | Client-rendered listing |
| 3 | `scheda-film.html` | Nessuno (pubblica) | `scheda-film.js` | `?id=`, `?cinema=` | — | Client-rendered detail |
| 4 | `my-cinemas.html` | Nessuno (pubblica) | `my-cinemas.js` | `?IdCinema=`, `?lat=`, `?lng=` | — | Client-rendered list/detail |
| 5 | `login.html` | Solo anonimo (anonymousOnly) | `login.js` | `?redirect=` | — | Form login + social buttons |
| 6 | `registrazione.html` | Solo anonimo (anonymousOnly) | `registrazione.js` | — | — | Form registrazione + social |
| 7 | `recupera-password.html` | Nessuno (pubblica) | `recupera-password.js` | — | — | Richiesta reset (anti-enumerazione) |
| 8 | `reimposta-password.html` | Nessuno (pubblica) | `reimposta-password.js` | `?token=` | — | Set nuova password via token |
| 9 | `social-login-complete.html` | Nessuno (pubblica) | `social-login-complete.js` | `?code=`, `?redirect=` | — | Exchange code → token |
| 10 | `conferma-cancellazione.html` | Nessuno (pubblica) | `conferma-cancellazione.js` | `?token=` | — | Conferma cancellazione account |
| 11 | `privacy.html` | Nessuno (pubblica) | — (solo `legal-config.js`) | — | `#geolocalizzazione` | Statico + placeholder centralizzati |
| 12 | `cookie.html` | Nessuno (pubblica) | — (solo `legal-config.js`) | — | — | Statico + placeholder centralizzati |
| 13 | `termini-condizioni.html` | Nessuno (pubblica) | — (solo `legal-config.js`) | — | — | Statico + placeholder centralizzati |

### 0.2.2 Superfici protette utente (4)

| # | File | Ruolo richiesto | JS pagina principale | Query params | Hash section | Contenuto |
| --- | --- | --- | --- | --- | --- | --- |
| 14 | `profilo.html` | User+ | `profilo.js` | — | `#tickets-section`, `#orders-section`, etc. | Dashboard con accordion, fetch dati |
| 15 | `acquista.html` | User+ | `acquista.js` | `?showId=` | — | Selezione posti (seat map) |
| 16 | `pagamento.html` | User+ | `pagamento.js` | `?orderId=` | — | Checkout pagamento |
| 17 | `esito-acquisto.html` | User+ | `esito-acquisto.js` | `?orderId=`, `?success=` | — | Risultato acquisto |

### 0.2.3 Superfici admin/backoffice (11)

| # | File | Ruolo richiesto | JS pagina principale | Query params | Hash section | Contenuto |
| --- | --- | --- | --- | --- | --- | --- |
| 18 | `dashboard.html` | CinemaStaff+ | — (solo `admin-shell.js`) | — | — | KPI dashboard, CTA links |
| 19 | `films.html` | PowerUser+ | `films.js` | — | — | CRUD film |
| 20 | `registi.html` | PowerUser+ | `registi.js` | — | — | CRUD registi |
| 21 | `cinemas.html` | Admin | `cinemas.js` | — | — | CRUD cinema |
| 22 | `shows.html` | CinemaStaff+ | `shows.js` | `?salaId=` | — | Gestione show, cancellazione |
| 23 | `categorie.html` | PowerUser+ | `categorie.js` | — | — | CRUD categorie |
| 24 | `sale.html` | PowerUser+ | `sale.js` | — | — | Gestione sale e posti |
| 25 | `ricarica-credito.html` | CinemaStaff+ | `ricarica-credito.js` | — | — | Ricarica credito utenti |
| 26 | `validazione-biglietti.html` | CinemaStaff+ | `validazione-biglietti.js` | `?codice=` | — | Validazione ticket |
| 27 | `utenti.html` | Admin | `utenti.js` | — | — | Gestione utenti, ruoli, GDPR |
| 28 | `refund-review.html` | PowerUser+ | `refund-review.js` | `?showCancellationId=` | — | Revisione rimborsi manuali |

### Note sui ruoli:
- **Nessuno (pubblica)**: `anonimo, user, cinemastaff, poweruser, admin` — `authRequired: false`
- **Solo anonimo**: `anonimo` — `authRequired: false, anonymousOnly: true`
- **User+**: `user, cinemastaff, poweruser, admin` — `authRequired: true`
- **CinemaStaff+**: `cinemastaff, poweruser, admin` — `authRequired: true`
- **PowerUser+**: `poweruser, admin` — `authRequired: true`
- **Admin**: `admin` — `authRequired: true`

---

## 0.3 Inventario API Backend

### 0.3.1 Route root di primo livello

| Group | Prefisso | Endpoint principali |
| --- | --- | --- |
| `/auth` | — | register, login, refresh, logout, me, forgot-password, reset-password, change-password, set-password/request, security/me, me/legal-acceptance, me/export, me/delete/request, me/delete/confirm |
| `/auth/external` | — | providers, google/start, google/callback, microsoft/start, microsoft/callback, exchange |
| `/films` | — | GET(all), GET/{id}, POST, PUT/{id}, DELETE/{id} |
| `/films/{id}/scheda` | — | GET (programmazione) |
| `/cinemas` | — | GET(all), GET/{id}, POST, PUT/{id}, DELETE/{id} |
| `/cinemas/{cinemaId}/sale` | — | GET(all), POST |
| `/sale` | — | GET/{salaId}, PUT/{salaId}, DELETE/{salaId}, GET/{salaId}/posti, PUT/{salaId}/posti |
| `/shows` | — | GET(all), GET/{id}, POST, PUT/{id}, DELETE/{id}, GET/{id}/cancellation-preview, POST/{id}/cancel |
| `/show-cancellations` | — | GET/{id}, POST/{id}/refunds/process, POST/{id}/refunds/retry, POST/{id}/emails/retry, GET/manual-reviews, POST/manual-reviews/{id}/resolve |
| `/categorie` | — | GET(all), GET/{id}, POST, PUT/{id}, DELETE/{id} |
| `/registi` | — | GET(all), GET/{id}, POST, PUT/{id}, DELETE/{id}, GET/{id}/films, POST/{id}/films |
| `/checkout` | — | shows/{showId}/seat-map, holds, holds/{holdToken}/refresh, orders, orders/{orderId}, orders/{orderId}/pdf, orders/{orderId}/pay, orders/{orderId}/cancel, orders/{orderId}/stripe-checkout-session, orders/{orderId}/checkout-status, orders/{orderId}/reconcile-checkout-session, tickets, tickets/{ticketId} |
| `/credito/me` | — | GET |
| `/admin/credito` | — | GET /users, GET /ricariche, POST /ricariche |
| `/admin/utenti` | — | GET, GET/roles, POST/inviti, POST/{id}/password-setup, PUT/{id}/ruolo, GET/{id}/security, GET/{id}/cinema-assignments, PUT/{id}/cinema-assignments, DELETE/{id}, POST/{id}/export, POST/{id}/disable, POST/{id}/enable |
| `/admin/tickets/validate` | — | GET/{code}, POST |
| `/staff/me/cinemas` | — | GET |
| `/profilo` | — | GET, PUT, GET/cinema-preferito, PUT/cinema-preferito, PUT/cinema-preferito/{cinemaId} |
| `/media` | — | POST/covers |
| `/payments/stripe/webhook` | — | POST |
| `/programmazione/films` | — | GET |
| `/programmazione/cinemas` | — | GET |
| `/my-cinemas` | — | GET |
| `/my-cinemas/{cinemaId}/schedule` | — | GET |
| `/config/frontend` | — | GET (anonimo) |
| `/swagger` | — | GET (dev only) |

**Totale**: ~90 route API in ~20 gruppi di prefisso.

---

## 0.4 Matrice Collisioni: Route canoniche proposte vs API esistenti

**Legenda**: 🔴 Collisione certa | 🟡 Rischio alto/ambiguità | 🟢 Nessuna collisione

### Pagine pubbliche

| Canonica proposta | API in conflitto | Severità | Note |
| --- | --- | --- | --- |
| `/` | — | 🟢 | `GET /` reindirizza a `/index.html` (frontend server) |
| `/programmazione` | `/programmazione/films`, `/programmazione/cinemas` | 🔴 | API occupa il prefisso `/programmazione/*` |
| `/film/{id-slug}` | `/films`, `/films/{id}`, `/films/{id}/scheda` | 🟡 | `/film/{id}` vs `/films/{id}` — risolvibile con ordine route o distinguendo `{id-slug}` da `{id:int}` |
| `/cinema` | `/cinemas` | 🟡 | `/cinema` vs `/cinemas` — prefissi diversi, semanticamente vicini |
| `/cinema/{id-slug}` | `/cinemas/{id}`, `/cinemas/{cinemaId}/sale` | 🟡 | `/cinema/{id-slug}` vs `/cinemas/{id:int}` — risolvibile con constraint |
| `/privacy` | — | 🟢 | Nessuna API su questo path |
| `/cookie` | — | 🟢 | Nessuna API su questo path |
| `/termini-e-condizioni` | — | 🟢 | Nessuna API su questo path |

### Auth e utility

| Canonica proposta | API in conflitto | Severità | Note |
| --- | --- | --- | --- |
| `/accedi` | — | 🟢 | |
| `/registrati` | — | 🟢 | |
| `/password/dimenticata` | — | 🟢 | |
| `/password/reimposta` | — | 🟢 | |
| `/accesso/social/callback` | — | 🟢 | |
| `/account/cancellazione/conferma` | — | 🟢 | |

### Area utente

| Canonica proposta | API in conflitto | Severità | Note |
| --- | --- | --- | --- |
| `/account` | — | 🟢 | `/profilo` è l'API; `/account` è libero |
| `/prenotazione/posti/{showId}` | — | 🟢 | |
| `/prenotazione/pagamento/{orderId}` | — | 🟢 | |
| `/prenotazione/esito/{orderId}` | — | 🟢 | |

### Area admin/backoffice

| Canonica proposta | API in conflitto | Severità | Note |
| --- | --- | --- | --- |
| `/admin` | `/admin/credito`, `/admin/utenti`, `/admin/tickets/validate` | 🔴🔴🔴 | **CRITICO**: API occupano `/admin/*`. Impossibile usare `/admin/*` per UI senza `/api` namespace. |
| `/admin/films` | — (ma vedi sopra) | 🔴 | `/admin/*` già occupato dalle API |
| `/admin/registi` | — | 🔴 | idem |
| `/admin/cinema` | — | 🔴 | idem |
| `/admin/shows` | — | 🔴 | idem |
| `/admin/categorie` | — | 🔴 | idem |
| `/admin/sale` | — | 🔴 | idem |
| `/admin/credito/ricariche` | `/admin/credito/*` (API) | 🔴🔴🔴 | Collisione diretta: stessa path per API e UI |
| `/admin/biglietti/validazione` | `/admin/tickets/validate` | 🔴 | Stesso prefisso `/admin/` |
| `/admin/utenti` | `/admin/utenti` (API) | 🔴🔴🔴 | **Collisione diretta**: stesso path esatto! |
| `/admin/rimborsi/revisioni` | — (ma vedi sopra) | 🔴 | `/admin/*` già occupato |

### Conclusione collisioni

**Senza `/api` namespace, la mappa URL proposta è IMPRATICABILE.** Tre ragioni strutturali:

1. **`/admin/*` è già territorio API** — 3 gruppi di endpoint mappati: `/admin/credito`, `/admin/utenti`, `/admin/tickets/validate`. Qualsiasi pagina UI sotto `/admin/*` entrerebbe in collisione diretta.
2. **`/programmazione` collide con le API** — `/programmazione/films` e `/programmazione/cinemas` sono servite dal backend.
3. **Ambiguità semantiche** — `/film/{slug}` vs `/films` e `/cinema/{slug}` vs `/cinemas/{id}` sono distinguibili tecnicamente con constraint, ma creano superficie fragile.

**La strategia `/api` namespace è architetturalmente obbligatoria, non opzionale.**

---

## 0.5 Riferimenti a `.html` nella codebase

### 0.5.1 Route guard (`route-guard.js`) — 27 route definite con `.html`

```js
'/index.html', '/programmazione.html', '/scheda-film.html', '/my-cinemas.html',
'/login.html', '/registrazione.html', '/dashboard.html', '/films.html',
'/registi.html', '/cinemas.html', '/shows.html', '/categorie.html', '/sale.html',
'/ricarica-credito.html', '/validazione-biglietti.html', '/utenti.html',
'/refund-review.html', '/profilo.html', '/acquista.html', '/pagamento.html',
'/esito-acquisto.html', '/recupera-password.html', '/reimposta-password.html',
'/social-login-complete.html', '/conferma-cancellazione.html', '/privacy.html',
'/cookie.html', '/termini-condizioni.html'
```

### 0.5.2 Template loader (`template-loader.js`) — 27 path `.html`

Set `landingPaths` (17) e `adminShellPaths` (10) — tutti con `.html`.

### 0.5.3 Admin shell (`admin-shell.js`) — 11 route `.html`

Percorsi admin definiti con `.html` in `ADMIN_PATHS` e `PAGE_TITLES`.

### 0.5.4 API enforce (`api.js`) — 9 percorsi `.html`

```js
'/dashboard.html', '/films.html', '/registi.html', '/cinemas.html',
'/shows.html', '/categorie.html', '/sale.html', '/ricarica-credito.html',
'/validazione-biglietti.html', '/utenti.html'
```

### 0.5.5 Navbar (`navbar.js`) — active state con `.html`

```js
href === currentPath || (currentPath === '/' && href === '/index.html')
```

### 0.5.6 Componenti HTML — link hardcoded `.html`

**navbar-landing.html** — 12 link `.html`:
`/index.html` (×2), `/programmazione.html` (×2), `/dashboard.html` (×2), `/login.html` (×2), `/registrazione.html` (×2), `/profilo.html` (×3)

**footer-landing.html** — 14 link `.html`:
`/index.html` (×2), `/programmazione.html`, `/login.html`, `/registrazione.html`, `/profilo.html` (×2), `/films.html`, `/cinemas.html`, `/dashboard.html`, `/termini-condizioni.html`, `/privacy.html`, `/cookie.html`

### 0.5.7 Page JS — redirect/link `.html`

| File | Riferimenti `.html` |
| --- | --- |
| `home.js` | `/programmazione.html` (×3) |
| `programmazione.js` | `/scheda-film.html?id=...` |
| `scheda-film.js` | `/acquista.html?showId=...`, `/login.html?redirect=...` |
| `my-cinemas.js` | `/my-cinemas.html` (×2), `/acquista.html` (×2), `/login.html` |
| `profilo.js` | `/login.html?redirect=...`, `/my-cinemas.html` (×2), `/esito-acquisto.html` |
| `acquista.js` | `/login.html?redirect=...`, `/pagamento.html?orderId=...` |
| `pagamento.js` | `/login.html?redirect=...`, `/esito-acquisto.html` (×3), `/acquista.html` |
| `esito-acquisto.js` | `/login.html?redirect=...` |
| `login.js` | `/index.html` (×2) |
| `registrazione.js` | `/index.html` (×3) |
| `social-login-complete.js` | `/index.html` |
| `shows.js` | `/refund-review.html` (×2) |
| `auth.js` | `/dashboard.html`, `/index.html`, `/login.html` |
| `admin-shell.js` | `/index.html` (×2), `/dashboard.html` (×1 diretto + 1 sidebar), 10 link sidebar `.html` |
| `cookie-banner.js` | `/cookie.html`, `/privacy.html` |

### 0.5.8 Pagine legali — link `.html` interni

`privacy.html`: `/cookie.html`, `/termini-condizioni.html`, `/index.html`
`cookie.html`: `/privacy.html` (×2), `/termini-condizioni.html` (×2), `/index.html`
`termini-condizioni.html`: `/privacy.html` (×2), `/cookie.html` (×2), `/index.html`

### 0.5.9 Altre pagine con link `.html`

`registrazione.html`: `/index.html` (×2), `/privacy.html`, `/termini-condizioni.html`, `/login.html`
`login.html`: `/index.html` (×2), `/recupera-password.html`, `/registrazione.html`, `/privacy.html`, `/cookie.html`, `/termini-condizioni.html`
`social-login-complete.html`: `/index.html`, `/privacy.html`, `/termini-condizioni.html`, `/login.html`
`recupera-password.html`: `/index.html`, `/login.html`
`reimposta-password.html`: `/index.html`, `/login.html`, `/recupera-password.html`
`conferma-cancellazione.html`: `/index.html`
`dashboard.html`: `/shows.html`, `/sale.html`, `/ricarica-credito.html`, `/validazione-biglietti.html`
`esito-acquisto.html`: `/programmazione.html` (×2), `/profilo.html`
`pagamento.html`: `/programmazione.html`, `/termini-condizioni.html`, `/privacy.html`
`profilo.html`: `/my-cinemas.html`

**Totale riferimenti `.html`: ~130 in 34 file.**

---

## 0.6 Redirect e `window.location.*` (46 occorrenze in 19 file JS)

### Redirect critici per area

| File | Riga | Redirect | Trigger |
| --- | --- | --- | --- |
| `route-guard.js:275` | `replace` | `/login.html?redirect=...` | Non autenticato → login |
| `route-guard.js:281` | `replace` | `/index.html?forbidden=true` | Ruolo non autorizzato |
| `route-guard.js:267` | `replace` | `getDefaultLandingPath(role)` | Anonimo su pagina anonymous-only |
| `route-guard.js:264` | `replace` | `redirect` (sanitizzato) | Redirect da query string |
| `auth.js:239` | `href` | `Auth.startExternalLogin()` URL | Avvio social login |
| `auth.js:247` | `href` | `safePath` | Post-login redirect |
| `auth.js:249` | `href` | `getDefaultLandingPath()` | Post-login default |
| `auth.js:256` | `href` | `/auth/external/.../start?redirect=...` | Chiamata social |
| `api.js:80` | `href` | `/index.html?forbidden=true` | Accesso API non autorizzato |
| `api.js:191` | `href` | redirect a login | Refresh token fallito |
| `admin-shell.js:145,149` | `href` | `/index.html` | Logout |
| `acquista.js:19` | `replace` | `/login.html?redirect=...` | Non autenticato |
| `acquista.js:589` | `href` | `/pagamento.html?orderId=...` | Checkout → pagamento |
| `pagamento.js:8` | `replace` | `/login.html?redirect=...` | Non autenticato |
| `pagamento.js:24` | `href` | `/esito-acquisto.html?orderId=...` | Pagamento completato |
| `pagamento.js:224` | `href` | `/acquista.html?showId=...` | Riprova selezione posti |
| `pagamento.js:255,259` | `href` | `/esito-acquisto.html?orderId=...&success=...` | Risultato Stripe |
| `pagamento.js:273,289` | `href` | `stripeCheckoutUrl` (esterno) | Redirect Stripe |
| `esito-acquisto.js:8` | `replace` | `/login.html?redirect=...` | Non autenticato |
| `profilo.js:22` | `replace` | `/login.html?redirect=...` | Non autenticato |
| `login.js:35,110` | `href` | `safePath \|\| getDefaultLandingPath()` | Post-login |
| `registrazione.js:27,247` | `href` | `/index.html` | Registrazione completata / già loggato |
| `social-login-complete.js:53` | `href` | `safeRedirect` | Completamento social |
| `my-cinemas.js:126` | `href` | `/my-cinemas.html` | Ritorno a lista |
| `my-cinemas.js:130` | `href` | `/my-cinemas.html?IdCinema=...` | Dettaglio cinema |
| `my-cinemas.js:250` | `href` | `/login.html?redirect=...` | Login redirect |
| `my-cinemas.js:487,490` | `href` | `/acquista.html?showId=...` | Acquista biglietti |
| `scheda-film.js:418,421` | `href` | `/acquista.html?showId=...` | Acquista biglietti |
| `scheda-film.js:418,421` | `href` | `/login.html?redirect=...` | Login redirect |
| `programmazione.js:579` | `href` | `/scheda-film.html?id=...` | Naviga a dettaglio |
| `home.js:240` | `href` | `/programmazione.html` | CTA programmazione |
| `shows.js:720` | `href` | `/refund-review.html?showCancellationId=...` | Vai a revisione rimborsi |
| `navbar-landing.html:211,213` | `href` | `/index.html` | Logout mobile |

---

## 0.7 Query String e Deep Link Attuali

| Parametro | Usato da | Formato |
| --- | --- | --- |
| `?id=` | `scheda-film.html` | `int` (film ID) |
| `?cinema=` | `scheda-film.html`, `programmazione.html`, `index.html` | `int` (cinema ID) |
| `?IdCinema=` | `my-cinemas.html` | `int` (cinema ID) |
| `?showId=` | `acquista.html` | `int` (show ID) |
| `?orderId=` | `pagamento.html`, `esito-acquisto.html` | string (order code) |
| `?success=` | `esito-acquisto.html` | `true/false` |
| `?token=` | `reimposta-password.html`, `conferma-cancellazione.html` | string (token one-time) |
| `?code=` | `social-login-complete.html` | string (exchange code) |
| `?redirect=` | `login.html`, `social-login-complete.html` | string (path relativo) |
| `?showCancellationId=` | `refund-review.html` | `int` |
| `?codice=` | `validazione-biglietti.html` | string (ticket code) |
| `?forbidden=true` | `index.html` | flag (accesso negato) |
| `?data=` | `index.html` | data ISO? |
| `?film=` | `programmazione.html` | `int` (film ID) |
| `?lat=`, `?lng=` | `my-cinemas.html` | `float` (coordinate) |
| `?salaId=` | `shows.html` | `int` |

### Hash section usate

| Hash | Usato da | Scopo |
| --- | --- | --- |
| `#tickets-section` | `profilo.html`, navbar link | Apre sezione biglietti |
| `#orders-section` | `profilo.html` | Apre sezione ordini |
| `#geolocalizzazione` | `privacy.html`, `programmazione.js`, `scheda-film.js`, `my-cinemas.js` | Link a sezione privacy |

---

## 0.8 Inventario Asset Statici e Percorsi Tecnici

| Path | Tipo | Note |
| --- | --- | --- |
| `/css/*` | Asset | styles.css, theme files |
| `/js/*` | Asset | Tutti i JS helper e page script |
| `/components/*` | Asset | navbar, footer, HTML partial |
| `/img/*` | Asset | Immagini |
| `/swagger/*` | Dev tool | Solo in development |
| `/config/frontend` | API (anonima) | Stripe key + versioni legali |
| `/payments/stripe/webhook` | Webhook | Stripe callback (deve restare invariato) |

---

## 0.9 File Helper Condivisi (js/)

| File | Funzione | Caricato da |
| --- | --- | --- |
| `tailwind-config.js` | CDN Tailwind config | Tutte le pagine |
| `theme.js` | Tema chiaro/scuro | Tutte le pagine |
| `route-guard.js` | Guard route frontend, PAGE_PERMISSIONS | Tutte le pagine |
| `api.js` | Fetch API, auto-refresh, enforce area admin | Tutte le pagine (tranne conferma-cancellazione) |
| `auth.js` | Login, refresh, social, redirect | Tutte le pagine |
| `template-loader.js` | Carica navbar/footer in base al path | Tutte le pagine |
| `navbar.js` | Active state, mobile menu | Tutte le pagine |
| `utils.js` | Toast, escape HTML, utility | Tutte le pagine pubbliche+admin (non pagine auth semplici) |
| `admin-shell.js` | Sidebar admin, active link, logout, badge ruolo | Solo pagine admin |
| `form-handlers.js` | Form validazione | Solo pagine admin CRUD |
| `date-rail.js` | Date picker/selettore | `scheda-film.html`, `my-cinemas.html` |
| `geolocation-preferences.js` | Geolocalizzazione opt-in 7gg | `programmazione.html`, `scheda-film.html`, `my-cinemas.html` |
| `legal-config.js` | Placeholder GDPR centralizzati | `privacy.html`, `cookie.html`, `termini-condizioni.html` |
| `cookie-banner.js` | Banner cookie leggero | Caricato da `template-loader.js` su tutte le pagine |

---

## 0.10 Dipendenze da `localhost:5000` / host hardcoded

Da verificare con grep: `rg -n "localhost:5000|localhost:5001" frontend/CineBase.Web/wwwroot`
(Da eseguire come smoke separato nella FASE 9, ma l'architettura attuale usa `/api` come path relativo in `api.js` con `API_BASE_URL` configurabile.)

---

## 0.11 Exit Criteria — Verifica

| Criterio | Stato |
| --- | --- |
| Baseline build backend OK | ✅ 0w/0e |
| Baseline build frontend OK | ✅ 0w/0e |
| Baseline build test OK | ✅ 0w/0e |
| Test suite 100% pass | ✅ 398/398 PASS |
| `node --check` file critici | ✅ OK |
| Inventario completo 28 pagine | ✅ |
| Inventario completo ~90 route API | ✅ |
| Matrice collisioni compilata | ✅ (3 coll. CRITICHE: `/admin/*`, `/programmazione`, `/film` vs `/films`) |
| Riferimenti `.html` censiti | ✅ ~130 ref in 34 file |
| `window.location` redirect censiti | ✅ 46 ref in 19 file |
| Query string e hash mappate | ✅ 16 query params, 3 hash section |

**FASE 0 completata con successo. La baseline è fissata.**
