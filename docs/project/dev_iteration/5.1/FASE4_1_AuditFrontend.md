# FASE 4.1 - Audit Frontend Post-Migrazione

Autore: OpenCode

Data audit: 2026-05-15

Stato: audit statico completato; cleanup mirato e refactor minimo applicati e verificati il 2026-05-15.

## Scopo

Questa è la fonte unica e dettagliata dell'audit frontend della `FASE 4.1`.

Obiettivi dell'audit:

- classificare il codice frontend tra `attivo`, `compat layer temporaneo`, `probabilmente morto` e `morto verificato`;
- distinguere i residui legacy ancora necessari dai refusi o rami non più coerenti con il routing canonico;
- valutare `frontend/CineBase.Web/Program.cs` dopo la migrazione alle route canoniche;
- identificare duplicazioni e punti di drift tra routing server-side e routing JS;
- preparare una base sicura per eventuali cleanup e refactor successivi.

## Fonte autorevole

Questo file è la single source of truth dell'audit frontend della `FASE 4.1`.

I seguenti documenti devono solo riassumerne l'esito e referenziarlo:

- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`
- `docs/project/status.md`
- `docs/project/changelog.md`

## Metodo di audit

Audit eseguito inizialmente in sola lettura. Dopo la classificazione, è stato applicato solo il cleanup verificato come sicuro e un refactor minimo senza cambio di comportamento.

Superfici analizzate:

- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/*.html`
- `frontend/CineBase.Web/wwwroot/components/*.html`
- `frontend/CineBase.Web/wwwroot/js/*.js`
- `frontend/CineBase.Web/wwwroot/js/pages/*.js`

Tecniche usate:

- inventario dei file HTML, componenti, shared JS e page script;
- verifica dei riferimenti HTML -> JS e JS -> componenti;
- verifica dei consumer degli export di `routes.js` e `route-guard.js`;
- ricerca di riferimenti fantasma e rami irraggiungibili;
- confronto tra mapping server-side in `Program.cs` e route JS in `routes.js`.

## Regole di classificazione

### Attivo

Codice o file con consumer chiari nel runtime attuale oppure necessari per i flussi canonici oggi supportati.

### Compat layer temporaneo

Codice legacy ancora intenzionale, mantenuto per transizione, rollback, supporto a URL vecchie o stabilizzazione post-cutover.

### Probabilmente morto

Codice senza consumer evidenti o ridondante rispetto ad altri entry point, ma non ancora classificabile come morto verificato senza ulteriore decisione o test mirato.

### Morto verificato

Codice o file con ramo irraggiungibile, asset orfano o reference fantasma confermata nel perimetro frontend attuale.

## Sintesi esecutiva

- `frontend/CineBase.Web/Program.cs` non contiene metodi morti.
- Il compat layer e ancora presente e in parte necessario.
- Esistono candidati concreti di cleanup minimo sicuro.
- Il debito tecnico principale emerso non e il codice morto, ma la duplicazione della conoscenza del routing.

## Inventario e classificazione per area

## 1. Server Routing Frontend

### 1.1 `frontend/CineBase.Web/Program.cs`

Classificazione complessiva: `attivo` con presenza di `compat layer temporaneo`.

Elementi attivi:

- configurazione backend dev tramite `CineBase:BackendBaseUrl` / `CINEBASE_BACKEND_BASE_URL`;
- registrazione `HttpClient` named `backend-api`;
- proxy same-origin `/api/{**path}`;
- handler `GET /favicon.ico` con `204 No Content`;
- mapping espliciti delle route canoniche pagina;
- middleware redirect legacy `*.html` -> route pulite.

Valutazione dei metodi/helper:

- `MapPage`: attivo
- `ProxyApiRequestAsync`: attivo
- `IsHopByHopHeader`: attivo
- `TryGetLegacyPageRedirect`: attivo
- `WithQuery`: attivo
- `WithPathParameter`: attivo
- `GetQueryValue`: attivo
- `BuildQueryString`: attivo

Conclusione:

- nessun metodo o helper morto rilevato;
- struttura verbosa e ricca di routing hardcoded;
- forte duplicazione di conoscenza con `routes.js`.

#### Finding AUD-PROGRAM-001

Tipo: osservazione strutturale

Classificazione: `attivo`

Descrizione:

`Program.cs` non contiene metodi morti, quindi non c'e evidenza che il file sia “sporco” di refusi inutilizzati. Il problema reale e la manutenzione: route canoniche, redirect legacy e fallback sono tutti codificati in modo locale e ripetitivo.

Riferimenti:

- `frontend/CineBase.Web/Program.cs:40-72`
- `frontend/CineBase.Web/Program.cs:138-223`

#### Finding AUD-PROGRAM-002

Tipo: fallback da rivalutare

Classificazione: `compat layer temporaneo`

Descrizione:

Le seguenti route vengono servite anche senza identificativo, ma le corrispondenti pagine client richiedono poi un parametro obbligatorio e vanno in errore se manca:

- `/film`
- `/prenotazione/posti`
- `/prenotazione/pagamento`
- `/prenotazione/esito`

Queste route appaiono oggi come reti di sicurezza, non come flussi canonici target.

Riferimenti server:

- `frontend/CineBase.Web/Program.cs:42`
- `frontend/CineBase.Web/Program.cs:56`
- `frontend/CineBase.Web/Program.cs:58`
- `frontend/CineBase.Web/Program.cs:60`

Riferimenti client:

- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js:109-116`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js:29-35`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js:18-24`
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js:18-28`

#### Finding AUD-PROGRAM-003

Tipo: compat layer intenzionale

Classificazione: `compat layer temporaneo`

Descrizione:

Il middleware `TryGetLegacyPageRedirect` e ancora coerente con il piano di migrazione e rollback. Non e codice morto; e parte del layer di transizione.

Riferimenti:

- `frontend/CineBase.Web/Program.cs:24-33`
- `frontend/CineBase.Web/Program.cs:138-223`

## 2. Routing Manifest e Helper Condivisi

### 2.1 `wwwroot/js/routes.js`

Classificazione complessiva: `attivo` con parti `compat layer temporaneo` e alcuni export `probabilmente morti`.

Elementi attivi:

- `NAMES`
- `resolveName`
- `getParams`
- `getPath`
- `getCanonical`
- `toCanonicalUrl`
- `isValidInternalPath`
- `appendQuery`

Elementi compat layer:

- `LEGACY_TO_NAME`
- gestione di `/my-cinemas.html?IdCinema=...`
- canonicalizzazione da path/query legacy alle route pulite

Elementi probabilmente morti o sovraesposti:

- export pubblico `buildUrl`
- export pubblico `LEGACY_PATHS`
- esposizione pubblica di `CANONICAL`
- esposizione pubblica di `LEGACY_TO_NAME`

#### Finding AUD-ROUTES-001

Tipo: export non referenziato

Classificazione: `probabilmente morto`

Descrizione:

`buildUrl` e esportato ma non risulta consumato fuori da `routes.js`.

Riferimenti:

- definizione: `frontend/CineBase.Web/wwwroot/js/routes.js:216-221`
- export: `frontend/CineBase.Web/wwwroot/js/routes.js:335`

#### Finding AUD-ROUTES-002

Tipo: export non referenziato

Classificazione: `probabilmente morto`

Descrizione:

`LEGACY_PATHS` e esportato ma non ha consumer rilevati nel frontend.

Riferimenti:

- definizione: `frontend/CineBase.Web/wwwroot/js/routes.js:313`
- export: `frontend/CineBase.Web/wwwroot/js/routes.js:329`

#### Finding AUD-ROUTES-003

Tipo: compat layer intenzionale

Classificazione: `compat layer temporaneo`

Descrizione:

`LEGACY_TO_NAME` e la logica di canonicalizzazione legacy sono ancora necessarie al cutover per supportare redirect interni, deep link vecchi e query legacy.

Riferimenti:

- `frontend/CineBase.Web/wwwroot/js/routes.js:69-109`
- `frontend/CineBase.Web/wwwroot/js/routes.js:223-260`

## 3. Route Guard

### 3.1 `wwwroot/js/route-guard.js`

Classificazione complessiva: `attivo` con piccoli residui `probabilmente morti`.

Elementi attivi:

- `PAGE_PERMISSIONS`
- auth gating
- redirect login/forbidden
- attesa `auth:ready`
- bootstrap differito

Elementi probabilmente morti:

- fallback locale di `Routes.NAMES`
- eventi custom `routeguard:*` senza listener noti
- export pubblici non consumati (`check`, `normalizeRole`, `isPending`)

#### Finding AUD-GUARD-001

Tipo: fallback ridondante

Classificazione: `probabilmente morto`

Descrizione:

Il fallback locale di `Routes.NAMES` in testa al file sembra ridondante: tutte le pagine che caricano `route-guard.js` caricano gia `routes.js` subito prima.

Riferimenti:

- fallback: `frontend/CineBase.Web/wwwroot/js/route-guard.js:2-11`
- inclusioni HTML: tutte le pagine che caricano `route-guard.js` caricano anche `routes.js` prima

#### Finding AUD-GUARD-002

Tipo: evento senza consumer

Classificazione: `probabilmente morto`

Descrizione:

Gli eventi `routeguard:authorized`, `routeguard:blocked`, `routeguard:resolved` vengono emessi ma non risultano listener nel frontend.

Riferimenti:

- emit: `frontend/CineBase.Web/wwwroot/js/route-guard.js:186-187`

#### Finding AUD-GUARD-003

Tipo: export non consumato

Classificazione: `probabilmente morto`

Descrizione:

Non risultano consumer di:

- `RouteGuard.check(...)`
- `RouteGuard.normalizeRole(...)`
- `RouteGuard.isPending(...)`

Riferimenti:

- export: `frontend/CineBase.Web/wwwroot/js/route-guard.js:350-356`

## 4. Template Loader e Componenti

### 4.1 `wwwroot/js/template-loader.js`

Classificazione complessiva: `attivo` con reference storiche incoerenti.

Elementi attivi:

- caricamento componenti landing
- attesa `RouteGuard.whenReady()`
- caricamento `cookie-banner.js`

Problemi emersi:

- reference a `navbar-admin.html` ma file assente;
- reference a `footer-admin.html` ma ramo di bootstrap di fatto irraggiungibile nell'architettura corrente dell'admin shell.

#### Finding AUD-TPL-001

Tipo: reference fantasma

Classificazione: `morto verificato`

Descrizione:

`template-loader.js` referenzia `navbar-admin.html`, ma il file non esiste in `wwwroot/components`.

Riferimenti:

- `frontend/CineBase.Web/wwwroot/js/template-loader.js:64`

#### Finding AUD-TPL-002

Tipo: asset orfano

Classificazione: `morto verificato`

Descrizione:

`footer-admin.html` esiste ma non risulta raggiungibile nel bootstrap reale delle pagine admin attuali.

Riferimenti:

- file: `frontend/CineBase.Web/wwwroot/components/footer-admin.html`
- reference: `frontend/CineBase.Web/wwwroot/js/template-loader.js:65`
- early return su admin shell pages: `frontend/CineBase.Web/wwwroot/js/template-loader.js:57-62`

### 4.2 Componenti HTML

#### `components/navbar-landing.html`

Classificazione: `attivo`

Note:

- usato dal template loader sulle pagine landing;
- contiene ancora route hardcoded, quindi contribuisce alla duplicazione della conoscenza del routing.

#### `components/footer-landing.html`

Classificazione: `attivo`

Note:

- usato dal template loader sulle pagine landing;
- stesso problema di hardcode del routing.

#### `components/footer-admin.html`

Classificazione: `morto verificato`

Note:

- vedi `AUD-TPL-002`.

## 5. Admin Shell

### 5.1 `wwwroot/js/admin-shell.js`

Classificazione complessiva: `attivo`.

Elementi attivi:

- costruzione shell admin;
- lista pagine admin;
- titoli pagina;
- active state;
- logout;
- visibilita per ruolo.

Fragilita rilevata:

- contiene un altro inventario delle pagine admin;
- contribuisce alla duplicazione del routing insieme a `Program.cs`, `routes.js`, `template-loader.js` e `api.js`.

#### Finding AUD-ADMIN-001

Tipo: duplicazione routing admin

Classificazione: `attivo`

Descrizione:

La conoscenza delle route admin e distribuita tra piu file, con rischio di drift.

Riferimenti:

- `frontend/CineBase.Web/wwwroot/js/admin-shell.js:26-38`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js:57`
- `frontend/CineBase.Web/wwwroot/js/api.js:47-60`
- `frontend/CineBase.Web/Program.cs:62-72`

## 6. API/Auth Layer

### 6.1 `wwwroot/js/api.js`

Classificazione complessiva: `attivo` con una ridondanza probabile.

Elementi attivi:

- `API_BASE_URL = '/api'`
- `apiFetch`
- wait su RouteGuard
- auth retry con refresh
- controllo accesso admin area

Elemento probabilmente ridondante:

- `API.getAccountSecurity()`

#### Finding AUD-API-001

Tipo: metodo ridondante

Classificazione: `probabilmente morto`

Descrizione:

Il consumer reale del profilo usa `Auth.getAccountSecurity()`, non `API.getAccountSecurity()`.

Riferimenti:

- consumer reale: `frontend/CineBase.Web/wwwroot/js/pages/profilo.js:527`
- wrapper Auth: `frontend/CineBase.Web/wwwroot/js/auth.js:338-345`

### 6.2 `wwwroot/js/auth.js`

Classificazione complessiva: `attivo` con un piccolo fallback legacy intenzionale.

Elemento da notare:

- `deviceId = 'web-default'` quando esiste solo un vecchio refresh token senza device id persistito.

#### Finding AUD-AUTH-001

Tipo: fallback legacy intenzionale

Classificazione: `compat layer temporaneo`

Descrizione:

Il fallback `web-default` sembra servire solo sessioni/browser gia esistenti e non e un refuso casuale.

Riferimenti:

- `frontend/CineBase.Web/wwwroot/js/auth.js:34-39`

## 7. Page Scripts

Classificazione generale: tutti i page script risultano `attivi` come file, ma alcuni contengono ancora `compat layer temporaneo`.

### 7.1 Script con parsing legacy ancora presente

- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`

#### Finding AUD-PAGES-001

Tipo: parsing legacy mantenuto

Classificazione: `compat layer temporaneo`

Descrizione:

Questi script leggono ancora sia query legacy sia route params canonici per supportare il cutover e i redirect storici.

Riferimenti:

- `scheda-film.js:109-113`
- `acquista.js:29-31`
- `pagamento.js:18-20`
- `esito-acquisto.js:18-24`

## 8. File Shared JS: copertura

Tutti i file shared JS inventariati risultano referenziati da almeno una pagina HTML, ad eccezione dei problemi gia classificati come reference fantasma o export non usati.

File coperti e attivi come asset:

- `routes.js`
- `route-guard.js`
- `api.js`
- `auth.js`
- `template-loader.js`
- `navbar.js`
- `admin-shell.js`
- `utils.js`
- `tailwind-config.js`
- `theme.js`
- `form-handlers.js`
- `geolocation-preferences.js`
- `date-rail.js`
- `legal-config.js`
- `cookie-banner.js`

## 9. Duplicazioni e punti di drift

### Finding AUD-DRIFT-001

Tipo: duplicazione strutturale

Classificazione: `attivo`

Descrizione:

L'inventario delle route pagina e duplicato almeno tra:

- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`

Impatto:

- maggiore rischio di drift;
- maggiore costo di manutenzione;
- piu difficile capire cosa sia canonico e cosa sia solo compat.

### Finding AUD-DRIFT-002

Tipo: hardcode HTML

Classificazione: `attivo`

Descrizione:

Molti link restano hardcoded negli HTML/componenti invece di essere derivati da `Routes`, quindi il router JS non e ancora l'unica sorgente di verita lato frontend.

## 10. Decisioni consigliate e stato di esecuzione

1. Completato il cleanup del morto verificato:
   - `template-loader.js` tratta ora `/admin` e le route admin legacy/canoniche come `admin shell` e non cerca più `navbar-admin.html` o `footer-admin.html`;
   - `frontend/CineBase.Web/wwwroot/components/footer-admin.html` è stato rimosso come file orfano.
2. Completato il cleanup dei candidati probabilmente morti a basso rischio:
   - rimossi gli export pubblici non consumati in `routes.js` (`buildUrl`, `LEGACY_PATHS`, `CANONICAL`, `LEGACY_TO_NAME`);
   - rimossi gli eventi `routeguard:*` senza listener;
   - rimosso `API.getAccountSecurity()` perché il consumer reale usa `Auth.getAccountSecurity()`.
3. Completato il refactor minimo di `Program.cs`, senza cambiare comportamento:
   - mapping pagina raggruppati tramite `MapPages(...)`;
   - separazione più leggibile tra superfici pubbliche, utility/auth, checkout e admin.
4. Rimandato intenzionalmente, dopo decisione esplicita, il riesame dei fallback server-side senza ID:
   - `/film`
   - `/prenotazione/posti`
   - `/prenotazione/pagamento`
   - `/prenotazione/esito`
5. Da rivalutare in una fase successiva:
   - riduzione del parsing legacy nei page script;
   - phase-out progressivo del compat layer globale.

## 11. Conclusione

Conclusione dell'audit frontend `FASE 4.1`:

- il frontend non è in uno stato di codice morto diffuso;
- il compat layer esiste ancora per una ragione e non va smontato senza strategia;
- il piccolo set di cleanup chiaramente verificato è stato applicato senza regressioni;
- il principale miglioramento architetturale successivo resta il consolidamento del routing e la riduzione delle duplicazioni, non la sola cancellazione di metodi o file.
