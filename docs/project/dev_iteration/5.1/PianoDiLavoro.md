# Piano di Lavoro - Iterazione 5.1

Autore: OpenCode

Documento operativo per trasformare CineBase da MPA statica con file `.html` esposti e contenuto pubblico prevalentemente client-rendered a MPA SEO-friendly con URL pulite, separazione robusta tra pagine e API, compatibilità con hosting tramite ASP.NET Core e predisposizione per un futuro deploy frontend statico su piattaforme edge come Cloudflare Pages o Vercel.

Branch target suggerito: `dev_iteration_5_1`

## Approfondimenti

- [Q&A - Program.cs, compat layer, proxy e deploy edge](Q_A_Program_CompatLayer_Proxy_Edge.md) - approfondimento su refactor di `Program.cs`, stato del compat layer legacy, proxy `/api` e `/media`, deploy Cloudflare/Vercel e gap residui per un cutover edge SEO-safe.

---

## Stato Avanzamento Fasi

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Preflight, baseline e inventario rotte | **Completata** | 2026-05-14 | 398/398 PASS; 28 pagine, ~90 route API, ~130 ref `.html`, 46 redirect, matrice collisioni → `/api` obbligatorio; vedi `FASE0_Inventario.md` |
| FASE 1 - Decisione canonica URL strategy e manifest centralizzato | **Completata** | 2026-05-14 | `routes.js`: 31 route, mapping legacy↔canonico, helper `getPath`/`getCanonical`/`resolveName`/`isValidInternalPath`; `route-guard.js`, `auth.js`, `admin-shell.js`, `navbar.js` adottano Routes con fallback; 27 HTML aggiornati; 398/398 PASS |
| FASE 2 - Namespace API `/api` e compat layer transitorio | **Completata** | 2026-05-14 | 16 endpoint rifattorizzati a `IEndpointRouteBuilder`; `app.MapGroup("/api")` in `Program.cs`; legacy root alias preservati; Stripe webhook e OIDC callback immutati; frontend `api.js`/`auth.js`/page JS con `/api` prefix e 0 hardcoded `localhost:5000`; 398/398 PASS |
| FASE 3 - Clean routes frontend su ASP.NET Core con redirect legacy `.html` | **Completata** | 2026-05-14 | `CineBase.Web` serve le URL canoniche pulite; redirect 301 legacy `.html` con query preservate; `/api/*` e asset esclusi dal routing pagina; route guard/template loader compatibili con path canonici; 398/398 PASS |
| FASE 4 - Migrazione helper shared, navigazione e flussi auth/checkout | **Completata** | 2026-05-14 | Link, CTA, redirect auth/checkout/admin e navigazione pubblica migrati alle route canoniche; `.html` residuo solo in compat layer e component loader |
| FASE 4.1 - Audit frontend post-migrazione, cleanup legacy e consolidamento routing | **Completata** | 2026-05-15 | Audit consolidato nella fonte unica; rimossi residui frontend verificati, corretto il loader admin, refactor minimo di `Program.cs`; 398/398 PASS |
| FASE 5 - Hardening SEO tecnico di base | **Completata** | 2026-05-15 | Metadata minimi allineati sulle route canoniche, `seo.js` per detail dinamici, `robots.txt`, `sitemap.xml`, `Link rel=canonical` e `X-Robots-Tag` sulle superfici `noindex` |
| FASE 6 - SEO reale per superfici pubbliche ad alto valore | **Completata** | 2026-05-16 | Home/programmazione con HTML iniziale più utile; detail film/cinema con metadata e structured data server-assisted; base chiara per prerender futuro |
| FASE 7 - Predisposizione deploy dual-mode: ASP.NET Core hosted + edge export | **Completata** | 2026-05-16 | `runtime-config.js`, proxy `/media`, CORS backend allineato al dominio frontend e artefatti edge (`_redirects`, `vercel.json`, manifest, `README.md`); 398/398 PASS |
| FASE 8 - Strategia alternativa conservativa e fallback plan | **Non necessaria** | 2026-05-16 | Piano B già documentato, ma non attivato: `/api` è stato introdotto con successo in FASE 2 |
| FASE 9 - Test automatici, smoke routing e verifiche manuali | **Completata** | 2026-05-16 | Build backend/frontend/test OK; 427/427 PASS; smoke hosted e browser Edge headless su route critiche; gap dual-mode classificati: query -> path `accettato`, SEO detail hosted-only `follow-up`, `robots`/`sitemap` hosted-only `pre-cutover edge` |
| FASE 10 - Documentazione finale, cutover e rollback | **Completata** | 2026-05-16 | Changelog, status e note deploy allineati; cutover hosted approvato; piano di rollback e phase-out compat layer formalizzati |

---

## 1) Obiettivo Iterazione

L'Iterazione 5.1 deve rendere CineBase una MPA con caratteristiche adatte a un'evoluzione produttiva e SEO-friendly senza introdurre una riscrittura completa del frontend.

Obiettivi concreti:

- esporre URL pulite e stabili per le pagine frontend;
- separare in modo robusto lo spazio URL delle pagine dallo spazio URL delle API;
- evitare conflitti futuri tra route frontend e route backend;
- mantenere inizialmente il frontend servito da ASP.NET Core, ma senza creare dipendenze architetturali rigide da questo hosting;
- predisporre il frontend a essere esportato o servito anche da piattaforme edge/static hosting;
- migliorare in modo sostanziale la SEO tecnica del sito e preparare la base per SEO contenutistica reale sulle superfici pubbliche.

## 1.1 Risultato finale atteso

Al termine dell'iterazione, il sistema dovrà avere:

- API canoniche sotto prefisso `/api`;
- pagine frontend con URL canoniche senza `.html`;
- redirect legacy dalle URL `.html` alle URL pulite;
- route manifest centralizzato lato frontend;
- flussi auth, checkout, profilo e admin allineati alle nuove route;
- metadata SEO minimi coerenti sulle pagine indicizzabili;
- distinzione chiara tra pagine `indexable` e pagine `noindex`;
- runtime config compatibile sia con frontend hosted da ASP.NET Core sia con frontend statico dietro reverse proxy o edge;
- suite di test e smoke in grado di dimostrare che la trasformazione non rompe comportamento esistente.

## 1.2 Non obiettivo dell'iterazione

Questa iterazione non deve:

- riscrivere il frontend in un framework SPA/SSR diverso;
- introdurre una dipendenza obbligatoria da Razor Pages, MVC o Next/Nuxt;
- cambiare in modo arbitrario la UX applicativa già stabilizzata nell'Iterazione 5;
- spostare subito il deploy frontend su Cloudflare o Vercel;
- eliminare in un solo passo tutta la compatibilità legacy senza finestra di migrazione.

## 1.3 Principio guida

La migrazione deve essere incrementale, verificabile e reversibile. Ogni fase deve lasciare il sistema in uno stato consistente anche se l'iterazione venisse interrotta prima della successiva.

---

## 2) Stato reale di partenza

## 2.1 Architettura repository

```text
repo-root/
|- backend/FilmAPI/               (Minimal API .NET)
|- frontend/CineBase.Web/         (frontend statico servito da ASP.NET Core)
|- tests/backend/                 (xUnit + integration)
|- docs/
```

## 2.2 Frontend attuale

Il frontend attuale è servito da `frontend/CineBase.Web/Program.cs` con configurazione minima:

- `UseStaticFiles()`
- `UseDefaultFiles()`
- redirect esplicito da `/` a `/index.html`

Questo implica che:

- le pagine reali sono oggi file `.html` fisici in `wwwroot`;
- non esiste un layer canonico di clean routing lato frontend;
- il web server non conosce ancora il concetto di route pagina indipendente dal file fisico.

## 2.3 Pagine attuali

### Superfici pubbliche

- `index.html`
- `programmazione.html`
- `scheda-film.html`
- `my-cinemas.html`
- `login.html`
- `registrazione.html`
- `recupera-password.html`
- `reimposta-password.html`
- `social-login-complete.html`
- `conferma-cancellazione.html`
- `privacy.html`
- `cookie.html`
- `termini-condizioni.html`

### Superfici protette utente

- `profilo.html`
- `acquista.html`
- `pagamento.html`
- `esito-acquisto.html`

### Superfici admin/backoffice

- `dashboard.html`
- `films.html`
- `registi.html`
- `cinemas.html`
- `shows.html`
- `categorie.html`
- `sale.html`
- `ricarica-credito.html`
- `validazione-biglietti.html`
- `utenti.html`
- `refund-review.html`

## 2.4 Dipendenze attuali da pathname `.html`

I seguenti file rappresentano superfici ad alto rischio nella migrazione:

- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`
- `frontend/CineBase.Web/wwwroot/js/navbar.js`
- `frontend/CineBase.Web/wwwroot/js/legal-config.js`
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`
- `frontend/CineBase.Web/wwwroot/components/footer-landing.html`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`

## 2.5 Query string attualmente usate

Flussi oggi vincolati a query params:

- `scheda-film.html?id=...&cinema=...`
- `my-cinemas.html?IdCinema=...`
- `acquista.html?showId=...`
- `pagamento.html?orderId=...`
- `esito-acquisto.html?orderId=...&success=...`
- `refund-review.html?showCancellationId=...`
- `login.html?redirect=...`
- `social-login-complete.html?code=...&redirect=...`
- `reimposta-password.html?token=...`
- `conferma-cancellazione.html?token=...`

## 2.6 Stato SEO attuale

Situazione attuale:

- i `<title>` esistono, ma spesso sono statici e generici;
- non ci sono `meta description` coerenti sulle superfici pubbliche principali;
- non sono presenti `canonical` e metadata social in modo sistematico;
- non sono presenti JSON-LD e structured data dove avrebbero senso;
- alcune pagine pubbliche servono quasi solo shell HTML e poi fetch client-side;
- il linking interno di navbar e footer è parzialmente caricato via JS;
- non esiste distinzione chiara `index` vs `noindex`.

Quindi il sito attuale ha una SEO tecnica insufficiente per essere definito davvero SEO-friendly.

## 2.7 Backend API attuale e collisioni

Le API oggi occupano molte root di primo livello, tra cui:

- `/films`
- `/cinemas`
- `/shows`
- `/auth`
- `/checkout`
- `/profilo`
- `/credito`
- `/categorie`
- `/registi`
- `/sale`
- `/admin/utenti`
- `/admin/credito`
- `/admin/tickets/validate`
- `/my-cinemas`
- `/programmazione/films`
- `/programmazione/cinemas`

Conclusione architetturale: con API in root non è possibile avere una strategia di clean URLs robuste e future-proof senza introdurre collisioni, ambiguità o regole di rewrite fragili.

---

## 3) Decisione architetturale canonica

## 3.1 Strategia raccomandata

La strategia canonica raccomandata per questo repo è:

- pagine frontend in root;
- API canoniche sotto prefisso `/api`;
- compatibilità transitoria per le vecchie API root durante la migrazione;
- frontend ancora servito da ASP.NET Core nella prima fase;
- frontend costruito in modo da poter essere servito anche da un hosting statico/edge.

## 3.2 Motivazione

Questa strategia è preferibile perché:

- elimina i conflitti strutturali tra route pagina e route API;
- permette URL SEO-friendly naturali per il sito pubblico;
- rende naturale l'uso di `/admin/*` per la UI backoffice solo dopo aver liberato quello spazio dalle API;
- semplifica reverse proxy, CDN, rewrites edge e caching;
- prepara il frontend a essere estratto dal server .NET senza riscrivere il routing una seconda volta.

## 3.3 Principio di compatibilità

Durante la migrazione l'implementazione dovrà distinguere:

- **Route canoniche**: nuove route ufficiali da usare internamente e pubblicamente;
- **Route legacy**: vecchie `.html` e vecchie API root mantenute solo per transizione controllata;
- **Route tecniche**: asset statici, callback esterne, webhook e configurazione runtime.

## 3.4 Strategia alternativa conservativa

Se per ragioni tecniche o di timing non fosse possibile introdurre `/api` subito, il piano B più sicuro è:

- lasciare temporaneamente le API in root;
- spostare le pagine pubbliche sotto `/app/*`;
- spostare la UI backoffice sotto `/backoffice/*` e non sotto `/admin/*`;
- mantenere `.html` nascosto dietro rewrite lato frontend server.

Questa alternativa è funzionale, ma non è la soluzione preferita perché:

- produce URL meno eleganti;
- complica il posizionamento SEO del sito pubblico;
- non risolve davvero il problema alla radice;
- renderebbe necessaria una seconda migrazione URL futura.

Per questo documento, il piano operativo dettagliato è costruito sulla strategia primaria con `/api`.

---

## 4) Mappa URL canonica proposta

## 4.1 Pagine pubbliche

| Legacy | Canonica proposta | Note |
| --- | --- | --- |
| `/index.html` | `/` | Home pubblica |
| `/programmazione.html` | `/programmazione` | Listing pubblico programmazione |
| `/scheda-film.html?id={id}` | `/film/{id-slug}` | Scelta consigliata: ID + slug per migrazione graduale |
| `/my-cinemas.html` | `/cinema` | Elenco cinema |
| `/my-cinemas.html?IdCinema={id}` | `/cinema/{id-slug}` | Dettaglio cinema |
| `/privacy.html` | `/privacy` | Pagina legale indicizzabile |
| `/cookie.html` | `/cookie` | Pagina legale indicizzabile |
| `/termini-condizioni.html` | `/termini-e-condizioni` | Pagina legale indicizzabile |

## 4.2 Auth e utility pubbliche

| Legacy | Canonica proposta | Indicizzazione |
| --- | --- | --- |
| `/login.html` | `/accedi` | `noindex` |
| `/registrazione.html` | `/registrati` | `noindex` |
| `/recupera-password.html` | `/password/dimenticata` | `noindex` |
| `/reimposta-password.html?token=...` | `/password/reimposta?token=...` | `noindex` |
| `/social-login-complete.html?...` | `/accesso/social/callback?...` | `noindex` |
| `/conferma-cancellazione.html?token=...` | `/account/cancellazione/conferma?token=...` | `noindex` |

## 4.3 Area utente autenticata

| Legacy | Canonica proposta | Note |
| --- | --- | --- |
| `/profilo.html` | `/account` | Sezioni interne su hash |
| `/acquista.html?showId=...` | `/prenotazione/posti/{showId}` | Flow protetto |
| `/pagamento.html?orderId=...` | `/prenotazione/pagamento/{orderId}` | Flow protetto |
| `/esito-acquisto.html?orderId=...` | `/prenotazione/esito/{orderId}` | Flow protetto |

## 4.4 Area admin/backoffice

| Legacy | Canonica proposta | Note |
| --- | --- | --- |
| `/dashboard.html` | `/admin` | Dashboard backoffice |
| `/films.html` | `/admin/films` | CRUD film |
| `/registi.html` | `/admin/registi` | CRUD registi |
| `/cinemas.html` | `/admin/cinema` | CRUD cinema |
| `/shows.html` | `/admin/shows` | Gestione show |
| `/categorie.html` | `/admin/categorie` | CRUD categorie |
| `/sale.html` | `/admin/sale` | Gestione sale |
| `/ricarica-credito.html` | `/admin/credito/ricariche` | Credito operativo |
| `/validazione-biglietti.html` | `/admin/biglietti/validazione` | Validazione ticket |
| `/utenti.html` | `/admin/utenti` | Gestione utenti |
| `/refund-review.html?showCancellationId=...` | `/admin/rimborsi/revisioni?showCancellationId=...` | Revisione rimborsi |

## 4.5 API canoniche

Tutte le API backend devono migrare a `/api/*`.

Esempi:

- `/films` -> `/api/films`
- `/cinemas` -> `/api/cinemas`
- `/shows` -> `/api/shows`
- `/auth/login` -> `/api/auth/login`
- `/checkout/orders` -> `/api/checkout/orders`
- `/profilo` -> `/api/profilo`
- `/admin/utenti` -> `/api/admin/utenti`

---

## 5) Scope dell'iterazione

## 5.1 In scope

- introduzione di `/api/*` come namespace canonico delle API;
- introduzione di URL pulite per le pagine frontend;
- redirect legacy dalle vecchie `.html`;
- centralizzazione route manifest lato frontend;
- revisione di route guard, auth redirect, admin shell, navbar, footer e page scripts;
- audit frontend post-migrazione con classificazione `attivo` / `compat layer temporaneo` / `probabilmente morto` / `morto verificato`;
- consolidamento del routing frontend/server e di `frontend/CineBase.Web/Program.cs` dopo audit;
- hardening SEO tecnico di base;
- predisposizione a deploy dual-mode;
- documentazione di strategia alternativa conservativa e strategia edge;
- test automatici e smoke completi sulle superfici toccate.

## 5.2 Out of scope

- rewrite completa del frontend in framework differente;
- introduzione obbligatoria di Playwright, Vitest o toolchain frontend complessa se non strettamente necessaria;
- rimozione immediata del contenuto dinamico client-side da tutte le pagine pubbliche;
- migrazione immediata del deploy verso edge hosting.

---

## 6) Nomenclatura canonica

| Concetto | Nome consigliato |
| --- | --- |
| Namespace API | `/api/*` |
| Manifest route frontend | `routes.js` o equivalente |
| Config runtime frontend | `runtime-config.js` o equivalente |
| URL profilo utente | `/account` |
| URL login | `/accedi` |
| URL registrazione | `/registrati` |
| Area admin UI | `/admin/*` |
| Compat layer API legacy | `legacy api alias` |
| Compat layer pagine legacy | `legacy page redirect` |
| Pagine indicizzabili | `public indexable pages` |
| Pagine non indicizzabili | `utility/admin noindex pages` |

---

## 7) Tabella aggiuntiva: file -> modifiche previste -> rischio -> test associati

| File / Pattern | Modifiche previste | Rischio | Test associati |
| --- | --- | --- | --- |
| `backend/FilmAPI/Program.cs` | Introdurre namespace canonico `/api`, ordinare correttamente middleware e mapping, esporre eventuale config runtime, preservare callback e webhook, aggiungere o orchestrare compat layer transitorio | Alto | `dotnet build`, suite integration completa, smoke HTTP `/api/*`, verifica callback social e webhook Stripe |
| `backend/FilmAPI/Endpoints/*.cs` | Rifattorizzare i metodi di mapping per supportare route grouping e/o prefisso `/api`; evitare duplicazioni incoerenti tra canonical e legacy alias | Alto | `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`, test mirati per auth, checkout, admin, shows |
| `frontend/CineBase.Web/Program.cs` | Sostituire redirect `/ -> /index.html` con serving canonico della home, aggiungere clean routes pagina, redirect legacy `.html`, esclusione asset e `/api/*` | Alto | smoke HTTP su `/`, `/programmazione`, `/accedi`, `/admin`, redirect 301/308 legacy, verifica asset statici |
| `frontend/CineBase.Web/wwwroot/js/routes.js` (nuovo) | Creare sorgente unica per route canoniche, helper di generazione URL, parser parametri, mapping legacy -> canonico | Alto | `node --check`, grep di adozione, smoke manuale deep link e redirect |
| `frontend/CineBase.Web/wwwroot/js/runtime-config.js` (nuovo o equivalente) | Incapsulare `API_BASE_URL` e config runtime in modo compatibile con hosting ASP.NET Core ed edge/static | Alto | `node --check`, smoke fetch `/api/*`, test manuale con host separato e host unico |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Rimuovere host hardcoded, usare runtime config, aggiornare detection aree admin, redirect forbidden e dipendenze pathname | Alto | `node --check`, grep `API_BASE_URL`, smoke auth/admin/checkout, test login redirect |
| `frontend/CineBase.Web/wwwroot/js/auth.js` | Allineare login, logout, social start/callback e redirect post-login alle nuove route canoniche | Alto | `node --check`, smoke login locale, social login, redirect con `?redirect=` interno sicuro |
| `frontend/CineBase.Web/wwwroot/js/route-guard.js` | Sostituire la mappa `.html` con route canoniche, normalizzare path, preservare sicurezza redirect, allineare default landing | Alto | `node --check`, smoke anonimo -> login, profilo protetto, admin guard, redirect forbidden |
| `frontend/CineBase.Web/wwwroot/js/template-loader.js` | Aggiornare il riconoscimento pagine landing/admin alle route canoniche, ridurre dipendenze da `.html`, verificare path componenti | Medio | `node --check`, smoke navbar/footer su pagine pubbliche e admin |
| `frontend/CineBase.Web/wwwroot/js/admin-shell.js` | Aggiornare sidebar, active state, titoli pagina e logout su `/admin/*` | Alto | `node --check`, smoke dashboard/admin pages, navigazione laterale, active state |
| `frontend/CineBase.Web/wwwroot/js/navbar.js` | Aggiornare active link logic e special case home senza `.html` | Medio | `node --check`, smoke navigazione pubblica desktop/mobile |
| `frontend/CineBase.Web/wwwroot/js/legal-config.js` | Allineare i link ai documenti legali alle nuove URL canoniche | Basso | `node --check`, smoke link footer e auth/legal |
| `frontend/CineBase.Web/wwwroot/components/navbar-landing.html` | Aggiornare tutti i link hardcoded a route canoniche | Medio | smoke navigazione pubblica, controllo anchor e CTA principali |
| `frontend/CineBase.Web/wwwroot/components/footer-landing.html` | Aggiornare link home, programmazione, auth, profilo, admin e pagine legali | Medio | smoke footer pubblico, controllo no broken links |
| `frontend/CineBase.Web/wwwroot/index.html` | Aggiungere metadata SEO coerenti, canonical home, eventuale fallback HTML più ricco per featured content | Medio | verifica HTML head, smoke home, grep metadata SEO |
| `frontend/CineBase.Web/wwwroot/programmazione.html` | Allineare head SEO, canonical, route canoniche, fallback HTML più significativo | Medio | smoke listing, controllo metadata, deep link verso scheda film |
| `frontend/CineBase.Web/wwwroot/scheda-film.html` | Preparare title/description dinamici o server-injected, canonical detail, structured data futura, parsing route detail | Alto | smoke film detail, verifica metadata, deep link da programmazione |
| `frontend/CineBase.Web/wwwroot/my-cinemas.html` | Mappare nuova route cinema list/detail e gestire compatibilità con `IdCinema` legacy | Medio | smoke cinema list/detail, geolocalizzazione, CTA acquisto/login |
| `frontend/CineBase.Web/wwwroot/login.html` | Aggiornare canonical, `noindex`, link auth e legali, riferimenti alla nuova route canonica | Medio | smoke accesso, redirect da pagine protette, verifica `robots` |
| `frontend/CineBase.Web/wwwroot/registrazione.html` | Aggiornare route, `noindex`, link auth/social/legal | Medio | smoke registrazione, redirect anonimo/loggato, verifica `robots` |
| `frontend/CineBase.Web/wwwroot/recupera-password.html` | Allineare head, canonical e route canoniche | Basso | smoke request reset password |
| `frontend/CineBase.Web/wwwroot/reimposta-password.html` | Allineare route e token flow senza `.html` esposto | Medio | smoke reset password con token valido e non valido |
| `frontend/CineBase.Web/wwwroot/social-login-complete.html` | Allineare callback UX route, `noindex`, redirect sicuri | Medio | smoke callback social e scambio code |
| `frontend/CineBase.Web/wwwroot/conferma-cancellazione.html` | Allineare utility route e `noindex` | Basso | smoke conferma cancellazione account |
| `frontend/CineBase.Web/wwwroot/profilo.html` | Allineare route protetta `/account`, hash section, canonical `noindex` | Medio | smoke profilo, hash sections, export/delete/account security |
| `frontend/CineBase.Web/wwwroot/acquista.html` | Adattare il flow a `/prenotazione/posti/{showId}` | Alto | smoke selezione posti, login redirect, ritorno alla pagina giusta |
| `frontend/CineBase.Web/wwwroot/pagamento.html` | Adattare il flow a `/prenotazione/pagamento/{orderId}` | Alto | smoke pagamento, retry, redirect login, ritorno checkout hosted |
| `frontend/CineBase.Web/wwwroot/esito-acquisto.html` | Adattare il flow a `/prenotazione/esito/{orderId}` | Medio | smoke risultato acquisto, polling e riconciliazione |
| `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js` | Generare link a scheda film usando route manifest, non `.html` hardcoded | Alto | `node --check`, smoke click film -> detail |
| `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` | Leggere parametri dalla route canonica, non solo da query string legacy | Alto | `node --check`, smoke detail -> acquisto/login |
| `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` | Migrare redirect, deep link, route cinema detail e login redirect | Alto | `node --check`, smoke cinema -> show -> acquisto |
| `frontend/CineBase.Web/wwwroot/js/pages/profilo.js` | Allineare login redirect, hash sections, route canoniche account | Medio | `node --check`, smoke profilo + sezioni |
| `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js` | Sostituire tutte le URL `.html` con route canoniche del checkout | Alto | `node --check`, smoke hosted checkout e ritorno esito |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | Aggiornare deep link verso revisione rimborsi e altre CTA admin | Medio | `node --check`, smoke shows -> refund review |
| `frontend/CineBase.Web/wwwroot/js/pages/utenti.js` | Verificare eventuali redirect o link admin dipendenti dal pathname | Medio | `node --check`, smoke admin utenti |
| `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js` | Mantenere correttamente il parsing di `codice` e la route admin canonica | Medio | `node --check`, smoke validazione ticket |
| `frontend/CineBase.Web/wwwroot/robots.txt` (nuovo) | Introdurre direttive crawler coerenti con nuove route | Basso | verifica contenuto file e accessibilità HTTP |
| `frontend/CineBase.Web/wwwroot/sitemap.xml` (nuovo o generato) | Elencare le pagine canoniche indicizzabili | Basso | verifica contenuto e raggiungibilità |
| `frontend/CineBase.Web/edge/_redirects` (nuovo) | Template Cloudflare/Netlify-style per route canoniche e legacy redirect | Medio | validazione sintattica, revisione manuale mapping |
| `frontend/CineBase.Web/edge/vercel.json` (nuovo) | Template Vercel rewrites/redirects/headers | Medio | validazione JSON e revisione regole |
| `docs/project/dev_iteration/5.1/PianoDiLavoro.md` | Documento operativo completo, matrice file-rischi-test, strategia principale e alternativa | Basso | rilettura strutturale, coerenza con repo e scope |
| `docs/project/status.md` | Aggiornare stato iterazione 5.1 durante e a fine lavori | Basso | controllo coerenza con piano e risultati |
| `docs/project/changelog.md` | Documentare la migrazione URL/API/SEO e il cutover | Basso | controllo coerenza con commit e deliverable |

---

## 8) Strategia operativa per l'agente AI implementatore

## 8.1 Ordine di esecuzione vincolante

L'agente AI che implementerà questa iterazione deve seguire il seguente ordine, senza saltare direttamente alla pulizia delle `.html` o alla rimozione dei compat layer.

Ordine consigliato:

1. baseline e inventario completo;
2. introduzione di una route manifest centralizzata;
3. introduzione di `/api` lato backend con compatibilità transitoria;
4. aggiornamento del frontend per usare `/api` e route canoniche;
5. clean routes lato frontend server;
6. redirect legacy `.html`;
7. audit frontend post-migrazione, classificazione compat/dead code e consolidamento routing;
8. hardening SEO tecnico;
9. predisposizione dual-mode edge/static;
10. test completi e smoke;
11. documentazione finale;
12. solo a stabilizzazione avvenuta, valutazione rimozione alias legacy.

## 8.2 Regole per evitare regressioni gravi

- Non cambiare contemporaneamente namespace API, route pagina, metadata SEO e logica business della stessa area senza test intermedi.
- Non eliminare subito le vecchie route API root finché il frontend non è stato completamente migrato.
- Non rimuovere subito le `.html` fisiche: in questa iterazione diventano dettaglio implementativo nascosto, non necessariamente artefatto da cancellare.
- Non spostare ancora il deploy frontend su edge platform; limitarsi a rendere la soluzione compatibile con quel target.
- Non introdurre slug puri senza ID se questo complica eccessivamente la risoluzione iniziale.

---

## 9) FASE 0 - Preflight, baseline e inventario

## 9.1 Obiettivi

- fissare una baseline affidabile;
- identificare tutte le dipendenze da `.html` e da route root legacy;
- costruire la matrice delle collisioni e delle superfici a rischio;
- avere una fotografia iniziale verificabile prima del refactor.

## 9.2 Attività dettagliate

1. Elencare tutte le pagine HTML in `frontend/CineBase.Web/wwwroot`.
2. Per ciascuna pagina mappare:
   - ruolo richiesto;
   - JS principale;
   - query params usati;
   - hash section usate;
   - contenuto statico vs fetch client-side.
3. Elencare tutte le route API backend realmente esposte.
4. Mappare collisioni potenziali tra:
   - route pagina desiderabili;
   - route API già occupate.
5. Cercare tutti i riferimenti a `.html` in:
   - HTML;
   - JS;
   - componenti;
   - helper shared.
6. Cercare tutti i redirect e le `window.location.*`.
7. Fissare baseline di build e test.
8. Eseguire smoke HTTP delle route chiave legacy.

## 9.3 Comandi baseline consigliati

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
dotnet build tests/backend/FilmAPI.Tests.csproj
dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal
```

```bash
node --check frontend/CineBase.Web/wwwroot/js/api.js
node --check frontend/CineBase.Web/wwwroot/js/auth.js
node --check frontend/CineBase.Web/wwwroot/js/route-guard.js
node --check frontend/CineBase.Web/wwwroot/js/template-loader.js
node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js
node --check frontend/CineBase.Web/wwwroot/js/navbar.js
```

```bash
rg -n "\.html" frontend/CineBase.Web/wwwroot
rg -n "window\.location|location\.href|location\.replace" frontend/CineBase.Web/wwwroot/js
rg -n "MapGet\(|MapPost\(|MapPut\(|MapDelete\(|MapGroup\(" backend/FilmAPI/Endpoints
```

## 9.4 Exit criteria

- baseline build/test tutta verde;
- inventario completo delle superfici e dipendenze;
- matrice collisioni disponibile;
- nessun punto cieco sulle route da migrare.

---

## 10) FASE 1 - URL strategy canonica e route manifest centralizzata

## 10.1 Obiettivi

- eliminare la dispersione delle route nel frontend;
- definire in un solo punto tutte le route canoniche;
- permettere redirect e deep link sicuri e coerenti.

## 10.2 Attività dettagliate

1. Creare un modulo centralizzato per le route frontend, ad esempio `wwwroot/js/routes.js`.
2. Inserire nel modulo:
   - route canoniche pubbliche;
   - route auth;
   - route account;
   - route admin;
   - helper per generare route detail da ID/slug;
   - helper per trasformare legacy path in canonical path;
   - helper per validare redirect interni.
3. Adottare il modulo progressivamente in:
   - `route-guard.js`;
   - `auth.js`;
   - `admin-shell.js`;
   - `navbar.js`;
   - page script con deep link.

## 10.3 Decisione su slug detail

Per minimizzare il rischio, la prima versione canonica delle pagine detail deve usare `id-slug`, non slug puri.

Esempi:

- `/film/12-avatar-la-via-dell-acqua`
- `/cinema/7-cinebase-roma-centro`

Questo approccio consente:

- lookup rapido e robusto lato client o server;
- compatibilità con i dati attuali;
- migrazione successiva a slug puro se desiderato.

## 10.4 Exit criteria

- tutte le route canoniche esistono nel manifest;
- nessun nuovo file introduce route hardcoded fuori dal manifest;
- i primi helper shared usano la nuova sorgente unica.

---

## 11) FASE 2 - Namespace API `/api` e compat layer transitorio

## 11.1 Obiettivi

- spostare tutte le API sotto `/api`;
- mantenere il sistema funzionante durante la transizione;
- preparare il frontend a chiamare la nuova base API.

## 11.2 Attività backend dettagliate

1. Rifattorizzare i metodi di mapping degli endpoint in modo che possano essere registrati sotto un prefisso di gruppo.
2. Registrare le API canoniche sotto `/api`.
3. Valutare uno strato compat legacy temporaneo per le route root esistenti.
4. Definire chiaramente la durata della compatibilità legacy.
5. Verificare che callback e webhook speciali continuino a funzionare.

## 11.3 Attività frontend dettagliate

1. Eliminare il valore hardcoded `http://localhost:5000` da `api.js`.
2. Introdurre una base URL runtime-driven, preferibilmente relativa a `/api`.
3. Adeguare tutte le fetch al nuovo namespace.

## 11.4 Compatibilità suggerita

Compatibilità consigliata in due step:

- Step A: backend espone sia `/api/*` sia alias legacy root;
- Step B: frontend passa a `/api/*`;
- Step C: test di parità funzionale;
- Step D: rimozione alias legacy in iterazione successiva o subfase finale controllata.

## 11.5 Test obbligatori

- auth login/refresh/logout;
- social callback/exchange;
- profilo e legal acceptance;
- checkout, holds, orders, pay, esito;
- admin utenti, credito, validazione ticket, shows;
- show cancellation e refund review.

## 11.6 Exit criteria

- tutte le API canoniche rispondono sotto `/api`;
- il frontend usa `/api` come namespace primario;
- nessuna regressione funzionale rilevata nei test backend esistenti.

---

## 12) FASE 3 - Clean routes frontend su ASP.NET Core

## 12.1 Obiettivi

- servire le pagine alle nuove URL pulite;
- nascondere `.html` come dettaglio implementativo;
- evitare interferenze con asset e API.

## 12.2 Attività dettagliate

1. Modificare `frontend/CineBase.Web/Program.cs` per servire la home su `/` senza redirect a `.html`.
2. Introdurre mapping puliti per tutte le route canoniche.
3. Escludere dal routing pagina:
   - `/api/*`
   - `/css/*`
   - `/js/*`
   - `/components/*`
   - eventuali asset media/font.
4. Introdurre redirect legacy da `.html` a canonical path.
5. Preservare correttamente query string dove necessario.

## 12.3 Decisione implementativa raccomandata

Per minimizzare il rischio, in questa iterazione è accettabile mantenere i file fisici `.html` esistenti e farli servire tramite route canoniche.

Vantaggi:

- meno invasività;
- meno rischio di rompere asset relativi e script includes;
- compatibilità semplice con l'attuale struttura `wwwroot`.

## 12.4 Exit criteria

- tutte le route canoniche principali rispondono 200 o redirect auth corretto;
- le route `.html` fanno redirect alle canoniche;
- asset e fetch API non vengono intercettati dal routing pagina.

## 12.5 Esito implementazione

Data completamento: 2026-05-14

- `frontend/CineBase.Web/Program.cs`: sostituito il redirect `/ -> /index.html` con mapping espliciti delle route canoniche pulite; i file `.html` restano fisici in `wwwroot`, ma vengono serviti come dettaglio implementativo.
- Redirect legacy 301 introdotti per tutte le pagine `.html`, con trasformazione dei parametri principali in path canonico (`id`, `IdCinema`, `showId`, `orderId`) e preservazione delle query residue.
- `/api/*` non è mappato dal frontend e resta escluso dal routing pagina; gli asset statici continuano a essere serviti da `UseStaticFiles()`.
- `routes.js` ora usa i path canonici come output di `Routes.getPath()` e riconosce le route dinamiche `/film/{id}`, `/cinema/{id}` e `/prenotazione/*/{id}`.
- `route-guard.js`, `template-loader.js`, `api.js` e `navbar.js` riconoscono anche i path canonici, così deep link puliti e area admin restano protetti e renderizzati correttamente.
- Parsing minimo dei parametri canonici aggiunto a `scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js` ed `esito-acquisto.js` per mantenere funzionanti i redirect legacy dinamici.

Verifiche eseguite:

- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `node --check` sui JS modificati: OK.
- Smoke HTTP frontend: OK su route canoniche, redirect legacy `.html`, asset statici e isolamento `/api/*`.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: OK, 0 warning, 0 errori.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.

---

## 13) FASE 4 - Migrazione helper shared, navigazione e flussi critici

## 13.1 Obiettivi

- rimuovere dal frontend la dipendenza semantica da `.html`;
- rendere coerenti deep link, CTA, active state e redirect.

## 13.2 Aree critiche

### Route guard

Deve usare route canoniche e solo opzionalmente riconoscere legacy path durante la fase transitoria.

### Auth

Deve:

- costruire login redirect con route canoniche;
- redirigere post-login e post-refresh sulle nuove route;
- mantenere sicuro il parametro `redirect` accettando solo path interni.

### Checkout

Deve allineare:

- selezione posti;
- pagamento;
- esito;
- ritorni da login o da Stripe hosted.

### Admin shell

Deve allineare:

- sidebar;
- titoli pagina;
- active link;
- logout;
- deep link a refund review.

### Navbar e footer pubblici

Devono aggiornare tutte le route verso la tassonomia nuova.

## 13.3 Exit criteria

- nessun link critico del frontend punta ancora direttamente a `.html`, salvo compat layer esplicitamente documentato;
- route guard e auth redirect funzionano su canonical path;
- tutte le CTA principali navigano correttamente.

## 13.4 Esito implementazione

Data completamento: 2026-05-14

- `routes.js`: aggiunti helper condivisi `appendQuery`, `buildUrl` e `toCanonicalUrl` per costruire URL canoniche, preservare query/hash e normalizzare redirect legacy interni.
- `route-guard.js`: matrice permessi spostata su route names canonici; i path legacy sono riconosciuti solo tramite `Routes.resolveName()` durante la fase transitoria.
- `auth.js`: sanitizzazione redirect allineata a `Routes.isValidInternalPath()` e normalizzazione post-login verso URL canoniche.
- Backend social/auth/checkout: callback OIDC, link email account, validazione biglietti e ritorni Stripe usano `/accedi`, `/accesso/social/callback`, `/password/reimposta`, `/account/cancellazione/conferma`, `/admin/biglietti/validazione` e `/prenotazione/esito/{orderId}`.
- `api.js`, `template-loader.js`, `admin-shell.js`, `navbar.js`: detection admin, layout, sidebar, titolo pagina, logout e active state allineati a `/admin/*`, `/account` e `/`.
- `navbar-landing.html`, `footer-landing.html` e pagine HTML pubbliche/utility aggiornate per puntare direttamente alle route pulite (`/`, `/programmazione`, `/accedi`, `/registrati`, `/privacy`, `/cookie`, `/termini-e-condizioni`, `/admin/*`).
- Flussi critici migrati:
  - programmazione e scheda film generano `/film/{id}` e `/prenotazione/posti/{showId}`;
  - cinema list/detail generano `/cinema` e `/cinema/{id}`;
  - checkout genera `/prenotazione/pagamento/{orderId}` e `/prenotazione/esito/{orderId}`;
  - profilo e storico ordini generano `/account` e `/prenotazione/esito/{orderId}`;
  - shows/admin genera deep link refund review su `/admin/rimborsi/revisioni?showCancellationId=...`.
- Residui `.html` intenzionali e documentati: mapping legacy in `routes.js` e fetch dei componenti statici in `template-loader.js` (`/components/*.html`). Nessun redirect o link critico punta più direttamente a pagine `.html`.

Verifiche eseguite:

- `node --check` sui JS modificati: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- Grep strutturali: OK; nessun host locale hardcoded; nessun `window.location` diretto verso `.html`; `.html` residuo solo nei compat/component layer attesi.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: OK, 0 warning, 0 errori.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.

## 13.5 Fix post-FASE 4

Data completamento: 2026-05-14

- Problema runtime dev: dopo la migrazione a `API_BASE_URL = '/api'`, il frontend servito su `http://localhost:5001` non inoltrava automaticamente le richieste al backend `http://localhost:5000`; il browser riceveva quindi `404` su chiamate come `/api/shows`.
- `frontend/CineBase.Web/Program.cs`: introdotto proxy same-origin `/api/{**path}` verso il backend configurato, con forwarding di metodo, query string, body e header ammessi; il backend target viene letto da `CineBase:BackendBaseUrl` o `CINEBASE_BACKEND_BASE_URL`.
- `frontend/CineBase.Web/appsettings.Development.json`: aggiunta configurazione locale predefinita `CineBase.BackendBaseUrl = http://localhost:5000` per mantenere il flusso dev zero-config sul repository.
- `frontend/CineBase.Web/Program.cs`: aggiunto handler `GET /favicon.ico` con risposta `204 No Content` per pulire gli smoke browser da errori non funzionali.
- Problema social/Microsoft: il callback frontend mostrava correttamente l'interstitial legale, ma `social-login-complete.js` chiamava `API.acceptLegalDocuments()` prima di persistere `accessToken`/`refreshToken`; la richiesta risultava anonima e il login falliva pur avendo completato l'exchange code.
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`: salvataggio sessione anticipato prima della acceptance, cleanup completo con `Auth.clearAuth()` in caso di errore e fallback redirect finale alla route canonica home `/`.

Verifiche eseguite:

- `node --check frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: OK, 0 warning, 0 errori.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.

## 13.6 FASE 4.1 - Audit frontend post-migrazione, cleanup legacy e consolidamento routing

## 13.6.1 Obiettivi

- classificare il codice frontend tra comportamento attivo, compat layer temporaneo, codice probabilmente morto e codice morto verificato;
- distinguere i residui legacy ancora necessari dai veri refusi post-migrazione;
- consolidare `frontend/CineBase.Web/Program.cs` e ridurre i punti di drift tra routing server-side e `routes.js`;
- preparare una base più stabile per le fasi SEO, dual-mode, test finali e documentazione di cutover.

## 13.6.2 Scope

- audit statico di `frontend/CineBase.Web/Program.cs`, `wwwroot/js`, componenti HTML e pagine che partecipano al routing;
- inventario di route canoniche, redirect legacy `.html`, route tecniche (`/api`, `favicon`, asset`) e fallback dinamici;
- classificazione per file, helper, export e mapping in quattro categorie: `attivo`, `compat layer temporaneo`, `probabilmente morto`, `morto verificato`;
- identificazione di duplicazioni o disallineamenti tra `Program.cs`, `routes.js`, `route-guard.js`, `template-loader.js` e page script principali;
- proposta di refactor minimo e mirato per `Program.cs` e per gli helper di routing condivisi.

## 13.6.3 Non obiettivi

- rimuovere in blocco tutto il compat layer legacy senza verifica e senza finestra di stabilizzazione;
- cambiare la UX applicativa, la business logic o anticipare lavori SEO delle fasi successive;
- eliminare i file `.html` fisici da `wwwroot` solo per ragioni estetiche o di naming.

## 13.6.4 Attività dettagliate

1. Eseguire un audit completo del frontend con focus su routing, redirect, component loader, fallback e helper shared.
2. Produrre un inventario ragionato di simboli, mapping e file, classificandoli come `attivo`, `compat layer temporaneo`, `probabilmente morto` o `morto verificato`.
3. Verificare in particolare `frontend/CineBase.Web/Program.cs` per capire se contiene codice realmente inutilizzato, fallback ancora necessari o solo struttura migliorabile.
4. Identificare i punti di drift tra `Program.cs` e `routes.js` che possono generare debito tecnico o divergenze future.
5. Applicare eventuale cleanup solo sul codice verificato come inutilizzato, seguito da build, `node --check` e grep strutturali coerenti con la migrazione canonica.
6. Documentare in `status.md`, `changelog.md` e nel presente piano cosa resta come compat layer e cosa viene rimosso o consolidato.

## 13.6.5 Exit criteria

- esiste un inventario frontend aggiornato con classificazione esplicita dei residui legacy e dei candidati dead code;
- `frontend/CineBase.Web/Program.cs` ha una valutazione documentata dei suoi mapping, helper e fallback;
- nessun simbolo viene rimosso senza evidenza di inutilizzo o senza una ragione architetturale esplicita;
- eventuali cleanup o refactor eseguiti non introducono regressioni in build, `node --check`, grep strutturali e test backend esistenti;
- il compat layer residuo è documentato come temporaneo con motivazione e impatto sul cutover finale.

## 13.6.6 Impatto sulle fasi successive

- **FASE 5**: metadata, canonical e `noindex` verranno applicati solo alle superfici e ai path consolidati, evitando investimenti SEO su fallback destinati a cambiare.
- **FASE 6**: il lavoro sulle superfici pubbliche ad alto valore partirà da helper e route già ripuliti o almeno classificati, riducendo il rischio di rifare lavoro poco dopo.
- **FASE 7**: gli artefatti dual-mode (`_redirects`, `vercel.json`, manifest edge) potranno riflettere il routing consolidato reale, non una fotografia mista tra compat layer e canonical path.
- **FASE 9**: smoke test e grep strutturali potranno includere verifiche esplicite sul compat layer residuo e sui cleanup effettuati nella FASE 4.1.
- **FASE 10**: il consuntivo finale potrà documentare con precisione cosa è stato classificato come legacy, cosa è stato rimosso e quale phase-out resta da completare.

## 13.6.7 Esito audit e implementazione

Data completamento: 2026-05-15

Fonte unica dettagliata:

- `docs/project/dev_iteration/5.1/FASE4_1_AuditFrontend.md`

Sintesi:

- `frontend/CineBase.Web/Program.cs` non presenta metodi morti, ma resta strutturalmente verboso e duplicato rispetto al routing JS.
- Il compat layer è ancora in parte necessario e non va rimosso in blocco senza strategia.
- Cleanup applicato sul perimetro verificato:
  - `template-loader.js`: `/admin` e le route admin legacy/canoniche vengono trattate come `admin shell`; rimosse le reference runtime a `navbar-admin.html` e `footer-admin.html`; caricamento `cookie-banner.js` reso coerente anche sulle pagine admin.
  - `frontend/CineBase.Web/wwwroot/components/footer-admin.html`: rimosso come file orfano.
  - `routes.js`: rimossi gli export pubblici non consumati `buildUrl`, `LEGACY_PATHS`, `CANONICAL` e `LEGACY_TO_NAME`.
  - `route-guard.js`: rimossi gli eventi custom `routeguard:*` senza listener nel repository.
  - `api.js`: rimosso `API.getAccountSecurity()` perché ridondante rispetto al consumer reale `Auth.getAccountSecurity()`.
  - `frontend/CineBase.Web/Program.cs`: refactor minimo con raggruppamento dei mapping tramite `MapPages(...)`, senza cambi di comportamento.
- Compat layer mantenuto intenzionalmente:
  - redirect legacy `.html` lato server;
  - mapping legacy interno di `routes.js`;
  - parsing legacy nei page script;
  - fallback server-side senza ID su `/film` e `/prenotazione/*`, classificati come reti di sicurezza da rivalutare separatamente.

Verifiche eseguite:

- `node --check` su `routes.js`, `route-guard.js`, `template-loader.js`, `api.js`, `auth.js`: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.

---

## 14) FASE 5 - Hardening SEO tecnico di base

## 14.1 Obiettivi

- introdurre metadata SEO essenziali;
- distinguere le pagine che devono essere indicizzate da quelle che non devono esserlo;
- preparare sitemap e robots.

## 14.2 Attività dettagliate

1. Definire l'elenco delle pagine indicizzabili.
2. Definire l'elenco delle pagine `noindex`.
3. Aggiungere a ogni pagina indicizzabile:
   - `title` specifico;
   - `meta description`;
   - `canonical`;
   - metadata Open Graph minimi;
   - metadata Twitter card minimi.
4. Aggiungere `robots noindex` dove opportuno.
5. Introdurre `robots.txt`.
6. Introdurre `sitemap.xml` o generazione equivalente.

## 14.3 Pagine da indicizzare

- `/`
- `/programmazione`
- `/film/{id-slug}`
- `/cinema`
- `/cinema/{id-slug}`
- `/privacy`
- `/cookie`
- `/termini-e-condizioni`

## 14.4 Pagine da escludere dall'indice

- `/accedi`
- `/registrati`
- `/password/*`
- `/accesso/social/callback`
- `/account/*`
- `/prenotazione/*`
- `/admin/*`

## 14.5 Exit criteria

- tutte le pagine pubbliche canoniche hanno metadata minimi corretti;
- le pagine utility e admin hanno `noindex` coerente;
- sitemap e robots sono presenti e consistenti.

## 14.6 Esito implementazione

Data completamento: 2026-05-15

- `frontend/CineBase.Web/wwwroot/js/seo.js`: nuovo helper condiviso che sincronizza `title`, `description`, `canonical`, `robots`, Open Graph e Twitter card a partire dalle route canoniche consolidate.
- Pagine pubbliche indicizzabili (`index.html`, `programmazione.html`, `scheda-film.html`, `my-cinemas.html`, `privacy.html`, `cookie.html`, `termini-condizioni.html`): head HTML aggiornato con metadata SEO minimi coerenti.
- Pagine utility, area account, checkout e backoffice: aggiunti `meta description`, `canonical` canonico e `robots noindex,nofollow` coerenti con la tassonomia FASE 5.
- `frontend/CineBase.Web/Program.cs`: aggiunti `GET /robots.txt` e `GET /sitemap.xml`; introdotti header `Link rel="canonical"` su tutte le route pagina e `X-Robots-Tag: noindex, nofollow` sulle superfici non indicizzabili.
- Hardening specifico del fallback condiviso `/film`: la route senza identificativo resta servita come rete di sicurezza tecnica, ma viene ora marcata `noindex` lato server per non competere con i detail canonici reali.
- `scheda-film.js` e `my-cinemas.js`: title, description, canonical e metadata social vengono raffinati lato client quando sono disponibili i dati reali di film e cinema.
- `sitemap.xml`: include sempre le superfici statiche indicizzabili e prova ad aggiungere anche detail film/cinema quando il backend canonico è raggiungibile; in caso contrario resta disponibile una sitemap valida con il perimetro statico minimo.

Verifiche eseguite:

- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.
- Smoke HTTP dedicato su istanza temporanea frontend: `robots.txt` 200, `sitemap.xml` 200, header `X-Robots-Tag` su `/film`, header `Link rel=canonical` su `/film` e `/programmazione` verificati.

---

## 15) FASE 6 - SEO reale per superfici pubbliche ad alto valore

## 15.1 Obiettivi

Passare da una SEO solo formale a una SEO sostanziale almeno per le pagine che più probabilmente verranno indicizzate e condivise.

## 15.2 Problema reale da risolvere

Oggi home, programmazione e scheda film dipendono molto da fetch client-side. Questo limita:

- qualità dell'indicizzazione;
- qualità delle anteprime social;
- time-to-content per crawler e utenti;
- portabilità del frontend verso hosting statici con cache aggressiva.

## 15.3 Strategia progressiva raccomandata

### Step 1

Rendere ricco l'HTML iniziale delle pagine pubbliche più importanti senza riscrivere tutto il frontend.

### Step 2

Valutare rendering server-assisted o prerender leggero per:

- home;
- scheda film;
- eventuale pagina cinema detail.

### Step 3

Lasciare inizialmente programmazione listing come pagina parzialmente dinamica, ma con:

- head SEO corretto;
- intro testuale reale;
- struttura HTML più utile ai crawler.

## 15.4 Deliverable minimi realistici per questa iterazione

- home con metadata e testo introduttivo utili e non solo placeholder;
- scheda film predisposta per title/description/canonical coerenti con il film richiesto;
- pages cinema predisposte a future structured data;
- decisione documentata su quali pagine restano client-driven e perché.

## 15.5 Exit criteria

- le superfici pubbliche prioritarie non risultano più SEO-povere a causa di placeholder generici e metadata assenti;
- esiste una base tecnica chiara per eventuale prerender successivo.

## 15.6 Esito implementazione

Data completamento: 2026-05-16

- `frontend/CineBase.Web/wwwroot/index.html`: hero e contenuto introduttivo riposizionati in ottica utente finale; aggiunto structured data `WebSite` e una sezione statica che spiega chiaramente il valore di home, programmazione e rete cinema anche senza attendere il caricamento client-side dei film in evidenza.
- `frontend/CineBase.Web/wwwroot/programmazione.html`: introdotti `h1`, testo introduttivo reale e linking interno; la pagina non è più una shell quasi vuota dal punto di vista SEO, pur restando dinamica nella parte operativa.
- `frontend/CineBase.Web/Program.cs`: implementato un enrichment server-assisted minimo su `/film/{id}` e `/cinema/{id}`. La risposta HTML iniziale può ora contenere `title`, `description`, `canonical`, metadata social, structured data e un preface HTML coerenti con il film o il cinema richiesto.
- `frontend/CineBase.Web/wwwroot/scheda-film.html` e `my-cinemas.html`: aggiunti hook per structured data e preface SEO; `scheda-film.js` e `my-cinemas.js` nascondono il preface iniziale quando l'idratazione client completa il rendering effettivo della pagina.
- `frontend/CineBase.Web/wwwroot/js/seo.js`: esteso per gestire anche `application/ld+json`, così metadata e structured data restano allineati nello stesso helper e la base tecnica è pronta per prerender leggero o ulteriori schemi futuri.

Decisione documentata sulle superfici che restano client-driven:

- **Home**: resta static-first con sezione featured idratata lato client. In questa fase era più importante arricchire il contenuto iniziale senza introdurre fetch server-side multipli o coupling superfluo con il catalogo operativo.
- **Programmazione**: resta client-driven perché dipende da cinema selezionato, ricerca, filtri categoria, tab dinamiche e geolocalizzazione opzionale. Il guadagno SEO realistico deriva dall'intro HTML e dai metadata coerenti, non da un falso SSR parziale di uno stato altamente variabile.
- **Scheda film** e **dettaglio cinema**: ricevono invece supporto server-assisted mirato, perché sono superfici detail deterministiche, ad alto valore di condivisione e molto più adatte a metadata iniziali coerenti basati su ID.

Verifiche eseguite:

- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.
- Smoke HTTP dedicato su istanze temporanee backend/frontend: `/film/{sample}` e `/cinema/{sample}` restituiscono HTML iniziale con titolo/nome reali e header `Link rel=canonical` coerenti.

## 15.7 Aggiornamento operativo post-FASE 6

Data: 2026-05-16

- `frontend/CineBase.Web/wwwroot/index.html`: affinato il copy della card "Scelta rapida" sostituendo la locuzione tecnica `superficie pubblica` con `pagina del sito`, più naturale per il tono editoriale della home.
- Durante la verifica operativa delle superfici pubbliche è emerso che il palinsesto locale seedato in precedenza era scaduto: `0` show futuri disponibili, ultima data `2026-05-15`.
- `backend/scripts/FilmApiSeeder/Program.cs`: aggiornato il reset `--reset-shows` per rimuovere anche `ManualRefundReviews`, `OrdineRefunds` e `ShowCancellations`, evitando il fallimento del tool sullo schema introdotto dopo la FASE 7.5.
- Rigenerazione eseguita con il seeder per ripristinare un contesto realistico di verifica su home, programmazione e detail pubblici: `1992` show futuri, `20` cinema, `64` film, orizzonte `2026-05-16` → `2026-05-22`.

Verifiche eseguite:

- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: OK.
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force`: OK.
- `mysqlsh` su DB locale: prossimo show `2026-05-16 08:30:00 UTC`, ultimo show `2026-05-22 20:00:00 UTC`.

---

## 16) FASE 7 - Predisposizione deploy dual-mode: ASP.NET Core hosted + edge export

## 16.1 Obiettivi

- evitare che il frontend dipenda strettamente dall'hosting tramite ASP.NET Core;
- rendere la stessa build frontend servibile anche da edge/static hosting con poche regole di rewrite;
- tenere aperta la possibilità di una futura separazione frontend/backend.

## 16.2 Requisiti architetturali

- nessun host API hardcoded rigido nel codice frontend;
- tutte le route canoniche devono poter essere replicate tramite rewrites edge;
- gli asset devono avere percorsi coerenti e non dipendere da peculiarità del server .NET;
- la config runtime deve poter arrivare sia da backend sia da file statico.

## 16.3 Artefatti consigliati

- `frontend/CineBase.Web/edge/_redirects`
- `frontend/CineBase.Web/edge/vercel.json`
- eventuale `frontend/CineBase.Web/edge/routes-manifest.json`
- documentazione di caching e rewrites

## 16.4 Cosa significa “export-ready” in questa iterazione

Non significa implementare subito un build pipeline di export, ma assicurare che:

- il frontend possa essere copiato come insieme di asset statici;
- le route canoniche siano descrivibili fuori da ASP.NET Core;
- le API siano raggiungibili sotto `/api` tramite proxy o rewrite;
- i file HTML possano vivere anche dietro un web server non .NET.

## 16.5 Exit criteria

- esiste una strategia documentata e verificabile per Cloudflare/Vercel;
- il frontend non dipende più da `http://localhost:5000` o equivalenti hardcoded;
- le regole di rewrite necessarie sono esplicitate in artefatti o documentazione.

## 16.6 Esito implementazione

Data completamento: 2026-05-16

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: introdotta una config runtime condivisa per `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode`; il comportamento standard resta same-origin (`/api`, `/media`), ma la stessa build può ora essere riallineata a origin separati senza cambiare i page script.
- Tutte le pagine HTML del frontend caricano `runtime-config.js`; `api.js`, `auth.js` e gli helper che risolvono le copertine film usano la config runtime invece di assumere implicitamente lo stesso host di esecuzione o una base media immutabile.
- `frontend/CineBase.Web/Program.cs`: il proxy hosted già presente per `/api/*` è stato esteso anche a `/media/*`, così la build servita da ASP.NET Core continua a funzionare in same-origin anche per gli asset backend pubblici.
- `backend/FilmAPI/Program.cs`: la policy CORS del backend non è più limitata al solo `localhost:5001`, ma deriva dal dominio `FRONTEND_BASE_URL` e da eventuali origini aggiuntive in `FRONTEND_ALLOWED_ORIGINS`, aprendo il deploy edge a origin frontend separato senza patch manuali al codice.
- `backend/.env.example`: documentata `FRONTEND_ALLOWED_ORIGINS`.
- Creati gli artefatti `frontend/CineBase.Web/edge/_redirects`, `edge/vercel.json`, `edge/routes-manifest.json` ed `edge/README.md` per descrivere redirect legacy, rewrite delle route canoniche, proxy `/api` + `/media`, strategia di caching prudente e procedura minima di cutover verso hosting statico/edge.

Limiti residui documentati:

- La promozione query -> path dei legacy detail (`scheda-film.html?id=...`, `my-cinemas.html?IdCinema=...`, checkout legacy con `showId`/`orderId`) resta più ricca nel frontend hosted ASP.NET Core; nei template edge la query viene preservata sul path canonico base, senza re-encoding automatico nel pathname.
- L'enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}` introdotto in FASE 6 resta una capacità hosted-only in questa iterazione; il pure static export mantiene la funzionalità, ma non la stessa ricchezza del primo HTML senza un successivo step di prerender o generazione.
- `robots.txt` e `sitemap.xml` restano generati dal frontend hosted; la parità piena su static hosting è rimandata a una fase successiva esplicitamente documentata.

Verifiche eseguite:

- `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/home.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: OK.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: OK.
- Parsing JSON di `frontend/CineBase.Web/edge/vercel.json`: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 398/398 PASS, 0 FAIL, 0 SKIP.
- Grep strutturale su `frontend/CineBase.Web/wwwroot`: nessun `http://localhost:5000` o `http://localhost:5001` residuo nel runtime frontend pubblico.

---

## 17) FASE 8 - Strategia alternativa conservativa e fallback plan

## 17.1 Quando usare il piano B

Solo se introdurre `/api` si rivelasse troppo costoso o bloccante nella prima finestra di lavoro.

## 17.2 Piano B dettagliato

- API restano temporaneamente in root;
- pagine pubbliche si spostano sotto `/app/*`;
- area admin si sposta sotto `/backoffice/*`;
- non si usa `/admin/*` per la UI, perché già occupato dalle API;
- la SEO pubblica migliora meno elegantemente, ma i conflitti vengono evitati.

## 17.3 Svantaggi del piano B

- URL meno pulite;
- peggior ergonomia di branding e condivisione;
- seconda migrazione quasi certa in futuro;
- maggior debito tecnico residuo.

## 17.4 Uso consigliato del fallback

Usare il piano B solo come fallback di delivery, non come target architetturale desiderato.

## 17.5 Esito finale della fase

Data: 2026-05-16

- La FASE 8 viene chiusa come **non necessaria** per l'iterazione 5.1.
- Motivo: il trigger del piano B non si è verificato, perché `/api` è stato introdotto con successo in FASE 2 e poi consolidato da clean routes, SEO e predisposizione dual-mode.
- Il valore della fase resta comunque preservato come documentazione di fallback: la strategia alternativa conservativa è già descritta in `§3.4` e nella presente sezione `§17`, quindi non serve un'ulteriore implementazione separata.

---

## 18) FASE 9 - Test automatici, smoke routing e verifiche manuali

## 18.1 Principio

Questa iterazione tocca simultaneamente routing, auth redirect, checkout, admin shell, serving statico e SEO. Il livello di rischio è alto. La verifica deve essere multilivello.

## 18.2 Livello 1 - Build e sintassi

Eseguire sempre:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
dotnet build tests/backend/FilmAPI.Tests.csproj
dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal
```

```bash
node --check frontend/CineBase.Web/wwwroot/js/routes.js
node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js
node --check frontend/CineBase.Web/wwwroot/js/api.js
node --check frontend/CineBase.Web/wwwroot/js/auth.js
node --check frontend/CineBase.Web/wwwroot/js/route-guard.js
node --check frontend/CineBase.Web/wwwroot/js/template-loader.js
node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js
node --check frontend/CineBase.Web/wwwroot/js/navbar.js
node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js
node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js
node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js
node --check frontend/CineBase.Web/wwwroot/js/pages/profilo.js
node --check frontend/CineBase.Web/wwwroot/js/pages/pagamento.js
node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js
```

## 18.3 Livello 2 - Test backend routing `/api`

Verificare la parità funzionale di route come:

- `/api/auth/login`
- `/api/auth/refresh`
- `/api/auth/external/exchange`
- `/api/films`
- `/api/cinemas`
- `/api/shows`
- `/api/checkout/orders`
- `/api/profilo`
- `/api/admin/utenti`

e, se presenti alias transitori, verificare anche la coerenza delle vecchie route root.

## 18.4 Livello 3 - Smoke HTTP route pagina

Verificare almeno:

- `GET /` -> 200
- `GET /programmazione` -> 200
- `GET /film/{sample}` -> 200 o rendering compatibile
- `GET /cinema` -> 200
- `GET /accedi` -> 200
- `GET /registrati` -> 200
- `GET /account` -> redirect auth corretto se anonimo
- `GET /admin` -> redirect auth o rendering corretto in base al ruolo

Verificare inoltre i redirect legacy:

- `/index.html`
- `/programmazione.html`
- `/scheda-film.html?id=...`
- `/login.html`
- `/registrazione.html`
- `/profilo.html`
- `/dashboard.html`

## 18.5 Livello 4 - Grep di regressione strutturale

Eseguire grep mirate per trovare residui non intenzionali:

```bash
rg -n "\.html" frontend/CineBase.Web/wwwroot
rg -n "http://localhost:5000|http://localhost:5001" frontend/CineBase.Web/wwwroot
rg -n "window\.location\.href\s*=\s*['\"][^'\"]+\.html|window\.location\.replace\(\s*['\"][^'\"]+\.html" frontend/CineBase.Web/wwwroot/js
```

Risultato atteso:

- nessun riferimento a `.html` fuori dai compat layer esplicitamente permessi;
- nessun host locale hardcoded residuo in runtime frontend;
- nessun redirect legacy non documentato.

## 18.6 Livello 5 - Verifiche SEO

Per le pagine indicizzabili verificare:

- `title` non vuoto;
- `meta description` presente;
- `canonical` presente;
- `og:title` e `og:url` presenti;
- assenza di `noindex` indesiderato.

Per le pagine non indicizzabili verificare:

- `robots noindex` o equivalente.

## 18.7 Livello 6 - Smoke manuale browser

### Pubblico

- home;
- programmazione;
- scheda film;
- cinema list/detail;
- pagine legali.

### Auth

- login;
- registrazione;
- forgot/reset password;
- social callback.

### Utente

- profilo;
- acquisto posti;
- pagamento;
- esito acquisto.

### Admin

- dashboard;
- films;
- shows;
- sale;
- utenti;
- refund review;
- validazione biglietti;
- ricarica credito.

## 18.8 Focalizzazione obbligatoria sui limiti residui dual-mode

La FASE 9 non deve limitarsi a verificare che "funzioni tutto" in hosted mode: deve anche classificare in modo esplicito i tre limiti residui emersi dopo la FASE 7.

1. **Promozione query -> path dei legacy detail**
   - Verificare in hosted mode che i redirect server-side continuino a promuovere correttamente `id`, `IdCinema`, `showId` e `orderId` nel pathname canonico.
   - Verificare sugli artefatti edge che il comportamento declassato sia almeno coerente e documentato: redirect al path canonico base con query preservata, non path promotion completa.
   - Esito atteso della FASE 9: stabilire se il comportamento edge declassato è accettabile per il cutover iniziale oppure se esiste un requisito reale che impone Worker/middleware dedicato.

2. **Enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}`**
   - Verificare in hosted mode che il primo HTML continui a contenere metadata, canonical e structured data coerenti.
   - Verificare che in pure static mode la pagina resti funzionale, pur senza parity piena del primo HTML.
   - Esito atteso della FASE 9: classificare questo gap come semplice limitazione accettabile del pure static export oppure come blocker esplicito per un eventuale edge cutover con obiettivo di parity SEO.

3. **`robots.txt` e `sitemap.xml` generati dal frontend hosted**
   - Verificare in hosted mode che entrambi restino raggiungibili, coerenti con host corrente e non regressi dopo il lavoro dual-mode.
   - Verificare che gli artefatti edge non diano una falsa impressione di parity totale su questo punto.
   - Esito atteso della FASE 9: decidere se serva chiudere questo gap prima di un vero deploy edge oppure se possa restare come differenza documentata finché il target produttivo resta hosted.

Priorità consigliata per un futuro cutover edge reale:

- **Primo gap da chiudere se serve parity edge concreta**: `robots.txt` + `sitemap.xml`, perché è il più circoscritto, a basso rischio tecnico e con impatto immediato su crawler e discovery.
- **Secondo gap da valutare solo se esiste traffico legacy significativo**: query -> path promotion dei legacy detail, perché oggi il fallback resta funzionale e il problema è soprattutto di eleganza/canonicalizzazione del redirect.
- **Gap più costoso, da non infilare in FASE 9 senza requisito esplicito**: enrichment SEO server-assisted dei detail in pure static mode, perché richiede prerender, static generation o funzioni edge più intelligenti.

## 18.9 Exit criteria

- build completa verde;
- suite backend verde;
- smoke routing verde;
- grep strutturali coerenti;
- nessuna regressione critica manuale nei flussi principali;
- i 3 limiti dual-mode residui sono verificati e classificati come `accettato per il cutover`, `da chiudere prima del cutover edge` oppure `follow-up esplicito`.

## 18.10 Esito implementazione

Data completamento: 2026-05-16

- `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`: introdotti 6 test per fissare la parità del namespace canonico `/api` su auth, social exchange, catalogo, checkout, profilo, admin utenti e header `Location` coerenti sulle `201 Created`.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: introdotti 23 smoke test sul frontend hosted per route canoniche, redirect legacy `.html`, promozione query -> path in hosted mode, `robots.txt`, `sitemap.xml`, header SEO e classificazione dei limiti edge.
- `tests/backend/FilmAPI.Tests.csproj`: aggiunto riferimento al progetto `frontend/CineBase.Web`, così la suite può hostare direttamente il frontend ASP.NET Core durante la fase di smoke.
- `frontend/CineBase.Web/FrontendAssemblyMarker.cs`: aggiunto marker pubblico minimale per supportare `WebApplicationFactory` senza accoppiare la suite test al file top-level `Program.cs` del frontend.
- `backend/FilmAPI/Endpoints/EndpointRouteLocation.cs`: introdotto helper condiviso per mantenere canonici gli header `Location` quando gli endpoint POST vengono chiamati sotto `/api/*`; gli alias root legacy restano disponibili, ma la risposta canonica non regredisce più al path deprecated.
- `frontend/CineBase.Web/Program.cs`: corretto il rendering della structured data nei detail hosted; gli smoke FASE 9 hanno evidenziato che le chiavi JSON-LD `@context` e `@type` non venivano serializzate correttamente, quindi la generazione è stata riscritta in forma esplicita tramite dizionari serializzati.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: rimossi due riferimenti `.html` puramente commentali, per ridurre i falsi positivi nel grep strutturale finale.

Verifiche eseguite:

- `dotnet build backend/FilmAPI/FilmAPI.csproj`: OK, 0 warning, 0 errori.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK, 0 warning, 0 errori.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: OK, 0 warning, 0 errori.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: 427/427 PASS, 0 FAIL, 0 SKIP.
- `node --check` su `routes.js`, `runtime-config.js`, `api.js`, `auth.js`, `route-guard.js`, `template-loader.js`, `admin-shell.js`, `navbar.js`, `programmazione.js`, `scheda-film.js`, `my-cinemas.js`, `profilo.js`, `pagamento.js`, `shows.js`: OK.
- Grep strutturali:
  - nessun `http://localhost:5000` o `http://localhost:5001` residuo in `frontend/CineBase.Web/wwwroot`;
  - nessun redirect hardcoded `window.location` verso `.html` in `frontend/CineBase.Web/wwwroot/js`;
  - riferimenti `.html` residui solo nei compat layer intenzionali (`routes.js` per il mapping legacy e `template-loader.js` per il caricamento dei componenti statici).
- Smoke browser reale via Microsoft Edge headless:
  - superfici pubbliche: `/`, `/programmazione`, `/film/{id}`, `/cinema/{id}`, `/privacy`;
  - auth/utility: `/accedi`, `/registrati`, `/password/dimenticata`, `/password/reimposta`;
  - route protette: anonimo su `/account` -> redirect a login; utente autenticato su `/account` -> rendering corretto;
  - guard admin: utente autenticato su `/admin` -> ritorno alla home con query `forbidden` consumata da `home.js`; admin autenticato -> accesso corretto a `/admin`, `/admin/films`, `/admin/shows`, `/admin/sale`, `/admin/utenti`, `/admin/rimborsi/revisioni`, `/admin/biglietti/validazione`, `/admin/credito/ricariche`;
  - deep link utente: `/prenotazione/posti/{showId}`, `/prenotazione/pagamento/{orderId}`, `/prenotazione/esito/{orderId}` caricati con backend/frontend reali locali.

Classificazione finale dei 3 limiti dual-mode residui:

1. **Promozione query -> path dei legacy detail**
   - Hosted mode ASP.NET Core: verificata e ancora completa su `id`, `IdCinema`, `showId` e `orderId`.
   - Artefatti edge: verificato il comportamento declassato ma coerente e documentato (`_redirects` e `routes-manifest.json`), con redirect al path canonico base e query preservata.
   - Classificazione finale FASE 9: **accettato per il cutover**.

2. **Enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}`**
   - Hosted mode: verificata la presenza del primo HTML arricchito con `title`, `description`, `canonical`, metadata social e structured data corretta (`Movie`, `MovieTheater`).
   - Pure static/edge mode: confermato che la pagina resta funzionale, ma non mantiene la stessa ricchezza del primo HTML senza prerender o logica edge dedicata.
   - Classificazione finale FASE 9: **follow-up esplicito**.

3. **`robots.txt` e `sitemap.xml` generati dal frontend hosted**
   - Hosted mode: verificati raggiungibilità, coerenza con host corrente e assenza di regressioni dopo la FASE 7.
   - Artefatti edge: confermato che non promettono parità totale su questo punto e che il gap è già documentato come differenza esplicita.
   - Classificazione finale FASE 9: **da chiudere prima del cutover edge** se il target diventa davvero un deploy statico orientato all'indicizzazione; finché il target resta hosted, può restare differenza documentata.

---

## 19) FASE 10 - Documentazione finale, cutover e rollback

## 19.1 Attività dettagliate

1. Aggiornare `docs/project/status.md` con l'avanzamento 5.1.
2. Aggiornare `docs/project/changelog.md` con le modifiche architetturali.
3. Documentare:
    - route canoniche nuove;
    - route legacy da deprecare;
    - durata prevista del compat layer;
    - esito della classificazione FASE 4.1 (`attivo`, `compat`, `rimosso`);
    - strategia deploy hosted e edge;
    - comportamento atteso dei redirect legacy in hosted vs edge;
    - scope reale della parity SEO tra hosted e pure static export;
    - strategia finale per `robots.txt` e `sitemap.xml` in caso di cutover edge.
4. Preparare un rollback plan.

## 19.2 Rollback plan minimo

In caso di problemi gravi dopo il cutover:

- mantenere le API legacy root attive finché necessario;
- reindirizzare temporaneamente le route canoniche alle vecchie `.html` senza cambiare il frontend business logic;
- disattivare solo i redirect più invasivi se compromettono i flow critici;
- non rimuovere mai insieme route canoniche e route legacy nella stessa finestra di rollback.

## 19.3 Decisione operativa sui limiti residui dual-mode

La FASE 10 deve chiudere formalmente la decisione su ciascuno dei tre limiti residui, non solo ripeterli.

Decisione raccomandata salvo nuovi requisiti emersi in FASE 9:

1. **Query -> path promotion legacy**
   - Trattarlo come compat layer migliorativo, non come blocker di chiusura iterazione.
   - Accettare per il cutover hosted e anche per un eventuale primo edge cutover se il fallback con query preservata resta funzionale.
   - Aprire follow-up solo se analytics, SEO o supporto utenti mostrano valore reale nel ripristinare la promozione completa anche fuori da ASP.NET Core.

2. **Enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}`**
   - Non considerarlo blocker per la chiusura dell'iterazione 5.1, perché l'obiettivo principale dell'iterazione resta compatibilità dual-mode, non parity assoluta tra hosted e pure static.
   - Considerarlo invece blocker solo se il cutover target dichiarato diventa "frontend edge/static con parity SEO dei detail rispetto all'hosted".
   - In quel caso il follow-up corretto non è un micro-fix, ma una fase dedicata di prerender/static generation o edge rendering leggero.

3. **`robots.txt` e `sitemap.xml` hosted-only**
   - Questo è il gap più ragionevole da chiudere prima di un deploy edge reale orientato all'indicizzazione.
   - Se il target produttivo immediato resta hosted ASP.NET Core, può restare differenza documentata.
   - Se invece si prepara un cutover edge reale nel breve, la FASE 10 deve dichiarare esplicitamente se questi artefatti verranno generati staticamente, serviti da funzione edge oppure mantenuti dietro origin hosted.

## 19.4 Criteri di chiusura iterazione

L'iterazione può essere chiusa solo se:

1. `/api/*` è il namespace API canonico funzionante;
2. le pagine principali hanno URL pulite funzionanti;
3. i vecchi path `.html` redirigono correttamente;
4. auth, checkout, admin e deep link non risultano regressi;
5. la SEO tecnica minima è stata introdotta;
6. il frontend è compatibile sia con hosting ASP.NET Core sia con futuro edge/static hosting;
7. il piano di rimozione del compat layer legacy è documentato;
8. i limiti dual-mode residui sono stati classificati esplicitamente come `accettati`, `pre-cutover edge` o `follow-up`.

Tutti gli 8 criteri risultano soddisfatti al 2026-05-16.

## 19.5 Esito implementazione

Data completamento: 2026-05-16

- `docs/project/status.md`, `docs/project/changelog.md` e `frontend/CineBase.Web/edge/README.md` sono stati aggiornati per riflettere la chiusura formale della FASE 10 e la decisione finale di cutover.
- Decisione di cutover: il target approvato a fine iterazione è il frontend hosted su ASP.NET Core con proxy same-origin `/api` + `/media`; gli artefatti edge restano pronti per prove tecniche o preview, ma non costituiscono ancora un cutover pubblico approvato con parità SEO.
- Route canoniche ufficiali: restano quelle elencate nel `§4`, esposte dal manifest `frontend/CineBase.Web/wwwroot/js/routes.js` e replicate in `frontend/CineBase.Web/edge/routes-manifest.json`.
- Route legacy da deprecare: tutte le `.html` pubbliche/protette/admin, gli alias API root pre-`/api`, i fallback senza identificativo `/film` e `/prenotazione/*`, e il parsing query legacy mantenuto nei page script come rete di sicurezza.
- Durata prevista del compat layer: mantenere attivi tutti i layer legacy per l'intera prima finestra di stabilizzazione post-cutover hosted; nessuna rimozione nella 5.1 e nessuna rimozione simultanea di canonical + legacy nello stesso rilascio.
- Esito finale della classificazione FASE 4.1: `attivo` per routing server-side, manifest `routes.js`, route guard, loader e page script canonici; `compat` per redirect `*.html`, mapping `LEGACY_TO_NAME`, parsing query legacy e fallback server-side senza identificativo; `rimosso` per `footer-admin.html`, reference runtime admin orfane, export `routes.js` non consumati, eventi `routeguard:*` senza listener e `API.getAccountSecurity()` ridondante.
- Strategia finale hosted vs edge: hosted ASP.NET Core approvato per il cutover immediato; edge/static compatibile ma destinato solo a preview, follow-up tecnico o futuro cutover esplicito.
- Comportamento atteso dei redirect legacy: in hosted mode resta la promozione completa query -> path su detail e checkout; in edge mode il redirect degrada in modo documentato verso il path canonico base con query preservata.
- Scope reale della parità SEO: home, programmazione, metadata minimi, canonical e noindex restano coerenti nei due modi; l'enrichment server-assisted dei detail `/film/{id}` e `/cinema/{id}` resta hosted-only finché non esiste prerender o rendering edge dedicato.
- Strategia finale per `robots.txt` e `sitemap.xml` in caso di cutover edge: preferire generazione statica in pipeline come soluzione target; finché questa automazione non esiste, un cutover edge orientato all'indicizzazione non è approvato.
- Piano di phase-out del compat layer: mantenere invariati alias API root e redirect `.html` nel primo rilascio post-iterazione; monitorare log/accessi su alias API root, redirect `.html` e fallback senza identificativo; rimuovere per primi gli alias API root in una fase dedicata; rivalutare poi fallback senza identificativo e parsing query legacy; tenere i redirect 301 delle `.html` come ultimo layer da rimuovere, oppure mantenerli se il costo resta trascurabile e il traffico legacy persiste.
- Rollback plan operativo: ripuntare il traffico al frontend hosted, conservare attivi alias API root e redirect `.html`, disattivare solo le regole che mostrano regressioni nei flow critici e non rimuovere mai nello stesso rollback sia il path canonico sia il path legacy corrispondente.

---

## 20) Strategia dettagliata per Cloudflare Pages o Vercel

## 20.1 Obiettivo

Garantire che il frontend possa essere separato dal backend e pubblicato come sito statico senza riprogettare routing, fetch e struttura URL.

## 20.2 Modello target edge

- frontend statico su dominio o sottodominio dedicato;
- backend API su origin separata;
- reverse proxy o rewrite da `/api/*` verso backend;
- cache aggressiva su asset statici;
- cache più prudente sugli HTML.

## 20.3 Requisiti pratici Cloudflare Pages

- route canoniche traducibili in `_redirects` o equivalente;
- proxy `/api/*` gestibile tramite configuration o Workers;
- eventuali fallback route dichiarati esplicitamente;
- asset statici self-contained.

## 20.4 Requisiti pratici Vercel

- `vercel.json` con `rewrites`, `redirects` e `headers`;
- route pagina e route API chiaramente separate;
- gestione semplice dei legacy redirect `.html`;
- possibilità di proxy verso backend esterno.

## 20.5 Decisione per questa iterazione

Non eseguire ancora il deploy edge, ma produrre:

- path e config compatibili;
- artefatti o template di rewrite;
- documentazione di come fare il cutover in futuro.

---

## 21) Rischi principali e mitigazioni

| Rischio | Probabilità | Impatto | Mitigazione |
| --- | --- | --- | --- |
| Collisioni route pagina/API | Alta | Alta | Introdurre `/api` e test HTTP di isolamento |
| Rottura login redirect | Alta | Alta | Centralizzare route e verificare `redirect` in smoke specifici |
| Rottura checkout/esito | Media | Alta | Migrazione dedicata del flow con test mirati e compatibilità graduale |
| Rottura admin shell | Media | Alta | Aggiornare `admin-shell.js` presto e validare tutte le pagine admin |
| Residui `.html` in JS/HTML | Alta | Media | Grep finali e route manifest centralizzato |
| SEO solo cosmetica | Alta | Media | Distinguere chiaramente SEO tecnico da HTML-first sulle pagine prioritarie |
| Dipendenza da host hardcoded | Alta | Alta | Runtime config centralizzata |
| Rewrites edge incomplete | Media | Media | Template `_redirects` e `vercel.json` verificati durante la documentazione |

---

## 22) Check-list finale per l'agente AI

- [x] Baseline build/test acquisita
- [x] Inventario route legacy e route canoniche completato
- [x] Manifest route frontend creato
- [x] Runtime config frontend creata
- [x] API canoniche `/api/*` introdotte
- [x] Compat layer API legacy definito e testato
- [x] Clean routes frontend introdotte
- [x] Redirect legacy `.html` introdotti
- [x] Auth redirect, profilo, checkout e admin aggiornati
- [x] Metadata SEO minimi aggiunti
- [x] `robots.txt` e `sitemap.xml` introdotti
- [x] Artefatti edge `_redirects` / `vercel.json` predisposti
- [x] Build backend/frontend/test verdi
- [x] `node --check` dei file critici verde
- [x] Smoke HTTP e smoke manuale principali verdi
- [x] Decisione esplicita sui limiti dual-mode residui
- [x] `status.md` e `changelog.md` aggiornati

---

## 23) Consuntivo atteso post-iterazione

Se l'iterazione viene eseguita correttamente, CineBase passerà da:

- MPA statica con file `.html` esposti;
- frontend dipendente da pathname legacy hardcoded;
- API in root potenzialmente conflittuali con pagine future;
- SEO tecnica debole;
- dipendenza pratica dal serving via ASP.NET Core;

a:

- MPA con URL pulite e stabili;
- separazione robusta tra pagine e API;
- base SEO tecnica adeguata;
- frontend più portabile e predisposto al deploy edge;
- architettura sostenibile per iterazioni future senza un secondo refactor URL distruttivo.
