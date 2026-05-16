# FASE 0 - Baseline 5.2 e Inventario Residui

Data: 2026-05-16
Stato: **Completata**

---

## 0.1 Baseline build e test

| Comando | Esito |
| --- | --- |
| `dotnet build backend/FilmAPI/FilmAPI.csproj` | **OK** (0 warning, 0 errori) |
| `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` | **OK** (0 warning, 0 errori) |
| `dotnet build tests/backend/FilmAPI.Tests.csproj` | **OK** (0 warning, 0 errori) |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **432/432 PASS, 0 FAIL, 0 SKIP** |
| `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/routes.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/api.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/auth.js` | **OK** |

**Baseline fissata**: repository funzionante, build pulita e suite corrente verde con **432 test**.

---

## 0.2 Fotografia di partenza post-5.1

- il backend ha già un namespace canonico `/api`, ma mantiene ancora alias root legacy e `/config/frontend` anche fuori dal namespace canonico;
- il frontend serve URL canoniche, ma `frontend/CineBase.Web/Program.cs` resta ancora un host applicativo con redirect legacy, proxy `/api` e `/media`, `robots.txt`, `sitemap.xml` e SEO request-time per i detail;
- il runtime frontend e gli artefatti edge assumono ancora `same-origin-proxy` come default semantico;
- CORS e link generation backend condividono ancora la stessa variabile `FRONTEND_BASE_URL`, con estensione via `FRONTEND_ALLOWED_ORIGINS`;
- la strategia SEO e `preview noindex` è stata decisa nei documenti 5.2, ma non è ancora implementata nella pipeline o negli artefatti statici.

---

## 0.3 Matrice residui da eliminare

| ID | Area | Evidenza | Conseguenza 5.2 | Fase target |
| --- | --- | --- | --- | --- |
| R1 | Frontend hosted | `frontend/CineBase.Web/Program.cs:30-47`, `frontend/CineBase.Web/Program.cs:255-297`, `frontend/CineBase.Web/Program.cs:312-349`, `frontend/CineBase.Web/Program.cs:399-524` | Il frontend hosted resta redirector legacy, reverse proxy applicativo e punto di generazione SEO request-time invece di diventare host minimale. | FASE 4, FASE 8 |
| R2 | Frontend routing legacy | `frontend/CineBase.Web/wwwroot/js/routes.js:69-109`, `frontend/CineBase.Web/wwwroot/js/routes.js:216-274`, `frontend/CineBase.Web/wwwroot/js/route-guard.js:262` | Il frontend non è ancora canonical-only: continua a riconoscere `.html` legacy e a promuovere query storiche verso path canonici. | FASE 3 |
| R3 | Runtime frontend | `frontend/CineBase.Web/wwwroot/js/runtime-config.js:1-4`, `frontend/CineBase.Web/wwwroot/js/runtime-config.js:83-101`, `frontend/CineBase.Web/edge/routes-manifest.json:4-25` | `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode` continuano a raccontare come modello primario il same-origin proxy, non il browser -> backend diretto. | FASE 6, FASE 7 |
| R4 | Backend public surface | `backend/FilmAPI/Program.cs:227-287`, `backend/FilmAPI/Endpoints/MediaEndpoints.cs:8` | Il backend non è ancora canonical-only: espone sia `/api/*` sia alias root legacy, compreso `/config/frontend` in root e `MapMediaEndpoints()` anche fuori da `/api`. | FASE 2 |
| R5 | Configurazione backend e CORS | `backend/FilmAPI/Program.cs:103-114`, `backend/FilmAPI/Program.cs:300-346`, `backend/FilmAPI/Services/AccountEmailService.cs:19-31`, `backend/FilmAPI/Services/AuthService.cs:420-423`, `backend/FilmAPI/Services/ExternalAuthService.cs:445-448`, `backend/FilmAPI/Services/AccountDeletionService.cs:358-361`, `backend/FilmAPI/Services/UserAdminService.cs:629-632`, `backend/FilmAPI/Services/PagamentoService.cs:782-784`, `backend/FilmAPI/Services/BigliettoService.cs:213-244`, `backend/FilmAPI/Endpoints/AuthEndpoints.cs:273-315` | `FRONTEND_BASE_URL` continua a valere insieme come base URL pubblica del frontend e fonte per le origini browser consentite, quindi link generation e policy CORS restano accoppiate. | FASE 5 |
| R6 | SEO statica e prerender | `frontend/CineBase.Web/Program.cs:143-208`, `frontend/CineBase.Web/Program.cs:399-524`, `frontend/CineBase.Web/wwwroot/scheda-film.html:7-45`, `frontend/CineBase.Web/wwwroot/my-cinemas.html:7-43` | `robots.txt`, `sitemap.xml` e l'enrichment iniziale di `/film/{idSlug}` e `/cinema/{idSlug}` dipendono ancora dal runtime hosted invece che dalla pipeline build-time. | FASE 8 |
| R7 | Preview indexing control | `frontend/CineBase.Web/Program.cs:143-155`, `frontend/CineBase.Web/edge/README.md:45-53`, `docs/project/dev_iteration/5.2/PreviewNoIndex.md:41-103` | I preview `noindex` sono definiti solo a livello documentale: oggi il runtime hosted genera sempre un `robots.txt` orientato alla produzione e gli artefatti edge non hanno ancora automazione preview-specifica. | FASE 7, FASE 8 |
| R8 | Edge artifacts | `frontend/CineBase.Web/edge/_redirects:3-70`, `frontend/CineBase.Web/edge/vercel.json:14-298`, `frontend/CineBase.Web/edge/routes-manifest.json:3-25`, `frontend/CineBase.Web/edge/routes-manifest.json:353-356`, `frontend/CineBase.Web/edge/README.md:21-23`, `frontend/CineBase.Web/edge/README.md:45-53` | Il deploy edge/static è ancora descritto attorno a rewrites same-origin e a gap hosted-only, quindi non rappresenta ancora il modello canonico API-first. | FASE 7 |
| R9 | Test e documentazione | `tests/backend/Integration/FrontendHostedSmokeTests.cs:54-199`, `tests/backend/Integration/LegalAcceptanceIntegrationTests.cs:167-185`, `docs/project/status.md`, `docs/project/dev_iteration/5.1/PianoDiLavoro.md:1412-1422`, `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md:231-233`, `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md:1033` | La suite e la documentazione riflettono ancora comportamenti legacy/hosted che andranno riallineati mano a mano che il compat layer verrà rimosso. | FASE 9, FASE 10 |

---

## 0.4 Classificazione file da pulire

| Area | File | Classe | Nota operativa |
| --- | --- | --- | --- |
| Frontend | `frontend/CineBase.Web/Program.cs` | cleanup primario | Rimuovere proxy `/api` e `/media`, redirect `.html`, `robots.txt`, `sitemap.xml` hosted e SEO request-time dai detail. |
| Frontend | `frontend/CineBase.Web/wwwroot/js/routes.js` | cleanup primario | Eliminare `LEGACY_TO_NAME`, `NAME_TO_LEGACY` e la logica di canonicalizzazione legacy. |
| Frontend | `frontend/CineBase.Web/wwwroot/js/runtime-config.js` | cleanup primario | Cambiare il default semantico da `same-origin-proxy` a configurazione esplicita API-first. |
| Frontend | `frontend/CineBase.Web/wwwroot/js/route-guard.js` | cleanup secondario | Smettere di dipendere dal compat helper `toCanonicalUrl(...)` quando il routing legacy sarà rimosso. |
| Frontend | `frontend/CineBase.Web/wwwroot/scheda-film.html` | template da preservare | Template detail film da rendere sorgente del prerender build-time. |
| Frontend | `frontend/CineBase.Web/wwwroot/my-cinemas.html` | template da preservare | Template detail cinema da rendere sorgente del prerender build-time. |
| Frontend | `frontend/CineBase.Web/wwwroot/index.html` | static-first da preservare | Home già coerente con metadata statici: va mantenuta compatibile con pipeline SEO. |
| Frontend | `frontend/CineBase.Web/wwwroot/programmazione.html` | static-first da preservare | Pagina client-driven ma già arricchita con HTML iniziale utile. |
| Backend | `backend/FilmAPI/Program.cs` | cleanup primario | Rimuovere alias root legacy e separare esplicitamente configurazione CORS da link generation. |
| Backend | `backend/FilmAPI/Endpoints/AuthEndpoints.cs` | eccezione tecnica da riesaminare | I callback OIDC vanno valutati come callback esterne reali, non rimossi automaticamente insieme agli alias root. |
| Backend | `backend/FilmAPI/Services/AccountEmailService.cs`, `AuthService.cs`, `ExternalAuthService.cs`, `AccountDeletionService.cs`, `UserAdminService.cs`, `PagamentoService.cs`, `BigliettoService.cs` | refactor configurazione | Portare i consumer di `FRONTEND_BASE_URL` verso un contratto più esplicito (`FRONTEND_PUBLIC_BASE_URL` e derivati). |
| Backend | `backend/.env.example` | refactor configurazione | Documentare la separazione tra URL frontend pubblica, origini CORS e URL tecnici. |
| Edge | `frontend/CineBase.Web/edge/_redirects` | cleanup primario | Passare da template proxy-centrico a recipe direct-to-backend canonica con rewrite opzionale. |
| Edge | `frontend/CineBase.Web/edge/vercel.json` | cleanup primario | Stesso riallineamento di `_redirects`, più supporto a preview `noindex`. |
| Edge | `frontend/CineBase.Web/edge/routes-manifest.json` | cleanup primario | Aggiornare il manifest per raccontare runtime API-first e non `canonical-pages-plus-proxied-backend`. |
| Edge | `frontend/CineBase.Web/edge/README.md` | cleanup primario | Sostituire il cutover hosted/proxy come target con recipe API-first e note preview/prod separate. |
| Test | `tests/backend/Integration/FrontendHostedSmokeTests.cs` | migrazione test | Oggi valida legacy redirect, proxy same-origin e SEO hosted; andrà rifocalizzato sulle topologie canoniche 5.2. |
| Test | `tests/backend/Integration/LegalAcceptanceIntegrationTests.cs` | migrazione test | Sposta l'assert di config frontend da `/config/frontend` root al namespace canonico quando FASE 2 rimuoverà l'alias legacy. |
| Test | `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs` | copertura da estendere | Già utile come base canonical-only; andrà esteso quando spariranno gli alias root. |
| Docs | `docs/project/status.md`, `docs/project/changelog.md`, `docs/project/dev_iteration/5.1/PianoDiLavoro.md`, `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md` | cleanup documentale | Conservare la 5.1 come baseline storica, ma non come target architetturale vigente. |

---

## 0.5 Template HTML da preservare per il prerender build-time

| File | Superficie | Stato attuale | Ruolo 5.2 |
| --- | --- | --- | --- |
| `frontend/CineBase.Web/wwwroot/index.html` | `/` | Pagina pubblica static-first con metadata e JSON-LD già presenti (`index.html:7-22`). | Artefatto statico canonico di produzione e preview. |
| `frontend/CineBase.Web/wwwroot/programmazione.html` | `/programmazione` | Pagina pubblica client-driven con HTML iniziale utile e metadata stabili (`programmazione.html:7-57`). | Artefatto static-first canonico, non dettaglio da prerender dedicato. |
| `frontend/CineBase.Web/wwwroot/scheda-film.html` | `/film/{idSlug}` | Template con metadata base, JSON-LD e marker `<!-- SEO_PREFACE -->` (`scheda-film.html:7-45`). | Template primario per prerender film build-time. |
| `frontend/CineBase.Web/wwwroot/my-cinemas.html` | `/cinema/{idSlug}` | Template con metadata base, JSON-LD e marker `<!-- SEO_PREFACE -->` (`my-cinemas.html:7-43`). | Template primario per prerender cinema build-time. |
| `frontend/CineBase.Web/wwwroot/privacy.html`, `cookie.html`, `termini-condizioni.html` | pagine legali pubbliche | Superfici statiche già canoniche e indicizzabili. | Restano parte del pacchetto statico e della sitemap build-time. |

Non rientrano nel compat layer delle page route pubbliche:

- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`;
- `frontend/CineBase.Web/wwwroot/components/footer-landing.html`;
- il loro caricamento da `frontend/CineBase.Web/wwwroot/js/template-loader.js:82-83`.

Questi file sono partial statici, non alias legacy di pagina, quindi non vanno trattati come target della FASE 3.

---

## 0.6 Baseline operativa per le fasi successive

- FASE 2 parte da un backend funzionante ma ancora dual-surface: la rimozione degli alias root può essere trattata come cleanup deliberato, non come introduzione di `/api` da zero.
- FASE 3 parte da un frontend già canonico per le URL principali, ma con compat layer ancora attivo e verificato nei test.
- FASE 4 può alleggerire `frontend/CineBase.Web/Program.cs` solo dopo avere spostato fuori da esso proxy, redirect legacy e responsabilità SEO request-time.
- FASE 5 deve introdurre un contratto di configurazione più pulito tra `FRONTEND_PUBLIC_BASE_URL`, allowlist CORS e URL tecnici opzionali.
- FASE 7 deve trasformare gli artefatti edge da modalità same-origin predefinita a recipe direct-to-backend canonica con rewrite opzionale.
- FASE 8 deve sostituire in pipeline ciò che oggi è ancora hosted-only: `robots.txt`, `sitemap.xml`, prerender detail e preview `noindex`.

**Conclusione FASE 0**: la baseline 5.2 e ora esplicita, verificata e collegata ai file reali da ripulire nelle fasi successive.
