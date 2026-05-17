# Edge Deploy Notes

Questa cartella contiene la recipe reale delle FASI 7-8 per portare il frontend static-first su Vercel o Cloudflare Pages senza dipendere dal proxy applicativo di `frontend/CineBase.Web/Program.cs`.

Per la guida operativa passo passo lato provider vedere anche `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`.

In 5.2 il frontend hosted ASP.NET Core resta solo un host minimale per sviluppo locale e smoke test.

## File inclusi

- `_redirects`: esempio committed Cloudflare Pages per produzione `direct-backend`.
- `_headers`: esempio committed Cloudflare Pages per cache prudente di `js/runtime-config.js`.
- `vercel.json`: esempio committed Vercel per produzione `direct-backend`.
- `routes-manifest.json`: manifest descrittivo di route canoniche, topologie supportate, policy preview e artefatti generabili.
- `prepare-edge-deploy.mjs`: script che copia `wwwroot`, rigenera `js/runtime-config.js`, prerenderizza i detail pubblici e scrive gli artefatti provider-specifici.

## Modello canonico

La topologia canonica di prodotto resta:

- frontend static-first su origine propria;
- browser -> backend diretto;
- `deploymentMode = 'direct-backend'`;
- backend configurato con `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS` coerenti.

Gli artefatti committed `_redirects`, `_headers` e `vercel.json` rappresentano proprio questo caso: produzione `direct-backend`, senza rewrite `/api` o `/media` sul provider edge.

## Topologia opzionale

La topologia opzionale resta:

- preview o casi infrastrutturali specifici con rewrite same-origin `/api` e `/media`;
- `deploymentMode = 'edge-rewrite'`;
- browser che parla con l'edge, non direttamente con il backend;
- preview `noindex` di default.

Questa topologia non è il modello canonico del prodotto: viene generata on demand dallo script.

## Cosa genera lo script

`prepare-edge-deploy.mjs` produce una cartella di deploy pulita partendo da `frontend/CineBase.Web/wwwroot`.

Lo script:

1. copia tutti gli asset statici del frontend;
2. riscrive `js/runtime-config.js` con `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode` coerenti con la topologia richiesta;
3. genera `robots.txt` e `sitemap.xml` di produzione come artefatti statici;
4. prerenderizza `/film/{idSlug}` e `/cinema/{idSlug}` dentro `/_prerender/`, con rewrite esplicite verso i file generati;
5. genera `vercel.json` oppure `_redirects` + `_headers`;
6. in preview genera `robots.txt` con `Disallow: /`, forza `noindex` anche negli HTML e aggiunge `X-Robots-Tag: noindex, nofollow`.

I parametri obbligatori per la FASE 8 sono:

- `--backend-origin`: origine backend senza suffix `/api` o `/media`, ad esempio `https://api.cinebase.example`;
- `--frontend-origin`: origine canonica pubblica del frontend usata per canonical, `robots.txt`, `sitemap.xml` e metadata assoluti, ad esempio `https://www.cinebase.example`.

## Esempi d'uso

Produzione Vercel `direct-backend`:

```powershell
node "frontend/CineBase.Web/edge/prepare-edge-deploy.mjs" --provider vercel --topology direct-backend --environment production --backend-origin https://api.cinebase.example --frontend-origin https://www.cinebase.example --output-dir "C:\Users\genna\AppData\Local\Temp\opencode\cinebase-vercel-prod"
```

Preview Vercel `edge-rewrite`:

```powershell
node "frontend/CineBase.Web/edge/prepare-edge-deploy.mjs" --provider vercel --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --frontend-origin https://www.cinebase.example --output-dir "C:\Users\genna\AppData\Local\Temp\opencode\cinebase-vercel-preview"
```

Produzione Cloudflare Pages `direct-backend`:

```powershell
node "frontend/CineBase.Web/edge/prepare-edge-deploy.mjs" --provider cloudflare --topology direct-backend --environment production --backend-origin https://api.cinebase.example --frontend-origin https://www.cinebase.example --output-dir "C:\Users\genna\AppData\Local\Temp\opencode\cinebase-cloudflare-prod"
```

Preview Cloudflare Pages `edge-rewrite`:

```powershell
node "frontend/CineBase.Web/edge/prepare-edge-deploy.mjs" --provider cloudflare --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --frontend-origin https://www.cinebase.example --output-dir "C:\Users\genna\AppData\Local\Temp\opencode\cinebase-cloudflare-preview"
```

## Runtime vs infrastruttura edge

Separazione da preservare:

- `js/runtime-config.js` appartiene al runtime frontend. Decide `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode` e va generato per ogni deploy reale.
- `_redirects`, `_headers` e `vercel.json` appartengono all'infrastruttura edge. Servono per route statiche, rewrites dei detail prerenderizzati, eventuali rewrites same-origin e policy preview `noindex`.
- La topologia edge non deve reintrodurre assunzioni nel codice applicativo: il browser vede sempre il contratto esplicito prodotto da `runtime-config.js`.

In pratica, la FASE 8 completa il pacchetto statico: il deploy agisce sul file runtime condiviso, sui config provider-specifici e sugli artefatti SEO build-time generati a partire dal backend canonico.

## Preview noindex

La regola tecnica della FASE 7 è:

- ogni preview genera `robots.txt` con:

```txt
User-agent: *
Disallow: /
```

- ogni preview aggiunge `X-Robots-Tag: noindex, nofollow` via `vercel.json` o `_headers`;
- ogni preview forza anche `meta name="robots" content="noindex, nofollow"` negli HTML generati, così il runtime non reintroduce accidentalmente metadata indicizzabili dopo l'idratazione;
- i preview restano ambienti di verifica funzionale, non fonti canoniche SEO.

Questo chiude la parte preview della strategia SEO senza reintrodurre dipendenze dal host ASP.NET Core.

## SEO build-time di produzione

In produzione lo script genera anche:

- `robots.txt` con `Allow: /`, `Disallow: /api/`, `Disallow: /_prerender/` e riferimento alla sitemap;
- `sitemap.xml` con home, programmazione, cinema list, pagine legali e tutti i detail prerenderizzati con successo;
- file HTML prerenderizzati per `/film/{idSlug}` e `/cinema/{idSlug}` dentro `/_prerender/`, raggiunti dal pubblico tramite rewrite dedicata e non come URL canonica.

I detail prerenderizzati includono nel primo HTML:

- title e description specifici;
- canonical e `og:url` assoluti verso `--frontend-origin`;
- JSON-LD coerente (`Movie` e `MovieTheater`);
- un preface HTML minimo che il runtime nasconde dopo l'idratazione.

## Ruolo del frontend hosted locale

- il frontend hosted ASP.NET Core è solo un host minimale per sviluppo e smoke test;
- non espone più proxy `/api/*` e `/media/*`;
- non genera più `robots.txt` o `sitemap.xml` a runtime;
- non fa più enrichment SEO request-time per `/film/{idSlug}` e `/cinema/{idSlug}`.

## Stato attuale

- FASE 7: completata sulla recipe deploy e preview `noindex` infrastrutturale.
- FASE 8: completata su `robots.txt`, `sitemap.xml` e prerender build-time dei detail pubblici.
- gli artefatti committed in questa cartella restano esempi di produzione `direct-backend`: le varianti preview, `edge-rewrite` e le rewrite specifiche dei detail prerenderizzati vengono generate dallo script a ogni deploy reale.

## Stato rispetto alle fasi 5.2

- FASE 4: completata sul host ASP.NET Core, ora minimale.
- FASE 6: completata sul runtime condiviso, che usa `direct-backend` come semantica primaria e `edge-rewrite` solo come override esplicito.
- FASE 7: completata con recipe deploy ripetibili per Vercel/Cloudflare, runtime-config generato per topologia e preview `noindex` tecnico.
- FASE 8: completata con artefatti SEO statici reali di produzione e detail prerenderizzati build-time.
