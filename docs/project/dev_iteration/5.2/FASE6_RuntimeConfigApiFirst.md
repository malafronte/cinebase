# FASE 6 - Contratto runtime corretto per `/api` e `/media`

Data: 2026-05-16
Stato: **Completata**

---

## Scopo

Riallineare il runtime frontend al target API-first della 5.2.

La fase chiude l'ultima ambiguità rimasta dal modello 5.1 hosted/proxy:

- il runtime condiviso non racconta più `/api` e `/media` same-origin come comportamento di default del prodotto;
- `direct-backend` diventa il default semantico del frontend;
- la modalità same-origin resta disponibile solo come topologia esplicita `edge-rewrite`.

---

## Modifiche applicate

## 1. `runtime-config.js` ora parte in modalità API-first

`frontend/CineBase.Web/wwwroot/js/runtime-config.js` usa ora come default condiviso:

- `apiBaseUrl = 'http://localhost:5000/api'`
- `mediaBaseUrl = 'http://localhost:5000/media'`
- `deploymentMode = 'direct-backend'`

Inoltre il file normalizza ora il contratto runtime con una regola esplicita:

- in `direct-backend` il fallback usa URL backend assolute;
- in `edge-rewrite` il fallback usa `/api` e `/media` relativi;
- `same-origin-proxy` non esiste più come etichetta runtime attiva.

Quando viene dichiarato `deploymentMode = 'direct-backend'` con base URL relative, il runtime emette anche un warning esplicito invece di trattare la topologia come implicita.

## 2. Rimossi i fallback nascosti same-origin dai consumer API

`frontend/CineBase.Web/wwwroot/js/api.js`, `auth.js` e `pages/acquista.js` non hanno più fallback impliciti a `'/api'`.

Ora:

- usano `window.CineBaseRuntime.buildApiUrl(...)` come fonte canonica;
- in fallback leggono `window.CineBaseRuntimeConfig.apiBaseUrl` già normalizzata;
- se la runtime config non è disponibile falliscono in modo esplicito, invece di ricadere silenziosamente su path same-origin sbagliati.

Questo evita che il frontend continui a funzionare "per caso" solo quando esiste un proxy locale o edge non dichiarato.

## 3. Artefatti edge riallineati al nuovo contratto

`frontend/CineBase.Web/edge/README.md` e `frontend/CineBase.Web/edge/routes-manifest.json` distinguono ora due concetti diversi:

- default condiviso del runtime: `direct-backend` con URL assolute locali;
- override di topologia edge: `edge-rewrite` con `/api` e `/media` relativi.

Questo rende esplicito che i rewrites same-origin sono ancora possibili, ma non sono più la semantica predefinita del runtime condiviso.

## 4. SEO/runtime non si accoppiano più al same-origin di default

La FASE 6 non cambia `seo.js`, ma verifica l'effetto atteso del nuovo contratto:

- canonical e metadata restano costruiti sul dominio frontend (`window.location.origin`);
- le immagini social/structured data possono usare `mediaBaseUrl` assoluta senza rompere canonical o metadata build-time;
- il runtime non reintroduce più implicitamente `/media` same-origin come modello di prodotto.

## 5. Smoke test aggiornati

`tests/backend/Integration/FrontendHostedSmokeTests.cs` verifica ora esplicitamente che:

- `runtime-config.js` esponga il default `direct-backend` locale;
- il file non contenga più `same-origin-proxy`;
- README e manifest edge parlino di `edge-rewrite` esplicito e non del vecchio default same-origin.

---

## Verifiche eseguite

| Comando | Esito |
| --- | --- |
| `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/api.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/auth.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js` | **OK** |
| `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **442/442 PASS** |

---

## Esito FASE 6

La FASE 6 è completata perché il frontend:

- funziona con `apiBaseUrl` e `mediaBaseUrl` assolute come contratto canonico;
- non richiede più fallback impliciti a `/api` same-origin nei consumer runtime critici;
- tratta `/api` e `/media` relative solo come scelta esplicita `edge-rewrite`.

In questo stato il runtime condiviso racconta finalmente la topologia di prodotto corretta della 5.2: browser -> backend diretto come default, rewrites same-origin solo come opzione infrastrutturale dichiarata.

---

## Riferimenti

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/routes-manifest.json`
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
