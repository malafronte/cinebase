# FASE 9 - Test automatici e smoke multi-topologia

Data: 2026-05-17
Stato: **Completata**

---

## 1. Scopo

Chiudere la 5.2 con verifiche automatiche che riflettano davvero le topologie supportate del progetto, non solo il codice sorgente in isolamento.

La fase consolida quattro punti:

- backend canonical-only verificato sotto `/api`;
- CORS controllati su origini allowed e disallowed;
- smoke static-first coerenti con `direct-backend` ed `edge-rewrite`;
- guardrail strutturali contro il ritorno di proxy legacy frontend e alias root backend.

---

## 2. Modifiche implementate

## 2.1 Matrice provider/topologia coperta in automatico

`tests/backend/Integration/FrontendHostedSmokeTests.cs` include ora anche `FE13_PrepareEdgeDeploy_CoversRemainingProviderTopologyMatrix`.

Lo smoke completa la matrice rimasta fuori dai test precedenti:

- Cloudflare production `direct-backend`;
- Vercel preview `edge-rewrite`.

Le verifiche aggiunte fissano che:

- `runtime-config.js` generato usi URL assolute backend in `direct-backend` e URL relative `/api` + `/media` in `edge-rewrite`;
- Cloudflare production non reintroduca rewrite `/api` o `/media` come default implicito;
- Vercel preview esponga davvero le rewrite same-origin verso il backend e il blocco `noindex` globale previsto per gli ambienti preview;
- le rewrite prerender dei detail pubblici restino coerenti in entrambe le topologie coperte.

## 2.2 Guardrail strutturali su regressioni architetturali

Nello stesso file è stato aggiunto `FE14_SourceGuards_BlockLegacyProxyAndRootAliasRegression`.

Questo test automatizza i grep strutturali richiesti dalla fase e blocca il ritorno di:

- proxy `/api` e `/media` dentro `frontend/CineBase.Web/Program.cs`;
- responsabilità hosted-only come `robots.txt` e `sitemap.xml` nel dev host frontend;
- alias root backend come `app.MapFilmsEndpoints()` o `app.MapGet("/config/frontend"...)` fuori dal gruppo canonico `/api`;
- vecchi marker di compat layer frontend come `same-origin-proxy`, `LEGACY_TO_NAME`, `NAME_TO_LEGACY` e `toCanonicalUrl(...)`.

## 2.3 Copertura di fase consolidata

La FASE 9 non introduce nuovo comportamento di prodotto, ma chiude il pacchetto di verifiche automatiche della 5.2 componendo:

- `ApiCanonicalNamespaceIntegrationTests` per il backend canonical-only;
- `CorsConfigurationIntegrationTests` per allowed/disallowed origin e preflight;
- `FrontendHostedSmokeTests` per shell static-first, generator edge/static, SEO artifact, admin shell e matrice provider/topologia.

---

## 3. Verifiche eseguite

- `dotnet build backend/FilmAPI/FilmAPI.csproj`
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`
- `dotnet build tests/backend/FilmAPI.Tests.csproj`
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`

Risultato confermato:

- build backend/frontend/test verdi;
- copertura mirata FASE 9 verde con **43/43 PASS**;
- suite completa verde con **447/447 PASS**.

---

## 4. Esito

La FASE 9 formalizza che la 5.2 non dipende più da verifiche manuali sparse per garantire:

- correttezza del backend sotto `/api`;
- compatibilità `direct-backend` ed `edge-rewrite` sui provider supportati;
- assenza di regressioni verso il modello hosted/proxy della 5.1.

I gap residui dell'iterazione non sono più tecnici di runtime o topologia, ma solo documentali di consuntivo finale da chiudere nella FASE 10.

---

## Riferimenti

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`
- `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`
- `tests/backend/Integration/CorsConfigurationIntegrationTests.cs`
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `frontend/CineBase.Web/Program.cs`
- `backend/FilmAPI/Program.cs`
