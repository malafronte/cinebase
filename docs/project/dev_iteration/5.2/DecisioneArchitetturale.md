# Decisione Architetturale - Iterazione 5.2

Data: 2026-05-16

## Scopo

Fissare in modo esplicito le decisioni architetturali della 5.2 su:

- modello di comunicazione frontend/backend;
- contratto runtime frontend/backend e topologie supportate;
- rimozione del compat layer legacy;
- ruolo futuro di `frontend/CineBase.Web`;
- strategia SEO compatibile con possibili deploy su Vercel o Cloudflare.

## Contesto

La 5.1 ha portato il progetto a uno stato funzionante ma ancora ibrido:

- URL canoniche introdotte;
- namespace API `/api` introdotto;
- compat layer legacy ancora presente;
- frontend hosted ASP.NET Core promosso come target operativo di fine iterazione;
- SEO detail dipendente da rendering server-assisted nel `Program.cs` del frontend hosted.

Il target chiarito dal committente per la 5.2 è però diverso:

- architettura più API-first;
- frontend statico o static-first;
- browser che parla direttamente al backend come modello canonico;
- nessuna esigenza di mantenere retrocompatibilità pubblica con il legacy pre-5.1;
- deploy edge/static su Vercel o Cloudflare da considerare opzione reale.

## Decisione 1 - Modello canonico di comunicazione

Il modello canonico della 5.2 è:

- browser -> frontend statico per pagine e asset del sito;
- browser -> backend diretto per `/api/*` e `/media/*`.

Il same-origin via proxy o edge rewrite resta supportato come opzione infrastrutturale, ma non è più il modello architetturale di riferimento.

### Diagramma canonico

```mermaid
flowchart LR
  B[Browser] --> F[Frontend statico]
  B --> A[Backend API /api]
  B --> M[Backend media /media]
```

## Decisione 2 - Backend canonical-only

Il backend deve convergere a queste superfici canoniche:

- `/api/*` per le API browser-consumate;
- `/media/*` per gli asset media pubblici;
- endpoint tecnici esterni fuori da questi namespace solo se richiesto da provider esterni reali.

Conseguenza:

- gli alias root legacy introdotti o mantenuti in 5.1 devono essere rimossi;
- il frontend non deve più appoggiarsi a path legacy o root alias per funzionare.

## Decisione 3 - Frontend canonical-only

Il frontend deve usare e riconoscere solo:

- URL pagina canoniche;
- `apiBaseUrl` e `mediaBaseUrl` esplicite;
- nessun mapping runtime di pagine `.html` legacy;
- nessuna promozione query -> path per compatibilità storica.

Conseguenza:

- il compat layer di `routes.js` e del frontend hosted deve essere rimosso;
- il concetto di "legacy accettato per prudenza di migrazione" non fa più parte del target prodotto 5.2.

## Decisione 4 - Ruolo target di `frontend/CineBase.Web`

`frontend/CineBase.Web` non è più il proxy applicativo del prodotto.

Il suo ruolo target è:

- host minimale per sviluppo locale e smoke test;
- eventuale static host canonico per test funzionali;
- contenitore del frontend buildato.

Non deve più essere il punto strutturale in cui vivono:

- proxy `/api/*` e `/media/*`;
- redirect legacy `.html`;
- SEO request-time obbligatoria per la produzione.

## Decisione 5 - Strategia SEO canonica, edge-compatible

La strategia SEO canonica della 5.2 è provider-agnostic e compatibile con Vercel/Cloudflare senza dipendere da SSR hosted-only.

### 5.1 Principio generale

La SEO di produzione non deve dipendere da rendering request-time nel `Program.cs` del frontend hosted.

La strategia scelta è:

- pagine pubbliche statiche con metadata curati per le superfici non dipendenti da dati dinamici forti;
- generazione statica in pipeline di `robots.txt` e `sitemap.xml`;
- prerender build-time delle superfici detail pubbliche ad alto valore;
- idratazione client successiva per aggiornare i dati runtime.

### 5.2 Superfici indicizzabili target

Le superfici pubbliche indicizzabili restano:

- `/`
- `/programmazione`
- `/cinema`
- `/film/{idSlug}`
- `/cinema/{idSlug}`
- `/privacy`
- `/cookie`
- `/termini-e-condizioni`

Le superfici non indicizzabili restano tali:

- auth;
- account;
- checkout;
- admin/backoffice;
- callback tecniche.

### 5.3 Strategia per `robots.txt` e `sitemap.xml`

Decisione:

- `robots.txt` e `sitemap.xml` diventano artefatti statici generati in pipeline build/deploy;
- non devono più essere generati soltanto dal frontend hosted ASP.NET Core;
- la pipeline deve usare il dominio frontend canonico per costruire gli URL di sitemap.

### 5.4 Strategia per `/film/{idSlug}` e `/cinema/{idSlug}`

Decisione:

- i detail pubblici devono avere un primo HTML SEO-utile anche in hosting statico/edge;
- la soluzione canonica 5.2 è il prerender build-time, non il rendering request-time del host ASP.NET Core;
- il prerender deve generare almeno:
  - `title`
  - `meta description`
  - canonical
  - metadata social
  - JSON-LD
  - preface HTML minimo utile al crawler

Dopo il primo rendering statico, il client mantiene la responsabilità di idratare i dati runtime aggiornati.

### 5.5 Perché è stata scelta questa strategia

Perché è la più coerente con tutti i vincoli insieme:

- compatibile con Vercel e Cloudflare;
- non obbliga a tenere un runtime .NET pubblico per servire SEO;
- non richiede di legarsi a runtime edge proprietari o provider-specifici;
- produce artefatti deterministici e verificabili in CI/CD;
- evita che la SEO pubblica sparisca nel passaggio da hosted a static/edge.

### 5.6 Strategia preview environments

Per i deploy preview dinamici su Vercel/Cloudflare la regola è diversa dalla produzione.

Decisione:

- i preview deploy devono essere `noindex` di default;
- la pipeline preview deve generare `robots.txt` con `Disallow: /`;
- i preview non devono essere considerati fonte canonica di sitemap pubblica;
- l'obiettivo del preview è verifica funzionale, non indicizzazione.

Questo evita che URL effimere o instabili entrino nell'indice.

Dettaglio operativo dedicato:

- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`

### 5.7 Edge rewrite: ruolo rispetto alla SEO

I rewrites edge same-origin possono restare utili, ma non sono la base della strategia SEO.

La SEO deve restare valida anche senza:

- reverse proxy ASP.NET Core;
- rendering request-time lato frontend hosted;
- runtime edge custom per il primo HTML.

## Decisione 6 - Contratto runtime target

La 5.2 fissa come contratto runtime target del frontend queste tre chiavi:

- `apiBaseUrl`;
- `mediaBaseUrl`;
- `deploymentMode`.

Regole vincolanti:

- `apiBaseUrl` e `mediaBaseUrl` devono poter puntare in modo esplicito all'origine backend canonica, senza assumere il same-origin come semantica implicita di prodotto;
- `deploymentMode` deve distinguere almeno tra `direct-backend` ed `edge-rewrite`;
- `same-origin-proxy` non fa più parte del contratto runtime attuale; il runtime condiviso usa `direct-backend` come semantica primaria;
- i path relativi `/api` e `/media` restano ammessi solo quando esiste una rewrite edge dichiarata e documentata tramite `deploymentMode = 'edge-rewrite'`.

Sul backend la configurazione target deve essere separata in modo esplicito:

- `FRONTEND_PUBLIC_BASE_URL` per link, email, ticket, redirect utente e ritorni browser;
- `CORS_ALLOWED_ORIGINS` per la allowlist delle origini browser che chiamano direttamente il backend.

Conseguenza:

- `FRONTEND_BASE_URL` non deve più restare la variabile unica che guida insieme link generation e CORS.

Dettaglio operativo dedicato:

- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`

## Decisione 7 - Topologie supportate

La 5.2 documenta esplicitamente tre topologie supportate:

1. locale sviluppo API-first;
2. produzione frontend statico + backend diretto;
3. preview edge con rewrite opzionale e `noindex`.

Regole guida:

- la topologia canonica di prodotto è la numero 2;
- la topologia numero 1 serve a rendere il direct-to-backend normale già in sviluppo;
- la topologia numero 3 serve a rendere praticabili preview Vercel/Cloudflare senza promuovere il rewrite edge a modello architetturale primario.

Esempi di configurazione per ciascun ambiente:

- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`

## Alternative considerate e scartate

### A. Mantenere il rendering SEO request-time nel frontend hosted

Scartata come strategia canonica perché:

- non è compatibile in modo naturale con deploy statici/edge;
- lascia la SEO dipendente da `frontend/CineBase.Web/Program.cs`;
- perpetua la complessità introdotta dalla 5.1.

### B. Accettare detail pubblici completamente client-rendered

Scartata come strategia canonica perché:

- riduce la qualità del primo HTML per crawler e condivisioni;
- vanifica parte del lavoro SEO delle fasi 5 e 6 della 5.1.

### C. Rendere obbligatorio l'edge rendering provider-specifico

Scartata come strategia canonica perché:

- lega l'architettura a runtime e capability specifiche della piattaforma;
- complica la portabilità tra Vercel e Cloudflare;
- aggiunge complessità operativa non necessaria per la 5.2.

## Conseguenze pratiche

La 5.2 dovrà quindi produrre questi risultati concreti:

1. rimozione del proxy applicativo da `frontend/CineBase.Web/Program.cs`;
2. rimozione totale del compat layer legacy frontend e backend;
3. configurazione CORS esplicita e separata dalla link generation frontend;
4. `runtime-config.js` orientato al direct-to-backend come modello canonico;
5. pipeline SEO che generi `robots.txt`, `sitemap.xml` e prerender detail;
6. preview deploy `noindex` di default;
7. deploy edge come opzione reale senza regressione SEO strutturale.

## Tabella decisionale sintetica

| Ambito | Decisione canonica 5.2 |
| --- | --- |
| Chiamate API browser | dirette al backend |
| Proxy same-origin | opzionale, non canonico |
| Compat layer legacy | da rimuovere completamente |
| `frontend/CineBase.Web` | host minimale/dev host |
| `robots.txt` / `sitemap.xml` | generazione statica in pipeline |
| Detail SEO `/film` e `/cinema` | prerender build-time |
| Preview Vercel/Cloudflare | `noindex` |
| Produzione edge/static | supportata con SEO edge-compatible |

## Riferimenti

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- [Tutorial confronto architetturale CineBase 5.1 vs 5.2 API-first vs SPA React](../../../tutorials/TUTORIAL_CONFRONTO_ARCHITETTURA_CINEBASE_API_FIRST_VS_SPA_REACT.md)
- `frontend/CineBase.Web/Program.cs`
- `backend/FilmAPI/Program.cs`
