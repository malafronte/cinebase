# Guida Operativa Deploy Vercel e Cloudflare Pages

Data: 2026-05-17

## Scopo

Questa guida traduce la recipe tecnica della FASE 7 in un runbook operativo passo passo per:

1. deploy su Vercel;
2. deploy su Cloudflare Pages;
3. checklist finale di verifica.

Resta valida la distinzione architetturale della 5.2:

- produzione canonica: `direct-backend`;
- preview opzionale: `edge-rewrite` + `noindex`.

## Prerequisiti

Prima di iniziare servono questi dati:

- origine frontend di produzione, per esempio `https://app.cinebase.example`;
- origine backend di produzione, per esempio `https://api.cinebase.example`;
- eventuale origine backend preview, per esempio `https://api-preview.cinebase.example`;
- accesso al provider scelto;
- repository collegabile al provider;
- backend già raggiungibile in HTTPS.

Sul backend ricordarsi sempre:

- `FRONTEND_PUBLIC_BASE_URL` deve puntare all'URL pubblica del frontend;
- `CORS_ALLOWED_ORIGINS` deve includere l'origine frontend reale nei deploy `direct-backend`;
- nei preview `edge-rewrite` il browser non parla direttamente al backend, quindi non è obbligatorio aprire CORS verso l'origine preview.

## Variabili da usare nel provider

Per evitare build command diverse tra produzione e preview, la soluzione consigliata è usare lo stesso comando e cambiare solo le environment variables del provider.

Variabili da configurare:

- `CINEBASE_TOPOLOGY`
- `CINEBASE_ENVIRONMENT`
- `CINEBASE_BACKEND_ORIGIN`

Valori consigliati:

| Ambiente | `CINEBASE_TOPOLOGY` | `CINEBASE_ENVIRONMENT` | `CINEBASE_BACKEND_ORIGIN` |
| --- | --- | --- | --- |
| Produzione | `direct-backend` | `production` | `https://api.cinebase.example` |
| Preview | `edge-rewrite` | `preview` | `https://api-preview.cinebase.example` |

## 1. Vercel passo passo

## 1.1 Creazione progetto

1. Aprire Vercel e creare un nuovo project.
2. Collegare il repository CineBase.
3. Lasciare come root del progetto la root del repository.
4. Usare un preset statico/generico, senza introdurre framework aggiuntivi.

## 1.2 Build settings

Impostare questi valori:

- Build Command:

```bash
node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology "$CINEBASE_TOPOLOGY" --environment "$CINEBASE_ENVIRONMENT" --backend-origin "$CINEBASE_BACKEND_ORIGIN" --output-dir frontend/CineBase.Web/edge/out/vercel
```

- Output Directory:

```text
frontend/CineBase.Web/edge/out/vercel
```

- Install Command:

```text
lasciare vuoto se il provider lo consente; altrimenti usare il default minimale del progetto
```

## 1.3 Environment variables

Configurare in Vercel:

Produzione:

- `CINEBASE_TOPOLOGY=direct-backend`
- `CINEBASE_ENVIRONMENT=production`
- `CINEBASE_BACKEND_ORIGIN=https://api.cinebase.example`

Preview:

- `CINEBASE_TOPOLOGY=edge-rewrite`
- `CINEBASE_ENVIRONMENT=preview`
- `CINEBASE_BACKEND_ORIGIN=https://api-preview.cinebase.example`

## 1.4 Deploy

1. Salvare configurazione e variabili.
2. Lanciare un deploy di produzione.
3. Verificare che il build output contenga `vercel.json`.
4. Verificare che il build output contenga `js/runtime-config.js`.
5. Verificare che il build output contenga gli asset statici del frontend.
6. Aprire una preview deploy e verificare che il build output contenga anche `robots.txt` bloccante.

## 1.5 Cosa aspettarsi da Vercel

Produzione:

- `js/runtime-config.js` con URL assolute backend;
- nessuna rewrite `/api` e `/media` nel `vercel.json` committed di default;
- browser -> backend diretto.

Preview:

- `js/runtime-config.js` con `apiBaseUrl = '/api'` e `mediaBaseUrl = '/media'`;
- rewrite same-origin verso backend preview;
- `X-Robots-Tag: noindex, nofollow`;
- `robots.txt` con `Disallow: /`.

## 2. Cloudflare Pages passo passo

## 2.1 Creazione progetto

1. Aprire Cloudflare Dashboard.
2. Creare un nuovo progetto Pages.
3. Collegare il repository CineBase.
4. Usare build da repository, non Pages Functions o Worker custom per questa fase.

## 2.2 Build settings

Impostare questi valori:

- Build Command:

```bash
node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology "$CINEBASE_TOPOLOGY" --environment "$CINEBASE_ENVIRONMENT" --backend-origin "$CINEBASE_BACKEND_ORIGIN" --output-dir frontend/CineBase.Web/edge/out/cloudflare
```

- Build Output Directory:

```text
frontend/CineBase.Web/edge/out/cloudflare
```

## 2.3 Environment variables

Configurare in Cloudflare Pages:

Produzione:

- `CINEBASE_TOPOLOGY=direct-backend`
- `CINEBASE_ENVIRONMENT=production`
- `CINEBASE_BACKEND_ORIGIN=https://api.cinebase.example`

Preview:

- `CINEBASE_TOPOLOGY=edge-rewrite`
- `CINEBASE_ENVIRONMENT=preview`
- `CINEBASE_BACKEND_ORIGIN=https://api-preview.cinebase.example`

## 2.4 Deploy

1. Salvare configurazione e variabili.
2. Lanciare un deploy di produzione.
3. Verificare che l'output contenga `_redirects`.
4. Verificare che l'output contenga `_headers`.
5. Verificare che l'output contenga `js/runtime-config.js`.
6. Aprire una preview deploy e verificare la presenza anche di `robots.txt` bloccante.

## 2.5 Cosa aspettarsi da Cloudflare Pages

Produzione:

- `_redirects` committed di esempio senza rewrite `/api` e `/media` come default di prodotto;
- `_headers` con cache prudente su `js/runtime-config.js`;
- browser -> backend diretto.

Preview:

- `_redirects` generato con rewrite `/api/*` e `/media/*` verso backend preview;
- `_headers` generato con `X-Robots-Tag: noindex, nofollow`;
- `robots.txt` con `Disallow: /`.

## 3. Checklist finale di verifica

## 3.1 Verifiche runtime frontend

Controllare in produzione:

1. `GET /js/runtime-config.js`.
2. Verificare che contenga `deploymentMode: 'direct-backend'`.
3. Verificare che contenga `apiBaseUrl` assoluta verso il backend.
4. Verificare che contenga `mediaBaseUrl` assoluta verso il backend.

Controllare in preview:

1. `GET /js/runtime-config.js`.
2. Verificare che contenga `deploymentMode: 'edge-rewrite'`.
3. Verificare che contenga `apiBaseUrl: '/api'`.
4. Verificare che contenga `mediaBaseUrl: '/media'`.

## 3.2 Verifiche CORS e connettività

Produzione `direct-backend`:

1. Aprire home, programmazione e una scheda film.
2. Verificare dal browser che le chiamate API vadano all'origine backend attesa.
3. Verificare che non ci siano errori CORS.
4. Verificare che i media siano caricati dalla `mediaBaseUrl` attesa.

Preview `edge-rewrite`:

1. Aprire la preview.
2. Verificare che le chiamate browser vadano a `/api` e `/media` sulla stessa origine preview.
3. Verificare che le rewrite rispondano correttamente.

## 3.3 Verifiche SEO e noindex

Preview:

1. `GET /robots.txt` deve restituire:

```txt
User-agent: *
Disallow: /
```

2. Le risposte HTML devono includere `X-Robots-Tag: noindex, nofollow`.
3. La preview non deve essere trattata come ambiente canonico.

Produzione:

1. Verificare che il sito sia servito senza policy preview `noindex`.
2. Ricordare che `robots.txt` e `sitemap.xml` di produzione non sono chiusi da questa guida: restano materia della FASE 8.

## 3.4 Verifiche funzionali minime

Controllare almeno:

1. `/`
2. `/programmazione`
3. `/film/{idSlug}`
4. `/cinema/{idSlug}`
5. login e logout
6. una chiamata autenticata verso `/api`

## 3.5 Verifiche sui file generati

Vercel produzione:

- `frontend/CineBase.Web/edge/out/vercel/vercel.json`
- `frontend/CineBase.Web/edge/out/vercel/js/runtime-config.js`

Cloudflare produzione:

- `frontend/CineBase.Web/edge/out/cloudflare/_redirects`
- `frontend/CineBase.Web/edge/out/cloudflare/_headers`
- `frontend/CineBase.Web/edge/out/cloudflare/js/runtime-config.js`

Preview:

- presenza di `robots.txt`
- presenza di policy `noindex`

## 4. Note importanti

- Non aggiungere file provider-specifici extra se non servono davvero al deployment reale.
- Per Cloudflare Pages in questa fase non è necessario introdurre Worker custom o `wrangler` dedicato.
- Per Vercel e Cloudflare la recipe corrente è build-time e static-first; non richiede runtime .NET pubblico.
- Se un provider usa output isolati o build sandboxed, la suite test ora può essere rilanciata con `CINEBASE_REPO_ROOT` e `--artifacts-path` senza dipendere dai bin lockati del workspace.

## Riferimenti

- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
