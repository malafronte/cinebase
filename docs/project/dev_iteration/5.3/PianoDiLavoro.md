# Piano di Lavoro - Iterazione 5.3

Autore: OpenCode

## Obiettivo

Portare CineBase da uno stato "funzionante ma poco hardenizzato" a uno stato in cui:

- il rischio di furto sessione lato browser sia drasticamente ridotto;
- la superficie XSS sia significativamente più bassa;
- header, deploy statico/edge e backend siano coerenti con un profilo di sicurezza più serio;
- il tutto resti compatibile con il modello 5.2 `API-first`, `static-first`, `direct-backend` come topologia canonica.

## Decisioni Guida della 5.3

- non reintrodurre `frontend/CineBase.Web` come proxy applicativo canonico;
- non introdurre sessione server-side o BFF come soluzione primaria;
- considerare come target preferito il modello `access token in memoria + refresh token HttpOnly`;
- usare preview `edge-rewrite` quando serve testare auth con cookie senza aprire configurazioni cross-site più deboli;
- considerare obbligatorio l'hardening di base indipendentemente dal modello auth scelto.

## Stato Avanzamento Fasi

| Fase | Stato | Note |
| --- | --- | --- |
| FASE 0 - Chiusura requisiti e threat model 5.3 | **Completata** | Deliverable: `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`; produzione fissata su `direct-backend` same-site, preview auth-sensitive su `edge-rewrite`, `SameSite=Strict` approvato come target default |
| FASE 1 - Riduzione superficie XSS e rimozione pattern DOM pericolosi | **Completata** | Deliverable: `docs/project/dev_iteration/5.3/FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`; chiusi sink critici, render errore HTML e handler inline dei flussi principali; validazione successiva completata con guardrail FE17, smoke hosted `33/33 PASS` e audit Playwright/Edge `33/33 PASS` |
| FASE 2 - Security headers, CSP e dipendenze terze | **Completata** | Header verificabili su ASP.NET host e generator edge; asset UI self-hosted/build-time (`tailwind.css`, Inter, Font Awesome), CSP enforced/report-only riallineate senza CDN remoti né `unsafe-inline` lato `style-src`, con `style-src-attr 'none'` esplicito e guardrail automatico contro regressioni inline-style |
| FASE 3 - Hardening backend auth, segreti, log e token storage | **Proposta** | Fail-fast su segreti, log safe, refresh token hash, logout e clock skew |
| FASE 4 - Migrazione auth a memoria + cookie HttpOnly | **Proposta** | Adattamento mirato di `auth.js`, `api.js`, `route-guard.js`, CORS e auth endpoints |
| FASE 5 - Test automatici, smoke multi-topologia e checklist finale | **Proposta** | Regressione su XSS/base rendering, cookie/CORS, preview/prod; prime verifiche browser-based reali già introdotte in repo, ma la chiusura completa della fase resta ancora aperta |

---

## FASE 0 - Chiusura requisiti e threat model 5.3

## Scopo

Fissare i vincoli operativi prima di toccare il codice, così da evitare un hardening incoerente con la 5.2.

## Attività

- confermare quale sarà il dominio frontend di produzione e quale quello backend;
- confermare se produzione userà sottodomini dello stesso sito;
- confermare se i preview che devono testare login/logout useranno `edge-rewrite`;
- decidere se lo sviluppo locale dovrà usare HTTPS per i flussi auth hardenizzati;
- fissare una matrice di minacce sintetica: XSS, CSRF su refresh/logout, leakage di token, leakage di log, segreti mancanti.

## Criteri di accettazione

- esiste una decisione documentata su `direct-backend` produzione e `edge-rewrite` preview auth-sensitive;
- è chiaro se `SameSite=Strict` è compatibile con la topologia target;
- la 5.3 ha un perimetro chiuso e non ambiguo.

## Esito

- Deliverable della fase: `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- Produzione confermata su `direct-backend` con frontend e backend same-site in HTTPS.
- Preview auth-sensitive confermati su `edge-rewrite`, senza aprire topologie cross-site più deboli solo per comodità di test.
- `SameSite=Strict` approvato come target default del refresh cookie; HTTPS locale richiesto per chiudere le fasi cookie-based.

---

## FASE 1 - Riduzione superficie XSS e rimozione pattern DOM pericolosi

## Scopo

Chiudere i sink XSS più pericolosi prima di discutere se `localStorage` o `HttpOnly` siano abbastanza sicuri.

## Attività

- sostituire i render `innerHTML` che interpolano dati backend in pagine pubbliche e auth-adjacent con rendering safe via `textContent`, `createElement` o escaping centralizzato affidabile;
- correggere il toast globale in `wwwroot/js/utils.js` per evitare injection via messaggi backend;
- bonificare i render di ordini, biglietti, cinema, film e anagrafiche utente che oggi concatenano stringhe HTML non escapate;
- rimuovere progressivamente gli handler inline `onclick="..."` dalle superfici più esposte;
- evitare che i componenti HTML caricati dinamicamente dipendano da script inline eseguiti via `template-loader.js`.

## Ordine consigliato

1. superfici pubbliche: home, programmazione, scheda film, cinema, acquisto;
2. superfici auth/account: login, profilo, ordini, biglietti;
3. superfici admin: utenti, rimborsi, cataloghi.

## Criteri di accettazione

- i sink più critici del documento di audit non usano più `innerHTML` con dati backend grezzi;
- i messaggi errore non sono più iniettati come HTML;
- le superfici pubbliche e account non richiedono più handler inline per i flussi principali.

## Esito

- Deliverable della fase: `docs/project/dev_iteration/5.3/FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`
- `template-loader.js` non consente più dipendenze da script inline o attributi `on*` nei componenti caricati dinamicamente.
- I sink critici delle superfici pubbliche, account e admin sono stati riallineati a DOM API, `textContent`, escaping centralizzato o binding espliciti.
- I messaggi errore critici passano ora da rendering DOM-safe, inclusi gli ultimi residui chiusi in `shows.js` e `refund-review.js`.
- La validazione browser-based successiva ha chiuso anche gli ultimi residui della famiglia target in `frontend/CineBase.Web/wwwroot/js/pages/profilo.js` e `frontend/CineBase.Web/wwwroot/js/template-loader.js`, aggiungendo inoltre il guardrail `FE17_SourceGuards_BlockHtmlStringSinkRegression` nella suite hosted.
- Il browser audit ha evidenziato bug prodotto reali in `frontend/CineBase.Web/wwwroot/css/styles.css` e `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: il primo faceva battere le classi custom `display:*` contro `hidden`, il secondo aveva helper DOM mancanti e un render del dettaglio cinema che trattava una stringa come `DocumentFragment`.
- Verifiche di chiusura aggiornate: grep strutturali puliti su handler inline, `insertAdjacentHTML(...)` e sink HTML-string della famiglia target; `node --check` verde sui file JS ritoccati in chiusura e sulla suite `tests/frontend/browser-audit.spec.cjs`; `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **33/33 PASS**; `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **33/33 PASS, 0 FAIL, 0 SKIP**.
- Gli smoke browser completi sulle pagine ad alto rischio ora esistono nel repo sotto `tests/frontend/`, usando Playwright con Edge di sistema e `webServer` gestito dalla config; la chiusura completa della FASE 5 resta comunque separata, perché i temi auth/cookie/CORS multi-topologia non sono ancora stati esauriti.

---

## FASE 2 - Security headers, CSP e dipendenze terze

## Scopo

Introdurre difese browser reali e rendere possibile una CSP seria sia su ASP.NET host sia sui deploy Vercel/Cloudflare.

## Attività

- aggiungere header minimi su tutte le topologie:
- `Content-Security-Policy`
- `X-Frame-Options` o `frame-ancestors`
- `X-Content-Type-Options: nosniff`
- `Referrer-Policy`
- `Permissions-Policy`
- definire una prima CSP in `Report-Only` e poi una CSP enforced;
- estendere `prepare-edge-deploy.mjs`, `_headers` e `vercel.json` per emettere gli header anche sui deploy statici/edge;
- aggiungere gli stessi header nel frontend hosted ASP.NET per la topologia di sviluppo/smoke;
- rimuovere il più possibile dipendenze da script inline e da `cdn.tailwindcss.com` lato produzione;
- valutare self-hosting o build-time asset locali per Tailwind e, dove utile, SRI sugli asset terzi residui.

## Criteri di accettazione

- produzione e preview hanno header di sicurezza verificabili;
- esiste almeno una CSP `Report-Only` riproducibile nelle topologie supportate;
- gli asset/script più critici non impediscono più un'evoluzione verso CSP forte.

## Esito

- Header browser reali aggiunti su `frontend/CineBase.Web/Program.cs` e sugli output edge/static generati da `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`, con artefatti committed riallineati in `edge/_headers` e `edge/vercel.json`.
- Localizzati gli asset UI principali con una toolchain npm minima sotto `frontend/CineBase.Web`: Tailwind 3 build-time su `wwwroot/css/tailwind.css`, Inter self-hosted sotto `wwwroot/vendor/inter/` e Font Awesome self-hosted sotto `wwwroot/vendor/fontawesome/`.
- La CSP enforced e la `Content-Security-Policy-Report-Only` sono ora allineate a soli asset self-hosted per script/font/CSS, senza allowlist verso `cdn.tailwindcss.com`, Google Fonts o Font Awesome CDN, e con `style-src 'self'` + `style-src-attr 'none'` al posto di `unsafe-inline`.
- Aggiunti anche `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin` e `Permissions-Policy` coerente con le capability reali (`geolocation`, `camera`).
- Rimossi ulteriori blocker interni alla CSP forte: estratti gli ultimi script inline da `dashboard.html`, `films.html`, `cinemas.html`, `categorie.html`, `registi.html`, `privacy.html`, `cookie.html`, `termini-condizioni.html`; eliminati anche i residui `style="display:none"` nelle shell HTML e spostati i JSON-LD statici dalla shell HTML alla generazione runtime via `seo.js`.
- Verifiche di chiusura: grep strutturali puliti su script inline, `style="`, `.style.` e `unsafe-inline`; `node --check` verde sui file JS toccati; `npm run build:assets` verde sulla toolchain locale; `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **32/32 PASS, 0 FAIL, 0 SKIP**.
- Guardrail operativo aggiunto in chiusura: `FE16_SourceGuards_BlockInlineStyleAndUnsafeInlineRegression` nella suite `FrontendHostedSmokeTests`, per bloccare regressioni su `style=`, `<style>`, `element.style.*`, `createElement('style')`, `setAttribute('style', ...)` e `unsafe-inline` nelle sorgenti frontend/CSP.

---

## FASE 3 - Hardening backend auth, segreti, log e token storage

## Scopo

Chiudere i gap backend che oggi rendono il sistema fragile anche indipendentemente dal browser.

## Attività

- rimuovere i fallback hardcoded di `JWT_SECRET` e fallire in avvio se i segreti obbligatori non sono configurati;
- disabilitare `EnableSensitiveDataLogging()` e `EnableDetailedErrors()` fuori da `Development`;
- rendere i log applicativi coerenti con un profilo safe per staging/prod;
- memorizzare i refresh token hashed a riposo invece che in chiaro;
- impostare esplicitamente `ClockSkew` nella validazione JWT;
- riallineare il flusso di logout così che la revoca server-side avvenga davvero;
- valutare un controllo `Origin`/`Referer` sugli endpoint auth che diventeranno cookie-based.

## Criteri di accettazione

- il backend non parte con segreti di default deboli;
- i refresh token non risultano più leggibili dal DB come bearer raw values;
- i log di produzione non includono dati sensibili non necessari;
- login, refresh e logout hanno semantica esplicita e verificabile.

---

## FASE 4 - Migrazione auth a memoria + cookie HttpOnly

## Scopo

Applicare lo schema target del tutorial `5.6.3.1` senza alterare l'architettura API-first.

## Attività

- far restituire al backend l'access token nel body ma impostare il refresh token via `Set-Cookie` `HttpOnly; Secure`;
- salvare l'access token solo in memoria nel frontend;
- introdurre `silent refresh` al bootstrap pagina;
- adattare `auth.js`, `api.js` e `route-guard.js` perché usino il cookie solo per refresh/logout;
- usare `credentials: 'include'` dove necessario;
- aggiornare la policy CORS per supportare i cookie nelle sole topologie che lo richiedono;
- mantenere `direct-backend` come canonico in produzione e usare `edge-rewrite` nei preview auth-sensitive se il dominio preview non è same-site.

## Scelte da evitare

- non migrare a sessione server-side;
- non spostare tutto sotto lo stesso host tramite proxy applicativo come nuova regola di prodotto;
- non usare `SameSite=None` e aperture CORS ampie se non c'è un motivo architetturale forte e documentato.

## Criteri di accettazione

- il refresh token non è più accessibile via JavaScript;
- il browser sopravvive al reload tramite refresh silenzioso;
- i preview che devono testare auth restano funzionanti tramite topologia documentata;
- le richieste protette continuano a usare il contratto API-first.

---

## FASE 5 - Test automatici, smoke multi-topologia e checklist finale

## Scopo

Chiudere la 5.3 con prove automatiche e checklist ripetibili, non solo con ragionamento architetturale.

## Attività

- aggiungere test backend su cookie flags, rotazione refresh, logout e CORS con credenziali;
- aggiungere smoke frontend/topologia su bootstrap auth, refresh automatico e flussi login/logout;
- aggiungere verifiche sui security headers per ASP.NET host e output edge generati;
- aggiungere guardrail semplici contro regressioni `innerHTML`/handler inline almeno nelle superfici più sensibili;
- produrre una checklist finale per produzione `direct-backend` e preview `edge-rewrite`.

## Criteri di accettazione

- esistono test o smoke che coprono il nuovo ciclo di vita auth;
- esistono verifiche automatiche su header principali;
- la topologia di produzione e quella preview sono entrambe documentate e verificabili.

---

## Sequenza Raccomandata

La sequenza consigliata per ridurre rischio e rework è:

1. FASE 0
2. FASE 1
3. FASE 2 e FASE 3 in parallelo logico dove possibile
4. FASE 4
5. FASE 5

Il motivo è semplice:

- se si sposta subito il refresh token in cookie ma si lascia invariata la superficie XSS e l'assenza di header, il miglioramento c'è ma è incompleto;
- se invece si chiudono prima i fondamentali, la migrazione auth produce un risultato molto più pulito e difendibile.

## Risultato Atteso di Fine 5.3

Al termine della 5.3 il progetto dovrebbe avere:

- frontend con superficie XSS sensibilmente ridotta;
- header di sicurezza coerenti su ASP.NET host e deploy edge/static;
- segreti JWT obbligatori e niente fallback deboli;
- refresh token non più persistiti in chiaro;
- modello auth target del tutorial `5.6.3.1` applicato o pronto all'ultimo miglio con rischio residuo molto ridotto;
- documentazione chiara su come far convivere produzione `direct-backend` e preview `edge-rewrite` in presenza di cookie auth.

## Riferimenti

- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`
- `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
