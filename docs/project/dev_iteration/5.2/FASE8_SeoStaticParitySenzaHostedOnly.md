# FASE 8 - SEO/static parity senza dipendenze hosted-only

Data: 2026-05-17
Stato: **Completata**

---

## 1. Scopo

Chiudere il gap SEO rimasto dopo la FASE 7, così che il pacchetto static-first generato per Vercel o Cloudflare non dipenda più dal rendering request-time di `frontend/CineBase.Web/Program.cs` per:

- `robots.txt`;
- `sitemap.xml`;
- primo HTML SEO-utile dei detail pubblici `/film/{idSlug}` e `/cinema/{idSlug}`.

---

## 2. Modifiche implementate

## 2.1 Generator edge/static esteso alla SEO build-time

`frontend/CineBase.Web/edge/prepare-edge-deploy.mjs` ora non si limita più a copiare `wwwroot` e rigenerare `js/runtime-config.js`.

Lo script ora:

- richiede anche `--frontend-origin` come origine canonica pubblica del sito;
- usa il backend canonico come sorgente dati di build;
- genera `robots.txt` e `sitemap.xml` in produzione;
- prerenderizza i detail pubblici in `/_prerender/film/*.html` e `/_prerender/cinema/*.html`;
- aggiunge rewrite specifiche verso i file prerenderizzati, lasciando il catch-all template come fallback tecnico;
- continua a gestire preview `noindex` tramite `robots.txt`, header `X-Robots-Tag` e meta robots forzato negli HTML generati.

## 2.2 Prerender build-time di film e cinema

I detail pubblici vengono costruiti a partire da questi endpoint canonici:

- `/api/programmazione/films?tab=tutti&page=...&pageSize=100`
- `/api/films/{id}/scheda`
- `/api/my-cinemas`
- `/api/my-cinemas/{id}/schedule?date=...`

Per ogni pagina generata il primo HTML include:

- title specifico;
- meta description specifica;
- canonical e `og:url` assoluti verso `--frontend-origin`;
- JSON-LD coerente (`Movie` e `MovieTheater`);
- un preface HTML minimo con contenuto utile al crawler, nascosto poi dal runtime dopo l'idratazione.

## 2.3 Canonical runtime coerente anche dopo l'idratazione

Per evitare che il runtime client-side riportasse canonical e metadata verso l'origine corrente del browser o verso path senza slug, sono stati riallineati:

- `frontend/CineBase.Web/wwwroot/js/seo.js`
- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`

In pratica:

- `seo.js` legge una origine canonica build-time da `meta name="x-cinebase-site-origin"`;
- in preview il generator aggiunge anche `meta name="x-cinebase-force-robots" content="noindex, nofollow"`, così il runtime non reintroduce pagine indicizzabili dopo `SEO.applyCurrentPage()`;
- `Routes.toSlug(...)` e i page script pubblici producono ora URL detail slugged coerenti con il prerender build-time;
- le canonical detail vengono riallineate a `/film/{id}-{slug}` e `/cinema/{id}-{slug}` anche durante gli update SEO lato client.

## 2.4 Manifest e note edge riallineati

Sono stati aggiornati anche:

- `frontend/CineBase.Web/edge/routes-manifest.json`
- `frontend/CineBase.Web/edge/README.md`

per riflettere che:

- il prerender build-time è parte del pacchetto statico reale;
- `/_prerender/` è una cartella tecnica interna, non una superficie canonica indicizzabile;
- la FASE 8 non è più un follow-up documentale ma una capacità implementata della recipe edge.

## 2.5 Smoke end-to-end sul generator

`tests/backend/Integration/FrontendHostedSmokeTests.cs` è stato esteso con uno smoke dedicato che:

- avvia un backend mockato locale per gli endpoint canonici usati in build;
- esegue `prepare-edge-deploy.mjs` in produzione e preview;
- verifica `robots.txt`, `sitemap.xml`, rewrite prerender, meta build-time e preview `noindex`.

---

## 3. Artefatti prodotti in produzione

## 3.1 `robots.txt`

Contiene:

- `Allow: /`
- `Disallow: /api/`
- `Disallow: /_prerender/`
- `Sitemap: <frontend-origin>/sitemap.xml`

## 3.2 `sitemap.xml`

Include:

- `/`
- `/programmazione`
- `/cinema`
- `/privacy`
- `/cookie`
- `/termini-e-condizioni`
- tutti i detail film prerenderizzati con successo
- tutti i detail cinema prerenderizzati con successo

## 3.3 Detail prerenderizzati

Per ogni film/cinema viene generato un file HTML tecnico sotto `/_prerender/` e una rewrite specifica dal path canonico pubblico verso quel file.

Questo consente di servire il primo HTML SEO-utile senza rendere `/_prerender/` la URL canonica pubblica del sito.

---

## 4. Preview noindex

In preview la FASE 8 mantiene la regola della FASE 7 e la rende coerente anche col prerender:

- `robots.txt` con `Disallow: /`
- `X-Robots-Tag: noindex, nofollow`
- `meta name="robots" content="noindex, nofollow"` negli HTML generati
- canonical assolute ancora puntate a `--frontend-origin`, non all'host preview

---

## 5. Verifiche eseguite

- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`

Risultato finale confermato:

- `robots.txt` e `sitemap.xml` non dipendono più dal frontend hosted;
- i detail film/cinema hanno un primo HTML SEO-utile nel pacchetto statico finale;
- produzione e preview restano distinguibili e coerenti;
- suite backend/test completa verde con **444/444 PASS**.

---

## Riferimenti

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `frontend/CineBase.Web/edge/routes-manifest.json`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/wwwroot/js/seo.js`
- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`
