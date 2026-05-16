# FASE 4 - Host minimale per `frontend/CineBase.Web`

Data: 2026-05-16
Stato: **Completata**

---

## Scopo

Ridurre `frontend/CineBase.Web/Program.cs` al ruolo target deciso per la 5.2:

- host minimale per sviluppo locale e smoke test;
- serving delle sole route canoniche frontend;
- nessuna responsabilità strutturale di proxy applicativo o SEO request-time.

---

## Modifiche applicate

## 1. `Program.cs` ridotto a static host canonico

`frontend/CineBase.Web/Program.cs` è stato riscritto come entry point minimale.

Ora fa solo questo:

- blocca con `404` le vecchie page route `.html` già rimosse nella FASE 3;
- serve gli asset statici da `wwwroot`;
- mappa le sole route canoniche del frontend verso i file HTML corrispondenti;
- mantiene `GET /favicon.ico` come risposta `204` per non sporcare gli smoke locali.

## 2. Rimosse le responsabilità hosted-only fuori target

Da `Program.cs` sono stati rimossi:

- la lettura di `CineBase:BackendBaseUrl` / `CINEBASE_BACKEND_BASE_URL`;
- il named `HttpClient` `backend-api`;
- il proxy `/api/*` e `/media/*`;
- `GET /robots.txt` e `GET /sitemap.xml` generati a runtime;
- gli header runtime `Link rel="canonical"` e `X-Robots-Tag` iniettati dal server;
- il rendering SEO request-time dei detail `/film/{idSlug}` e `/cinema/{idSlug}`.

Conseguenza:

- il frontend hosted non è più una front door applicativa same-origin;
- il browser non può più dipendere dal dev host per chiamare backend o media;
- le responsabilità SEO rimosse restano demandate alle FASI 7-8, dove sono già pianificate come artefatti/static generation.

## 3. Configurazione dev host alleggerita

`frontend/CineBase.Web/appsettings.Development.json` non contiene più `CineBase.BackendBaseUrl`, perché il dev host non deve più conoscere o mediare l'origine backend.

## 4. Smoke test riallineati al nuovo contratto

`tests/backend/Integration/FrontendHostedSmokeTests.cs` ora verifica esplicitamente che:

- le route canoniche continuino a servire la shell HTML corretta;
- `/api/*`, `/media/*`, `/robots.txt` e `/sitemap.xml` non siano più superfici del host frontend;
- i detail `/film/{idSlug}` e `/cinema/{idSlug}` restituiscano il template statico, senza enrichment SEO server-assisted;
- gli asset statici locali utili al dev host (`/js/runtime-config.js`, `components/*.html`) restino disponibili.

## 5. Note edge/documentali riallineate al nuovo ruolo del host

`frontend/CineBase.Web/edge/README.md` e `frontend/CineBase.Web/edge/routes-manifest.json` ora chiariscono che:

- il frontend hosted ASP.NET Core è un host minimale per sviluppo e smoke test;
- proxy applicativo e SEO request-time non vivono più nel runtime hosted;
- prerender build-time e `robots.txt` / `sitemap.xml` statici restano follow-up espliciti delle fasi successive, non responsabilità residue del dev host.

---

## Verifiche eseguite

| Comando | Esito |
| --- | --- |
| `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **OK** |

---

## Esito FASE 4

La FASE 4 è completata perché `frontend/CineBase.Web/Program.cs` è ora un host minimale, nettamente più piccolo e con responsabilità allineate alla 5.2:

- serving locale delle sole route canoniche frontend;
- nessun proxy applicativo residuo;
- nessuna SEO request-time hosted-only residua.

Il riallineamento del runtime frontend verso il modello direct-to-backend, delle recipe edge e della pipeline SEO resta correttamente tracciato nelle FASI 6-8.

---

## Riferimenti

- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/appsettings.Development.json`
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/routes-manifest.json`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
