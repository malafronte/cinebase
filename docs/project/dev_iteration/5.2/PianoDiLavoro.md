# Piano di Lavoro - Iterazione 5.2

Autore: OpenCode

Documento operativo per portare CineBase dallo stato attuale post-5.1, ancora condizionato da compat layer legacy e runtime hosted-first, a un assetto più pulito e coerente con un obiettivo esplicitamente API-first:

- frontend static-first e deployabile su hosting edge o statico;
- backend esposto su origine API separata e stabile;
- chiamate browser dirette al backend come modello canonico;
- CORS trattato come requisito di primo livello, non come dettaglio aggirato via proxy;
- eliminazione totale del compat layer legacy e delle vecchie superfici root non canoniche.

## Premessa

Il committente ha chiarito che:

- prima della 5.1 il frontend chiamava già direttamente il backend;
- il proxy introdotto in `frontend/CineBase.Web/Program.cs` non rappresenta il target architetturale desiderato, ma una soluzione adottata nella 5.1 per un cutover hosted con compatibilità transitoria;
- il progetto non è ancora stato deployato realmente, quindi non esiste un vincolo forte di retrocompatibilità pubblica con versioni precedenti;
- l'obiettivo architetturale desiderato è andare verso un assetto più API-first, con frontend statico o static-first, dominio API separato stabile, CORS ben definiti e nessuna dipendenza strutturale dal proxy same-origin.

Conseguenza operativa:

- la 5.2 non deve ottimizzare ulteriormente il modello hosted+compat della 5.1;
- la 5.2 deve invece superarlo in modo esplicito e pianificato.

## Nota su CORS

I CORS non sono "diventati un problema" perché il backend non li supporti più.

Il backend li supporta già in `backend/FilmAPI/Program.cs:105-114`, con allowlist esplicita letta da `CORS_ALLOWED_ORIGINS` e separata da `FRONTEND_PUBLIC_BASE_URL` tramite `backend/FilmAPI/Services/FrontendEnvironment.cs`.

Il punto è un altro:

- nella 5.1 i CORS sono stati messi in secondo piano perché il target operativo era same-origin hosted con proxy `/api` e `/media`;
- nella 5.2, dato il nuovo obiettivo API-first, i CORS tornano a essere una superficie architetturale primaria e vanno riprogettati in modo esplicito, pulito e separato dalle logiche di link generation del frontend.

---

## Stato Avanzamento Fasi

| Fase | Stato | Note |
| --- | --- | --- |
| FASE 0 - Baseline 5.2 e inventario residui | **Completata** | Baseline build/test fissata, matrice residui compilata e file classificati in `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md` |
| FASE 1 - Decisione architetturale API-first e contratto runtime | **Completata** | Contratto runtime target e topologie supportate formalizzati in `DecisioneArchitetturale.md` e `FASE1_ContrattoRuntimeETopologie.md` |
| FASE 2 - Backend canonico puro `/api` e `/media` | **Completata** | Rimossi gli alias root legacy; backend canonico sotto `/api`; callback tecniche root residue documentate in `FASE2_BackendCanonicalOnly.md`; follow-up grep runtime frontend chiuso |
| FASE 3 - Frontend canonical-only e rimozione compat layer | **Completata** | Rimossi mapping `.html`, redirect legacy e parsing query storici; host frontend allineato a `404` sulle vecchie page route; dettaglio in `FASE3_FrontendCanonicalOnly.md` |
| FASE 4 - Refactor e alleggerimento di `frontend/CineBase.Web/Program.cs` | **Completata** | `Program.cs` ridotto a host minimale canonico; rimossi proxy, `robots/sitemap` hosted e SEO request-time; dettaglio in `FASE4_HostMinimaleFrontendHosted.md` |
| FASE 5 - CORS first-class e separazione configurazione frontend/backend | **Completata** | `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS` separati; test CORS/preflight verdi |
| FASE 6 - Contratto runtime corretto per `/api` e `/media` | **Completata** | `runtime-config.js` ora default `direct-backend`; `/api` e `/media` relativi solo con `deploymentMode = 'edge-rewrite'` |
| FASE 6.1 - Allineamenti applicativi e dati seed post-FASE 6 | **Completata** | Delta emersi fuori scope FASE 6 documentati in `FASE6_1_AllineamentiApplicativiESeed.md`: trailer TMDB in scheda film, semantica `In uscita` senza show, hardening `scheda-film.js`, seeder esteso a 28 giorni e rigenerazione palinsesto |
| FASE 7 - Deploy recipe Vercel/Cloudflare come opzione | **Completata** | Recipe ripetibili per produzione `direct-backend` e preview `edge-rewrite`, con preview `noindex` tecnico e smoke test compatibili con run isolati; **443/443 PASS** |
| FASE 8 - SEO/static parity senza dipendenze hosted-only | **Completata** | `robots.txt` e `sitemap.xml` build-time, prerender reale di `/film/{idSlug}` e `/cinema/{idSlug}`, preview `noindex` coerente anche dopo l'idratazione; **444/444 PASS** |
| FASE 8.1 - Fix backoffice catalogo film e KPI reali | **Completata** | `/admin/films` ripulita dal bottone `Export` inattivo, card summary riallineate a metriche reali del catalogo e smoke FE12 dedicato; **445/445 PASS** |
| FASE 9 - Test automatici e smoke multi-topologia | **Completata** | Copertura automatica riallineata a backend `/api`, CORS, generator multi-provider/multi-topologia e guardrail strutturali contro proxy legacy e alias root; **447/447 PASS** |
| FASE 10 - Documentazione finale e consuntivo 5.2 | **Completata** | `FASE10_ConsuntivoFinaleEStandardApiFirst.md`; standard API-first formalizzato, classificazione finale canonico/opzionale/rimosso e chiusura degli 8 criteri di iterazione; **447/447 PASS** |

---

## 0.1 Checklist SEO operativa 5.2

Questa checklist traduce la decisione SEO in attività verificabili distribuite lungo le fasi.

### FASE 0

- censire tutto ciò che oggi dipende da `frontend/CineBase.Web/Program.cs` per SEO o metadata iniziali;
- isolare i template HTML che dovranno essere compatibili con prerender build-time.

### FASE 1

- formalizzare che la SEO canonica non dipende più da request-time hosted;
- fissare i domini canonici di produzione e il comportamento `noindex` dei preview.

### FASE 2

- verificare che gli endpoint backend necessari al prerender siano disponibili e canonici;
- garantire che `/api` e `/media` bastino al generatore build-time senza dipendere da alias legacy.

### FASE 3

- rimuovere il compat layer frontend senza perdere le route canoniche usate dal prerender;
- mantenere la forma canonica dei detail pubblici come destinazione finale della generazione statica.

### FASE 4

- eliminare dal frontend hosted le responsabilità SEO request-time che vengono sostituite dal build-time;
- lasciare al dev host solo responsabilità minime di test o serving locale.

### FASE 5

- garantire che la pipeline di prerender possa leggere il backend canonico in ambienti build/staging/prod;
- non accoppiare la strategia SEO alla policy CORS browser.

### FASE 6

- allineare `runtime-config.js` al fatto che il primo HTML SEO-utile arriva da artefatti statici prerenderizzati;
- evitare che il runtime frontend rompa canonical o metadata costruiti in build.

### FASE 7

- documentare produzione e preview separatamente;
- garantire preview `noindex` e produzione indicizzabile;
- chiarire che eventuali rewrites edge non sono la fonte della SEO, ma solo una scelta di topologia.

### FASE 8

- implementare generazione build-time di `robots.txt` e `sitemap.xml`;
- implementare prerender build-time dei detail pubblici;
- verificare canonical, metadata social e JSON-LD sui file generati.

### FASE 9

- aggiungere smoke su artefatti statici generati;
- verificare `robots.txt` prod vs preview;
- verificare che Vercel/Cloudflare servano gli stessi artifact SEO attesi.

### FASE 10

- documentare la strategia finale come standard di progetto;
- esplicitare che hosted SEO request-time non è più il modello canonico.

---

## 1) Obiettivo Iterazione

La 5.2 deve ripulire l'assetto ibrido della 5.1 e stabilire una direzione architetturale più netta.

## 1.0 Decisione architetturale vincolante per la SEO

La 5.2 non lascia aperta la scelta SEO.

Decisione già fissata:

- la SEO di produzione non deve più dipendere dal rendering request-time di `frontend/CineBase.Web/Program.cs`;
- `robots.txt` e `sitemap.xml` devono diventare artefatti statici generati in pipeline build/deploy;
- i detail pubblici `/film/{idSlug}` e `/cinema/{idSlug}` devono avere primo HTML SEO-utile tramite prerender build-time;
- i preview deploy Vercel/Cloudflare devono essere `noindex` di default;
- i rewrites edge same-origin possono restare opzionali, ma non devono essere la base della strategia SEO.

Riferimento decisionale:

- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`

Riferimento operativo di dettaglio:

- `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
- `docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md`
- `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`
- `docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`
- `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- [Tutorial confronto architetturale CineBase 5.1 vs 5.2 API-first vs SPA React](../../../tutorials/TUTORIAL_CONFRONTO_ARCHITETTURA_CINEBASE_API_FIRST_VS_SPA_REACT.md)

### 1.1 Obiettivo principale

Portare CineBase a un modello in cui:

- il frontend è consumabile come sito statico o static-first;
- il browser chiama direttamente il backend API come comportamento canonico;
- il backend espone solo superfici canoniche, senza alias legacy root;
- il compat layer legacy viene rimosso del tutto;
- CORS, `/api` e `/media` sono definiti in modo esplicito e pulito;
- Vercel e Cloudflare diventano opzioni reali di deploy, non semplici note preparatorie.

### 1.2 Risultato finale atteso

Al termine della 5.2 il sistema dovrà avere:

- frontend canonical-only, senza redirect legacy `.html` e senza mapping legacy nel runtime JS;
- backend canonical-only sotto `/api/*`, con `/media/*` come superficie pubblica dedicata per gli asset media;
- nessun alias root legacy delle API;
- `frontend/CineBase.Web/Program.cs` ridotto a host minimale o dev host, senza responsabilità di proxy runtime applicativo;
- configurazione frontend basata su `apiBaseUrl` e `mediaBaseUrl` coerente con topologia API-first;
- configurazione backend che separa chiaramente link generation del frontend da allowlist CORS;
- recipe di deploy documentate per:
  - frontend statico + backend diretto;
  - frontend statico + edge rewrite opzionale;
- strategia chiara per `robots.txt`, `sitemap.xml` e per le superfici pubbliche che oggi dipendono dal server-assisted SEO hosted.

### 1.3 Non obiettivi

Questa iterazione non deve:

- introdurre una riscrittura completa del frontend in un nuovo framework solo per ragioni architetturali;
- conservare compatibilità legacy non richiesta dal committente;
- mantenere il proxy same-origin come requisito strutturale del prodotto finale;
- lasciare ambigua la distinzione tra configurazione di runtime del frontend e politica CORS del backend.

---

## 2) Stato reale di partenza post-5.1

## 2.1 Frontend hosted ancora carico di responsabilità

`frontend/CineBase.Web/Program.cs` oggi non fa solo da host statico, ma anche da:

- redirector legacy `.html` -> canonical: `frontend/CineBase.Web/Program.cs:30-39`, `312-349`
- reverse proxy `/api/*` e `/media/*`: `frontend/CineBase.Web/Program.cs:43-44`, `255-297`
- generatore di `robots.txt` e `sitemap.xml`: `frontend/CineBase.Web/Program.cs:45-47`, `143-208`
- renderer SEO server-assisted per detail film/cinema: `frontend/CineBase.Web/Program.cs:399-524`

Questo è uno dei principali punti di complessità accumulata.

## 2.2 Compat layer ancora presente nel frontend

Il routing frontend mantiene ancora esplicitamente il layer legacy:

- `LEGACY_TO_NAME` e `NAME_TO_LEGACY` in `frontend/CineBase.Web/wwwroot/js/routes.js:69-109`
- normalizzazione legacy -> canonical via `toCanonicalUrl(...)` in `frontend/CineBase.Web/wwwroot/js/routes.js:216-254`
- supporto a vecchie route `.html` e vecchi query parameter nei flow di dettaglio/checkout.

## 2.3 Compat layer ancora presente nel backend

Il backend oggi espone:

- namespace canonico `/api`: `backend/FilmAPI/Program.cs:227-257`
- alias root legacy: `backend/FilmAPI/Program.cs:259-287`

In particolare risultano ancora mappati anche:

- gli endpoint root legacy delle API;
- `MapMediaEndpoints()` anche fuori da `/api`;
- `/config/frontend` anche in root.

## 2.4 Runtime frontend ancora orientato al same-origin proxy

`frontend/CineBase.Web/wwwroot/js/runtime-config.js` oggi ha come default:

- `apiBaseUrl = '/api'`
- `mediaBaseUrl = '/media'`
- `deploymentMode = 'same-origin-proxy'`

Riferimento:

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js:1-5`

Questo default è coerente con la 5.1, ma non con l'obiettivo API-first dichiarato per la 5.2.

## 2.5 CORS già esistenti ma troppo intrecciati alla configurazione frontend

Il backend già gestisce CORS, ma la configurazione attuale ha un problema di modellazione:

- `FRONTEND_BASE_URL` viene usato sia per generare link frontend in servizi backend, sia come fonte per permettere origini browser;
- `FRONTEND_ALLOWED_ORIGINS` estende la policy CORS, ma non separa concettualmente il dominio canonico del frontend dalle origini browser temporanee o di preview.

Questa ambiguità oggi è tollerabile nel modello hosted della 5.1, ma è troppo debole per una 5.2 veramente API-first e multi-topologia.

## 2.6 Deploy edge attualmente predisposto ma ancora centrato sul modello same-origin

Gli artefatti `frontend/CineBase.Web/edge/` oggi assumono principalmente rewrites same-origin:

- `_redirects`: `frontend/CineBase.Web/edge/_redirects`
- `vercel.json`: `frontend/CineBase.Web/edge/vercel.json`
- README: `frontend/CineBase.Web/edge/README.md`

Inoltre la documentazione 5.1 approva ancora come target primario il frontend hosted con proxy same-origin.

---

## 3) Decisione architetturale canonica 5.2

## 3.1 Modello canonico: browser -> backend diretto

La decisione raccomandata per la 5.2 è:

- frontend static-first su origine pubblica dedicata;
- backend API su origine pubblica separata e stabile;
- il browser chiama direttamente il backend tramite `apiBaseUrl` e `mediaBaseUrl` configurati esplicitamente.

### Diagramma modello canonico

```mermaid
flowchart LR
  B[Browser] --> F[Frontend statico]
  B --> A[Backend API origin]
  B --> M[Media origin]
```

Nel caso più semplice `A` e `M` coincidono sulla stessa origine backend, ad esempio:

- `https://app.cinebase.example`
- `https://api.cinebase.example/api`
- `https://api.cinebase.example/media`

## 3.2 Modalità opzionale: edge rewrite same-origin

Per Vercel o Cloudflare si può comunque mantenere una modalità opzionale con rewrites edge:

- utile per preview, staging o esigenze specifiche di topologia;
- non più modello canonico dell'architettura;
- non più assunzione di default del runtime frontend.

### Diagramma modalità opzionale

```mermaid
flowchart LR
  B[Browser] --> E[Cloudflare o Vercel]
  E --> S[Static frontend]
  E -->|rewrite opzionale /api| A[Backend API]
  E -->|rewrite opzionale /media| M[Backend media]
```

## 3.3 Policy canonica delle superfici HTTP

La 5.2 deve convergere a questa distinzione netta:

- pagine frontend: solo URL canoniche;
- API browser-consumate: solo `/api/*`;
- media pubblici: solo `/media/*`;
- callback tecniche esterne: solo dove realmente richiesto da provider esterni, valutate esplicitamente e non lasciate come residui storici.

## 3.4 CORS come requisito di primo livello

Con il browser che parla direttamente al backend, CORS va trattato come parte del contratto architetturale, non come postilla.

Regole guida:

- allowlist esplicita per produzione;
- nessun `AllowCredentials()` se il frontend continua a usare bearer token e non cookie di sessione browser;
- separazione chiara tra:
  - URL frontend canonica usata per link, email, ticket, redirect utente;
  - origini browser autorizzate a chiamare il backend;
- strategia distinta per preview environment, senza allargare in modo indiscriminato la produzione.

## 3.5 Ruolo target di `frontend/CineBase.Web`

In 5.2 `frontend/CineBase.Web` non deve più essere il luogo dove vive la topologia proxy applicativa del prodotto.

Il suo ruolo target deve diventare uno di questi:

- host minimale per sviluppo locale e smoke test;
- host opzionale per static serving canonico durante i test;
- contenitore della build frontend, ma non reverse proxy applicativo di default.

---

## 4) Contratto di configurazione target

## 4.1 Frontend runtime

Il frontend deve usare un contratto chiaro e coerente con il modello API-first.

Chiavi target:

- `apiBaseUrl`
- `mediaBaseUrl`
- `deploymentMode`

Decisione proposta:

- il runtime non deve più assumere `same-origin-proxy` come default implicito di prodotto;
- il deploy deve poter impostare in modo esplicito URL assolute backend;
- il same-origin via edge rewrite resta una modalità opzionale, non il default semantico.

## 4.2 Backend configuration

La configurazione backend va separata in modo più pulito.

Modello proposto:

- `FRONTEND_PUBLIC_BASE_URL`: URL canonica del frontend usata per link, email, ticket, redirect browser e ritorni utente;
- `CORS_ALLOWED_ORIGINS`: allowlist esplicita delle origini browser che possono chiamare il backend;
- eventuale configurazione separata non-prod per preview origin controllate.

Questo evita di sovraccaricare una sola variabile con due responsabilità diverse.

## 4.3 Media

Decisione target consigliata:

- `mediaBaseUrl` punta a `/media` sulla stessa origine backend API, salvo futura introduzione di CDN;
- la lettura asset resta semplice;
- l'upload continua a passare dagli endpoint API canonici autorizzati;
- il frontend non deve più dipendere da un host intermedio per comporre o risolvere i media path.

## 4.4 Strategia SEO target

Decisione target già definita:

- `robots.txt` e `sitemap.xml` escono dal runtime hosted e vengono generati in pipeline;
- `/film/{idSlug}` e `/cinema/{idSlug}` usano prerender build-time come soluzione canonica;
- home, programmazione e pagine statiche pubbliche restano static-first con metadata curati;
- preview environment edge devono essere `noindex`.

Questa scelta serve a mantenere compatibilità reale con Vercel/Cloudflare senza perdere la qualità SEO del primo HTML sulle superfici pubbliche più importanti.

---

## 5) Fasi operative dettagliate

## FASE 0 - Baseline 5.2 e inventario residui

Obiettivo:

- congelare lo stato post-5.1 e trasformarlo in baseline esplicita della 5.2.

Attività:

- inventario dei punti ancora legacy/proxy/hosted-only;
- baseline build e test;
- classificazione dei file da pulire in frontend, backend, docs, edge artifacts.

Output atteso:

- matrice dei residui da eliminare;
- baseline tecnica condivisa per evitare regressioni durante il cleanup.

Esito implementazione (2026-05-16):

- baseline build/test aggiornata a **432/432 PASS**;
- matrice dei residui hosted/legacy/proxy compilata con riferimenti puntuali a frontend, backend, edge artifacts, test e documentazione;
- classificazione dei file da pulire e dei template HTML da preservare registrata in `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`.

## FASE 1 - Decisione architetturale API-first e contratto runtime

Obiettivo:

- formalizzare il nuovo target come decisione architetturale, non come dettaglio implementativo.

Attività:

- stabilire che il modello canonico è browser -> backend diretto;
- ridefinire il contratto `apiBaseUrl` / `mediaBaseUrl`;
- stabilire le topologie supportate:
  - locale sviluppo;
  - produzione frontend statico + backend diretto;
  - preview edge con rewrite opzionale.

Verifiche:

- documento di decisione coerente;
- esempi di configurazione per ogni ambiente.

Esito implementazione (2026-05-16):

- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md` esteso con contratto runtime target e topologie supportate;
- nuovo `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md` con esempi per locale sviluppo API-first, produzione static-first + backend diretto e preview edge con rewrite opzionale;
- `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` aggiornato per includere il nuovo riferimento operativo tra i documenti autorevoli della 5.2.

## FASE 2 - Backend canonico puro `/api` e `/media`

Obiettivo:

- rimuovere definitivamente le superfici legacy root.

Attività:

- eliminare gli alias root legacy in `backend/FilmAPI/Program.cs`;
- rimuovere `/config/frontend` root legacy;
- mantenere solo namespace canonici per le API browser-consumate;
- verificare che `Location` headers e link generati siano sempre coerenti col namespace canonico;
- riesaminare callback esterne per capire se debbano restare fuori da `/api` per motivi reali o se possano essere riallineate.

Verifiche:

- `/api/*` funziona;
- vecchi root alias non esistono più;
- test su `Location` e su endpoint media canonici verdi.

Esito implementazione (2026-05-16):

- rimossi da `backend/FilmAPI/Program.cs` gli alias root legacy delle API e `/config/frontend` root;
- confermati come canonici `/api/*`, `/api/config/frontend` e `/api/media/covers`, con `/media/*` mantenuto per la lettura pubblica degli asset;
- mantenute a root solo le callback tecniche esterne realmente motivate: `/payments/stripe/webhook`, `/auth/external/google/callback` e `/auth/external/microsoft/callback`;
- suite backend verde con **434/434 PASS** e verifiche esplicite sui root alias rimossi in `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`;
- chiuso anche il follow-up grep sul runtime frontend: `acquista.js` non hardcoda più `/api`, e i page script pubblici non reintroducono fallback `/media` same-origin fuori da `runtime-config.js`;
- dettaglio operativo registrato in `docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md`.

## FASE 3 - Frontend canonical-only e rimozione compat layer

Obiettivo:

- togliere completamente la retrocompatibilità legacy non richiesta.

Attività:

- rimuovere `LEGACY_TO_NAME`, `NAME_TO_LEGACY` e la logica di promozione legacy in `routes.js`;
- eliminare redirect `.html` dal runtime hosted;
- rimuovere parsing di query legacy non più necessari nei page script;
- lasciare solo le URL canoniche come contratto del frontend.

Nota:

- i componenti HTML come `navbar-landing.html` e `footer-landing.html` non sono legacy page route; non vanno confusi con il compat layer delle pagine pubbliche.

Verifiche:

- nessun riferimento runtime a pagine `.html` legacy;
- nessuna dipendenza del routing JS da percorsi legacy;
- smoke su tutte le route canoniche principali.

Esito implementazione (2026-05-16):

- `frontend/CineBase.Web/wwwroot/js/routes.js` ripulito da `LEGACY_TO_NAME`, `NAME_TO_LEGACY`, `toCanonicalUrl(...)` e dalla risoluzione delle route dinamiche incomplete senza identificativo;
- `frontend/CineBase.Web/wwwroot/js/auth.js` e `route-guard.js` non accettano più redirect verso page route `.html`;
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js`, `esito-acquisto.js` non leggono più i vecchi query param route-based `id`, `IdCinema`, `showId`, `orderId`;
- `frontend/CineBase.Web/Program.cs` non esegue più redirect legacy `.html` e non serve più i fallback senza identificativo `/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito`;
- `tests/backend/Integration/FrontendHostedSmokeTests.cs` riallineato per verificare `404` sulle superfici legacy rimosse e `200` sulle sole route canoniche ancora supportate;
- verifiche verdi con `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`, `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` (**438/438 PASS**) e grep strutturali senza residui runtime `.html` o query route-based legacy;
- dettaglio operativo registrato in `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`.

## FASE 4 - Refactor e alleggerimento di `frontend/CineBase.Web/Program.cs`

Obiettivo:

- trasformare `Program.cs` in un entry point minimale e pulito.

Attività:

- rimuovere il proxy `/api` e `/media`;
- rimuovere il middleware di redirect legacy;
- rimuovere la logica SEO request-time hosted-only, riallocando le responsabilità SEO verso pipeline build-time e artefatti statici;
- ridurre `Program.cs` a host minimale per sviluppo e test;
- se serve, mantenere solo una mappatura canonica minimale o manifest-driven per servire le pagine pulite in locale.

Verifiche:

- `Program.cs` drasticamente più piccolo e leggibile;
- nessuna responsabilità proxy residua;
- host locale ancora utilizzabile per sviluppo e smoke test.

Esito implementazione (2026-05-16):

- `frontend/CineBase.Web/Program.cs` riscritto come host minimale che serve solo asset statici e route canoniche frontend, mantenendo `404` sulle vecchie page route `.html` già rimosse in FASE 3;
- rimossi il proxy `/api` e `/media`, la configurazione `CineBase:BackendBaseUrl`, `robots.txt`, `sitemap.xml`, gli header SEO runtime e il rendering SEO request-time dei detail film/cinema;
- `frontend/CineBase.Web/appsettings.Development.json` alleggerito rimuovendo la dipendenza dal backend del dev host;
- `tests/backend/Integration/FrontendHostedSmokeTests.cs` riallineato per verificare il nuovo contratto minimale del host frontend, inclusa l'assenza delle superfici `/api`, `/media`, `/robots.txt` e `/sitemap.xml`;
- note edge/manifest aggiornate per chiarire che il frontend hosted non è più proxy applicativo o runtime SEO di prodotto;
- verifiche verdi con `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` e `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` (**437/437 PASS**); dettaglio operativo in `docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md`.

## FASE 5 - CORS first-class e separazione configurazione frontend/backend

Obiettivo:

- rendere CORS espliciti, robusti e coerenti con i deployment target.

Attività:

- separare configurazione link frontend e configurazione allowlist CORS;
- progettare allowlist per:
  - locale;
  - produzione;
  - preview Vercel/Cloudflare;
- evitare wildcard pericolose in produzione;
- mantenere modello bearer-token senza `AllowCredentials()` se non necessario;
- verificare preflight `OPTIONS`, header `Authorization`, `Content-Type`, upload media e fetch autenticati.

Verifiche:

- origini autorizzate accettate;
- origini non autorizzate respinte;
- preview environment gestibili senza allargare impropriamente la prod.

Esito implementazione (2026-05-16):

- introdotto `backend/FilmAPI/Services/FrontendEnvironment.cs` come helper condiviso per `FRONTEND_PUBLIC_BASE_URL`, composizione URL frontend e normalizzazione di `CORS_ALLOWED_ORIGINS`;
- `backend/FilmAPI/Program.cs` ora legge solo `CORS_ALLOWED_ORIGINS` per la policy `AllowCineBaseFrontend`, mantenendo il modello bearer-token senza `AllowCredentials()`;
- migrati a `FRONTEND_PUBLIC_BASE_URL` i consumer backend che costruiscono URL frontend pubbliche: reset/setup password, account deletion, social login callback/error redirect, inviti admin, ritorni checkout hosted e ticket validation URL;
- rimossi dal backend i riferimenti runtime a `FRONTEND_BASE_URL` e `FRONTEND_ALLOWED_ORIGINS`; `backend/.env` e `backend/.env.example` riallineati al nuovo contratto;
- aggiunti `tests/backend/Integration/CorsConfigurationIntegrationTests.cs` per request semplici, preflight `OPTIONS`, header `Authorization`/`Content-Type`, upload media e origini consentite/non consentite;
- note edge aggiornate per chiarire che `CORS_ALLOWED_ORIGINS` serve solo nelle topologie direct-to-backend, mentre i preview edge same-origin possono non richiedere aperture CORS dedicate lato backend;
- verifiche verdi con `dotnet build backend/FilmAPI/FilmAPI.csproj` e `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` (**442/442 PASS**); dettaglio operativo in `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`.

## FASE 6 - Contratto runtime corretto per `/api` e `/media`

Obiettivo:

- riallineare il frontend al modello API-first.

Attività:

- aggiornare `runtime-config.js` perché non assuma più implicitamente il same-origin-proxy come modello primario;
- verificare tutti i punti che costruiscono URL API/media;
- garantire che il frontend funzioni con `apiBaseUrl` e `mediaBaseUrl` assolute;
- verificare upload cover, immagini, auth, checkout, ticket validation, config frontend e callback applicative.

Verifiche:

- il frontend funziona in direct-to-backend senza proxy locale;
- nessun punto del codice richiede più `/api` same-origin come assunzione nascosta.

Esito implementazione (2026-05-16):

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js` ora usa come default condiviso `apiBaseUrl = 'http://localhost:5000/api'`, `mediaBaseUrl = 'http://localhost:5000/media'` e `deploymentMode = 'direct-backend'`; i fallback relativi `/api` e `/media` vengono riattivati solo quando la topologia è dichiarata come `edge-rewrite`;
- `frontend/CineBase.Web/wwwroot/js/api.js`, `auth.js` e `pages/acquista.js` non hanno più fallback impliciti same-origin su `/api`; tutte le URL backend passano dal contratto runtime condiviso;
- `frontend/CineBase.Web/edge/README.md` e `edge/routes-manifest.json` distinguono ora il default condiviso direct-to-backend dall'override esplicito `edge-rewrite` usato dalle recipe same-origin opzionali;
- `tests/backend/Integration/FrontendHostedSmokeTests.cs` verifica il nuovo contratto runtime e l'assenza del vecchio `same-origin-proxy` negli artefatti frontend/edge;
- verifiche verdi con `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js`, `node --check frontend/CineBase.Web/wwwroot/js/api.js`, `node --check frontend/CineBase.Web/wwwroot/js/auth.js`, `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`, `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` e `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` (**442/442 PASS**); dettaglio operativo registrato in `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`.

## FASE 6.1 - Allineamenti applicativi e dati seed post-FASE 6

Obiettivo:

- documentare le variazioni emerse in questa sessione dopo la chiusura della FASE 6, non previste nel suo perimetro originario ma necessarie per mantenere coerenza tra runtime API-first, frontend pubblico e dati seedati.

Dettaglio operativo:

- `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`

Attività:

- riallineare `ProgrammazioneService` e `FilmSchedaDTO` per esporre `FilmatoPath` e formalizzare `In uscita` come film in arrivo senza show schedulati;
- estendere `scheda-film.html` e `scheda-film.js` con trailer click-to-load, fallback provider esterni e hardening del cambio cinema;
- estendere il seeder TMDB per importare trailer, generare 28 giorni di palinsesto e riservare una quota deterministica di film `in uscita` senza show;
- aggiornare la documentazione operativa e le note del seeder per chiarire quando usare `--reset-shows --force`.

## FASE 7 - Deploy recipe Vercel/Cloudflare come opzione reale

Obiettivo:

- rendere Vercel e Cloudflare opzioni effettivamente praticabili.

Attività:

- documentare due modalità esplicite:
  - direct-to-backend come modello canonico;
  - edge rewrite come opzione infrastrutturale;
- aggiornare `_redirects`, `vercel.json`, `README.md` e manifest edge;
- introdurre la regola documentale e tecnica per cui i preview deploy sono `noindex` di default;
- chiarire cosa appartiene al runtime frontend e cosa all'infrastruttura edge.

Verifiche:

- deploy recipe ripetibili;
- nessuna dipendenza dal proxy ASP.NET Core per il funzionamento base.

Esito implementazione (2026-05-17):

- introdotto `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs` per generare cartelle di deploy Vercel/Cloudflare a partire da `wwwroot`, riscrivendo `js/runtime-config.js` per `direct-backend` o `edge-rewrite` senza edit manuali sulle singole pagine HTML;
- aggiunto `frontend/CineBase.Web/edge/_headers` e riallineati `edge/_redirects` e `edge/vercel.json` agli esempi committed di produzione `direct-backend`, senza rewrite `/api` e `/media` come default implicito;
- esteso `frontend/CineBase.Web/edge/routes-manifest.json` con metadata su generator, esempi committed, topologie supportate e policy preview `noindex`;
- `frontend/CineBase.Web/edge/README.md` ora distingue in modo esplicito runtime frontend, configurazione edge, produzione canonica `direct-backend` e preview opzionale `edge-rewrite`;
- aggiunta `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md` con runbook passo passo per Vercel, Cloudflare Pages e checklist finale di verifica post-deploy;
- `tests/backend/Integration/FrontendHostedSmokeTests.cs` ora risolve il repo root anche con output isolati tramite `CINEBASE_REPO_ROOT`, così gli smoke edge/frontend restano eseguibili senza dipendere dai bin lockati del workspace;
- preview deploy `noindex` applicato tecnicamente via `robots.txt` bloccante e `X-Robots-Tag: noindex, nofollow` generati dalla recipe preview, senza dipendere dal host ASP.NET Core;
- verifiche verdi con `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`, generazione recipe Vercel/Cloudflare in modalità production/preview e `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal --artifacts-path <temp> -p:UseAppHost=false` eseguito con `CINEBASE_REPO_ROOT` impostata al workspace; dettaglio operativo registrato in `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`.

## FASE 8 - SEO/static parity senza dipendenze hosted-only

Obiettivo:

- implementare la strategia SEO già definita per un assetto static-first ed edge-compatible.

Attività:

- generare `robots.txt` e `sitemap.xml` in pipeline usando il dominio frontend canonico;
- introdurre prerender build-time per `/film/{idSlug}` e `/cinema/{idSlug}`;
- definire il perimetro dei detail prerenderizzati e la sorgente dati build-time;
- garantire che le superfici pubbliche non dipendano più dal rendering request-time del frontend hosted;
- configurare i preview deploy come `noindex`.

Verifiche:

- il primo HTML dei detail pubblici resta SEO-utile senza host .NET pubblico;
- `robots.txt` e `sitemap.xml` esistono anche in deploy statico/edge;
- i preview environment non sono indicizzabili;
- il deploy edge/static ha una storia SEO coerente.

Esito implementazione (2026-05-17):

- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs` ora richiede anche `--frontend-origin`, genera `robots.txt` e `sitemap.xml` di produzione, prerenderizza `/film/{idSlug}` e `/cinema/{idSlug}` dentro `/_prerender/` e aggiunge rewrite dedicate verso i file build-time generati;
- `frontend/CineBase.Web/wwwroot/js/seo.js` legge una origine canonica build-time da `meta name="x-cinebase-site-origin"` e, in preview, rispetta `meta name="x-cinebase-force-robots"`, evitando che il runtime reintroduca canonical o robots incoerenti dopo l'idratazione;
- `frontend/CineBase.Web/wwwroot/js/routes.js`, `pages/programmazione.js`, `pages/scheda-film.js` e `pages/my-cinemas.js` generano ora URL detail slugged coerenti con il prerender build-time e con le canonical finali `/film/{id}-{slug}` e `/cinema/{id}-{slug}`;
- `frontend/CineBase.Web/edge/routes-manifest.json` e `edge/README.md` documentano ora `/_prerender/`, gli artefatti SEO di produzione e il fatto che la FASE 8 non è più un follow-up aperto ma una capacità reale della recipe edge;
- `tests/backend/Integration/FrontendHostedSmokeTests.cs` include uno smoke end-to-end che mocka gli endpoint backend canonici usati in build, esegue il generator in produzione e preview e verifica `robots.txt`, `sitemap.xml`, rewrite prerender, canonical assolute e preview `noindex`;
- verifiche verdi con `node --check` sui file JS/script modificati e `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` con suite completa a **444/444 PASS**; dettaglio operativo registrato in `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`.

## FASE 8.1 - Fix backoffice catalogo film e KPI reali

Obiettivo:

- chiudere il delta UX/dati emerso su `/admin/films` prima dell'ingresso nella FASE 9.

Attività:

- rimuovere il bottone `Export` non collegato ad alcuna azione reale per `PowerUser` e `Admin`;
- sostituire le card placeholder con metriche realmente supportate dal catalogo (`In uscita`, `Con trailer`, `Categorie attive`);
- rendere coerenti ricerca, filtro categoria e paginazione con il dataset completo della pagina;
- aggiungere uno smoke test dedicato alla shell admin film.

Verifiche:

- nessun CTA morto visibile nella pagina `/admin/films`;
- card di riepilogo alimentate da dati reali e non da placeholder statici;
- suite test verde con guardrail dedicato sulla shell admin film.

Esito implementazione (2026-05-17):

- `frontend/CineBase.Web/wwwroot/films.html`: rimosso il bottone `Export`; `Nuove Uscite` riallineato a `In uscita`; `Valutazione Media` e `Genres` sostituiti con `Con trailer` e `Categorie attive`;
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`: la pagina carica il catalogo completo una sola volta, applica ricerca/filtro/paginazione in modo coerente sul dataset reale, alimenta i KPI con dati veri e usa `API.getProgrammazioneFilms({ tab: 'uscita' })` per il conteggio `In uscita` con la semantica backend già formalizzata;
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE12_AdminFilmsShell_RemovesDeadExport_And_UsesRealStatLabels` per evitare il ritorno di CTA non cablate e label placeholder nella pagina admin film;
- verifiche verdi con `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js` e `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` con suite completa a **445/445 PASS**.

## FASE 9 - Test automatici e smoke multi-topologia

Obiettivo:

- verificare il sistema non solo nel codice, ma nelle topologie davvero supportate.

Attività:

- test backend canonical-only;
- test CORS allowed/disallowed;
- smoke frontend direct-to-backend;
- smoke deploy statico con Vercel/Cloudflare config;
- grep strutturali per verificare l'assenza di proxy legacy e alias root legacy.

Verifiche minime attese:

- build backend/frontend/test verdi;
- suite test aggiornata verde;
- smoke diretti browser/API verdi;
- no riferimenti runtime ai vecchi alias root o alle vecchie route `.html`.

Esito implementazione (2026-05-17):

- `tests/backend/Integration/FrontendHostedSmokeTests.cs` esteso con `FE13_PrepareEdgeDeploy_CoversRemainingProviderTopologyMatrix`, che completa la copertura automatica di Cloudflare production `direct-backend` e Vercel preview `edge-rewrite` verificando `runtime-config.js`, rewrite provider-specifiche, prerender route e policy preview `noindex`;
- nello stesso file aggiunto `FE14_SourceGuards_BlockLegacyProxyAndRootAliasRegression`, che automatizza i grep strutturali contro il ritorno del proxy frontend `/api` e `/media`, dei vecchi endpoint hosted-only (`robots.txt`, `sitemap.xml`) e degli alias root backend fuori dal gruppo canonico `/api`;
- la FASE 9 viene chiusa componendo la copertura esistente di `ApiCanonicalNamespaceIntegrationTests`, `CorsConfigurationIntegrationTests` e `FrontendHostedSmokeTests` invece di introdurre nuove superfici runtime di prodotto;
- verifiche verdi con `dotnet build backend/FilmAPI/FilmAPI.csproj`, `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`, `dotnet build tests/backend/FilmAPI.Tests.csproj`, `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal` (**43/43 PASS**) e suite completa `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` a **447/447 PASS**;
- dettaglio operativo registrato in `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`.

## FASE 10 - Documentazione finale e consuntivo 5.2

Obiettivo:

- chiudere la 5.2 con una documentazione che non lasci ambiguità.

Attività:

- aggiornare `status.md`, `changelog.md` e documenti iterazione;
- documentare il nuovo target API-first come decisione finale;
- marcare ciò che è stato rimosso, ciò che resta opzionale e ciò che è stato promosso a comportamento canonico.

Verifiche:

- coerenza tra `PianoDiLavoro.md`, `README_AGENT_5.2.md`, `docs/project/status.md` e `docs/project/changelog.md`;
- esistenza di una fonte unica di consuntivo finale 5.2;
- chiusura esplicita degli 8 criteri di accettazione dell'iterazione.

Esito implementazione (2026-05-17):

- creato `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md` come fonte unica di chiusura iterazione, con decisione finale sullo standard API-first post-5.2;
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `README_AGENT_5.2.md`, `docs/project/status.md` e `docs/project/changelog.md` riallineati per marcare completata la FASE 10 e fissare la classificazione finale tra comportamento canonico, opzionale e rimosso/superato;
- formalizzato che il modello standard di progetto è `direct-backend` + backend canonical-only + SEO build-time + preview `noindex`, mentre `edge-rewrite` resta solo opzione infrastrutturale;
- chiusi formalmente gli 8 criteri di accettazione della 5.2;
- nessuna nuova build o suite test eseguita in FASE 10: il consuntivo si basa sulle verifiche verdi della FASE 9 con suite completa a **447/447 PASS**.

---

## 6) Criteri di accettazione della 5.2

La 5.2 potrà dirsi conclusa quando saranno veri tutti questi punti:

1. Il browser può consumare tutto il frontend senza dipendere dal proxy di `frontend/CineBase.Web/Program.cs`.
2. Il backend espone solo le superfici canoniche richieste dal prodotto, senza alias API root legacy.
3. Il frontend non contiene più compat layer legacy per pagine `.html` o vecchie query route-based.
4. `Program.cs` del frontend è nettamente più piccolo e con responsabilità chiare.
5. CORS sono configurati in modo robusto per dev/prod/preview.
6. Il deploy su Vercel o Cloudflare è documentato e verificabile come opzione reale.
7. La gestione di `/api` e `/media` è coerente in tutte le topologie supportate.
8. La strategia SEO/statica non dipende più implicitamente dal runtime hosted della 5.1.

Tutti gli 8 criteri risultano soddisfatti al 2026-05-17.

---

## 7) Rischi e decisioni da gestire esplicitamente

## 7.1 Preview origin e CORS

Se si vogliono supportare preview dinamiche Vercel/Cloudflare, serve decidere se:

- aprire in modo controllato origini non-prod sul backend preview;
- oppure usare domini preview stabili e prevedibili;
- oppure usare rewrites edge same-origin in preview invece del direct-to-backend.

Questa decisione va trattata come scelta architetturale, non come workaround locale.

## 7.2 SEO detail hosted-only

Il cleanup del frontend hosted impatta il rendering SEO detail introdotto nella 5.1.

Decisione già presa:

- il rendering SEO detail hosted-only non resta la soluzione canonica;
- viene sostituito da prerender build-time;
- il dev host può eventualmente continuare a offrire supporto locale minimo, ma non rappresenta più la strategia SEO di prodotto.

Rischi residui da gestire:

- costo build-time e tempi di generazione;
- selezione del perimetro di pagine prerenderizzate;
- coerenza tra dati prerenderizzati e aggiornamenti runtime lato client.

## 7.3 Separazione configurazione pubblica vs tecnica

La FASE 5 ha chiuso questo punto introducendo `FRONTEND_PUBLIC_BASE_URL` per link/redirect pubblici e `CORS_ALLOWED_ORIGINS` per la policy browser -> backend.

---

## 8) Raccomandazione finale

La 5.2 deve essere trattata come una vera iterazione di riallineamento architetturale, non come un'estensione minore della 5.1.

La raccomandazione è:

- usare la 5.1 come baseline tecnica già funzionante;
- usare la 5.2 per rimuovere consapevolmente ciò che nella 5.1 era stato mantenuto per prudenza di migrazione;
- promuovere il modello API-first a comportamento canonico del progetto;
- chiudere contestualmente la strategia SEO in modo edge-compatible, senza lasciare dipendenze strutturali dal frontend hosted.

## Riferimenti iniziali

- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Endpoints/MediaEndpoints.cs`
- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/_redirects`
- `frontend/CineBase.Web/edge/vercel.json`
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
- `docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md`
- `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`
- `docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md`
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`
- `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- [Tutorial confronto architetturale CineBase 5.1 vs 5.2 API-first vs SPA React](../../../tutorials/TUTORIAL_CONFRONTO_ARCHITETTURA_CINEBASE_API_FIRST_VS_SPA_REACT.md)
