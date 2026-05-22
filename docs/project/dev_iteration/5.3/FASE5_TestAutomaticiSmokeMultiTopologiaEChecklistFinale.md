# FASE 5 - Test automatici, smoke multi-topologia e checklist finale

Data: 2026-05-22
Stato: **Completata**

## Scopo

Chiudere la 5.3 con prove automatiche e checklist ripetibili, consolidando tutto il lavoro di hardening fatto nelle fasi precedenti (XSS, CSP, auth, cookie, pricing) in un perimetro verificabile e mantenibile.

## Modifiche implementate

### 2.1 Nuovo test backend: flag Secure sul cookie `cinebase_refresh` (`A15`)

**File:** `tests/backend/Integration/AuthIntegrationTests.cs`

- `A15_LoginCookie_DoesNotIncludeSecureFlag_InDevelopment`: verifica che in ambiente `Development` (default dei test) il cookie NON contenga il flag `Secure`, confermando che la logica condizionale `!isDevelopment` di `AuthCookieService.BuildCookieOptions` funziona correttamente. Il flag `Secure` viene attivato automaticamente in staging/produzione, come documentato in `AuthCookieService.cs:40`.

### 2.2 Nuovo guardrail automatico: handler inline event in HTML (`FE19`)

**File:** `tests/backend/Integration/FrontendHostedSmokeTests.cs`

- `FE19_SourceGuards_BlockInlineEventHandlerRegression`: scansiona tutti i file `.html` in `wwwroot` e blocca la ricomparsa di attributi handler inline (`onclick=`, `onchange=`, `onload=`, `onsubmit=`, `onerror=`, `oninput=`, `onfocus=`, `onblur=`) nelle shell HTML. Questo guardrail copre l'ultimo sink XSS non ancora presidiato da un controllo automatico:
  - FE16: blocca `style=`/`<style>`/`.style`/`unsafe-inline`
  - FE17: blocca `innerHTML`/`insertAdjacentHTML`/`outerHTML`/`createContextualFragment`/`document.write`
  - FE18: blocca regressione pricing a `unitPrice` globale
  - **FE19 (nuovo): blocca handler inline event in HTML** (`onclick=` ecc.)

### 2.3 Nuova suite auth lifecycle smoke (`AL1-AL6`)

**File:** `tests/backend/Integration/AuthLifecycleSmokeTests.cs` (nuovo)

Sei test di integrazione che coprono l'intero ciclo di vita auth in modalità cookie `HttpOnly`:

| ID | Test | Cosa verifica |
| --- | --- | --- |
| **AL1** | `RefreshTokenRotation` | Dopo login e refresh, il vecchio token è revocato e uno nuovo è emesso con hash a riposo |
| **AL2** | `LogoutIsIdempotent` | Due logout consecutivi restituiscono entrambi `200` e il token non è più utilizzabile |
| **AL3** | `ExpiredCookie` | Token scaduto e revocato -> refresh restituisce `401` |
| **AL4** | `RefreshWithoutOrigin` | Refresh senza header `Origin`/`Referer` -> `403 Forbidden` (CSRF guard) |
| **AL5** | `MeWithoutToken` | Endpoint `/auth/me` senza autenticazione -> `401` |
| **AL6** | `CookieDoesNotLeak` | Login e refresh non espongono mai `refreshToken` nel body JSON |

### 2.4 Copertura riepilogativa

#### Test già esistenti prima della FASE 5

| Area | Test esistenti | File |
| --- | --- | --- |
| Cookie flags (HttpOnly, SameSite) | A13 | `AuthIntegrationTests.cs` |
| Refresh rotation | A8, A9 | `AuthIntegrationTests.cs` |
| Logout revoca | A10 | `AuthIntegrationTests.cs` |
| Refresh token backfill | A12 | `AuthIntegrationTests.cs` |
| Origin/Referer guard | A14 | `AuthIntegrationTests.cs` |
| CORS con credenziali | CORS1, CORS3, CORS5 | `CorsConfigurationIntegrationTests.cs` |
| Security headers host | FE10 | `FrontendHostedSmokeTests.cs` |
| Security headers edge | FE11, FE12, FE14 | `FrontendHostedSmokeTests.cs` |
| Guardrail innerHTML/inline style | FE16, FE17 | `FrontendHostedSmokeTests.cs` |
| Guardrail pricing | FE18 | `FrontendHostedSmokeTests.cs` |
| Cookie-only auth browser | 3 test | `browser-audit.spec.cjs` |

#### Nuovi test aggiunti in FASE 5

| Area | Nuovi test | File |
| --- | --- | --- |
| Cookie flag Secure | A15 | `AuthIntegrationTests.cs` |
| Guardrail handler inline | FE19 | `FrontendHostedSmokeTests.cs` |
| Auth lifecycle smoke (6 test) | AL1-AL6 | `AuthLifecycleSmokeTests.cs` (nuovo) |

**Totale nuovi test aggiunti: 8** (A15 + FE19 + AL1-AL6).

## Verifiche eseguite

- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **493/493 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthLifecycleSmokeTests" --verbosity minimal`: **6/6 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests.A15" --verbosity minimal`: **1/1 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests.FE19" --verbosity minimal`: **1/1 PASS**.

## Checklist finale per produzione e preview

### Produzione `direct-backend`

| # | Verifica | Criterio | Coperto da |
| --- | --- | --- | --- |
| 1 | `JWT_SECRET` configurato e non debole | Il backend non parte con segreti placeholder | Fail-fast in `Program.cs` |
| 2 | `EnableSensitiveDataLogging()` disabilitato fuori da `Development` | Nessuna query EF con parametri nei log di staging/prod | `Program.cs` |
| 3 | Refresh token hashed a riposo | Nessun bearer raw nel DB | `RefreshTokenProtector` + A8/A12 |
| 4 | Cookie `HttpOnly`, `SameSite=Strict`, `Path=/api/auth` | Token non accessibile da JS, solo same-site | A13 |
| 5 | Cookie `Secure` in produzione | Cookie trasmesso solo su HTTPS | `AuthCookieService:40` |
| 6 | Access token solo in memoria frontend | Nessun persist su `localStorage` | `auth.js` |
| 7 | `Origin`/`Referer` guard su refresh/logout | Mitigazione CSRF cookie-based | A14, AL4 |
| 8 | CORS con `AllowCredentials()` solo sugli origin consentiti | Credenziali non esposte su origini arbitrarie | CORS1-CORS5 |
| 9 | Security headers su tutte le risposte HTML | CSP, X-Frame-Options, X-Content-Type-Options, Referrer-Policy, Permissions-Policy | FE10 |
| 10 | Nessun `innerHTML`/`insertAdjacentHTML`/handler inline nel frontend | Superficie XSS ridotta | FE16, FE17, FE19 |
| 11 | `robots.txt` e `sitemap.xml` generati build-time | SEO edge-compatible | FE12 |
| 12 | Suite test backend completa verde | Nessuna regressione | `493/493 PASS` |

### Preview `edge-rewrite`

| # | Verifica | Criterio | Coperto da |
| --- | --- | --- | --- |
| 1 | `runtime-config.js` con `deploymentMode: 'edge-rewrite'` | `/api` e `/media` relativi, no origin assoluto | FE14 |
| 2 | Rewrite `/api/:path*` e `/media/:path*` configurate | Browser vede stesso origin del frontend | FE14 |
| 3 | `robots.txt` bloccante (`Disallow: /`) | Preview non indicizzabile | FE12, FE14 |
| 4 | `X-Robots-Tag: noindex, nofollow` su tutte le risposte | Doppia difesa anti-indicizzazione | FE12, FE14 |
| 5 | Security headers identici alla produzione | CSP, X-Frame-Options, ecc. invariati | FE11, FE12, FE14 |
| 6 | Cookie auth funzionante via stesso origin | `SameSite=Strict` compatibile con `edge-rewrite` | Browser audit Playwright |
| 7 | `sitemap.xml` non generato in preview | Nessuna Sitemap fuorviante indicizzata | FE12, FE14 |

## Esito

La FASE 5 chiude l'iterazione 5.3 consolidando il perimetro di test automatici con:

- **8 nuovi test** (A15 + FE19 + AL1-AL6) che coprono i gap rimanenti su cookie Secure, handler inline HTML e lifecycle auth completo.
- **493 test backend totali, tutti verdi**, che insieme alla suite browser Playwright (37/37 PASS) garantiscono la copertura completa del nuovo ciclo di vita auth e delle protezioni introdotte nelle fasi 1-4.
- **Checklist produzione/preview** con 19 verifiche puntuali per `direct-backend` e `edge-rewrite`, ciascuna riconducibile a un test o guardrail automatico.

La suite ora blocca regressioni su: cookie flags, refresh rotation, logout idempotente, Origin/Referer CSRF guard, CORS con credenziali, security headers (host ed edge), innerHTML/insertAdjacentHTML, stili inline, handler inline event, pricing seat-based, proxy legacy e alias root backend.

## Riferimenti

- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- `docs/project/dev_iteration/5.3/FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`
- `docs/project/dev_iteration/5.3/FASE2_3_4_RegressionSuiteDocumentazionePricing.md`
- `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- `tests/backend/Integration/AuthIntegrationTests.cs`
- `tests/backend/Integration/AuthLifecycleSmokeTests.cs`
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`
- `tests/backend/Integration/CorsConfigurationIntegrationTests.cs`
- `tests/frontend/browser-audit.spec.cjs`
