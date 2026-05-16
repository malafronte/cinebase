# Q&A - Program.cs, compat layer, proxy e deploy edge

Data: 2026-05-16

## Contesto

Questo documento raccoglie in forma strutturata le domande emerse sul frontend hosted `CineBase.Web`, sullo stato reale del compat layer legacy, sul funzionamento del proxy verso il backend e su come impostare un eventuale deploy su piattaforme edge/static come Cloudflare Pages o Vercel.

L'obiettivo e chiarire:

- se `frontend/CineBase.Web/Program.cs` possa essere rifattorizzato in modo piu pulito;
- se il frontend legacy sia ancora supportato oppure no;
- cosa succede davvero alle chiamate `/api` e `/media` nel deployment hosted corrente;
- come cambia il quadro in un deploy edge/static;
- quali sono oggi i gap residui per un cutover edge reale orientato alla SEO.

## Domanda 1

### E possibile migliorare `frontend/CineBase.Web/Program.cs` in modo che non ci siano tanti metodi e classi definite nel Program, ma si abbia una struttura del codice piu pulita?

### Risposta breve

Si. Il file si puo migliorare in modo sensibile senza cambiare comportamento runtime.

### Stato attuale

Oggi `frontend/CineBase.Web/Program.cs` ha contemporaneamente responsabilita molto diverse tra loro:

- bootstrap e configurazione `HttpClient` verso il backend;
- middleware di redirect legacy `.html` -> URL canoniche;
- mapping esplicito delle route pagina;
- generazione di `robots.txt` e `sitemap.xml`;
- reverse proxy `/api/*` e `/media/*`;
- rendering SEO server-assisted delle superfici detail;
- helper string/HTML per manipolare i template;
- DTO e record locali usati dal rendering SEO.

Esempi nel file corrente:

- bootstrap e `HttpClient`: `frontend/CineBase.Web/Program.cs:7-25`
- redirect legacy: `frontend/CineBase.Web/Program.cs:30-39`
- mapping route pagina: `frontend/CineBase.Web/Program.cs:49-92`
- `robots.txt` e `sitemap.xml`: `frontend/CineBase.Web/Program.cs:45-47`, `143-208`
- proxy `/api` e `/media`: `frontend/CineBase.Web/Program.cs:43-44`, `255-309`
- redirect legacy dinamici e query -> path: `frontend/CineBase.Web/Program.cs:312-397`
- rendering SEO detail: `frontend/CineBase.Web/Program.cs:399-524`
- helper HTML: `frontend/CineBase.Web/Program.cs:710-827`
- DTO/record locali: `frontend/CineBase.Web/Program.cs:829-869`

### Problema reale

Il problema principale non e semplicemente il numero di metodi.

Il problema vero e che `Program.cs` oggi funge allo stesso tempo da:

- composition root;
- page router;
- legacy redirector;
- reverse proxy;
- SEO renderer;
- sitemap generator;
- contenitore di contratti/DTO.

Inoltre le route sono descritte in piu punti diversi della codebase:

- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `frontend/CineBase.Web/edge/routes-manifest.json`

Questa e la principale fonte di possibile drift.

### Direzione di refactor consigliata

La strada migliore non e una riscrittura pesante, ma un refactor incrementale e minimale.

Conviene:

- lasciare `Program.cs` come file di bootstrap;
- estrarre la definizione del catalogo route in un file dedicato;
- estrarre la logica proxy in extension o helper dedicati;
- estrarre redirect legacy, sitemap e rendering SEO in componenti separati;
- spostare DTO e record fuori da `Program.cs`.

Una possibile forma target e la seguente:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBackendProxy(builder.Configuration);
builder.Services.AddSeoRendering();

var app = builder.Build();

app.UseLegacyPageRedirects();
app.UseStaticFiles();

app.MapBackendProxyRoutes();
app.MapSeoInfrastructure();
app.MapFrontendPages(FrontendPageCatalog.All);

app.Run();
```

### Struttura file consigliata

```text
frontend/CineBase.Web/
|- Program.cs
|- Hosting/
|  |- BackendProxyExtensions.cs
|  |- LegacyRedirects.cs
|  |- FrontendPageCatalog.cs
|- Seo/
|  |- SeoPageRenderer.cs
|  |- SitemapGenerator.cs
|  |- HtmlSeoTransformer.cs
|- Contracts/
   |- FilmSeoPayload.cs
   |- CinemaScheduleSeoPayload.cs
```

### Diagramma responsabilita target

```mermaid
flowchart TD
  P[Program.cs] --> R[FrontendPageCatalog]
  P --> L[LegacyRedirects]
  P --> X[BackendProxy]
  P --> S[SeoPageRenderer]
  S --> H[HtmlSeoTransformer]
  S --> M[SitemapGenerator]
```

### Benefici del refactor

- `Program.cs` torna leggibile come entry point;
- le responsabilita diventano piu isolate;
- si riduce il rischio di rompere routing, SEO e proxy toccando lo stesso file;
- i test futuri possono agganciarsi meglio ai moduli dedicati;
- si riduce il rischio di incoerenze tra hosted mode e deploy edge.

### Raccomandazione pratica

Questo refactor ha senso, ma andrebbe fatto in una fase dedicata, con regressioni controllate da smoke test e senza cambiare la semantica delle route.

In particolare sarebbe opportuno mantenere invariati:

- i mapping canonici delle pagine;
- i redirect legacy `.html`;
- il comportamento del proxy `/api` e `/media`;
- il rendering SEO server-assisted per `/film/{idSlug}` e `/cinema/{idSlug}`.

## Domanda 2

### Dobbiamo ancora supportare il frontend legacy oppure ora il compat layer e stato del tutto eliminato e gestiamo solo le URL canoniche?

### Risposta breve

No, il compat layer non e stato eliminato del tutto.

Le URL canoniche sono la forma ufficiale e da usare internamente, ma il layer legacy e ancora attivo ed e stato mantenuto intenzionalmente.

### Stato reale attuale

La situazione attuale e questa:

| Ambito | Stato canonico | Legacy ancora attivo | Riferimenti |
| --- | --- | --- | --- |
| Pagine frontend | Si | Si, redirect 301 da `.html` | `frontend/CineBase.Web/Program.cs:30-39`, `312-349` |
| Routing JS | Si | Si, mapping legacy -> canonical | `frontend/CineBase.Web/wwwroot/js/routes.js:69-109` |
| API backend | Si, sotto `/api` | Si, alias root legacy | `backend/FilmAPI/Program.cs:227-287` |

### Cosa significa in pratica

Oggi il sistema si comporta cosi:

- il frontend nuovo genera e usa URL canoniche pulite;
- le vecchie pagine `.html` sono ancora accettate in ingresso e vengono redirette con `301`;
- il backend continua a esporre sia le API canoniche sotto `/api`, sia gli alias legacy in root;
- alcuni fallback tecnici restano presenti per non rompere link o flussi esistenti.

### Esempi concreti di compat layer ancora attivo

#### Redirect legacy lato frontend hosted

`frontend/CineBase.Web/Program.cs` continua a intercettare URL legacy come:

- `/index.html`
- `/programmazione.html`
- `/scheda-film.html`
- `/my-cinemas.html`
- `/dashboard.html`
- `/validazione-biglietti.html`

e a redirigerle verso:

- `/`
- `/programmazione`
- `/film`
- `/cinema`
- `/admin`
- `/admin/biglietti/validazione`

Il mapping e implementato in `TryGetLegacyPageRedirect(...)`:

- `frontend/CineBase.Web/Program.cs:312-349`

#### Compat layer nel router JavaScript

`frontend/CineBase.Web/wwwroot/js/routes.js` mantiene ancora il mapping tra path legacy e route name canonici:

- `frontend/CineBase.Web/wwwroot/js/routes.js:69-98`

Questo serve a rendere tollerante il frontend se entra ancora traffico su vecchie URL.

#### Alias API legacy nel backend

Il backend espone sia:

- namespace canonico `/api`: `backend/FilmAPI/Program.cs:227-257`
- alias legacy root: `backend/FilmAPI/Program.cs:259-287`

Quindi oggi convivono entrambe le forme.

### Perche non e stato eliminato subito

Il compat layer non e rimasto per sbaglio. E una decisione esplicita di stabilizzazione post-cutover hosted.

La documentazione di progetto dice chiaramente che:

- il cutover approvato e il frontend hosted ASP.NET Core con proxy same-origin;
- il compat layer va mantenuto nella prima finestra di stabilizzazione;
- il phase-out deve essere graduale;
- i redirect `.html` sono l'ultimo strato da rimuovere.

Riferimenti:

- `docs/project/status.md:230-239`
- `frontend/CineBase.Web/edge/README.md:55-59`

### Ordine corretto di phase-out

L'ordine gia documentato e il seguente:

1. rimuovere prima gli alias API root legacy;
2. poi rivalutare fallback senza identificativo e parsing query legacy non piu usati;
3. mantenere piu a lungo i redirect `301` dalle `.html`.

### Perche lasciare piu a lungo i redirect `.html`

I redirect `.html` sono il layer meno costoso e piu utile per:

- link esterni storici;
- bookmark utenti;
- vecchi riferimenti condivisi;
- rollback controllati;
- transizione SEO morbida.

### Conclusione

La risposta netta e questa:

- le URL canoniche sono il formato ufficiale;
- il legacy e ancora supportato;
- il compat layer esiste ancora ed e intenzionale;
- non siamo ancora in uno stato "canonical only".

## Domanda 3

### Riguardo ai meccanismi di proxy implementati nel frontend non ho ben capito cosa e come viene effettuato il proxy. Riguardo a `/media` e `/api` il frontend cosa fa, effettua proxy? Le chiamate fetch API del frontend raggiungono direttamente il backend `backend/FilmAPI/Program.cs` oppure vengono proxate dal frontend?

### Risposta breve

Nel deployment hosted corrente, il frontend fa davvero da reverse proxy per le richieste browser verso `/api/*` e verso la lettura di `/media/*`.

Quindi, di default:

- il browser parla con il frontend hosted `CineBase.Web`;
- `CineBase.Web` inoltra la richiesta al backend `FilmAPI`;
- il browser non parla direttamente con l'origine backend, salvo configurazione runtime diversa.

## 3.1 Runtime frontend: configurazione di default

La configurazione runtime di default del frontend e:

- `apiBaseUrl = '/api'`
- `mediaBaseUrl = '/media'`
- `deploymentMode = 'same-origin-proxy'`

Riferimento:

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js:1-5`

La logica che normalizza e usa questi valori sta nello stesso file:

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js:20-35`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js:83-113`

### Implicazione pratica

Se il browser esegue il frontend hosted, allora le chiamate vengono costruite tipicamente come:

- `/api/films`
- `/api/auth/login`
- `/api/checkout/orders`
- `/media/covers/...`

## 3.2 Come il frontend costruisce le chiamate API

Il file `frontend/CineBase.Web/wwwroot/js/api.js` usa come base `/api`:

- `frontend/CineBase.Web/wwwroot/js/api.js:1-9`

La `apiFetch(...)` esegue poi le fetch verso `buildApiRequestUrl(endpoint)`:

- `frontend/CineBase.Web/wwwroot/js/api.js:119-153`

Anche `auth.js` usa la stessa logica per le chiamate auth:

- `frontend/CineBase.Web/wwwroot/js/auth.js:1-9`
- `frontend/CineBase.Web/wwwroot/js/auth.js:147-153`
- `frontend/CineBase.Web/wwwroot/js/auth.js:213-217`

### Esempi concreti

- login: `/api/auth/login`
- refresh token: `/api/auth/refresh`
- profilo: `/api/profilo`
- catalogo film: `/api/films`
- validazione ticket: `/api/admin/tickets/validate/...`

## 3.3 Dove avviene il proxy nel frontend hosted

Il frontend hosted registra esplicitamente due route di proxy:

- `frontend/CineBase.Web/Program.cs:43`
- `frontend/CineBase.Web/Program.cs:44`

In particolare:

- `/api/{**path}` con tutti i principali metodi HTTP;
- `/media/{**path}` in `GET` e `HEAD`.

Entrambe passano per `ProxyBackendRequestAsync`:

- `frontend/CineBase.Web/Program.cs:255-297`

### Cosa fa `ProxyBackendRequestAsync`

La funzione:

- crea un `HttpClient` verso il backend configurato;
- ricostruisce la request upstream con method, path e query string originali;
- copia gli header della request, escludendo gli header hop-by-hop;
- copia il body per le richieste non `GET`/`HEAD`;
- invia la richiesta al backend reale;
- copia status code, header e body della risposta upstream nella risposta verso il browser.

Gli header hop-by-hop esclusi sono gestiti da:

- `frontend/CineBase.Web/Program.cs:299-309`

### Diagramma del proxy API in hosted mode

```mermaid
sequenceDiagram
  participant Browser
  participant Frontend as Frontend ASP.NET Core
  participant Backend as Backend FilmAPI

  Browser->>Frontend: GET /api/films?page=1
  Frontend->>Backend: GET /api/films?page=1
  Backend-->>Frontend: 200 application/json
  Frontend-->>Browser: 200 application/json
```

### Diagramma del proxy media in hosted mode

```mermaid
sequenceDiagram
  participant Browser
  participant Frontend as Frontend ASP.NET Core
  participant Backend as Backend FilmAPI

  Browser->>Frontend: GET /media/covers/poster.jpg
  Frontend->>Backend: GET /media/covers/poster.jpg
  Backend-->>Frontend: file stream
  Frontend-->>Browser: file stream
```

## 3.4 Il backend cosa espone realmente

Nel backend, il namespace canonico viene montato sotto `/api`:

- `backend/FilmAPI/Program.cs:227-257`

e vengono mappati anche gli alias legacy root:

- `backend/FilmAPI/Program.cs:259-287`

### Il caso specifico di `/media`

Gli endpoint media sono definiti in:

- `backend/FilmAPI/Endpoints/MediaEndpoints.cs:8-42`

La definizione crea un gruppo `/media`:

- `backend/FilmAPI/Endpoints/MediaEndpoints.cs:10`

Dato che il backend li monta sia dentro `api.MapMediaEndpoints()` sia dentro `app.MapMediaEndpoints()`, oggi esistono entrambe le forme:

- canonica: `/api/media/...`
- legacy: `/media/...`

Riferimenti:

- `backend/FilmAPI/Program.cs:233`
- `backend/FilmAPI/Program.cs:263`

## 3.5 Distinzione importante: lettura media vs upload media

Qui c'e un dettaglio architetturalmente importante.

### Lettura media

Per mostrare immagini e asset media, il frontend usa URL costruite a partire da `mediaBaseUrl`:

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js:54-81`

Le pagine che risolvono copertine usano `buildMediaUrl(...)`, ad esempio:

- `frontend/CineBase.Web/wwwroot/js/pages/home.js:88`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js:585`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js:764`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js:619`
- `frontend/CineBase.Web/wwwroot/js/pages/films.js:35`

Nel deployment hosted standard, questo significa che il browser chiede al frontend hosted URL come:

- `/media/...`

e il frontend le proxa al backend.

### Upload media

L'upload copertine nel frontend non passa da `/media/...` diretto, ma da `buildApiRequestUrl('/media/covers')`:

- `frontend/CineBase.Web/wwwroot/js/api.js:307-324`

Quindi, nel caso standard hosted, il browser chiama:

- `/api/media/covers`

e il frontend hosted proxa poi verso il backend.

### Conclusione sulla distinzione

| Caso | URL lato browser | Primo hop | Destinazione finale |
| --- | --- | --- | --- |
| API JSON | `/api/...` | frontend hosted | backend |
| Auth | `/api/auth/...` | frontend hosted | backend |
| Upload cover | `/api/media/covers` | frontend hosted | backend |
| Media read | `/media/...` | frontend hosted | backend |

## 3.6 Le fetch del frontend raggiungono direttamente il backend oppure no?

### In modalita hosted standard

No, non direttamente.

Di default il browser chiama il frontend hosted, che poi fa proxy verso il backend.

### In modalita origini separate

Si, possono raggiungere direttamente il backend, ma solo se si cambia la configurazione runtime del frontend.

Questo e previsto e documentato.

Esempio riportato nelle note edge:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'https://backend.example.com/api',
    mediaBaseUrl: 'https://backend.example.com/media',
    deploymentMode: 'separate-origins'
  };
</script>
<script src="/js/runtime-config.js"></script>
```

Riferimento:

- `frontend/CineBase.Web/edge/README.md:23-34`

In questo scenario il browser puo parlare direttamente con il backend.

### Diagramma modalita direct-to-backend

```mermaid
sequenceDiagram
  participant Browser
  participant Backend as Backend FilmAPI

  Browser->>Backend: GET https://backend.example.com/api/films
  Backend-->>Browser: 200 application/json
```

## 3.7 CORS e autenticazione: cosa cambia se il browser parla direttamente col backend

Il backend e gia preparato per origini frontend configurabili tramite CORS.

Riferimenti:

- policy CORS: `backend/FilmAPI/Program.cs:103-114`
- risoluzione origini ammesse: `backend/FilmAPI/Program.cs:300-346`

Le variabili rilevanti sono:

- `FRONTEND_BASE_URL`
- `FRONTEND_ALLOWED_ORIGINS`

### Perche questo e importante

L'autenticazione frontend non si basa su cookie server-side impliciti, ma su bearer token gestiti dal frontend JavaScript.

Riferimenti:

- storage token in `localStorage`: `frontend/CineBase.Web/wwwroot/js/auth.js:61-67`
- refresh token lato JS: `frontend/CineBase.Web/wwwroot/js/auth.js:206-229`
- header `Authorization` nelle fetch: `frontend/CineBase.Web/wwwroot/js/api.js:135-138`

Quindi una modalita cross-origin e tecnicamente fattibile, ma richiede CORS corretti.

### Perche il same-origin proxy e comodo

Il same-origin proxy riduce complessita perche:

- evita quasi tutti i problemi CORS lato browser;
- mantiene stabili gli URL `/api` e `/media`;
- rende coerente la stessa build frontend tra hosted mode ed edge mode;
- evita di spargere l'host backend nei file frontend pubblici.

## Domanda 4

### Se volessi passare a un deployment su Cloudflare o su Vercel come dovrei fare?

### Risposta breve

Il repository e gia predisposto per un deploy edge/static su Cloudflare Pages o Vercel, ma oggi questo target e documentato come supportato per preview, staging o follow-up tecnico, non ancora come cutover pubblico finale orientato alla piena parita SEO.

## 4.1 Stato progettuale attuale

La decisione operativa a fine iterazione 5.1 e:

- target produttivo approvato: frontend hosted su ASP.NET Core con proxy same-origin `/api` e `/media`;
- target edge/static: predisposto e funzionante per preview o deploy tecnico;
- cutover edge pubblico SEO-sensitive: non ancora approvato.

Riferimenti:

- `docs/project/status.md:230-239`
- `frontend/CineBase.Web/edge/README.md:48-53`

## 4.2 Artefatti gia pronti nel repository

La cartella `frontend/CineBase.Web/edge/` contiene gia gli artefatti per il deploy edge:

- `_redirects`
- `vercel.json`
- `routes-manifest.json`
- `README.md`

Riferimento:

- `frontend/CineBase.Web/edge/README.md:5-9`

## 4.3 Flusso edge/static previsto

Il modello architetturale atteso per Cloudflare/Vercel e questo:

```mermaid
flowchart LR
  U[Browser] --> E[Cloudflare Pages o Vercel]
  E -->|rewrite pagine canoniche| S[Asset statici frontend]
  E -->|rewrite /api/*| B[Backend FilmAPI]
  E -->|rewrite /media/*| B
```

In pratica:

- le pagine HTML e gli asset statici sono serviti dalla piattaforma edge;
- le richieste `/api/*` vengono riscritte verso il backend reale;
- le richieste `/media/*` vengono riscritte verso il backend reale;
- il browser continua a vedere URL same-origin relative come `/api` e `/media`.

## 4.4 Procedura pratica per Cloudflare Pages o hosting compatibile con `_redirects`

### Passi consigliati

1. pubblicare il contenuto di `frontend/CineBase.Web/wwwroot` come root statica del sito;
2. copiare `frontend/CineBase.Web/edge/_redirects` nella root del deploy;
3. sostituire `https://backend.example.com` con il dominio reale del backend;
4. lasciare `runtime-config.js` con i default `/api` e `/media`, salvo esigenze speciali;
5. sul backend impostare `FRONTEND_BASE_URL` al dominio pubblico del frontend;
6. aggiungere eventuali origini supplementari in `FRONTEND_ALLOWED_ORIGINS` se servono.

### Cosa contiene `_redirects`

Il file definisce:

- rewrites `/api/*` verso `https://backend.example.com/api/:splat`: `frontend/CineBase.Web/edge/_redirects:3`
- rewrites `/media/*` verso `https://backend.example.com/media/:splat`: `frontend/CineBase.Web/edge/_redirects:4`
- redirect 301 legacy `.html` -> canoniche: `frontend/CineBase.Web/edge/_redirects:6-33`
- rewrites canoniche -> file statici `.html`: `frontend/CineBase.Web/edge/_redirects:38-70`

### Diagramma Cloudflare-like

```mermaid
sequenceDiagram
  participant Browser
  participant Edge as Cloudflare Pages
  participant Backend as Backend FilmAPI

  Browser->>Edge: GET /api/films
  Edge->>Backend: GET https://backend.example.com/api/films
  Backend-->>Edge: 200 JSON
  Edge-->>Browser: 200 JSON
```

## 4.5 Procedura pratica per Vercel

### Passi consigliati

1. pubblicare il contenuto di `frontend/CineBase.Web/wwwroot` come output statico;
2. copiare `frontend/CineBase.Web/edge/vercel.json` nella root del deploy;
3. sostituire `https://backend.example.com` con il dominio reale del backend;
4. mantenere di default `runtime-config.js` con `/api` e `/media`;
5. configurare CORS backend con il dominio frontend pubblico.

### Cosa contiene `vercel.json`

Il file definisce:

- redirect legacy `.html` -> canoniche: `frontend/CineBase.Web/edge/vercel.json:14-155`
- rewrites `/api/:path*` verso il backend: `frontend/CineBase.Web/edge/vercel.json:156-160`
- rewrites `/media/:path*` verso il backend: `frontend/CineBase.Web/edge/vercel.json:161-164`
- rewrites delle URL canoniche verso gli HTML statici: `frontend/CineBase.Web/edge/vercel.json:165-297`

## 4.6 Flusso completo di una pagina canonica in edge mode

Esempio con `/film/123-inception`:

```mermaid
sequenceDiagram
  participant Browser
  participant Edge as Vercel o Cloudflare
  participant Static as scheda-film.html
  participant Backend as Backend FilmAPI

  Browser->>Edge: GET /film/123-inception
  Edge->>Static: rewrite a /scheda-film.html
  Static-->>Browser: HTML iniziale statico
  Browser->>Edge: GET /api/films/123/scheda
  Edge->>Backend: GET https://backend.example.com/api/films/123/scheda
  Backend-->>Edge: JSON
  Edge-->>Browser: JSON
```

Questo e il punto chiave: in edge statico la pagina continua a funzionare, ma il primo HTML non gode automaticamente dello stesso arricchimento server-assisted della modalita hosted.

## 4.7 Differenza hosted vs edge dal punto di vista SEO

### Hosted ASP.NET Core

In hosted mode, `frontend/CineBase.Web/Program.cs` puo:

- ricevere la richiesta a `/film/{idSlug}` o `/cinema/{idSlug}`;
- chiamare il backend lato server;
- iniettare title, description, canonical, Open Graph e JSON-LD nel primo HTML restituito.

Riferimenti:

- `frontend/CineBase.Web/Program.cs:399-524`
- `frontend/CineBase.Web/Program.cs:653-708`

### Edge/static puro

In edge statico puro:

- la pagina HTML viene servita come file statico;
- poi il browser esegue JS e chiama il backend;
- il primo HTML torna piu generico.

Questa limitazione e documentata esplicitamente:

- `frontend/CineBase.Web/edge/README.md:42-47`
- `frontend/CineBase.Web/edge/routes-manifest.json:353-356`

## 4.8 Limiti residui oggi per un vero cutover edge

I limiti residui sono gia stati classificati nella documentazione di progetto.

### 1. Detail SEO hosted-only

`/film/{id}` e `/cinema/{id}` in pure static mode perdono l'enrichment SEO server-assisted del primo HTML.

Classificazione attuale:

- follow-up esplicito

### 2. `robots.txt` e `sitemap.xml`

Oggi sono ancora generati dal frontend hosted ASP.NET Core:

- `frontend/CineBase.Web/Program.cs:46-47`
- `frontend/CineBase.Web/Program.cs:143-208`

Classificazione attuale:

- da chiudere prima di un cutover edge reale orientato all'indicizzazione

### 3. Promozione query -> path legacy detail

In hosted mode la promozione query -> path e piu completa; in edge statico degrada verso path canonico base con query preservata.

Classificazione attuale:

- accettata per hosted cutover;
- accettabile anche per un primo edge cutover tecnico;
- non il primo vero blocker SEO rispetto agli altri due gap.

Riferimenti documentali:

- `docs/project/status.md:221-240`
- `frontend/CineBase.Web/edge/README.md:45-53`

## 4.9 Cosa fare se si vuole davvero un cutover edge di produzione

Per un deploy edge tecnico o preview, il repository e gia pronto.

Per un deploy edge di produzione SEO-sensitive conviene prima chiudere almeno questi due follow-up:

1. generazione statica o pipeline-based di `robots.txt` e `sitemap.xml`;
2. prerender o edge rendering leggero per `/film/{id}` e `/cinema/{id}`.

### Possibili strategie future

#### Strategia A - Generazione statica in pipeline

- build del frontend statico;
- fetch dati catalogo dal backend in pipeline;
- generazione di `sitemap.xml` statica;
- eventuale generazione di detail prerenderizzati ad alto valore.

#### Strategia B - Edge rendering selettivo

- mantenere statiche le pagine normali;
- introdurre funzioni edge solo per `/film/{id}` e `/cinema/{id}`;
- far generare a runtime il primo HTML enrichito solo per le superfici SEO importanti.

#### Strategia C - Restare hosted per la produzione principale

- mantenere ASP.NET Core come target produttivo principale;
- usare Cloudflare/Vercel solo per preview, staging o ambienti secondari;
- rinviare il cutover edge a una fase SEO dedicata.

## 4.10 Raccomandazione operativa finale

Se si dovesse decidere oggi:

1. produzione immediata: restare su frontend hosted ASP.NET Core;
2. preview o staging edge: usare subito Cloudflare/Vercel con rewrites same-origin `/api` e `/media`;
3. produzione edge futura: farla solo dopo refactor del layer hosted e chiusura dei gap SEO residui.

## Domanda 5

### In base alle best practices e meglio che le fetch API nel browser chiamino direttamente `backend/FilmAPI/Program.cs` oppure e meglio la soluzione proxy `frontend/CineBase.Web/Program.cs`?

### Risposta breve

In termini di best practice generali, non esiste una regola universale valida per ogni sistema.

La scelta giusta dipende dall'architettura del prodotto, dal deployment target, dai vincoli di sicurezza, da SEO, caching, osservabilita e semplicita operativa.

Per CineBase, nello stato attuale del progetto, la soluzione migliore come default produttivo e il proxy same-origin tramite `frontend/CineBase.Web/Program.cs`.

La chiamata browser -> backend diretto resta una capacita utile e corretta in alcuni scenari, ma non e oggi la soluzione primaria piu adatta al repo.

## 5.1 Best practice generali: non esiste un vincitore assoluto

Esistono due modelli legittimi.

### Modello A - Browser -> Backend diretto

Il browser chiama direttamente l'origine API, per esempio:

- frontend: `https://www.cinebase.example`
- backend: `https://api.cinebase.example`

### Modello B - Browser -> Frontend origin -> Proxy -> Backend

Il browser parla sempre con lo stesso origin pubblico e il frontend/reverse proxy inoltra al backend:

- browser -> `https://www.cinebase.example/api/...`
- proxy -> `https://api-internal-or-backend.example/api/...`

Entrambi i modelli sono usati in produzione reale. La best practice vera e scegliere il modello che minimizza complessita e rischi per il proprio sistema.

## 5.2 Quando il backend diretto e una buona scelta

Il modello browser -> backend diretto e spesso una buona soluzione quando:

- il frontend e una SPA o app static-first senza esigenze di server composition lato frontend;
- si accetta esplicitamente una separazione netta tra origin frontend e origin API;
- il team ha una configurazione CORS chiara e stabile;
- il backend e gia esposto come prodotto API-first su dominio dedicato;
- si vuole ridurre il numero di hop intermedi;
- non serve centralizzare riscritture, header, masking di origine o logica di edge routing in un livello intermedio.

### Vantaggi del backend diretto

- architettura piu esplicita: il browser chiama l'API reale;
- meno componenti nel percorso della request;
- riduzione del lavoro del frontend server quando il frontend e puro static hosting;
- piu naturale in ecosistemi SPA/API separati;
- molto adatto se il backend e gia progettato come public API origin.

### Svantaggi del backend diretto

- richiede CORS ben configurato e mantenuto nel tempo;
- espone in modo piu diretto la topologia delle origini;
- complica i deploy in cui si vuole mantenere `/api` e `/media` sotto lo stesso origin percepito dal browser;
- puo introdurre piu varianti di configurazione runtime tra ambienti;
- rende meno immediati alcuni scenari di proxying, caching, WAF, riscritture o rate limiting centralizzato sul fronte pubblico.

## 5.3 Quando il proxy same-origin e una buona scelta

Il modello browser -> frontend/proxy -> backend e spesso la scelta migliore quando:

- si vuole offrire al browser un solo origin pubblico;
- si vuole evitare quasi tutta la complessita CORS lato applicazione;
- si vogliono URL frontend e API coesi sotto lo stesso dominio;
- il frontend hosted gia esiste e non e solo un bucket statico;
- si vogliono centralizzare rewrite, header policy, log, throttling edge o masking dell'origine backend;
- si vuole mantenere la stessa surface `/api` e `/media` in hosted mode e in edge mode.

### Vantaggi del proxy same-origin

- niente o quasi niente problemi CORS nel browser;
- URL stabili e semplici per il frontend: `/api`, `/media`;
- stessa convenzione di chiamata in locale, hosted e edge;
- migliore disaccoppiamento tra frontend pubblico e backend reale;
- facilita futura introduzione di CDN, WAF, caching, riscritture o failover senza toccare il codice client;
- molto coerente in progetti MPA/SSR/light-server-assisted dove il frontend server fa gia altro oltre a servire file statici.

### Svantaggi del proxy same-origin

- aggiunge un hop in piu;
- richiede che il livello frontend/proxy sia robusto e ben osservabile;
- se implementato male puo introdurre bug su streaming, header, upload o timeout;
- puo diventare un collo di bottiglia se il layer proxy non e dimensionato correttamente.

## 5.4 Best practice applicata a CineBase

Per CineBase non stiamo parlando di una SPA pura completamente disaccoppiata dal server frontend.

Il frontend `CineBase.Web` oggi fa gia lavori infrastrutturali importanti:

- routing canonico pagina;
- redirect legacy `.html` -> canonical;
- `robots.txt` e `sitemap.xml`;
- SEO server-assisted per detail pubblici;
- proxy `/api/*` e `/media/*`.

Riferimenti:

- `frontend/CineBase.Web/Program.cs:30-47`
- `frontend/CineBase.Web/Program.cs:143-208`
- `frontend/CineBase.Web/Program.cs:255-297`
- `frontend/CineBase.Web/Program.cs:399-524`

Questo significa che il frontend hosted non e un semplice file server passivo. E gia un runtime applicativo leggero che orchestra routing e alcune responsabilita cross-cutting.

Per questo, nel caso specifico di CineBase, il proxy same-origin non e un workaround: e una scelta architetturale coerente con il resto del sistema.

## 5.5 Perche oggi il proxy e preferibile per CineBase

### 1. Coerenza tra routing pagina e routing API

L'intera iterazione 5.1 ha separato chiaramente:

- pagine in root;
- API sotto `/api`.

Far chiamare al browser `/api/...` e `/media/...` sullo stesso origin del frontend mantiene questa separazione chiara e stabile.

### 2. Riduzione della complessita CORS

Il backend supporta CORS configurabile:

- `backend/FilmAPI/Program.cs:103-114`
- `backend/FilmAPI/Program.cs:300-346`

Ma, come best practice pratica, se non hai un motivo forte per esporre il backend come origin separato al browser, evitare CORS applicativo e quasi sempre piu semplice e robusto.

### 3. Allineamento con il runtime configurabile del frontend

Il frontend e gia stato disegnato con default same-origin:

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js:1-5`

Questa scelta rende le fetch frontend piu stabili e meno dipendenti dall'ambiente.

### 4. Coerenza con il target deploy approvato

La decisione finale di iterazione e:

- target produttivo approvato: hosted ASP.NET Core con proxy same-origin `/api` e `/media`.

Riferimenti:

- `docs/project/status.md:230-239`
- `frontend/CineBase.Web/edge/README.md:48-53`

### 5. Possibilita di mantenere la stessa semantica anche in edge mode

Gli artefatti edge sono gia costruiti per mantenere la stessa interfaccia verso il browser:

- `/api/*`
- `/media/*`

anche quando dietro non c'e `CineBase.Web`, ma Cloudflare o Vercel che fanno rewrite al backend.

Riferimenti:

- `frontend/CineBase.Web/edge/_redirects:3-4`
- `frontend/CineBase.Web/edge/vercel.json:156-164`
- `frontend/CineBase.Web/edge/routes-manifest.json:17-26`

Questo e un punto forte: il browser continua a vedere la stessa interfaccia logica anche se cambia il layer infrastrutturale dietro.

## 5.6 Quando avrebbe senso preferire il backend diretto anche in CineBase

La soluzione browser -> backend diretto avrebbe senso se in futuro si decidesse di convergere verso un modello piu API-first puro, per esempio:

- frontend completamente statico o SPA senza bisogno di server composition lato frontend;
- dismissione del layer hosted ASP.NET Core come origin pubblico;
- scelta deliberata di esporre il backend su dominio API separato stabile;
- policy CORS ormai mature e banalizzate dall'infrastruttura;
- assenza di esigenze di SEO server-assisted nel frontend hosted.

In quel caso, il runtime frontend potrebbe usare override espliciti:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'https://backend.example.com/api',
    mediaBaseUrl: 'https://backend.example.com/media',
    deploymentMode: 'separate-origins'
  };
</script>
<script src="/js/runtime-config.js"></script>
```

Riferimento:

- `frontend/CineBase.Web/edge/README.md:23-34`

Quindi la chiamata diretta non e "sbagliata". Semplicemente non e oggi il miglior default per il sistema reale che abbiamo.

## 5.7 Valutazione comparativa sintetica

| Criterio | Browser -> backend diretto | Browser -> frontend proxy |
| --- | --- | --- |
| Semplicita browser | media | alta |
| Complessita CORS | piu alta | piu bassa |
| Stabilita URL client | buona | molto alta |
| Disaccoppiamento origin backend | minore | maggiore |
| Adatto a frontend statico puro | molto | si, con rewrite edge |
| Adatto a hosted MPA/server-assisted | meno naturale | molto naturale |
| Coerenza con CineBase oggi | discreta | migliore |

## 5.8 Diagramma decisionale semplificato

```mermaid
flowchart TD
  A[Il frontend ha un runtime server-side utile?] -->|Si| B[Preferire same-origin proxy]
  A -->|No| C[Frontend statico puro o SPA]
  C --> D[Serve esporre API su origin dedicato?]
  D -->|Si| E[Browser -> backend diretto]
  D -->|No| F[Edge rewrite o proxy same-origin]
```

## 5.9 Raccomandazione finale per CineBase

Questa conclusione va letta nel contesto della 5.1, cioe del target hosted-first con compat layer e proxy same-origin ancora attivi.

Nel perimetro della 5.1, la raccomandazione era:

1. mantenere come default il modello browser -> same-origin proxy -> backend;
2. considerare il backend diretto come opzione supportata ma secondaria, utile soprattutto per deploy separati o evoluzione futura piu API-first;
3. non cambiare immediatamente il frontend per parlare direttamente col backend durante la chiusura della 5.1, per non riaprire insieme routing, compat layer, SEO hosted e topologia deploy.

### Aggiornamento successivo: direzione 5.2

Questa raccomandazione non e piu la direzione target del progetto.

Con la pianificazione della 5.2 il target architetturale e stato ridefinito in modo esplicito come:

- modello canonico browser -> backend diretto;
- frontend static-first;
- rimozione completa del compat layer legacy;
- `frontend/CineBase.Web` ridotto a host minimale/dev host;
- strategia SEO edge-compatible basata su pipeline e prerender build-time, non su same-origin proxy hosted.

Riferimenti aggiornati:

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`

## Sintesi finale

### Risposta sintetica alle cinque domande

1. `Program.cs` si puo rifattorizzare e conviene farlo, ma con approccio incrementale e senza cambiare comportamento.
2. Il compat layer non e stato eliminato: le URL canoniche sono ufficiali, ma legacy e alias API sono ancora attivi.
3. In hosted mode il frontend fa da reverse proxy reale per `/api/*` e per la lettura di `/media/*`; l'upload media passa comunque dal frontend ma tramite `/api/media/covers`.
4. Cloudflare/Vercel sono gia supportati per deploy tecnico o preview; per un vero cutover edge SEO-safe mancano ancora `robots/sitemap` statici e una strategia per l'enrichment SEO dei detail.
5. Nel contesto della 5.1 il proxy same-origin hosted era la raccomandazione operativa piu prudente; questa conclusione e stata poi superata dalla pianificazione 5.2, che fissa come target il modello API-first con browser -> backend diretto.

## Riferimenti principali

- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/_redirects`
- `frontend/CineBase.Web/edge/vercel.json`
- `frontend/CineBase.Web/edge/routes-manifest.json`
- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Endpoints/MediaEndpoints.cs`
- `docs/project/status.md`
