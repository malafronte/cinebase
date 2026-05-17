# FASE 7 - Deploy Recipe Vercel e Cloudflare

Data: 2026-05-17
Stato: **Completata**

---

## 1. Scopo

Rendere Vercel e Cloudflare Pages opzioni di deploy realmente praticabili nella 5.2, senza tornare al modello hosted/proxy della 5.1 come target di prodotto.

Per la guida operativa passo passo lato provider vedere anche:

- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`

Questa fase chiude in modo esplicito quattro punti:

- produzione `direct-backend` come recipe canonica;
- `edge-rewrite` come topologia opzionale e dichiarata;
- generazione deploy-specific di `js/runtime-config.js` invece di override manuali sparsi negli HTML;
- preview deploy `noindex` come regola tecnica, non solo documentale.

---

## 2. Modifiche implementate

## 2.1 Generator di deploy edge/static

È stato introdotto `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`.

Lo script:

- copia `frontend/CineBase.Web/wwwroot` in una cartella output pulita;
- riscrive `js/runtime-config.js` con i valori corretti per:
  - `direct-backend`;
  - `edge-rewrite`;
- genera gli artefatti provider-specifici:
  - `vercel.json` per Vercel;
  - `_redirects` e `_headers` per Cloudflare Pages;
- genera `robots.txt` bloccante quando `--environment preview`.

Questo rende la recipe ripetibile senza editare a mano tutte le pagine che caricano `js/runtime-config.js`.

## 2.2 Artefatti committed riallineati

La cartella `frontend/CineBase.Web/edge/` ora contiene esempi committed coerenti con la topologia canonica di produzione:

- `_redirects`: esempio Cloudflare Pages `direct-backend`;
- `_headers`: cache prudente su `js/runtime-config.js`;
- `vercel.json`: esempio Vercel `direct-backend`.

Questi file non promuovono più la rewrite `/api` e `/media` come default implicito.

La rewrite same-origin resta supportata, ma viene generata on demand dal generator quando si seleziona `--topology edge-rewrite`.

## 2.3 Manifest edge esteso

`frontend/CineBase.Web/edge/routes-manifest.json` ora documenta anche:

- `generatorScript` usato per produrre i deploy reali;
- esempi committed di produzione;
- topologie supportate e loro proprietà (`canonical`, `requiresBrowserCors`);
- policy preview `noindex` con `robots.txt` e `X-Robots-Tag`.

## 2.4 Preview noindex come regola tecnica

La FASE 7 introduce una protezione preview applicata dal generator:

- `robots.txt` preview con `User-agent: *` e `Disallow: /`;
- `X-Robots-Tag: noindex, nofollow` su tutte le risposte preview:
  - via `vercel.json` su Vercel;
  - via `_headers` su Cloudflare Pages.

Questa parte è intenzionalmente infrastrutturale: non dipende dal runtime hosted ASP.NET Core e non ridefinisce la SEO di produzione.

## 2.5 Smoke test compatibili con output isolati

`tests/backend/Integration/FrontendHostedSmokeTests.cs` è stato irrigidito per supportare run con `--artifacts-path`.

In pratica:

- il repo root può essere risolto dal test anche tramite environment variable `CINEBASE_REPO_ROOT`;
- `FrontendWebApplicationFactory` non dipende più solo dal layout standard `bin/Debug/...` del workspace;
- la suite può essere eseguita su output dedicati in temp anche quando i bin del repository sono lockati da processi locali già in esecuzione.

---

## 3. Topologie effettivamente coperte

## 3.1 Produzione canonica `direct-backend`

Caratteristiche:

- browser -> backend diretto;
- `apiBaseUrl` e `mediaBaseUrl` assolute;
- nessuna rewrite edge `/api` o `/media` obbligatoria;
- backend responsabile di CORS verso le origini frontend reali.

## 3.2 Preview opzionale `edge-rewrite`

Caratteristiche:

- browser -> edge same-origin su `/api` e `/media`;
- `deploymentMode = 'edge-rewrite'`;
- backend origin nascosta dietro rewrite provider;
- preview `noindex` di default.

Questa topologia resta opzionale e non sostituisce il modello canonico di prodotto.

---

## 4. Chiarimento runtime vs infrastruttura

La separazione implementata è la seguente:

- `js/runtime-config.js` è parte del runtime frontend;
- `_redirects`, `_headers` e `vercel.json` sono configurazione edge;
- il generator collega i due livelli senza introdurre logiche nascoste negli HTML o nel host .NET.

Concretamente:

- il runtime frontend riceve un contratto esplicito e coerente con la topologia scelta;
- la topologia edge decide soltanto come servire gli asset, se aggiungere rewrites same-origin e come bloccare l'indicizzazione dei preview.

---

## 5. Verifiche eseguite

Verifiche usate per chiudere la fase:

- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology direct-backend --environment production --backend-origin https://api.cinebase.example --output-dir <temp>`
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --output-dir <temp>`
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology direct-backend --environment production --backend-origin https://api.cinebase.example --output-dir <temp>`
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --output-dir <temp>`
- `CINEBASE_REPO_ROOT=<workspace> dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal --artifacts-path <temp> -p:UseAppHost=false`

Risultato atteso confermato:

- recipe deploy ripetibili;
- nessuna dipendenza dal proxy ASP.NET Core per il funzionamento base;
- preview `noindex` applicato a livello tecnico;
- distinzione netta tra produzione `direct-backend` e preview `edge-rewrite`.
- suite .NET completa rieseguita con output isolati e **443/443 PASS**.

---

## 6. Limiti rimasti fuori fase

Restano fuori dalla FASE 7:

- `robots.txt` e `sitemap.xml` di produzione come artefatti statici finali;
- prerender build-time di `/film/{idSlug}` e `/cinema/{idSlug}`;
- parità SEO completa tra produzione static-first e quanto oggi arriverà con la FASE 8.

La FASE 7 chiude solo la parte deploy/runtime/preview del problema.

---

## Riferimenti

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/routes-manifest.json`
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
