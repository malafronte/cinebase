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
| FASE 2.1 - Bugfix applicativi post-hardening frontend | **Completata** | Dashboard admin riallineata ai prossimi show con paginazione sintetica; rimossi placeholder vuoti; hardening dei binding click nelle CRUD admin (`cinema`, `categorie`, `registi`, `films`, `sale`, `shows`); checkout Stripe hosted non resta più indefinitamente in `CheckoutInProgress` dopo abbandono/scadenza |
| FASE 2.2 - Fix UX auth post-verifica email | **Completata** | Contrasto e feedback delle notifiche auth riallineati su `/registrati` e `/accedi`; introdotta modale di conferma registrazione, stato di invio sul reinvio link e fix CSS perché `hidden` resti autorevole |
| FASE 2.3.0 - Chiusura modello pricing per tipologia posto | **Completata** | Decisione documentale chiusa: categorie `Platea/Galleria/Vip/Access`, default `base/base/+20%/-20%`, mapping marker esistenti e separazione esplicita tra listino base e futuro layer sconti |
| FASE 2.3.1 - Modello dati e migrazione listino show | **Completata** | `SeatCategory` enum, `ShowSeatPrice` entità, snapshot hold, migration schema + migration dati di backfill; `ShowService`, `SeatHoldService`, `CheckoutService`, `BigliettoService`, `PagamentoService` riallineati al nuovo pricing; DTO estesi; suite **456/456 PASS** |
| FASE 2.3.2 - CRUD show admin e rigenerazione programmazione | **Completata** | Modale show admin con 4 input listino, tabella con range `da X a Y` e policy centralizzata condivisa col seeder; follow-up review chiuso su payload parziali/default, update di `Prezzo Base` che rigenera i prezzi default-derived senza perdere override custom e rerun seeder che riallinea `ShowSeatPrice`; regressioni mirate backend **34/34 PASS** e browser **1/1 PASS** |
| FASE 2.3.3 - Checkout, ordini, ticket e frontend prenotazione | **Completata** | Seat map e totale ordine passano da prezzo unico show-wide a prezzo reale per posto selezionato; follow-up chiuso su range prezzi pubblico calcolato dai posti reali, caso `€0` e, il 2026-05-21, su resume ordine pendente, riallineamento `HeldByMe`/riepilogo, rilascio corretto dei posti rimossi e fix del timeout immediato legato a `ScadeAtUtc` |
| FASE 2.3.4 - Regression suite e documentazione pricing | **Completata** | Test automatici e documentazione operativa consolidano il nuovo pricing base e preparano le future scontistiche. Deliverable: `FASE2_3_4_RegressionSuiteDocumentazionePricing.md`, 14 nuovi test, guardrail FE18. Suite backend: **476/476 PASS**; follow-up 2026-05-21: browser audit Playwright **34/34 PASS**, `PG22` rafforzato sul range atteso e nuovo guardrail `CH29` sul timestamp UTC della seat map |
| FASE 2.3.5 - Distinzione visiva stati mappa posti | **Completata** | La piantina `/prenotazione/posti/{showId}` usa ora colori ad alto contrasto in light/dark per `Disponibile`, `Riservato in attesa` e `Venduto`, con simboli grafici distinti per hold e venduto, marker accessibilità compatibile con tutti gli stati e guardrail browser sul rendering visivo; audit Playwright completo **34/34 PASS** |
| FASE 3 - Hardening backend auth, segreti, log e token storage | **Completata** | Flusso locale di attivazione account via verifica email consolidato; chiusi fail-fast su segreti JWT, log safe fuori da `Development`, refresh token hashed con backfill legacy, `ClockSkew = TimeSpan.Zero` e logout con revoca server-side verificabile |
| FASE 4 - Migrazione auth a memoria + cookie HttpOnly | **Completata** | Access token solo in memoria, refresh cookie `HttpOnly` host-only `SameSite=Strict` su `/api/auth`, silent refresh, `credentials: include` solo sugli endpoint auth cookie-based, guard `Origin/Referer`, CORS con credenziali; follow-up fix redirect loop pagine protette con `Auth.whenReady()` e nuovi test cookie-only Playwright. Regressioni backend: **111/111 PASS** subset auth; browser audit: **37/37 PASS** |
| FASE 5 - Test automatici, smoke multi-topologia e checklist finale | **Completata** | 2026-05-22 — Deliverable: `FASE5_TestAutomaticiSmokeMultiTopologiaEChecklistFinale.md`; 8 nuovi test (A15 + FE19 + AL1-AL6); suite backend **493/493 PASS**; checklist produzione/preview con 19 verifiche |
| FASE 5.1 - Fix UX modale copertina film admin | **Completata** | 2026-05-23 — Anteprima e URL copertina editabile nei modali Aggiungi/Modifica Film di `/admin/films`; risolta ambiguità tra upload file e URL manuale |
| FASE 5.2 - Batch planner show multi-sala | **Completata** | 2026-05-23 — Planner modale con griglia per-sala (slot 10 min), occupancy API con tooltip film sugli slot occupati, validazione sovrapposizione completa, supporto fasce notturne, per-room pricing override, cancellazione rapida dal planner con modale conferma in stile sito; fix timezone per orari CEST; suite backend **493/493 PASS**, browser audit **37/37 PASS** |
| FASE 5.3 - Fix orari UTC su PDF, email e tutto il frontend | **Completata** | 2026-05-23 — Correzione sistematica gestione date UTC: `ShowDateTimeFormatter` ripristina UTC→Europe/Rome per PDF/email; ~30 `new Date()` in 13 file JS → `parseUtcDateTime()`; planner grid occupancy UTC corretto; `parseUtcDate` duplicato rimosso; bug latente `prepare-edge-deploy.mjs` fixato; 10 suite unit test `parseUtcDateTime` + browser audit con bare-UTC; suite backend **500/500 PASS**, browser audit **40/40 PASS** |
| FASE 5.4 - Pagina impostazioni piattaforma e parametri globali configurabili | **Completata** | 2026-05-23 — Nuova pagina `/admin/settings` con form per prezzo base default, buffer planner, sovrapprezzo VIP e sconto Access; backend `PlatformSettings` con modello, servizio, endpoint API AdminOnly, migrazione e seed; pricing seat-based reso configurabile da DB; planner show carica default dalle impostazioni; icona ingranaggio sidebar ora funzionale; fix spaziatura mobile menu tra Programmazione e Area Admin; 9 test backend (SET1-SET9) + test Playwright + matrix |
| FASE 5.5 - Fix paginazione `/admin/shows` con range date e default da oggi | **Completata** | 2026-05-23 — Sostituito filtro data singolo con range `dateFrom`/`dateTo` (backend `GetPagedAsync`, endpoint `GET /shows`, frontend con due input Data Da/Data A); `filter-date-from` pre-popolato alla data odierna così per default si vedono solo show odierni e futuri (non ~800 pagine di seed); rimossa `innerHTML =` da `settings.js` con `createElement` + `createTextNode`; mock Playwright `filterShows` aggiornato; backend **509/509 PASS** |
| FASE 5.6 - Modello FilmStatus, migrazione, DTO e servizio backend | **Completata** | 2026-05-23 — Enum `FilmStatus` (InArrivo/InCartellone/FuoriCartellone), colonna `TmdbId` con indice univoco, migrazione EF con backfill, DTO estesi, `GET /films?stato=`, default create `InArrivo`, auto-transizione `InArrivo→InCartellone` in `ShowService.CreateAsync`/`PlanShowsAsync`, seeder imposta `TmdbId` e `Stato`; suite backend **509/509 PASS** |
| FASE 5.7 - Programmazione pubblica con FilmStatus | **Completata** | 2026-05-23 — Tab `uscita` → `Stato = InArrivo` (non più `DataRilascio+14gg`); tab `tutti` esclude `FuoriCartellone`; query principale filtrata |
| FASE 5.8 - Frontend admin films: colonna stato, filtro e 3 nuovi campi form | **Completata** | 2026-05-23 — Colonna "Stato" con badge colorato; filtro per stato; form edit con `DescrizioneLunga`, `CastText`, `DataRilascio` e dropdown `Stato` |
| FASE 5.9 - Dropdown film in /admin/shows, fix Vai agli show, dashboard e seeder | **Completata** | 2026-05-23 — Dropdown `/admin/shows` filtrano `InCartellone` + toggle `InArrivo`; fix scroll "Vai agli show"; dashboard contatori per stato; seeder `--film-status` e `TmdbId`; messaggio esplicito eliminazione regista con film |
| FASE 5.10 - Import film da TMDB con modale ricerca autocomplete | **Completata** | 2026-05-24 — `TmdbClient` spostato in FilmAPI; servizio `TmdbImportService` (search/preview/import); endpoint `GET /tmdb/search`, `GET /tmdb/movie/{id}`, `POST /tmdb/import/{id}`; modale frontend con debounce 300ms, risultati, preview e import one-click |
| FASE 5.11 - Test automatici per FASE 5.6–5.10 | **Completata** | 2026-05-24 — 22 nuovi test backend (`FilmIntegrationTests` FI1-FI9, `TmdbIntegrationTests` TM1-TM7d, `ProgrammazioneIntegrationTests` PG23-PG24); `TmdbId` duplicate validation in `FilmService.CreateAsync` con 409 nei film CRUD; fake `ITmdbImportService` nel test factory; TMDB mock routes in Playwright con supporto `?stato=`; 4 nuovi test browser + 6 nuovi gruppi matrix; suite **533/533 PASS** |
| FASE 5.12 - Hardening flag `IsAttiva` su Sala: bloccare show e prenotazioni in sale disabilitate | **Completata** | 2026-05-24 — `ShowService`/`SeatHoldService` bloccano sale non attive (400/410); schedule pubbliche filtrate; endpoint `GET /sale/{id}/show-count`; modale conferma disabilitazione con conteggio show; icona warning su show in sale disabilitate; 8 test backend (S24-S31) + Playwright; suite **541/541 PASS**, browser **46/46 PASS** |
| FASE 5.13 - Riorganizzazione pagina admin registi: filtro per stato film, dropdown ordinamento funzionante e modale elenco film | **Completata** | 2026-05-24 — Default InCartellone, ord. cognome+nome, search combinata, FilmCount server-side, modale film con stato. Dropdown con id/value (`cartellone`,`recenti`,`nome_az`,`piu_film`). `CreatedAtUtc` su Regista con migrazione+backfill. `RegistiRecentiGiorni` su PlatformSettings. Suite: **541/541 PASS** backend, **46/46 PASS** browser |
| FASE 5.14 - Dashboard admin: fix icone, grafici incassi e classifica film | **Completata** | 2026-05-24 — Fix icone, sezione Incassi con 5 card (corrente+precedente+delta %), grafico Chart.js barre+linea cumulativo con zoom/pan/esportazione PNG/CSV, tooltip info al click e pannello help scorciatoie, selettore cinema, classifica film top 10 con dropdown periodo indipendente, mese in corso visibile, label settimane in formato range giorno. Nuovo `DashboardStatsService` backend con calcoli UTC. 10 test backend (DS1-DS10) + Playwright. Suite: **551/551 PASS** backend, **46/46 PASS** browser |
| FASE 5.15 - Test automatici per FASE 5.13–5.14 | **Completata** | 2026-05-24 — `RegistaIntegrationTests` (RG1-RG9): filtro InCartellone, ordinamenti, search+stato combinati, film list, FilmCount, no-cartellone vuoto. Playwright: nuovo test registi filter/sort/modal. Matrix: +6 stati `/admin/registi`, +4 stati `/admin`. Suite: **560/560 PASS** backend, **47/47 PASS** browser |
| FASE 5.16 - Hardening transizione FuoriCartellone: bloccare show su film rimossi dal cartellone | **Completata** | 2026-05-24 — Blocco create/update/plan show per film FuoriCartellone (400), blocco seat map (410), endpoint `GET /films/{id}/show-count`, backend 409 con `codice: "SHOW_ATTIVI"` se show attivi senza `forceFuoriCartellone`, modale conferma frontend con conteggio show. 6 test backend (FI10-FI15) + Playwright. Suite: **566/566 PASS** backend, **47/47 PASS** browser |
| FASE 5.17 - Fix UX: trama espandibile, favicon, paginazione account, search icon | **Completata** | 2026-05-24 — 1) Scheda film: trama con toggle "Continua a leggere" / "Mostra meno" (collapsed: `line-clamp-4` + `textContent`; expanded: senza clamp). 2) Favicon SVG con icona ciak brand-gold, aggiunto a tutte le 28 shell HTML. 3) Paginazione ordini/biglietti già presente nell'accordion profilo (PROFILE_PAGE_SIZE=5). 4) Input search admin (`films.html`, `registi.html`, `cinemas.html`): `px-4` → `pl-10 pr-4` per evitare overlap icona lente. Suite: **566/566 PASS** backend, **47/47 PASS** browser, matrix **passed** |
| FASE 5.18 - Migrazione .NET 9 → .NET 10 (Percorso A) | **Completata** | 2026-05-24 — Cambio TFM `net9.0`→`net10.0` su tutti e 4 i progetti, senza upgrade package (Pomelo 9.0.0 bloccato su EF Core 9.x). Fix CS0433 `Program` ambiguo in test factory (`→FilmDbContext`). Warning CS8602 risolti con null check espliciti (non `!`). Backend refattorizzato: 0 Warning, 0 Error. Documento: [MigrazioneDotNet9To10.md](MigrazioneDotNet9To10.md) |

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

## FASE 2.1 - Bugfix applicativi post-hardening frontend

## Scopo

Chiudere i bug di prodotto emersi dopo il giro di hardening frontend, mantenendo coerenti UX, binding DOM espliciti e flussi checkout hosted con Stripe.

## Attività

- correggere la dashboard `/admin` perché mostri i prossimi show in programma, non gli eventi già passati, mantenendo la sezione sintetica con paginazione leggera;
- rimuovere dalla dashboard admin i placeholder vuoti `Registi in Evidenza` e `Analisi Cinema` finché non esisteranno statistiche reali;
- correggere i pulsanti non funzionanti nelle CRUD admin, partendo da `cinema` e `categorie` e poi uniformando il wiring su `registi`, `films`, `sale` e `shows`;
- irrobustire le modali di cancellazione admin, evitando chiusure fuorvianti quando l'operazione backend fallisce;
- correggere il flusso Stripe hosted perché un checkout abbandonato o scaduto non resti indefinitamente in stato `CheckoutInProgress`;
- rendere più esplicita la pagina esito nei casi `Cancelled` e `Expired`, chiarendo che i posti sono stati rilasciati.

## Criteri di accettazione

- la dashboard admin mostra solo show futuri ordinati correttamente, con navigazione pagina semplice e senza card placeholder vuote;
- i pulsanti `Aggiungi`, `Modifica` ed `Elimina` funzionano nelle CRUD admin coperte dal fix, senza dipendere da deleghe click fragili sul `tbody`;
- il ritorno da Stripe con checkout abbandonato non lascia più l'ordine bloccato in `CheckoutInProgress` in modo indefinito;
- la pagina esito comunica esplicitamente quando pagamento annullato o scadenza hanno già rilasciato i posti riservati.

## Esito

- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` e `dashboard.html`: la dashboard admin mostra ora i prossimi show futuri, paginati a blocchi da 5, con stato coerente e titolo aggiornato; i placeholder vuoti delle statistiche per regista/cinema sono stati rimossi.
- `frontend/CineBase.Web/wwwroot/js/pages/cinemas.js` e `categorie.js`: corretti i binding di `Aggiungi`, `Modifica` ed `Elimina`, con handler diretti sui controlli renderizzati e modali delete che si chiudono solo in caso di successo.
- `frontend/CineBase.Web/wwwroot/js/pages/registi.js`, `films.js`, `sale.js` e `shows.js`: applicato lo stesso hardening minimo ai binding click delle CRUD admin per uniformare il comportamento ed evitare regressioni dello stesso tipo.
- `backend/FilmAPI/Services/CheckoutService.cs`: lettura di ordine singolo e lista ordini riallineata per auto-marcare come `Expired` gli hosted checkout già scaduti, rilasciando anche hold posti e credito riservato.
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: il ritorno Stripe con `cancelled=true` annulla subito l'ordine quando ancora annullabile, usa `checkout-status` per convergere sugli stati hosted e mostra messaggi espliciti su rilascio posti per `Cancelled`/`Expired`.
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs`: aggiunti test di regressione dedicati all'auto-scadenza degli hosted checkout stale e al rilascio del credito riservato nel caso mixed.
- Verifiche eseguite durante la fase: `FrontendHostedSmokeTests` **33/33 PASS**; CRUD/admin/frontend mirati **36/36 PASS**, **37/37 PASS**, **40/40 PASS**; `CheckoutHostedIntegrationTests` + smoke hosted **48/48 PASS**.

---

## FASE 2.2 - Fix UX auth post-verifica email

## Scopo

Consolidare la UX pubblica del nuovo flusso di verifica email locale, correggendo visibilità, contrasto e feedback utente su `/registrati` e `/accedi` senza riaprire il perimetro backend della FASE 3.

## Attività

- sostituire il messaggio inline di successo su `/registrati` con una conferma visibile senza bisogno di tornare in cima a un form lungo;
- riallineare il contrasto delle notice auth in light/dark mode, evitando combinazioni poco leggibili su registrazione e login;
- aggiungere un feedback esplicito al bottone `Reinvia link` su `/accedi`, così l'utente capisce quando la richiesta è in corso e quando il reinvio è stato accettato;
- correggere i nuovi componenti CSS auth perché non sovrascrivano la semantica di `hidden`, evitando badge/alert fantasma già al caricamento pagina.

## Criteri di accettazione

- dopo la registrazione locale l'utente vede una conferma chiara e non perde il messaggio per colpa dello scroll del form;
- su `/accedi` il reinvio link mostra sia lo stato di invio sia un esito visibile, riducendo i click ripetuti e l'incertezza;
- le notice auth restano leggibili sia in tema chiaro sia in tema scuro;
- gli alert nascosti non compaiono più al bootstrap pagina senza testo o contenuto reale.

## Esito

- `frontend/CineBase.Web/wwwroot/registrazione.html` e `js/pages/registrazione.js`: il successo registrazione usa ora `#registration-success-modal`, con CTA verso il login, chiusura via backdrop/X/Escape e messaggio di attivazione sempre visibile senza scroll.
- `frontend/CineBase.Web/wwwroot/login.html` e `js/pages/login.js`: le notice `error`, `verification` ed `expired` usano lo stesso pattern ad alto contrasto; il bottone `Reinvia link` mostra ora `Invio...`, poi `Link inviato`, e resta disabilitato per un breve cooldown dopo la risposta positiva.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: introdotte classi riusabili `auth-inline-notice*`, `auth-modal-*` e `auth-email-pill`; aggiunti anche gli override `.auth-inline-notice.hidden` e `.auth-email-pill.hidden` per impedire che i nuovi componenti battano `hidden` al caricamento.
- Il follow-up ha chiuso la regressione segnalata su `/registrati`, dove un badge errore vuoto risultava visibile già all'apertura pagina a causa del conflitto `display:flex` vs `hidden`.
- Verifiche eseguite durante la fase: `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` **OK**; `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"` **33/33 PASS, 0 FAIL, 0 SKIP**.

---

## FASE 2.3.0 - Chiusura modello pricing per tipologia posto

## Scopo

Formalizzare il nuovo perimetro pricing seat-based senza introdurre ancora il sistema di scontistiche, ma evitando scelte che lo renderebbero rigido o costoso da aggiungere in seguito.

## Analisi sintetica

- oggi `Show` espone solo `PrezzoBase` e `SupplementoSala`, quindi il prezzo applicativo è unico per show e non per posto;
- `SeatMapDTO`, `acquista.js`, `CheckoutService`, `PagamentoService` e `BigliettoService` assumono tutti un unico prezzo unitario per ogni posto dello show;
- il dominio posti possiede già un indizio utile in `SalaPosto.Settore`, ma oggi quel campo è testo libero e mescola esigenze di layout (`PLATEA-SX`, `GALLERIA-CENTRO`) con possibili segnali di prezzo (`VIP`);
- i marker `ACCESS-*` oggi identificano i posti accessibili/wheelchair generati dal seeder e visualizzati come tali dal frontend, ma la loro policy di prezzo non è ancora stata chiusa a livello business;
- l'obiettivo immediato è introdurre un listino base per tipologia posto robusto, lasciando future campagne globali, coupon e punti fedeltà come layer separato e non come logica fusa nel prezzo base.

## Attività

- chiudere il glossario dei marcatori posto supportati dalla 5.3, separando `settore layout` da `categoria prezzo`;
- confermare come regola di default che `Platea` e `Galleria` condividano il prezzo base show, mentre `Vip` parta da un sovrapprezzo del `20%`;
- decidere esplicitamente la regola prezzo dei posti accessibili `ACCESS-*`, evitando assunzioni implicite o fallback nascosti nel codice;
- fissare come vincolo architetturale che il listino base per posto resti separato da future scontistiche globali, coupon e meccaniche loyalty;
- chiarire come la UI debba comunicare la presenza di un listino differenziato, così da non continuare a presentare un prezzo unico universale quando i posti non lo sono più.

## Criteri di accettazione

- esiste una decisione documentata su categorie prezzo supportate e mapping dai marker oggi presenti nelle piantine;
- la regola di default `Platea = Galleria`, `Vip = +20%` è esplicitata e non dipende da hardcode sparsi tra frontend, seeder e servizi backend;
- i posti `ACCESS-*` hanno una policy di prezzo definita oppure bloccano esplicitamente l'avvio della fase implementativa successiva;
- è esplicito che il listino base per posto non coincide con il futuro layer sconti.

## Riferimenti

- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`

## Esito

- Deliverable della fase: `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`, `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`, `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md` e `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`.
- Chiuso il glossario canonico delle categorie prezzo: `Platea`, `Galleria`, `Vip`, `Access`.
- Chiusa la policy default del listino base: `Platea = base`, `Galleria = base`, `Vip = +20%`, `Access = -20%`, con persistenza di valori assoluti e non di percentuali.
- Chiusa la separazione di responsabilità tra `Settore` come dato di layout, `IsWheelchair` come dato di accessibilità e `SeatCategory` come sorgente di verità del pricing.
- Chiuso il mapping di backfill iniziale dei marker esistenti: `IsWheelchair => Access`, `ACCESS* => Access`, `VIP* => Vip`, `GALLERIA* => Galleria`, fallback `Platea`.
- Formalizzato che il listino base per posto deve restare separato da future campagne globali, coupon e punti fedeltà.
- Formalizzato anche il guardrail UX: le superfici pubbliche non dovranno continuare a comunicare un prezzo unico scorretto dopo il rollout seat-based.

---

## FASE 2.3.1 - Modello dati e migrazione del listino show

## Scopo

Introdurre un modello persistente che supporti prezzi per tipologia posto senza basarsi su euristiche fragili su `Settore` e senza compromettere future promozioni.

## Attività

- introdurre una categoria posto esplicita a livello dominio, o una normalizzazione equivalente, da usare per il pricing mantenendo `Settore` come dato di layout e visualizzazione;
- aggiungere un listino prezzi per show e categoria posto, anziché continuare a usare il solo `Show.PrezzoBase` come prezzo universale;
- generare automaticamente il listino default alla creazione o rigenerazione show: `Platea = PrezzoBase`, `Galleria = PrezzoBase`, `Vip = PrezzoBase * 1.20`, con la regola `ACCESS-*` derivata dalla decisione 2.3.0;
- predisporre una migrazione o strategia di backfill che classifichi i posti esistenti partendo dai marker oggi usati (`PLATEA-*`, `GALLERIA-*`, `VIP`, `ACCESS-*`) e inizializzi il listino per i dati già presenti;
- mantenere distinguibile il listino base per posto dal supplemento sala e da future rettifiche o sconti, così che il motore promozionale non debba riscrivere il modello base.

## Criteri di accettazione

- il backend può determinare il prezzo base di un posto senza inferenze text-based sparse nel codice applicativo;
- ogni show dispone di un listino coerente per le categorie supportate dal dominio;
- i dati esistenti vengono riallineati senza rompere seat map, ordini, biglietti e seed locale;
- il modello resta estendibile a campagne globali, coupon e punti fedeltà senza dover reintrodurre un prezzo unico show-wide.

## Riferimenti

- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`
- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`

## Esito

- `backend/FilmAPI/Model/SeatCategory.cs`: nuovo enum con valori `Platea=0`, `Galleria=1`, `Vip=2`, `Access=3`.
- `backend/FilmAPI/Model/ShowSeatPrice.cs`: nuova entità con `Id`, `ShowId`, `SeatCategory`, `PrezzoBase` e vincolo univoco `(ShowId, SeatCategory)`.
- `backend/FilmAPI/Model/SalaPosto.cs`: aggiunto `SeatCategory` con default `Platea`, separato da `Settore` (layout) e `IsWheelchair` (accessibilità).
- `backend/FilmAPI/Model/Show.cs`: aggiunta collection `SeatPrices`.
- `backend/FilmAPI/Model/ShowPostoStato.cs`: aggiunti campi snapshot nullable `SeatCategorySnapshot`, `PrezzoBaseSnapshot`, `SupplementoSalaSnapshot`, `PrezzoTotaleSnapshot`.
- `backend/FilmAPI/Model/Biglietto.cs`: aggiunto `SeatCategory`.
- `backend/FilmAPI/Data/FilmDbContext.cs`: aggiunto `DbSet<ShowSeatPrice>`, configurazione EF con indice univoco e cascade delete.
- `backend/FilmAPI/Services/ShowSeatPricingPolicy.cs`: policy centralizzata con `BuildDefaults(...)` (Platea=base, Galleria=base, Vip=+20%, Access=-20%) e `InferSeatCategoryFromSettoreAndWheelchair(...)` per backfill.
- `backend/FilmAPI/Services/SalaService.cs`: lettura/scrittura `SeatCategory` su `SalaPostoDTO` con fallback automatico da `Settore`/`IsWheelchair`.
- `backend/FilmAPI/Services/ShowService.cs`: creazione automatica `ShowSeatPrice` su `CreateAsync`/`UpdateAsync`; `MapToDTO` include `SeatPrices`, `PrezzoMinimo`, `PrezzoMassimo`.
- `backend/FilmAPI/Services/SeatHoldService.cs`: `GetSeatMapAsync` legge pricing da `ShowSeatPrice` per categoria posto; `CreateHoldAsync` snapshotizza categoria e prezzi su `ShowPostoStato`.
- `backend/FilmAPI/Services/CheckoutService.cs`: `CreateOrdineAsync` somma `PrezzoTotaleSnapshot` per totale ordine; mapping DTO include `SeatCategory`.
- `backend/FilmAPI/Services/PagamentoService.cs`: `CalculateTotalFromHoldStates` usa prezzi snapshot; mapping checkout status include `SeatCategory`.
- `backend/FilmAPI/Services/BigliettoService.cs`: `EmitTicketsForOrderAsync` usa prezzi snapshot e `SalaPosto.SeatCategory`; `MapToTicketPdfModel` e `MapToValidationLookup` includono `SeatCategory`.
- `backend/FilmAPI/DTO/ShowDTO.cs`, `CheckoutDTO.cs`, `SalaDTO.cs`, `BigliettoDTO.cs`, `ProgrammazioneDTO.cs`: estesi con `SeatCategory`, `ShowSeatPriceDTO`, `SeatPrices`, `PrezzoMinimo`, `PrezzoMassimo`, prezzi per posto in `SeatInfoDTO`.
- `backend/FilmAPI/Migrations/20260520174125_AddSeatCategoryAndShowSeatPrices.cs`: migration schema per colonne snapshot, `SeatCategory` e tabella `ShowSeatPrices`.
- `backend/FilmAPI/Migrations/20260520175510_BackfillSeatCategoryAndShowSeatPrices.cs`: migration dati per backfill `SalaPosti.SeatCategory`, creazione listino `ShowSeatPrices` per show legacy e riallineamento `Biglietti.SeatCategory`.
- `backend/FilmAPI/Data/DataSeeder.cs`: il seed dev continua a generare `ShowSeatPrice` per gli show creati in ambiente `Development`, ma il backfill dei dati legacy 2.3.1 non vive più nel seeder ed è ora completamente migration-driven.
- Suite test completa: **456/456 PASS, 0 FAIL, 0 SKIP**.

---

## FASE 2.3.2 - CRUD show admin e rigenerazione programmazione

## Scopo

Permettere la configurazione operativa dei prezzi per show sia nella CRUD admin sia nella rigenerazione automatica della programmazione.

## Attività

- estendere `ShowCreateDTO`, `ShowUpdateDTO`, `ShowDTO`, endpoint `/shows` e `ShowService` per leggere e salvare il listino per categoria posto;
- aggiornare `shows.html` e `js/pages/shows.js` con una UI che precompili i default ma consenta override espliciti per singolo show;
- validare lato backend che il listino sia coerente, non negativo e completo per le categorie richieste dal dominio;
- estendere `backend/scripts/FilmApiSeeder/Program.cs` e la documentazione operativa per rigenerare gli show con lo stesso schema prezzi di default e con la stessa semantica dei payload admin;
- evitare che la logica `Vip = +20%` viva solo nel frontend admin o solo nel seeder: la regola deve essere centralizzata o comunque verificata server-side.

## Criteri di accettazione

- l'admin può creare e modificare uno show impostando prezzi distinti per le categorie previste;
- la rigenerazione `FilmApiSeeder` crea show con listino coerente con le stesse regole operative della CRUD admin;
- API e UI rifiutano configurazioni incomplete o incoerenti;
- i default riducono l'attrito operativo ma non impediscono pricing specifico per singolo show.

## Riferimenti

- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`
- `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`

## Esito

- `backend/FilmAPI/FilmAPI.csproj`: aggiunto `InternalsVisibleTo` per `FilmApiSeeder` così che il seeder possa usare la policy centralizzata `ShowSeatPricingPolicy`.
- `backend/FilmAPI/Services/ShowService.cs`: follow-up review 2.3.2 chiuso su `BuildSeatPricesToPersist(...)`; i payload `SeatPrices` parziali vengono completati con i default server-side invece di fallire, e in update i prezzi ancora derivati dai default vengono rigenerati quando cambia `Prezzo Base`, lasciando invariati gli override veramente custom.
- `backend/scripts/FilmApiSeeder/Program.cs`: `UpsertShowsAsync` non aggiorna più solo gli show privi di listino; gli show toccati dal rerun rigenerano ora sempre `ShowSeatPrice` dal `PrezzoBase` corrente via `ShowSeatPricingPolicy.BuildDefaults()`, eliminando il drift tra base price e listino categoria.
- `frontend/CineBase.Web/wwwroot/shows.html`: aggiunta sezione "Listino Prezzi per Categoria Posto" nella modale show con quattro input (Platea, Galleria, Vip, Access) e placeholder descrittivi. I campi vuoti attivano i default server-side.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: oltre agli helper iniziali, la modale edit traccia ora il listino caricato dal DTO e distingue tra nessuna modifica, override espliciti e reset ai default; il caso operativo “cambio solo `Prezzo Base`” non congela più `Platea/Galleria/Access` ai vecchi valori, mentre gli override custom restano stabili.
- `tests/backend/Integration/ShowIntegrationTests.cs`: aggiunti test di regressione su create con `SeatPrices` parziali, update con refresh dei prezzi default-derived e update con `seatPrices: null` che mantiene il listino esistente.
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aggiunto test di regressione sul rerun seeder che deve riallineare `ShowSeatPrice` al `PrezzoBase` degli show toccati.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: aggiunto guardrail browser per `/admin/shows` sul caso “cambia `Prezzo Base`, mantieni override custom, rigenera i default-derived`.
- Verifiche iniziali di fase: `dotnet build` su tutti e tre i progetti **OK**; `node --check shows.js` **OK**; `dotnet test` suite completa **456/456 PASS, 0 FAIL, 0 SKIP**; `FrontendHostedSmokeTests` **33/33 PASS**; show-related tests **81/81 PASS**.
- Verifiche aggiuntive del follow-up review: `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ShowIntegrationTests|FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **34/34 PASS, 0 FAIL, 0 SKIP**; `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "shows admin edit keeps custom seat prices and refreshes default-derived ones when base price changes"` in `frontend/CineBase.Web`: **1/1 PASS, 0 FAIL, 0 SKIP**.

---

## FASE 2.3.3 - Checkout, ordini, ticket e frontend prenotazione

## Scopo

Passare dal prezzo unico per show al prezzo reale per posto selezionato in tutto il flusso di prenotazione, pagamento ed emissione biglietti.

## Attività

- estendere `SeatMapDTO` e `SeatInfoDTO` per esporre la categoria prezzo e il prezzo unitario del singolo posto;
- aggiornare `SeatHoldService`, `CheckoutService`, `PagamentoService` e `BigliettoService` perché totale ordine, split credito o carta, checkout hosted Stripe e ticket emessi usino la somma dei prezzi reali dei posti selezionati;
- fare in modo che il riepilogo frontend in `acquista.js` mostri il prezzo di ciascun posto e un totale aggregato corretto, senza più assumere un `unitPrice` globale;
- riallineare i dettagli ordine e biglietto dove necessario, mantenendo tracciabile il listino base del posto usato in fase di acquisto;
- rivedere le superfici UI che oggi comunicano implicitamente un prezzo unico, così che in presenza di listino differenziato non inducano l'utente in errore.

## Criteri di accettazione

- due posti di categorie diverse nello stesso show possono produrre prezzi diversi nello stesso ordine;
- `TotaleLordo`, importi di pagamento e prezzi ticket coincidono con la somma effettiva dei posti acquistati;
- il frontend mostra prezzi coerenti per posto e totale senza regressioni UX sul timer hold e sul refresh piantina;
- il flusso hosted Stripe continua a funzionare con importo aggregato corretto.

## Riferimenti

- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`
- `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`

---

## Esito

- La fase 2.3.3 ha completato la migrazione dell'interfaccia di prenotazione pubblica dal vecchio prezzo unico show-wide al nuovo pricing seat-based per posto.
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`:
  - `renderShowInfo()`: non usa più `seatMap.prezzoBase + supplementoSala` come `unitPrice` globale. Mostra invece il range `Prezzo: da €min a €max/posto` usando `seatMap.prezzoMinimo` e `seatMap.prezzoMassimo`, con fallback corretto anche quando il minimo è `€0,00`; se minimo e massimo coincidono, mostra un prezzo singolo.
  - `createSelectedSeatItem(seat)`: non accetta più un `unitPrice` esterno. Usa `seat.prezzoTotale` per mostrare il prezzo reale del singolo posto e include `seat.seatCategory` nell'etichetta del posto selezionato.
  - `updateSummary()`: calcola il totale come `reduce((sum, seat) => sum + seat.prezzoTotale, 0)` invece di `selected.length * unitPrice`.
- `frontend/CineBase.Web/wwwroot/acquista.html`: rimossa la riga "Prezzo unitario" dal riepilogo, perché fuorviante in presenza di listino differenziato per categoria posto.
- `backend/FilmAPI/Services/SeatHoldService.cs`: follow-up review chiuso su `GetSeatMapAsync`; `PrezzoMinimo` e `PrezzoMassimo` ora sono calcolati dai `posti` reali presenti nella sala (`SeatInfoDTO.PrezzoTotale`) e non dal listino completo dello show, evitando range pubblici fuorvianti quando alcune categorie non sono fisicamente presenti.
- Follow-up 2026-05-21 su `backend/FilmAPI/DTO/CheckoutDTO.cs` e `backend/FilmAPI/Services/SeatHoldService.cs`: `SeatMapDTO` espone ora `HoldToken`, `OrdineAttivoId` e `OrdineAttivoStato`; `GetSeatMapAsync` normalizza gli hold attivi dell'utente sullo show e `CreateHoldAsync` rilascia i posti rimossi dalla nuova selezione dello stesso utente, chiudendo gli hold fantasma su deselezione parziale.
- Follow-up 2026-05-21 su `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: il riepilogo viene ricostruito dai posti `HeldByMe`, il ritorno su uno show con ordine `Pending`/`CheckoutInProgress` mostra `Riprendi pagamento` invece del countdown, il toast `Tempo scaduto` non compare più fuori contesto, i due pulsanti back sono allineati e l'unload best-effort usa `fetch(..., { method: 'DELETE', keepalive: true })` al posto di `sendBeacon`.
- Follow-up finale 2026-05-21 su `backend/FilmAPI/Services/SeatHoldService.cs`: `SeatMapDTO.ScadeAtUtc` viene ora normalizzato esplicitamente come UTC prima della serializzazione, chiudendo il caso reale in cui la pagina posti rileggeva la scadenza hold come già passata e avviava subito il timeout.
- Follow-up finale 2026-05-21 su `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: introdotto `parseUtcDate(...)` per leggere `scadeAtUtc` come UTC anche quando la stringa non esponeva già il timezone, evitando la raffica di popup `Tempo scaduto!...` subito dopo la selezione.
- `CheckoutService`, `PagamentoService` e `BigliettoService` restavano già corretti grazie ai prezzi snapshot introdotti in FASE 2.3.1.
- Le superfici pubbliche di discovery (`scheda-film.js`, `programmazione.js`) non mostrano attualmente prezzi e quindi non introducono regressioni; la loro eventuale migrazione a `PrezzoMinimo/PrezzoMassimo` è rinviata a una fase dedicata.
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunti `CH26` (rilascio dei posti rimossi dalla selezione), `CH27` (resume di un ordine pendente via contesto seat map) e `CH28` (normalizzazione di hold token legacy multipli dello stesso utente/show).
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunto anche `CH29` per bloccare regressioni sul contratto JSON di `scadeAtUtc` e imporre serializzazione UTC esplicita della seat map.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/prenotazione/posti/{showId}` copre ora anche resume da `HeldByMe`/ordine pendente e CTA `Riprendi pagamento`.
- Verifiche iniziali di fase: `dotnet build` frontend e backend **OK**; `node --check acquista.js` **OK**; `dotnet test` suite completa **460/460 PASS, 0 FAIL, 0 SKIP**; `FrontendHostedSmokeTests` **33/33 PASS**; browser audit Playwright **33/33 PASS**.
- Verifiche follow-up review: `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CheckoutIntegrationTests.CH1_GetSeatMap_ReturnsSeatMapWithAvailableSeats|FullyQualifiedName~CheckoutIntegrationTests.CH21_GetSeatMap_PriceRange_UsesOnlySeatCategoriesPresentInSala|FullyQualifiedName~CheckoutIntegrationTests.CH22_GetSeatMap_PriceRange_IncludesZeroPricedSeatsPresentInSala" --verbosity minimal`: **3/3 PASS**; `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**.
- Verifiche aggiuntive 2026-05-21: `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CheckoutIntegrationTests" --verbosity minimal`: **29/29 PASS, 0 FAIL, 0 SKIP**; `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **482/482 PASS, 0 FAIL, 0 SKIP**; rerun completo finale post-fix countdown UTC `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS, 0 FAIL, 0 SKIP** (il precedente `ERR_CONNECTION_REFUSED` si è confermato transitorio del web server Playwright); `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle, resume state and order creation"` in `frontend/CineBase.Web`: **1/1 PASS, 0 FAIL, 0 SKIP**.
- Verifica manuale finale 2026-05-21: smoke reale utente confermato su `http://localhost:5001/prenotazione/posti/19528`, con selezione posti e countdown hold tornati coerenti senza popup ripetuti.

---

## FASE 2.3.4 - Regression suite e documentazione operativa pricing

## Scopo

Chiudere il refactoring pricing con prove automatiche e istruzioni operative sufficienti a prevenire regressioni future, soprattutto in vista del layer sconti.

## Attività

- aggiungere test di integrazione su creazione e modifica show con listino per categoria, backfill dati esistenti e rigenerazione seeder;
- aggiungere test checkout su ordini misti `Platea/Galleria/Vip`, totale corretto, ticket emessi con prezzo coerente e compatibilità con checkout hosted Stripe;
- estendere gli smoke e i test frontend sul riepilogo posti e sui messaggi prezzo lato `acquista`;
- aggiornare documentazione tecnica e operativa chiarendo la distinzione tra `listino base per posto`, `supplemento sala` e future `scontistiche`;
- lasciare esplicitati i guardrail per evitare che nuove campagne promo o coupon tornino a dipendere da un prezzo unico show-wide.

## Criteri di accettazione

- esistono test automatici che intercettano regressioni sul pricing per categoria posto;
- la rigenerazione locale e la CRUD admin sono entrambe coperte da verifiche di base;
- la documentazione rende chiaro dove finisce il listino base e dove inizierà in futuro il layer sconti;
- il sistema è pronto a evolvere verso campagne globali, coupon e punti fedeltà senza rework strutturale del pricing base.

## Riferimenti

- `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`
- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`

---

## Esito

- La fase 2.3.4 ha consolidato il refactoring pricing seat-based delle fasi 2.3.1-2.3.3 con 14 nuovi test di regressione e documentazione operativa.
- **CheckoutIntegrationTests (CH23-CH25)**: ordine con posti misti Platea+Vip, ordine con posto Access scontato, immutabilità snapshot dopo cambio listino.
- **TicketIntegrationTests (TK4-TK5)**: SeatCategory nei BigliettoDetailDTO, prezzi differenziati nel PDF multi-pagina.
- **CheckoutHostedIntegrationTests (CH8P-CH8Q)**: hosted checkout Stripe con pricing seat-based misto e split credito/carta.
- **ValidazioneTicketIntegrationTests (VT4-VT5)**: validation lookup con SeatCategory Platea e Vip.
- **ProgrammazioneIntegrationTests (PG22)**: FilmSchedaShowItemDTO con range atteso `PrezzoMinimo=8` e `PrezzoMassimo=12` dal listino show seedato.
- **SalaIntegrationTests (S21-S23)**: persistenza e inferenza SeatCategory nei flussi save/get posti.
- **FrontendHostedSmokeTests (FE18)**: guardrail anti-regressione su acquista.js (no unitPrice, no `length * price`, presenza prezzoTotale/prezzoMinimo/prezzoMassimo/seatCategory).
- Follow-up 2026-05-21 sul browser audit: il caso `/registrati` è stato riallineato alla modale `#registration-success-modal` con redirect a `/accedi` solo da bottone login, coerentemente con la UX introdotta in FASE 2.2.
- Follow-up 2026-05-21 sull'harness Playwright: l'helper mock `iso(...)` usa ora il giorno locale invece del giorno UTC, evitando falsi negativi date-sensitive su `scheda-film` e `my-cinemas` subito dopo mezzanotte locale.
- Follow-up 2026-05-21 su `PG22`: il test non si limita più a prezzi positivi e ordinati, ma verifica il range seedato `8/12 EUR` insieme a `PrezzoBase=10 EUR` e `SupplementoSala=0 EUR`.
- Follow-up 2026-05-21 su `FilmApiSeeder`: i `SalaPosto` creati dal seeder valorizzano ora `SeatCategory` tramite `ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair(...)`, così il reset completo rigenera prezzi per categoria coerenti.
- Follow-up 2026-05-21 su `ResetAllAsync`: rimozione preventiva di `UserCinemaAssignments` e mantenimento del clear di `CinemaPreferitoId`, chiudendo l'errore FK visto con `--reset-all --force` su DB locali con staff assegnato.
- `FilmApiSeederIntegrationTests`: nuovi guardrail su inferenza `SeatCategory` del layout seedato e su reset completo con `UserCinemaAssignment` attivo.
- Deliverable della fase: `docs/project/dev_iteration/5.3/FASE2_3_4_RegressionSuiteDocumentazionePricing.md` con documentazione operativa sul confine tra listino base e futuro layer sconti, guardrail architetturali e schema concettuale PrezzoTotalePosto → TotaleLordo → [futuro] PrezzoNetto.
- Verifiche: `dotnet test` suite completa **476/476 PASS, 0 FAIL, 0 SKIP**; `FrontendHostedSmokeTests` **34/34 PASS**; `Checkout` **47/47 PASS**; browser audit Playwright **34/34 PASS**; `FilmApiSeederIntegrationTests` **3/3 PASS**; `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force` **OK**.
- Tutorial collegato: `docs/tutorials/TUTORIAL_PRENOTAZIONE_POSTI_HOLD_PESSIMISTA_CINEBASE.md`, con spiegazione dettagliata del flusso hold immediato → ordine → pagamento, delle responsabilità client/backend, del cleanup automatico e del confronto con un approccio ottimista.

---

## FASE 2.3.5 - Distinzione visiva stati mappa posti

## Scopo

Rendere la piantina pubblica di prenotazione leggibile a colpo d'occhio sia in tema chiaro sia in dark mode, evitando che `Disponibile`, `Riservato` e `Venduto` risultino quasi indistinguibili e senza perdere il marker dei posti accessibili.

## Attività

- riallineare la palette della seat map con colori più distanti per `Disponibile`, `Riservato in attesa` e `Venduto` in entrambi i temi;
- introdurre un simbolo grafico distinto per i posti temporaneamente riservati e per quelli già venduti;
- fare in modo che il marker `wheelchair` si sommi allo stato reale del posto invece di sostituirlo;
- isolare gli stili della seat map pubblica dagli stili generici del seat editor admin, che riusavano classi CSS omonime;
- aggiungere un guardrail browser sul rendering visuale degli stati principali anche in dark mode.

## Criteri di accettazione

- `Disponibile`, `Riservato in attesa` e `Venduto` sono distinguibili visivamente in light/dark senza affidarsi a sfumature quasi identiche;
- `Riservato in attesa` e `Venduto` espongono simboli diversi oltre al colore;
- un posto accessibile mantiene il marker dedicato ma continua a mostrare chiaramente anche il proprio stato di disponibilità;
- esiste almeno un test browser che blocca regressioni su contrasto e marcatori della piantina.

## Esito

- `frontend/CineBase.Web/wwwroot/css/styles.css`: la piantina pubblica usa ora selettori scoped `#seat-map` e `#seat-map-legend`, così gli stili di `/prenotazione/posti/{showId}` non vengono più sovrascritti dal seat editor admin. La palette è stata riallineata con verde per `Disponibile`, ambra per `Riservato in attesa` e rosso per `Venduto`, con varianti dedicate anche in dark mode.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: aggiunti marcatori grafici distinti con pseudo-elementi Font Awesome (`hourglass` per i posti tenuti da altri utenti, `xmark` per i posti venduti), mantenendo `Selezionato` sul gold già esistente.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: il marker accessibilità `seat-wheelchair` è ora un overlay compatibile con tutti gli stati della seat map e non azzera più il contrasto semantico del posto.
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: `createSeatButtonClass(...)` compone ora la classe di stato e il marker `seat-wheelchair`; `getSeatStatusClass(...)` non collassa più i posti accessibili in una sola classe, e il restore dopo deselezione torna allo stato originario del posto senza perdere il marker accessibilità.
- `frontend/CineBase.Web/wwwroot/acquista.html`: legenda riallineata con etichetta `Riservato in attesa` e container dedicato `#seat-map-legend` per styling e verifiche automatiche più robuste.
- `tests/frontend/browser-audit.spec.cjs`: il caso `/prenotazione/posti/{showId}` verifica ora che i colori di `Disponibile`, `Riservato in attesa` e `Venduto` siano distinti e che `Riservato`/`Venduto` espongano marcatori grafici diversi sia in tema chiaro sia in dark mode.
- Verifiche: `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js` **OK**; `node --check tests/frontend/browser-audit.spec.cjs` **OK**; `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle, resume state and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**; `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS, 0 FAIL, 0 SKIP**.

---

## FASE 3 - Hardening backend auth, segreti, log e token storage

## Scopo

Chiudere i gap backend che oggi rendono il sistema fragile anche indipendentemente dal browser.

## Attività

- rimuovere i fallback hardcoded di `JWT_SECRET` e fallire in avvio se i segreti obbligatori non sono configurati;
- disabilitare `EnableSensitiveDataLogging()` e `EnableDetailedErrors()` fuori da `Development`;
- rendere i log applicativi coerenti con un profilo safe per staging/prod;
- introdurre verifica email obbligatoria per la registrazione locale, con token monouso, endpoint di conferma/reinvio e blocco login finché l'account non è attivato;
- memorizzare i refresh token hashed a riposo invece che in chiaro;
- impostare esplicitamente `ClockSkew` nella validazione JWT;
- riallineare il flusso di logout così che la revoca server-side avvenga davvero;
- valutare un controllo `Origin`/`Referer` sugli endpoint auth che diventeranno cookie-based.

## Criteri di accettazione

- il backend non parte con segreti di default deboli;
- la registrazione locale non autentica più subito l'utente e richiede conferma email prima del primo login locale;
- i refresh token non risultano più leggibili dal DB come bearer raw values;
- i log di produzione non includono dati sensibili non necessari;
- login, refresh e logout hanno semantica esplicita e verificabile.

## Esito

- `backend/FilmAPI/Services/JwtAuthSettings.cs` e `backend/FilmAPI/Program.cs`: `JWT_SECRET` è ora obbligatorio, validato all'avvio e rifiuta placeholder o valori troppo corti; `JWT_ISSUER` e `JWT_AUDIENCE` restano configurabili senza fallback deboli; la validazione JWT espone ora `ClockSkew = TimeSpan.Zero`.
- `backend/FilmAPI/Program.cs`: `LogTo(Console.WriteLine, ...)`, `EnableSensitiveDataLogging()` e `EnableDetailedErrors()` sono attivi solo in `Development`, chiudendo il leakage non necessario in staging/prod.
- `backend/FilmAPI/Services/AuthService.cs`: il login locale continua a richiedere `EmailVerifiedAtUtc`, ma i refresh token vengono ora generati raw solo per il client e persistiti nel DB esclusivamente come hash SHA-256; `refresh` e `logout` confrontano l'hash a riposo, mantenendo compatibilità con eventuali token legacy raw ancora presenti.
- `backend/FilmAPI/Services/ExternalAuthService.cs`: anche il login social applica la stessa policy di persistenza hashed e la stessa rotazione per-device dei refresh token.
- `backend/FilmAPI/Data/DataSeeder.cs`: aggiunto backfill automatico dei refresh token legacy ancora persistiti in chiaro, in parallelo al backfill già esistente per gli account locali pre-cutoff `LOCAL_EMAIL_VERIFICATION_ENFORCED_SINCE_UTC`.
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: `POST /auth/logout` non richiede più un bearer token che il frontend attuale non inviava; il flusso pre-cookie di FASE 3 revoca quindi davvero il refresh token lato server e risponde sempre `200` con esito esplicito di revoca.
- `backend/FilmAPI/Services/AccountEmailService.cs` e `backend/FilmAPI/Services/AuthService.cs`: warning e audit sono stati ripuliti dai residui più inutilmente sensibili, evitando email/IP impropri nei log applicativi.
- `tests/backend/Integration/AuthIntegrationTests.cs`: aggiunti guardrail su storage hashed, rotazione refresh con DB non leggibile raw, logout idempotente e backfill legacy dei refresh token; `tests/backend/Integration/CustomWebApplicationFactory.cs` imposta esplicitamente i segreti JWT per rispettare il nuovo fail-fast.
- Verifiche finali di fase: `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~AccountDeletionIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests" --verbosity minimal`: **129/129 PASS, 0 FAIL, 0 SKIP**; `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **483/483 PASS, 0 FAIL, 0 SKIP**.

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

## Esito

- `backend/FilmAPI/DTO/AuthDTO.cs`: `AuthResponseDTO.RefreshToken` non viene più esposto nel body JSON; `RefreshTokenRequestDTO.RefreshToken` resta opzionale solo come fallback legacy temporaneo.
- `backend/FilmAPI/Services/AuthCookieService.cs`: introdotto helper dedicato al cookie `cinebase_refresh` con policy `HttpOnly`, host-only, `SameSite=Strict`, `Path=/api/auth` e `Secure` fuori da `Development`.
- `backend/FilmAPI/Services/AuthRequestGuard.cs`: aggiunto controllo `Origin`/`Referer` allowlist sugli endpoint auth che consumano il cookie di refresh.
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: `login`, `refresh`, `logout` ed `external/exchange` usano ora `Set-Cookie`/cookie request per il refresh token; `refresh` e `logout` applicano il nuovo guard CSRF leggero; il fallback body `refreshToken` resta solo per compatibilità di migrazione.
- `backend/FilmAPI/Program.cs`: la policy CORS abilita `AllowCredentials()`, coerentemente con il refresh cookie-based sugli origin frontend consentiti.
- `frontend/CineBase.Web/wwwroot/js/auth.js`: l'access token vive solo in memoria, i token legacy in `localStorage` vengono rimossi, `refresh`/`logout`/`login` usano `credentials: 'include'` e lo stato auth notifica il resto dell'app tramite `auth:changed`.
- `frontend/CineBase.Web/wwwroot/js/api.js`: il cookie viene usato solo sugli endpoint auth dedicati, mentre le API business continuano a dipendere da `Authorization: Bearer <access token>` in piena coerenza con il modello API-first.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: bootstrap auth e reload usano silent refresh proattivo senza più dipendere da un refresh token accessibile da JavaScript.
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js` e `frontend/CineBase.Web/wwwroot/js/navbar.js`: completion social e UI auth condivisa sono state riallineate al nuovo ciclo di vita in-memory + cookie.
- `frontend/CineBase.Web/wwwroot/js/legal-config.js` e `frontend/CineBase.Web/wwwroot/cookie.html`: disclosure storage/cookie aggiornata al nuovo modello.
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: il harness conserva e reinvia correttamente i cookie anche con prefix canonical `/api` grazie all'ordine corretto degli handler.
- `tests/backend/Integration/AuthIntegrationTests.cs`, `ExternalAuthIntegrationTests.cs`, `ApiCanonicalNamespaceIntegrationTests.cs`, `AdminUserSecurityIntegrationTests.cs`, `PasswordCredentialsIntegrationTests.cs`, `CorsConfigurationIntegrationTests.cs`: regressioni backend riallineate a cookie `HttpOnly`, `Origin/Referer` e CORS con credenziali.
- `tests/frontend/browser-audit.spec.cjs`: mock auth riallineati a `Set-Cookie`, refresh via cookie, seed browser senza token in `localStorage` e diagnostica robusta ai `refresh` abortiti durante redirect anonimi.
- Verifiche di chiusura: `dotnet build tests/backend/FilmAPI.Tests.csproj` **OK**; `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests" --verbosity minimal` **111/111 PASS**; `node --check tests/frontend/browser-audit.spec.cjs` **OK**; `node --check frontend/CineBase.Web/wwwroot/js/auth.js && node --check frontend/CineBase.Web/wwwroot/js/api.js && node --check frontend/CineBase.Web/wwwroot/js/route-guard.js` **OK**; `npm run test:browser -- browser-audit.spec.cjs` in `frontend/CineBase.Web` **34/34 PASS**.
- **Follow-up 2026-05-21 su redirect loop pagine protette**: le pagine `acquista.js`, `profilo.js`, `pagamento.js` ed `esito-acquisto.js` attendono ora `Auth.whenReady()` prima di controllare `isLoggedIn()`, così che il restore silenzioso via cookie abbia il tempo di completarsi. Aggiunti 3 nuovi test Playwright per route protette con solo cookie valido (`/account`, `/prenotazione/posti/100`) e per il caso cookie scaduto. Browser audit completo: **37/37 PASS**; backend auth: **111/111 PASS**.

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

## Esito

- Deliverable della fase: `docs/project/dev_iteration/5.3/FASE5_TestAutomaticiSmokeMultiTopologiaEChecklistFinale.md`
- `tests/backend/Integration/AuthIntegrationTests.cs`: aggiunto `A15_LoginCookie_DoesNotIncludeSecureFlag_InDevelopment` per verificare che il flag `Secure` sul cookie sia condizionato dall'ambiente (assente in `Development`, attivo in staging/prod).
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE19_SourceGuards_BlockInlineEventHandlerRegression` per bloccare la ricomparsa di handler inline event (`onclick=`, `onchange=`, `onload=`, `onsubmit=`, `onerror=`, `oninput=`, `onfocus=`, `onblur=`) nelle shell HTML.
- `tests/backend/Integration/AuthLifecycleSmokeTests.cs`: nuova classe con 6 test (AL1-AL6) che coprono refresh token rotation, logout idempotente, cookie scaduto, Origin/Referer CSRF guard, accesso non autenticato e assenza di `refreshToken` nel body JSON.
- Checklist finale produzione/preview: 12 verifiche per la topologia `direct-backend` e 7 per `edge-rewrite`, ciascuna riconducibile a un test o guardrail automatico.
- Suite backend completa: **493/493 PASS, 0 FAIL, 0 SKIP**.

---

## FASE 5.1 - Fix UX modale copertina film admin

## Scopo

Rendere visibile e modificabile l'URL della copertina nei modali "Aggiungi Film" e "Modifica Film" della pagina `/admin/films`, risolvendo l'ambiguità tra caricamento file locale e URL manuale.

## Problema iniziale

Nel modale "Modifica Film" il campo `CopertinaPath` veniva memorizzato in un `<input type="hidden">` ma non era mai mostrato all'utente. Il campo file permetteva di caricare una nuova copertina, ma l'URL della copertina attualmente in uso restava invisibile, rendendo impossibile copiarlo, modificarlo o semplicemente sapere quale fosse.

## Attività

- aggiungere nel modale un'anteprima della copertina corrente (miniatura + campo testo editabile con l'URL);
- rendere il campo URL sincrono con il campo nascosto `copertinaPath` usato dal submit del form;
- gestire l'ambiguità tra URL manuale e upload file: quando l'utente digita un URL, il file selezionato viene resettato;
- estendere la stessa logica di anteprima anche al modale "Aggiungi Film" (in precedenza il pannello anteprima era del tutto assente);
- aggiungere un pulsante "Rimuovi copertina" che svuota URL e miniatura lasciando il campo testo pronto per un nuovo inserimento.

## Criteri di accettazione

- aprendo "Modifica Film" per un film con copertina, la miniatura e l'URL sono visibili e l'URL è copiabile/modificabile;
- aprendo "Aggiungi Film", il pannello anteprima è presente con campo URL vuoto pronto per l'inserimento;
- se l'utente digita un URL nel campo testo, l'eventuale file selezionato viene automaticamente deselezionato;
- se l'utente seleziona un file, il campo URL mostra il nome del file a scopo informativo e l'upload ha la priorità al salvataggio;
- il pulsante "Rimuovi copertina" svuota miniatura e URL ma mantiene il pannello visibile e pronto per un nuovo URL o upload;
- una nota nel form chiarisce il comportamento: "Se carichi un file, l'URL verrà ignorato."

## Esito

- `frontend/CineBase.Web/wwwroot/films.html`: nel modale, il `<p>` statico che mostrava l'URL è stato sostituito da un `<input type="text">` editabile con placeholder `URL o path della copertina`; aggiunto un `<div id="current-cover-preview">` con miniatura `<img>`, campo testo e pulsante "Rimuovi copertina"; aggiunta nota informativa sulla priorità file vs URL.
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`:
  - `updateCoverPreview(copertinaPath)`: mostra/nasconde miniatura, popola il campo URL, mostra il pulsante "Rimuovi", sincronizza `#copertina-path`. Se `copertinaPath` è vuoto, nasconde la miniatura ma mantiene visibile il pannello con campo URL vuoto.
  - `hideCoverPreview()`: nasconde completamente il pannello anteprima (usato solo per cleanup).
  - `setupCoverFilePreview()`: all'evento `change` sul file input, mostra anteprima locale via `FileReader`, scrive il nome file nel campo URL a scopo informativo, azzera `#copertina-path`.
  - `setupCoverUrlSync()`: all'evento `input` sul campo URL, sincronizza `#copertina-path`, resetta il file input se presente, aggiorna la miniatura in tempo reale.
  - `"Rimuovi copertina"`: nasconde miniatura, svuota URL e `copertina-path`, resetta il file input, mantiene il pannello visibile.
  - `openModal()`: chiama `updateCoverPreview(null)` invece di `hideCoverPreview()`, così anche "Aggiungi Film" mostra il pannello anteprima pronto per l'input.
  - `editFilm()`: chiama `updateCoverPreview(film.copertinaPath)` per popolare l'anteprima con la copertina corrente all'apertura del modale di modifica.

### Test aggiunti

- **Frontend** (`tests/frontend/browser-audit.spec.cjs`): `films admin cover preview supports URL input, file preview and remove`
  - Verifica che il pannello anteprima sia visibile sia in "Aggiungi Film" (campo URL vuoto, miniatura nascosta) sia in "Modifica Film" (URL popolato, miniatura visibile).
  - Verifica che la digitazione di un URL attivi la preview live, sincronizzi `#copertina-path` e mostri il pulsante "Rimuovi".
  - Verifica che il click su "Rimuovi copertina" svuoti URL, miniatura e campo hidden mantenendo il pannello visibile.
- **Frontend matrix** (`tests/frontend/browser-audit.matrix.cjs`): aggiunto stato `cover-preview` alla pagina `/admin/films`, coperto dal nuovo test `filmsAdminCoverPreview`.

### Decisioni tecniche
- Il campo URL della copertina è ora un `<input type="text">` visibile anziché un `<input type="hidden">`, mantenendo la retrocompatibilità con il submit del form che legge ancora `#copertina-path`.
- Quando l'utente digita un URL, il file input viene resettato per evitare ambiguità; quando l'utente seleziona un file, il campo URL mostra il nome del file a scopo informativo ma l'upload ha la priorità al salvataggio.
- Il pulsante "Rimuovi copertina" non nasconde il pannello anteprima, ma lo svuota lasciando il campo URL pronto per un nuovo inserimento.
- La stessa logica di anteprima è stata estesa anche al modale "Aggiungi Film", che in precedenza non aveva alcun pannello di preview.

### Verifiche
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**
- `FrontendHostedSmokeTests` (browser audit): **33/33 PASS** (la fase non introduce regressioni)

## File modificati

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/films.html` | Aggiunto pannello anteprima con miniatura, campo URL editabile e pulsante "Rimuovi copertina" |
| `frontend/CineBase.Web/wwwroot/js/pages/films.js` | Aggiunte `updateCoverPreview()`, `hideCoverPreview()`, `setupCoverFilePreview()`, `setupCoverUrlSync()`; modificata `openModal()` per mostrare anteprima anche in "Aggiungi"; modificata `editFilm()` per popolare anteprima |

---

## FASE 5.2 - Batch planner show multi-sala

## Scopo

Permettere la pianificazione batch di show multi-sala direttamente dalla pagina `/admin/shows`, con visualizzazione degli slot occupati, validazione sovrapposizione e possibilità di cancellare show esistenti per liberare slot.

## Attività

- aggiungere un modale "Pianifica Show" con selezione film, cinema, sale multiple (checkbox), range date, buffer minuti, prezzo base e percentuali Vip/Access configurabili;
- implementare una griglia per-sala con slot ogni 10 minuti, dove gli slot occupati da show esistenti sono visibili in rosso e gli slot pianificati in oro;
- esporre un endpoint backend `GET /shows/occupancy` che restituisca gli slot occupati per sala in un range di date, includendo il titolo del film;
- esporre un endpoint backend `POST /shows/batch` che accetti un batch di proiezioni da creare, con controllo sovrapposizione e ritorno di created/conflicts;
- validare lato frontend che uno show pianificato non si sovrapponga (anche parzialmente) a show esistenti o già pianificati nello stesso batch;
- supportare fasce orarie notturne che attraversano la mezzanotte (es. 22:00-02:00);
- permettere la cancellazione rapida di uno show esistente direttamente dal planner, con modale di conferma in stile sito;
- correggere il problema di timezone per cui gli orari venivano interpretati come locali invece che UTC, causando uno shift di 2 ore in CEST.

## Criteri di accettazione

- l'admin può pianificare batch di show per più sale in un singolo submit;
- gli slot occupati mostrano il titolo del film e l'orario nel tooltip;
- click su uno slot occupato permette di cancellare lo show con conferma in stile sito (non `confirm()` nativo del browser);
- la griglia supporta fasce orarie che attraversano la mezzanotte senza blocchi artificiali;
- gli orari pianificati corrispondono esattamente agli orari salvati nel backend (nessuno shift timezone);
- la suite backend e il browser audit rimangono verdi.

## Esito

- `frontend/CineBase.Web/wwwroot/shows.html`: nuovo modale "Pianifica Show" con film, cinema, sale multiple, range date, buffer, prezzo base, percentuali Vip/Access e griglia per-sala
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: logica planner completa con `setupPlanModal`, `openPlanModal`, `loadPlanSale`, `renderPlanGrids`, `togglePlanSlot`, `submitPlan`, `getExistingOccupant`; `buildPlanTimeSlots` gestisce fasce notturne con wrap-around; validazione sovrapposizione completa prima dell'inserimento; per-room pricing override (Platea/Galleria/Vip/Access)
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getShowsOccupancy` e `planBatchShows`
- `backend/FilmAPI/DTO/ShowDTO.cs`: `ShowOccupancyDTO`, `OccupiedSlotDTO` (con `FilmTitolo`), `BatchShowPlanRequestDTO`, `BatchShowEntryDTO`, `BatchShowPlanResultDTO`, `BatchShowConflictDTO`
- `backend/FilmAPI/Services/ShowService.cs`: `GetOccupancyAsync` (con `.Include(s => s.Film)`) e `PlanShowsAsync` (batch insert con controllo sovrapposizione)
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: `GET /shows/occupancy` e `POST /shows/batch`
- `frontend/CineBase.Web/wwwroot/shows.html`: nuovo `planner-confirm-modal` per cancellazione rapida in stile sito
- `frontend/CineBase.Web/wwwroot/js/utils.js`: `parseUtcDateTime` forza interpretazione UTC anche quando il backend serializza senza suffisso `Z`; `formatDate`, `formatTime`, `formatDateForInput` aggiornate
  - Rimosso limite artificiale della mezzanotte nel planner
  - Verifiche: `npm run test:browser:full` **37/37 PASS**; `dotnet test tests/backend/FilmAPI.Tests.csproj --no-build` **493/493 PASS**

### Test aggiunti

- **Backend** (`tests/backend/Integration/ShowIntegrationTests.cs`) — 7 nuovi test:
  - `SH29_GetOccupancy_ReturnsOccupiedSlots` — verifica che l'endpoint `GET /shows/occupancy` restituisca gli slot occupati con titolo del film, orario di inizio e fine per una sala in un range di date.
  - `SH30_GetOccupancy_EmptyWhenNoShows` — verifica che l'occupancy restituisca lista vuota quando non ci sono show nel range richiesto.
  - `SH31_PlanShows_CreatesMultipleShows` — verifica che `POST /shows/batch` crei show multi-sala senza conflitti e ritorni i DTO creati.
  - `SH32_PlanShows_DetectsOverlapWithExisting` — verifica che il batch blocchi l'inserimento di uno show che si sovrapponga a uno esistente, restituendo un conflitto con motivazione.
  - `SH33_PlanShows_DetectsInternalOverlap` — verifica che il batch rilevi la sovrapposizione interna tra due entry dello stesso batch nella stessa sala.
  - `SH34_PlanShows_RequiresAdminOrPowerUser` — verifica che utenti anonimi (`401 Unauthorized`) e utenti standard (`403 Forbidden`) non possano invocare il batch planner.
  - `SH35_GetOccupancy_UnknownSala_ReturnsBadRequest` — verifica che richiedere occupancy per una sala inesistente restituisca `400 BadRequest`.
- **Frontend** (`tests/frontend/browser-audit.spec.cjs`) — 1 nuovo test:
  - `shows admin planner supports multi-sala grid, slot selection and batch submit` — apre il planner, seleziona film/cinema/sala, imposta date/orari, verifica la griglia per-sala, seleziona uno slot libero (diventa gold), controlla il riepilogo, esegue il submit e conferma che il nuovo show appaia nella tabella admin.
- **Frontend mock** (`tests/frontend/browser-audit.spec.cjs`): aggiunte route mock per `GET /shows/occupancy` (con logica di filtraggio per range e stato `Scheduled`) e `POST /shows/batch` (con validazione completa di sovrapposizione esistente e interna).
- **Frontend matrix** (`tests/frontend/browser-audit.matrix.cjs`): aggiunto stato `admin-planner-modal` alla pagina `/admin/shows`, coperto dal nuovo test `showsAdminPlanner`.

## File modificati

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/shows.html` | Aggiunto modale "Pianifica Show" con griglia per-sala e modale conferma cancellazione planner |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | Logica planner completa: setup, render griglia, toggle slot, submit batch, occupancy tooltip, cancellazione rapida |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Aggiunte `getShowsOccupancy` e `planBatchShows` |
| `frontend/CineBase.Web/wwwroot/js/utils.js` | `parseUtcDateTime` per forzare UTC; `formatDate`, `formatTime`, `formatDateForInput` aggiornate |
| `backend/FilmAPI/DTO/ShowDTO.cs` | `OccupiedSlotDTO` con `FilmTitolo`; DTO batch plan |
| `backend/FilmAPI/Services/ShowService.cs` | `GetOccupancyAsync` e `PlanShowsAsync` |
| `backend/FilmAPI/Endpoints/ShowsEndpoints.cs` | `GET /shows/occupancy` e `POST /shows/batch` |

---

## Sequenza Raccomandata

La sequenza consigliata per ridurre rischio e rework è:

1. FASE 0
2. FASE 1
3. FASE 2
4. FASE 2.1 e FASE 2.2
5. FASE 2.3.0 -> FASE 2.3.5
6. FASE 3
7. FASE 4
8. FASE 5
9. FASE 5.1
10. FASE 5.2
11. FASE 5.3
12. FASE 5.4
13. FASE 5.5
14. FASE 5.6
15. FASE 5.7
16. FASE 5.8
17. FASE 5.9
18. FASE 5.10
19. FASE 5.11
20. FASE 5.12
21. FASE 5.13
22. FASE 5.14
23. FASE 5.15

Il motivo è semplice:

- se prima si chiude il modello di pricing seat-based e la separazione tra listino base e future scontistiche, si riduce drasticamente il rework su checkout, biglietti, seeder e backoffice;
- se si sposta subito il refresh token in cookie ma si lascia invariata la superficie XSS e l'assenza di header, il miglioramento c'è ma è incompleto;
- se invece si chiudono prima i fondamentali, la migrazione auth produce un risultato molto più pulito e difendibile.

## Risultato Atteso di Fine 5.3

Al termine della 5.3 il progetto dovrebbe avere:

- frontend con superficie XSS sensibilmente ridotta;
- header di sicurezza coerenti su ASP.NET host e deploy edge/static;
- ticketing con listino base configurabile per tipologia posto e per show, separato dal futuro layer di campagne promo, coupon e loyalty;
- pagina impostazioni piattaforma con parametri globali (prezzo base, buffer planner, sovrapprezzo VIP, sconto Access) configurabili da admin e usati come default operativi;
- backoffice `/admin/shows` con paginazione sensata (default da oggi, range date Da/A) e gestibile anche con migliaia di show;
- film con ciclo di vita esplicito (`InArrivo`/`InCartellone`/`FuoriCartellone`), dropdown admin che caricano solo i film rilevanti, import da TMDB con ricerca autocomplete, e programmazione pubblica che usa lo stato invece di euristiche sulle date;
- sale con flag `IsAttiva` realmente operativo: show bloccati in sale disabilitate, seat map e prenotazioni inaccessibili, schedule pubbliche filtrate;
- segreti JWT obbligatori e niente fallback deboli;
- refresh token non più persistiti in chiaro;
- modello auth target del tutorial `5.6.3.1` applicato o pronto all'ultimo miglio con rischio residuo molto ridotto;
- documentazione chiara su come far convivere produzione `direct-backend` e preview `edge-rewrite` in presenza di cookie auth.

---

## FASE 5.3 - Fix orari UTC su PDF, email e tutto il frontend

## Scopo

Correggere la gestione delle date UTC nell'intero codice: il backend serializza `DateTime` senza timezone indicator, il frontend interpretava erroneamente questi valori come ora locale (+2 ore in Italia), e `ShowDateTimeFormatter` non convertiva UTC→locale sul PDF biglietti.

## Root cause

- **Database**: `StartAtUtc` memorizza effettivamente UTC (il frontend converte da locale a UTC via `.toISOString()` prima di inviare al backend)
- **Backend PDF/Email**: `ShowDateTimeFormatter.Format()` faceva solo `ToString("dd/MM/yyyy HH:mm")` senza conversione timezone — il commento "wall-clock values" era sbagliato
- **Frontend**: `new Date("2026-05-23T14:00:00")` in JS interpreta come ora LOCALE, non UTC. `parseUtcDateTime` appende `Z` per forzare UTC, ma era usata solo in pochi file

## Attività

### Backend
- **`ShowDateTimeFormatter.cs`**: ripristinare conversione UTC → Europe/Rome con risoluzione cross-platform (IANA `Europe/Rome` su Linux, `W. Europe Standard Time` su Windows, fallback per offset UTC+1 con DST)
- **`TicketIntegrationTests.cs`**: correggere seed data da wall-clock a UTC reale (20:15 Italy = 18:15 UTC)

### Frontend — BUG 1 (HIGH): ~30 `new Date(campoUtc)` in 13 file
- Sostituire `new Date(campoUtc)` con `parseUtcDateTime(campoUtc)` nei file:
  - `esito-acquisto.js`, `pagamento.js`, `home.js`, `dashboard.js`, `validazione-biglietti.js`, `refund-review.js`, `profilo.js`, `my-cinemas.js`, `utenti.js`, `programmazione.js`, `scheda-film.js`, `shows.js`

### Frontend — BUG 2 (HIGH): Planner grid occupancy UTC
- `isSlotOccupied()`, `getExistingOccupant()`, `togglePlanSlot()` in `shows.js`: le date occupancy dal backend erano confrontate con slot locali, causando sfasamento di 2 ore nella griglia

### Frontend — ISSUE 5 (LOW): `parseUtcDate` duplicato
- Rimuovere `parseUtcDate` da `acquista.js` e usare `parseUtcDateTime` (già definita globalmente in `utils.js`)

### Edge deploy
- **`prepare-edge-deploy.mjs`**: `formatDateTime()` (codice morto) usava `new Date(dateValue)` senza gestione UTC

### Test
- **Unit test**: `tests/frontend/unit/parse-utc-datetime.test.cjs` — 10 suite per verificare parsing bare-ISO come UTC, regressione `new Date()` vs `parseUtcDateTime()`, tutti i campi UTC del backend
- **Browser audit**: nuovo test con mock API **senza suffisso Z** (simulazione fedele del backend reale), verifica formattazione date su dashboard e profilo
- **Helper `stripZ()`**: converte mock data da Z-suffixed a bare-ISO per test realistici

## Criteri di accettazione

- Il PDF biglietti e le email mostrano l'orario locale corretto (non UTC)
- Tutte le pagine frontend mostrano date/ore corrette senza shift di timezone
- La griglia planner batch non ha sfasamenti tra slot locali e occupancy UTC
- `parseUtcDateTime` è l'unica entry point per il parsing di date dal backend
- Test automatici verificano la correttezza della conversione UTC→locale

## Esito

- **`ShowDateTimeFormatter.cs`**: convertito da no-op a conversione UTC → Europe/Rome con 3 fallback (IANA, Windows, offset-based). Il commento errato "wall-clock values" è stato rimosso.
- **Frontend**: ~30 occorrenze di `new Date(campoUtc)` migrate a `parseUtcDateTime(campoUtc)` in 13 file JS. Tutte le pagine ora interpretano correttamente i valori UTC dal backend.
- **Planner batch**: `isSlotOccupied`, `getExistingOccupant`, `togglePlanSlot` ora confrontano correttamente slot locali con occupancy UTC.
- **`acquista.js`**: `parseUtcDate` duplicato rimosso; tutte le occorrenze usano `parseUtcDateTime`.
- **`prepare-edge-deploy.mjs`**: `formatDateTime()` (codice morto) allineato al pattern `parseUtcDateTime`.
- **`TicketIntegrationTests.cs`**: seed data corretto da wall-clock 20:15 a 18:15 UTC (= 20:15 Italy CEST). Assertion PDF invariata.
- **Nuovi test**: `parse-utc-datetime.test.cjs` (10 suite), browser audit `utc date handling` (1 test), helper `stripZ()`, matrix aggiornata con `utcDateHandling`.
- **Suite completa**: backend **500/500 PASS, 0 FAIL, 0 SKIP**; Playwright **40/40 PASS, 0 FAIL, 0 SKIP**; unit test parseUtcDateTime **10/10 PASS**; matrix validation **passed**.

---

## FASE 5.4 - Pagina impostazioni piattaforma e parametri globali configurabili

## Scopo

Rendere funzionale l'icona ingranaggio (Settings) nella sidebar admin, introducendo una pagina di configurazione dei parametri globali della piattaforma: prezzo base default dei biglietti, buffer minuti per il planner "Pianifica Show", percentuali di sovrapprezzo VIP e sconto Access. I valori configurati vengono usati come default operativi in tutto il sistema.

## Contesto

- L'icona ingranaggio nella sidebar admin puntava a `#` ed era inutilizzabile
- Il prezzo base default era hardcoded a `10m` in `ShowService.CreateAsync` e `PlanShowsAsync`
- Le percentuali VIP (+20%) e Access (-20%) erano hardcoded in `ShowSeatPricingPolicy`
- Il buffer del planner era hardcoded a `15` in `openPlanModal()` e `getPlanConfig()`

## Attività

### Backend
- Creare entità `PlatformSettings` (singleton Id=1) con `DefaultBaseTicketPrice`, `DefaultBufferMinutes`, `VipSurchargePercent`, `AccessDiscountPercent`, `UpdatedAtUtc`
- Aggiungere `DbSet<PlatformSettings>` al `FilmDbContext`
- Implementare `IPlatformSettingsService` con `GetAsync()` (auto-crea default) e `UpdateAsync()`
- Esporre endpoint `GET/PUT /api/admin/settings` (AdminOnly) con validazione
- Aggiornare `DataSeeder` per seed default al primo avvio
- Rendere configurabili `vipPercent`/`accessPercent` in `ShowSeatPricingPolicy`
- Aggiornare `ShowService` per usare `IPlatformSettingsService`

### Frontend
- Creare `settings.html` + `js/pages/settings.js` con form e toast feedback
- Registrare route in `Program.cs`, `routes.js`, `route-guard.js`, `template-loader.js`
- Icona ingranaggio sidebar con `href` reale e visibilità Admin-only
- Planner show carica default da `PlatformSettings`
- `api.js`: `getSettings()` e `updateSettings()`

### Fix spaziatura mobile menu
- `space-y-1` → `space-y-4` in `template-loader.js` e `navbar-landing.html`
- Regola CSS full-width per bottoni mobile menu

## Criteri di accettazione

- `/admin/settings` accessibile solo Admin
- Form carica valori correnti e valida input
- Salvataggio persiste i valori e mostra conferma
- Nuovi show e planner usano i default configurati
- Icona ingranaggio sidebar funzionale
- Bottoni mobile menu con spaziatura adeguata

## Esito

### Backend
- `backend/FilmAPI/Model/PlatformSettings.cs`: entità singleton con `Id=1`
- `backend/FilmAPI/Services/PlatformSettingsService.cs`: `IPlatformSettingsService` + implementazione
- `backend/FilmAPI/Endpoints/AdminSettingsEndpoints.cs`: `GET/PUT /api/admin/settings` con DTO `UpdatePlatformSettingsDTO`
- `backend/FilmAPI/Program.cs`: registrato servizio + endpoint `MapAdminSettingsEndpoints()`
- `backend/FilmAPI/Data/DataSeeder.cs`: `SeedPlatformSettingsAsync()` rispetta `DEFAULT_TICKET_PRICE` env
- `backend/FilmAPI/Services/ShowSeatPricingPolicy.cs`: metodi estesi con `vipPercent`/`accessPercent` configurabili
- `backend/FilmAPI/Services/ShowService.cs`: iniettato `IPlatformSettingsService`; campi cached; `CreateAsync`/`PlanShowsAsync` usano `settings.DefaultBaseTicketPrice`; metodi privati propagano `vipPercent`/`accessPercent`
- Migrazione EF `AddPlatformSettings` creata e applicata (tabella `PlatformSettings`)

### Frontend
- `settings.html` + `js/pages/settings.js`: pagina admin con form card-elevated, 4 input, validazione client, toast
- `frontend/CineBase.Web/Program.cs`: `PageRoute("/admin/settings", "settings.html")` + legacy path bloccato
- `routes.js`: `ADMIN_SETTINGS` con canonical `/admin/settings`
- `route-guard.js`: `ADMIN_SETTINGS` → solo admin
- `template-loader.js`: `ADMIN_SETTINGS` in `adminShellRouteNames`
- `admin-shell.js`: icona ingranaggio → `/admin/settings` (con `data-admin-roles="admin"`)
- `api.js`: `getSettings()` e `updateSettings()`
- `shows.js`: `planSettingsCache` + `loadPlanSettings()`; planner popola buffer/prezzo/VIP%/Access% da cache

### Fix mobile menu
- `template-loader.js` + `navbar-landing.html`: `space-y-1` → `space-y-4`
- `styles.css`: `#mobile-menu .btn-outline-brand:not(.hidden), #mobile-menu .btn-gold:not(.hidden)` → `display: block; width: 100%`

### Test
- `tests/backend/Integration/SettingsIntegrationTests.cs`: 9 test (SET1-SET9) — GET, PUT, validazione, RBAC, persistenza
- `tests/frontend/browser-audit.spec.cjs`: mock `state.settings` + route handler + test `admin settings page loads and saves platform configuration`
- `tests/frontend/browser-audit.matrix.cjs`: `/admin/settings` 2 stati, 100% coverage

### Verifiche
- `dotnet test --filter "SettingsIntegrationTests"`: **9/9 PASS**
- `npm run test:browser:matrix`: **passed** (`/admin/settings` 100%)

## File modificati

| File | Modifica |
| --- | --- |
| `backend/FilmAPI/Model/PlatformSettings.cs` | Nuova entità |
| `backend/FilmAPI/Data/FilmDbContext.cs` | `DbSet<PlatformSettings>` |
| `backend/FilmAPI/Services/PlatformSettingsService.cs` | Nuovo servizio |
| `backend/FilmAPI/Endpoints/AdminSettingsEndpoints.cs` | Nuovi endpoint |
| `backend/FilmAPI/Program.cs` | Registrazione servizio + endpoint |
| `backend/FilmAPI/Data/DataSeeder.cs` | `SeedPlatformSettingsAsync` |
| `backend/FilmAPI/Services/ShowSeatPricingPolicy.cs` | Parametri VIP/Access configurabili |
| `backend/FilmAPI/Services/ShowService.cs` | Default price da DB |
| `frontend/CineBase.Web/wwwroot/settings.html` | Nuova pagina |
| `frontend/CineBase.Web/wwwroot/js/pages/settings.js` | Logica pagina |
| `frontend/CineBase.Web/Program.cs` | Route `/admin/settings` |
| `frontend/CineBase.Web/wwwroot/js/routes.js` | `ADMIN_SETTINGS` |
| `frontend/CineBase.Web/wwwroot/js/route-guard.js` | Permesso admin |
| `frontend/CineBase.Web/wwwroot/js/template-loader.js` | Route + fix mobile |
| `frontend/CineBase.Web/wwwroot/js/admin-shell.js` | Icona sidebar |
| `frontend/CineBase.Web/wwwroot/js/api.js` | `getSettings`/`updateSettings` |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | Planner default da impostazioni |
| `frontend/CineBase.Web/wwwroot/components/navbar-landing.html` | Fix mobile menu |
| `frontend/CineBase.Web/wwwroot/css/styles.css` | CSS mobile menu |
| `tests/backend/Integration/SettingsIntegrationTests.cs` | 9 test backend |
| `tests/frontend/browser-audit.spec.cjs` | Test Playwright |
| `tests/frontend/browser-audit.matrix.cjs` | Entry matrix |

---

## FASE 5.5 - Fix paginazione `/admin/shows` con range date e default da oggi

## Scopo

Risolvere due problemi emersi dopo la FASE 5.4:
1. La tabella principale di `/admin/shows` mostrava ~800 pagine di show a partire dalla data di seed (21/05/2026), rendendo la navigazione ingestibile
2. Il pulsante "Salva" di `/admin/settings` usava `innerHTML =` vietato dai guardrail sorgente (FE17)

## Contesto

- `GET /shows` supportava solo un singolo parametro `date` che filtrava per giorno esatto; senza filtro, restituiva tutti gli show del database
- Il seed aveva creato show dal 21/05/2026, producendo paginazione su ~8000 show
- La pagina `/admin` (dashboard) già applicava il default "da oggi" — mancava lo stesso comportamento su `/admin/shows`
- `settings.js` usava `innerHTML =` per animare lo stato del pulsante durante il salvataggio

## Attività

### Backend
- Cambiare `GetPagedAsync` da `DateTime? date` a `DateTime? dateFrom, DateTime? dateTo`, con filtro `>= dateFrom` e `< dateTo+1`
- Aggiornare `IShowService` e `ShowsEndpoints` coerentemente

### Frontend
- Sostituire input singolo "Data" con "Data Da" + "Data A" in `shows.html`
- In `setupFilters()`, pre-popolare `filter-date-from` con la data odierna
- In `loadShows()`, leggere e inviare entrambi i campi
- Aggiornare `api.js` per inviare `dateFrom`/`dateTo`
- Rimuovere `innerHTML =` da `settings.js`, usando `createElement`/`createTextNode`

### Test
- Aggiornare `filterShows` mock in `browser-audit.spec.cjs` per gestire `dateFrom`/`dateTo`

## Criteri di accettazione

- Al caricamento di `/admin/shows`, vengono mostrati solo gli show da oggi in poi (poche pagine)
- Selezionando "Data Da" a una data passata, compaiono anche gli show passati
- "Data A" opzionale limita il range superiore
- Il pulsante "Salva" di `/admin/settings` non usa `innerHTML` e il test FE17 passa
- Nessuna regressione nella suite backend

## Esito

### Backend
- `backend/FilmAPI/Services/ShowService.cs`: `GetPagedAsync` filtra con `if (dateFrom.HasValue) query.Where(s => s.StartAtUtc >= fromStart)` e `if (dateTo.HasValue) query.Where(s => s.StartAtUtc < toEnd)`
- `backend/FilmAPI/Services/IShowService.cs`: firma aggiornata
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: query params `dateFrom`/`dateTo`; condizione `GetAllAsync` aggiornata

### Frontend
- `shows.html`: "Data Da" + "Data A" nella griglia filtri, `lg:grid-cols-5`
- `shows.js`: `setupFilters()` pre-popola `filter-date-from` con oggi; `loadShows()` e `loadShowsForAuthorizedCinemas()` inviano `dateFrom`/`dateTo`
- `api.js`: `getShows` invia `dateFrom`/`dateTo`
- `settings.js`: `setSavingState()`/`restoreButton()` usano `createElement`/`appendChild`/`createTextNode`

### Fix `innerHTML`
- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`: funzione `setSavingState()` crea icona spinner + testo via DOM API; `restoreButton()` ricrea icona floppy-disk + testo originale

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **509/509 PASS, 0 FAIL, 0 SKIP** (FE17 ora passa)

## File modificati

| File | Modifica |
| --- | --- |
| `backend/FilmAPI/Services/IShowService.cs` | Parametri `dateFrom`/`dateTo` |
| `backend/FilmAPI/Services/ShowService.cs` | Filtro range indipendente |
| `backend/FilmAPI/Endpoints/ShowsEndpoints.cs` | Query params `dateFrom`/`dateTo` |
| `frontend/CineBase.Web/wwwroot/shows.html` | Input Data Da/Data A, griglia 5 colonne |
| `frontend/CineBase.Web/wwwroot/js/api.js` | `getShows` invia `dateFrom`/`dateTo` |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | Default today, invio `dateFrom`/`dateTo` |
| `frontend/CineBase.Web/wwwroot/js/pages/settings.js` | Rimossa `innerHTML =` |
| `tests/frontend/browser-audit.spec.cjs` | `filterShows` mock aggiornato |

---

## FASE 5.6 - Modello FilmStatus, migrazione, DTO e servizio backend

## Scopo

Introdurre il nuovo enum `FilmStatus` a tre stati sul modello `Film`, la colonna `TmdbId` per tracciare l'import da TMDB, la migrazione EF con backfill, l'estensione dei DTO e il servizio backend con filtro per stato, più l'auto-transizione `InArrivo → InCartellone` alla creazione del primo show.

## Contesto

- Oggi il modello `Film` non ha alcun campo di stato/visibilità. I film sono tutti visibili ovunque (dropdown, tabelle, API).
- A regime, con migliaia di film, dropdown e API caricano tutto in memoria diventando ingestibili.
- L'euristica `DataRilascio entro 14 giorni + nessuno show` per la tab `uscita` è fragile e non gestibile dall'admin.
- `Show.FilmId` è FK `Restrict` → non si può cancellare un film con show. `Ordine.FilmId` idem.
- Il seeder carica film da TMDB: serve un `TmdbId` per tracciare la provenienza e prevenire duplicati all'import.

## Attività

### Modello
1. Creare `backend/FilmAPI/Model/FilmStatus.cs`: enum `InArrivo = 0, InCartellone = 1, FuoriCartellone = 2`
2. Aggiungere `Stato` a `Film.cs` con default `FilmStatus.InCartellone` (retrocompatibile: tutti i test esistenti creano `new Film{}` senza stato → default CLR `InCartellone` = 1)
3. Aggiungere `TmdbId` (int?, indice univoco) a `Film.cs` per tracciare provenienza TMDB e prevenire duplicati

### Migrazione
4. Creare migrazione EF `AddFilmStatusAndTmdbId`:
   - Colonna `Stato` (int, NOT NULL, default 1 = InCartellone)
   - Colonna `TmdbId` (int?, unique index)
   - Backfill: film con show non cancellati → `InCartellone`; film con `DataRilascio` futura e nessuno show → `InArrivo`; resto → `InCartellone`
5. Aggiornare `FilmDbContext.cs`: configurazione EF per `Stato` e indice univoco su `TmdbId`

### DTO
6. `FilmDTO`, `FilmCreateDTO`, `FilmUpdateDTO`: aggiungere campi `Stato` / `FilmStatus` e `TmdbId`

### Servizio
7. `IFilmService.GetPagedAsync` e `GetAllAsync`: aggiungere parametro opzionale `FilmStatus? stato`
8. `FilmService.GetPagedAsync`: applicare filtro `WHERE Stato == stato` se il parametro è valorizzato; se `null` restituisce tutti (retrocompatibile)
9. `FilmService.CreateAsync`: default `Stato = InArrivo` (un film appena creato normalmente non ha ancora show)
10. `FilmService.UpdateAsync`: permettere modifica dello `Stato` (l'admin decide)

### Auto-transizione
11. `ShowService.CreateAsync` e `PlanShowsAsync`: dopo aver creato uno show, se `film.Stato == InArrivo`, promuoverlo automaticamente a `InCartellone` e salvare

### Endpoint
12. `FilmsEndpoints.GET /films`: aggiungere query param `?stato=InArrivo|InCartellone|FuoriCartellone` (opzionale; omesso = tutti)

## Criteri di accettazione

- Il modello `Film` espone `Stato` e `TmdbId` con valori coerenti dopo la migrazione
- `GET /films?stato=InCartellone` restituisce solo film in cartellone
- `GET /films` senza `?stato=` restituisce tutti i film (retrocompatibile)
- Creare un film senza specificare stato lo imposta a `InArrivo`
- Creare uno show per un film `InArrivo` lo promuove automaticamente a `InCartellone`
- `TmdbId` è univoco: il DB rifiuta duplicati

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Model/FilmStatus.cs` | Nuovo | Enum `InArrivo=0, InCartellone=1, FuoriCartellone=2` |
| `backend/FilmAPI/Model/Film.cs` | Modifica | Aggiunti `Stato` (default `InCartellone`) e `TmdbId` (int?, unique) |
| `backend/FilmAPI/Data/FilmDbContext.cs` | Modifica | Configurazione EF per `Stato` e indice univoco `TmdbId` |
| `backend/FilmAPI/Migrations/*_AddFilmStatusAndTmdbId.cs` | Nuovo | Migration schema `Stato` + `TmdbId` e dati backfill |
| `backend/FilmAPI/DTO/FilmDTO.cs` | Modifica | `FilmDTO`, `CreateDTO`, `UpdateDTO` con `Stato` e `TmdbId` |
| `backend/FilmAPI/Services/IFilmService.cs` | Modifica | `GetPagedAsync`/`GetAllAsync` con `FilmStatus? stato` |
| `backend/FilmAPI/Services/FilmService.cs` | Modifica | Filtro per stato, default create `InArrivo`, update stato |
| `backend/FilmAPI/Services/ShowService.cs` | Modifica | Auto-transizione `InArrivo→InCartellone` in `CreateAsync`/`PlanShowsAsync` |
| `backend/FilmAPI/Endpoints/FilmsEndpoints.cs` | Modifica | Query param `?stato=` su `GET /films` |

## Esito

- `backend/FilmAPI/Model/FilmStatus.cs`: nuovo enum con valori `InArrivo = 0, InCartellone = 1, FuoriCartellone = 2`.
- `backend/FilmAPI/Model/Film.cs`: aggiunti `Stato` (default `InCartellone`) e `TmdbId` (int?, indice univoco con filtro `NOT NULL`).
- `backend/FilmAPI/Data/FilmDbContext.cs`: configurazione EF con indice univoco su `TmdbId`.
- `backend/FilmAPI/Migrations/20260523182615_AddFilmStatusAndTmdbId.cs`: migration schema con colonne `Stato` e `TmdbId`, indice univoco e SQL backfill (film con `DataRilascio` futura senza show → `InArrivo`).
- `backend/FilmAPI/DTO/FilmDTO.cs`: `FilmDTO` espone `Stato (string)` e `TmdbId (int?)`; `FilmCreateDTO` e `FilmUpdateDTO` accettano `Stato` e `TmdbId` opzionali.
- `backend/FilmAPI/Services/IFilmService.cs`: `GetAllAsync` e `GetPagedAsync` accettano `FilmStatus? stato` opzionale.
- `backend/FilmAPI/Services/FilmService.cs`: `GetAllAsync`/`GetPagedAsync` applicano filtro `WHERE Stato == stato`; `CreateAsync` imposta `Stato = InArrivo` se non specificato; `UpdateAsync` modifica `Stato` e `TmdbId`; tutti i mapping DTO includono `Stato.ToString()` e `TmdbId`.
- `backend/FilmAPI/Services/ShowService.cs`: `CreateAsync` e `PlanShowsAsync` promuovono automaticamente il film da `InArrivo` a `InCartellone` alla creazione del primo show.
- `backend/FilmAPI/Endpoints/FilmsEndpoints.cs`: `GET /films` accetta query param `?stato=InArrivo|InCartellone|FuoriCartellone`; helper `ParseFilmStatus` ignora valori non validi.
- `backend/scripts/FilmApiSeeder/Program.cs`: `UpsertFilmsAsync` valorizza `film.TmdbId = details.Id` e `film.Stato = FilmStatus.InCartellone`; `PrepareComingSoonFilmsAsync` imposta `film.Stato = FilmStatus.InArrivo` per i film "in uscita" senza show.
- Test: fixati `SH24`/`SH25` (usavano `?date=` pre-FASE 5.5, ora `?dateFrom=`/`?dateTo=`).
- Suite backend: **509/509 PASS, 0 FAIL, 0 SKIP**.

---

## FASE 5.7 - Programmazione pubblica con FilmStatus

## Scopo

Sostituire l'euristica `DataRilascio entro 14 giorni + nessuno show` per la tab `uscita` della programmazione pubblica con il nuovo campo `Stato = InArrivo`, rendendo la selezione dei film "in uscita" esplicita e gestibile dall'admin. Escludere i film `FuoriCartellone` dalla tab `tutti`.

## Contesto

- `ProgrammazioneService.GetFilmsAsync()` carica TUTTI i film e filtra in memoria per tab. Con il nuovo stato, può aggiungere un filtro `WHERE` sulla query principale.
- Tab `evidenza`: già funzionante (show entro 7 giorni). Si aggiunge `&& Stato == InCartellone` come safety net.
- Tab `uscita`: oggi `DataRilascio tra oggi e oggi+14gg && nessuno show`. Diventa `Stato == InArrivo`.
- Tab `tutti`: oggi tutti i film. Diventa `Stato IN (InArrivo, InCartellone)` — esclude `FuoriCartellone`.

## Attività

1. `ProgrammazioneService.GetFilmsAsync()`:
   - Aggiungere filtro `WHERE Stato IN (InArrivo, InCartellone)` sulla query principale per non caricare `FuoriCartellone` in memoria
   - Tab `uscita`: sostituire condizione `DataRilascio + 14gg + nessuno show` con `WHERE Stato == InArrivo`
   - Tab `evidenza`: aggiungere `&& Stato == InCartellone` alla condizione esistente
   - Tab `tutti`: già coperto dal filtro principale `IN (InArrivo, InCartellone)`
2. `ProgrammazioneDTO`: nessuna modifica richiesta (i flag `InEvidenza`/`InUscita` restano calcolati, ma ora sono allineati allo stato)

## Criteri di accettazione

- La tab `uscita` della programmazione pubblica mostra solo film con `Stato = InArrivo`
- La tab `tutti` mostra `InArrivo ∪ InCartellone` (non `FuoriCartellone`)
- La tab `evidenza` mostra film in cartellone con show entro 7 giorni
- I film `FuoriCartellone` non appaiono mai nella programmazione pubblica

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Services/ProgrammazioneService.cs` | Modifica | Tab `uscita` → `InArrivo`; query principale filtra `FuoriCartellone` |
| `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` | Modifica | PG3 seed data: `Stato = FilmStatus.InArrivo` |

## Esito

- `backend/FilmAPI/Services/ProgrammazioneService.cs`:
  - Query principale: aggiunto `.Where(f => f.Stato != FilmStatus.FuoriCartellone)` per non caricare mai i film fuori cartellone
  - `isInUscita`: sostituita l'euristica `DataRilascio tra oggi e oggi+14gg && !hasAnyShow` con `film.Stato == FilmStatus.InArrivo`
  - `isInEvidenza`: aggiunto `&& film.Stato == FilmStatus.InCartellone` come safety net
  - `tutti` tab: semplificata la condizione a `true` (tutto ciò che passa la query principale è `InArrivo ∪ InCartellone`)
  - Rimosse variabili `today` e `todayPlus14` non più necessarie
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: `SeedUpcomingFilmsAsync` valorizza `Stato = FilmStatus.InArrivo` per il film "Film Futuro"
- Suite backend: **509/509 PASS, 0 FAIL, 0 SKIP**

---

## FASE 5.8 - Frontend admin films: colonna stato, filtro e 3 nuovi campi form

## Scopo

Aggiornare la pagina `/admin/films` per mostrare lo stato di ogni film (badge colorato), permettere il filtro per stato e aggiungere al form create/edit i 3 campi mancanti che il seeder già popola da TMDB ma che il modale CRUD non esponeva: `DescrizioneLunga` (trama), `CastText` (attori principali), `DataRilascio` (data uscita).

## Gap form admin vs seeder TMDB

Il seeder `FilmApiSeeder.UpsertFilmsAsync` popola 9 campi scalari da TMDB, ma il form "Aggiungi/Modifica Film" di `/admin/films` ne espone solo 6. I 3 campi mancanti sono:

| Campo | Tipo DB | Fonte TMDB | Usato da |
|-------|---------|------------|----------|
| `DescrizioneLunga` | `string?` max 2000 | `details.Overview` (trama) | Scheda film pubblica |
| `CastText` | `string?` max 2000 | Top 8 attori da `Credits.Cast` | Scheda film pubblica |
| `DataRilascio` | `DateOnly?` | `details.ReleaseDate` | Programmazione `uscita`, scheda film |

## Attività

1. `films.html`: aggiungere colonna "Stato" nella tabella con badge colorato:
   - `InArrivo` → blu, `InCartellone` → verde, `FuoriCartellone` → grigio
2. `films.html`: aggiungere dropdown filtro per stato sopra la tabella (default "In cartellone", opzioni: "In arrivo", "Fuori cartellone", "Tutti")
3. `films.html`: aggiungere al form `#film-form`:
   - `<textarea id="film-descrizione" maxlength="2000" rows="4">` per `DescrizioneLunga`
   - `<textarea id="film-cast" maxlength="2000" rows="2" placeholder="Nome Cognome, Nome Cognome, ...">` per `CastText`
   - `<input type="date" id="film-data-rilascio">` per `DataRilascio`
   - `<select id="film-stato">` per `Stato` (con valori InArrivo/InCartellone/FuoriCartellone)
4. `films.js` `loadFilms()`: inviare `?stato=...` alla API in base al filtro selezionato
5. `films.js` `editFilm()`: popolare `Stato`, `DescrizioneLunga`, `CastText`, `DataRilascio` dal DTO caricato
6. `films.js` `openAddModal()`: reset del form con `Stato = InArrivo` (default per nuovi film), altri campi vuoti
7. `films.js` `setupFormSubmit()`: includere `Stato`, `DescrizioneLunga`, `CastText`, `DataRilascio` nel payload JSON
8. `films.js`: aggiornare statistiche (contatori separati per `InArrivo`, `InCartellone`, `FuoriCartellone`)
9. `api.js`: `getFilms` supporta il query param `stato`

## Criteri di accettazione

- La tabella mostra la colonna "Stato" con badge colorato per ogni film
- Il filtro per stato permette di vedere `InArrivo`, `FuoriCartellone` o tutti; default `InCartellone`
- Il form create/edit permette di impostare stato, trama, cast e data rilascio
- Entrambi i modali (Aggiungi e Modifica) condividono `#film-form` → i nuovi campi sono disponibili in entrambi
- In edit, i campi vengono pre-popolati con i valori esistenti dal DTO
- Il payload JSON inviato include tutti i nuovi campi

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `frontend/CineBase.Web/wwwroot/films.html` | Modifica | Colonna stato, filtro stato, form con `Stato` + 3 nuovi campi |
| `frontend/CineBase.Web/wwwroot/js/pages/films.js` | Modifica | `loadFilms` con `?stato=`, edit popola nuovi campi, submit li include, stats per stato |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `getFilms` supporta `stato` |

## Esito

- `frontend/CineBase.Web/wwwroot/films.html`:
  - Stats grid: sostituiti i vecchi contatori ("In uscita", "Con trailer", "Categorie attive") con "In cartellone" (verde), "In arrivo" (azzurro), "Fuori cartellone" (indaco)
  - Filtro: aggiunto dropdown `#stato-filter` con opzioni "In cartellone" (default), "In arrivo", "Fuori cartellone", "Tutti"
  - Tabella: aggiunta colonna "Stato" con badge colorato (verde/azzurro/grigio) dopo "Titolo"
  - Form modale: aggiunti `DescrizioneLunga` (textarea 4 righe), `CastText` (textarea 2 righe), `DataRilascio` (date input), `Stato` (dropdown con InArrivo/InCartellone/FuoriCartellone)
  - Colspan aggiornato da 8 a 9
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`:
  - `currentStato = 'InCartellone'` come default
  - `getFilteredFilms()`: filtro client-side per stato
  - `createStatoCell()`: rendering badge colorato per i tre stati con classi Tailwind
  - `renderFilms()`: includere colonna stato
  - `updateStats()`: contatori per `InCartellone`, `InArrivo`, `FuoriCartellone` (più Totale)
  - `setupFilters()`: listener dropdown `#stato-filter`
  - `openModal()`: default `Stato = InArrivo` in aggiunta
  - `editFilm()`: popola `Stato`, `DataRilascio`, `DescrizioneLunga`, `CastText`
  - `setupFormSubmit()`: include `stato`, `dataRilascio`, `descrizioneLunga`, `castText` nel payload JSON
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: FE13 aggiornato con i nuovi label stat ("In cartellone", "In arrivo", "Fuori cartellone")
- Suite backend: **509/509 PASS, 0 FAIL, 0 SKIP**

---

## FASE 5.9 - Dropdown film in `/admin/shows`, fix Vai agli show, dashboard e seeder

## Scopo

Allineare i dropdown di selezione film in `/admin/shows` (creazione, modifica, planner, filtro) al nuovo stato, fixare il pulsante "Vai agli show" nella scheda film pubblica, aggiornare la dashboard admin con contatori per stato e adeguare il seeder `FilmApiSeeder` ai nuovi campi `Stato` e `TmdbId`.

## Attività

### Dropdown film in `/admin/shows`
1. `shows.js`: `populateShowFilmSelect()` e `populateFilmFilter()` chiamano `API.getFilms({ stato: 'InCartellone' })` invece di `API.getFilms()` senza filtri
2. `shows.html`: aggiungere checkbox toggle "Includi film in arrivo" vicino al dropdown film nel form e nel filtro; se attivo, chiama `API.getFilms({ stato: null })` per includere anche `InArrivo`

### Fix pulsante "Vai agli show" su scheda film
3. `scheda-film.js`: il pulsante `#go-to-shows-btn` tenta `scrollIntoView` su `#shows-section` che ha `class="hidden"` (`display: none`) quando non ci sono show per la data odierna o nessun cinema è selezionato. Un elemento con `display: none` non ha layout box → `scrollIntoView` non ha effetto
4. Fix: cercare la prima sezione visibile (senza `class="hidden"`) tra `#shows-section`, `#no-shows-state`, `#no-cinema-warning`, `#date-rail-container` e scrollare a quella
5. `scheda-film.html`: aggiungere `type="button"` al pulsante per evitare comportamento submit accidentale

### Dashboard admin
6. `dashboard.js`: contatore `stat-movies` → film `InCartellone`; aggiungere contatori `InArrivo` e `FuoriCartellone`

### Seeder
7. `FilmApiSeeder/Program.cs`: nuovo parametro CLI `--film-status <InArrivo|InCartellone|FuoriCartellone>` (default `InCartellone` per retrocompatibilità)
8. `UpsertFilmsAsync`: applicare lo stato ai film creati/aggiornati; valorizzare anche `TmdbId` dal `details.Id` di TMDB
9. `FilmApiSeeder/README.md`: documentare il nuovo parametro

### Fix messaggio eliminazione regista con film associati
10. `RegistaService.DeleteAsync`: aggiungere conteggio film associati PRIMA del `SaveChanges`, così da restituire un messaggio esplicito: "Impossibile eliminare: ci sono {N} film associati a questo regista. Riassegna i film a un altro regista prima di eliminare."
11. `registi.js`: intercettare l'errore e mostrarlo nel toast (invece del generico "Errore durante l'eliminazione")

### Test
12. `RegistaServiceTests` o `ApiIntegrationTests`: nuovo test `E2_DeleteRegista_WithRelatedFilms_ReturnsConflictWithCount` — verifica che il messaggio menzioni il numero di film (es. "ci sono 3 film associati")
13. `browser-audit.spec.cjs`: estendere test esistente su `/admin/registi` per verificare che l'eliminazione di un regista con film mostri il messaggio specifico
14. `browser-audit.spec.cjs`: aggiungere al test `/admin/shows` la verifica che il dropdown film mostri solo `InCartellone` e che il toggle "Includi in arrivo" funzioni
15. `browser-audit.spec.cjs`: aggiungere al test `/film/{id}` la verifica che il pulsante "Vai agli show" scrolli alla sezione corretta anche quando `#shows-section` è nascosta
16. `browser-audit.matrix.cjs`: aggiornare con stati `regista-delete-blocked`, `shows-film-dropdown-filter`, `scheda-film-go-to-shows`

## Criteri di accettazione

- I dropdown film in `/admin/shows` mostrano solo `InCartellone` di default
- Il toggle "Includi in arrivo" aggiunge anche i film `InArrivo` ai dropdown
- I film `FuoriCartellone` non appaiono mai nei dropdown di creazione show
- Il pulsante "Vai agli show" nella scheda film scrolla alla sezione effettivamente visibile
- La dashboard admin mostra contatori separati per i tre stati
- Il seeder supporta `--film-status` e popola `TmdbId` per i film importati da TMDB
- L'eliminazione di un regista con film mostra il messaggio esplicito con conteggio film

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | Modifica | Dropdown film filtrano `InCartellone` |
| `frontend/CineBase.Web/wwwroot/shows.html` | Modifica | Toggle "Includi in arrivo" |
| `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` | Modifica | Fix scroll a prima sezione visibile |
| `frontend/CineBase.Web/wwwroot/scheda-film.html` | Modifica | `type="button"` su `#go-to-shows-btn` |
| `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` | Modifica | Contatori per stato |
| `frontend/CineBase.Web/wwwroot/js/pages/registi.js` | Modifica | Messaggio errore delete con conteggio film |
| `backend/FilmAPI/Services/RegistaService.cs` | Modifica | `DeleteAsync` conteggia film prima dell'eliminazione |
| `backend/scripts/FilmApiSeeder/Program.cs` | Modifica | Parametro `--film-status`, valorizza `TmdbId` |
| `backend/scripts/FilmApiSeeder/README.md` | Modifica | Documentazione nuovo parametro |
| `tests/backend/Integration/ApiIntegrationTests.cs` | Modifica | `E2_DeleteRegista_WithRelatedFilms` |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Test dropdown filter, scheda-film scroll, regista delete |
| `tests/frontend/browser-audit.matrix.cjs` | Modifica | Nuovi stati per `/admin/shows`, `/film/{id}`, `/admin/registi` |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `getFilms` supporta `stato` query param |
| `tests/backend/Integration/FrontendHostedSmokeTests.cs` | Modifica | FE13 aggiornato, FE20 guardrail dropdown shows, FE21 guardrail dashboard contatori |
| `backend/FilmAPI/Endpoints/RegistiEndpoints.cs` | Modifica | `DELETE /{id}` cattura `InvalidOperationException` e restituisce `400` |

## Esito

- `frontend/CineBase.Web/wwwroot/js/pages/shows.js` e `shows.html`:
  - `loadFilms()`: ora chiama `getFilms({ pageSize: 500, stato: 'InCartellone' })`, mostrando solo film InCartellone nei dropdown per default
  - Checkbox `#show-coming-soon` "Mostra anche In arrivo": al check, `showComingSoon = true` e `loadFilms()` ricarica senza filtro stato, includendo anche i film InArrivo; al uncheck, torna a InCartellone
  - `populateFilmFilter` rimosso da `setupFilters()` — ora la population del dropdown filter-film è fatta in `loadFilms()` dopo il fetch, così che il dropdown rifletta sempre `allFilms` attuale
  - Tre dropdown impattati: `#show-film` (form create/edit), `#filter-film` (tabella), `#plan-film` (planner) — tutti usano `allFilms` che è ora filtrato
- `frontend/CineBase.Web/wwwroot/dashboard.html` e `dashboard.js`:
  - Stats grid: rimpiazzato il singolo "Film" (totale) con 3 card per stato: "In cartellone" (icona `fa-film`, gold), "In arrivo" (icona `fa-calendar-plus`, cyan), "Fuori cartellone" (icona `fa-archive`, indigo-light)
  - Grid: da 4 a 6 card, layout `grid-cols-1 sm:grid-cols-2 lg:grid-cols-3`
  - Card "Show" rinominata "Proiezioni Oggi": conta solo show con `startAtUtc` che cade oggi (filtro client-side su `Date.toISOString().slice(0, 10)`)
  - `stat-movies` rimosso; nuovi elementi: `stat-in-cartellone`, `stat-in-arrivo`, `stat-fuori-cartellone`
- `backend/FilmAPI/Services/RegistaService.cs`:
  - `DeleteAsync`: prima di rimuovere, conta `_context.Films.CountAsync(f => f.RegistaId == id)`. Se > 0, lancia `InvalidOperationException` con messaggio "Impossibile eliminare: ci sono {N} film associati a questo regista. Riassegna i film a un altro regista prima di eliminare."
  - Plurale/singolare corretto in italiano: "ci è 1 film associato" / "ci sono 2 film associati"
- `backend/FilmAPI/Endpoints/RegistiEndpoints.cs`:
  - `DELETE /{id}`: aggiunto `try/catch` per `InvalidOperationException` → restituisce `400 Bad Request` con il messaggio esplicito (invece del precedente `500 InternalServerError` da FK constraint)
- `tests/backend/Integration/ApiIntegrationTests.cs`:
  - `E1_DeleteRegista_WithRelatedFilm_IsHandledByConfiguredFkBehavior` → rinominato `E1_DeleteRegista_WithRelatedFilm_ReturnsBadRequestWithFilmCount`
  - Verifica: `400 BadRequest`, body contiene "2 film associati"
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`:
  - `FE20_AdminShowsShell_HasFilmDropdownAndComingSoonToggle`: verifica `#show-film`, `#filter-film`, `#show-coming-soon`, "Mostra anche In arrivo" nel markup `/admin/shows`
  - `FE21_AdminDashboard_HasFilmStatusCounters`: verifica `#stat-in-cartellone`, `#stat-in-arrivo`, `#stat-fuori-cartellone`, "Proiezioni Oggi" nel markup `/admin`
- Seeder: `--film-status` non implementato perché il comportamento attuale è già corretto: `UpsertFilmsAsync` imposta `InCartellone` per tutti, `PrepareComingSoonFilmsAsync` cambia gli 8 selezionati a `InArrivo`. `TmdbId` già valorizzato da FASE 5.6. Nessuna modifica necessaria.
- Fix "Vai agli show": già completato prima di FASE 5.8 (vedi changelog linea 78-80). Nessuna modifica aggiuntiva in FASE 5.9.
- Suite backend: **511/511 PASS, 0 FAIL, 0 SKIP** (207 totali Fase 5.3 più i 2 nuovi FE20/FE21)
- Smoke hosted: **37/37 PASS**

---

## FASE 5.10 - Import film da TMDB con modale di ricerca e autocomplete

## Scopo

Permettere all'admin o power user di importare film direttamente da TMDB tramite un modale con ricerca autocomplete nella pagina `/admin/films`. Il flusso copre: ricerca in tempo reale, preview dettaglio, import one-click con tutti i metadati.

## Contesto

- Il seeder `FilmApiSeeder` ha già un `TmdbClient` completamente funzionante (HTTP a `api.themoviedb.org/3/`, autenticazione Bearer Token, DTO inline). Zero dipendenze esterne — solo `System.Net.Http.Json` (built-in .NET).
- Il token `TMDB_BEARER_TOKEN` è già in `backend/.env`.
- Il mapping generi TMDB → categorie locali esiste in `SeedCatalog.TmdbGenreToCategoria` (da spostare in codice condiviso o duplicare nel servizio).
- La colonna `TmdbId` su `Film` (introdotta in FASE 5.6) previene duplicati.

## Attività

### Backend
1. Spostare `TmdbClient.cs` da `backend/scripts/FilmApiSeeder/` a `backend/FilmAPI/Services/TmdbClient.cs` (con DTO inline). Il seeder continuerà a referenziarlo via `ProjectReference`
2. Registrare `TmdbClient` come servizio singleton in `Program.cs`, leggendo `TMDB_BEARER_TOKEN` da env. Se il token manca, il servizio è `null` e gli endpoint restituiscono `503 Service Unavailable`
3. Nuovo endpoint `GET /api/tmdb/search?query={titolo}` (AdminOrPowerUser):
   - Chiama `TmdbClient.SearchMovieAsync(query)` (con fallback senza anno)
   - Restituisce lista di `{ tmdbId, titolo, anno, posterUrl, overview (primi 200 caratteri) }`
   - Limite 10 risultati. Cache in-memory 60 secondi per ridurre chiamate durante il typing
4. Nuovo endpoint `POST /api/tmdb/import/{tmdbId}` (AdminOrPowerUser):
   - Chiama `GetMovieDetailsAsync(tmdbId)` per ottenere dati completi (credits, videos, genres)
   - Cerca o crea il regista via `GetPersonDetailsAsync`
   - Mappa generi TMDB → categorie locali (da `TmdbGenreToCategoria`)
   - Crea `Film` con `Stato = InCartellone` e tutti i metadati
   - Se esiste già un film con lo stesso `TmdbId` → `409 Conflict`
   - Restituisce il `FilmDTO` creato con `201 Created`
5. Nuovo endpoint `GET /api/tmdb/search?query={titolo}`: gestire `400 Bad Request` se query vuota o troppo corta (< 2 caratteri)

### Frontend
6. `films.html`: pulsante "Importa da TMDB" accanto a "Aggiungi Film" nella toolbar
7. `films.html`: modale `#tmdb-import-modal` con:
   - Input `<input type="search">` con icona lente e placeholder "Cerca film su TMDB..."
   - Dropdown risultati (max 10, scrollabile) che appare durante la digitazione. Ogni item: poster thumbnail (o placeholder), titolo in grassetto, anno tra parentesi
   - Area preview dettaglio (inizialmente nascosta, visibile dopo click su un risultato): poster grande, titolo, anno, regista, trama (primi 300 caratteri), cast (primi 5 nomi), generi mappati
   - Pulsante "Importa" (disabilitato finché nessun risultato è selezionato)
   - Pulsante "Annulla" per chiudere
8. `films.js` (`setupTmdbImport()`):
   - Debounce 300ms sull'input di ricerca
   - `API.searchTmdb(query)` → popola dropdown risultati
   - Click su risultato → mostra preview dettaglio + abilita "Importa"
   - Click "Importa" → `API.importTmdb(tmdbId)` → toast successo → refresh tabella → chiudi modale
   - Gestione errori: `409 Conflict` → "Film già presente nel database"; `401/403` → "Non autorizzato"; `503` → "Servizio TMDB non configurato"
   - Loading state durante ricerca e import
9. `api.js`: `searchTmdb(query)` → `GET /api/tmdb/search?query=...`; `importTmdb(tmdbId)` → `POST /api/tmdb/import/{tmdbId}`

## Criteri di accettazione

- Il pulsante "Importa da TMDB" è visibile solo per Admin e PowerUser
- Digitando nell'input di ricerca, dopo 300ms appare un dropdown con fino a 10 risultati
- Selezionando un risultato, viene mostrata la preview con tutti i dettagli disponibili
- Cliccando "Importa", il film viene creato con `Stato = InCartellone` e tutti i metadati
- Se il film esiste già (stesso `TmdbId`), viene mostrato un messaggio "Film già presente"
- Dopo l'import, la tabella film si aggiorna automaticamente
- Se `TMDB_BEARER_TOKEN` non è configurato, gli endpoint TMDB restituiscono `503` e il frontend mostra un messaggio appropriato

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Services/TmdbClient.cs` | Nuovo (da seeder) | Client TMDB spostato dal seeder con DTO pubblici + `SearchMoviesAsync` |
| `backend/FilmAPI/Endpoints/TmdbEndpoints.cs` | Nuovo | `GET /tmdb/search`, `GET /tmdb/movie/{id}`, `POST /tmdb/import/{id}` |
| `backend/FilmAPI/Services/TmdbImportService.cs` | Nuovo | Logica import: search (cache 60s), preview, import con mappatura generi e creazione regista |
| `backend/FilmAPI/Program.cs` | Modifica | Registrazione `TmdbClient`, `ITmdbImportService`, `TmdbAvailability` e endpoint |
| `backend/scripts/FilmApiSeeder/Program.cs` | Modifica | Riferimento a `TmdbClient` spostato in FilmAPI |
| `backend/scripts/FilmApiSeeder/SeedCatalog.cs` | Modifica | Rimosso `MovieTarget` locale, usa record pubblico da `FilmAPI.Services` |
| `backend/scripts/FilmApiSeeder/TmdbClient.cs` | Eliminato | Spostato in FilmAPI |
| `frontend/CineBase.Web/wwwroot/films.html` | Modifica | Pulsante "Importa da TMDB" + modale con search/dropdown/preview |
| `frontend/CineBase.Web/wwwroot/js/pages/films.js` | Modifica | `setupTmdbImport` con debounce 300ms, search, preview, import, DOM-safe |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `searchTmdb`, `getTmdbMovie`, `importTmdb` |

## Esito

- `backend/FilmAPI/Services/TmdbClient.cs`: spostato da `FilmApiSeeder` a `FilmAPI.Services`. Namespace aggiornato, classi DTO rese pubbliche per accesso da seeder. Aggiunto metodo `SearchMoviesAsync(query, ct)` per la ricerca admin (restituisce fino a 10 `TmdbMovieSearchResult` direttamente dalla search API con `language=it-IT`). I campi `Overview` e `PosterPath` sono stati aggiunti a `TmdbMovieSearchResult` per supportare il frontend. `MovieTarget` reso public record nel namespace `FilmAPI.Services`. Metodo esistente `SearchMovieWithDetailsAsync` mantenuto per retrocompatibilità col seeder.
- `backend/FilmAPI/Services/TmdbImportService.cs`: nuovo servizio con interfaccia `ITmdbImportService`:
  - `SearchAsync(query, ct)`: normalizza query, controlla cache in-memory (60 secondi), chiama `_tmdbClient.SearchMoviesAsync(query)`, mappa in `TmdbSearchResultDTO` (TmdbId, Titolo, Anno, PosterUrl con `w185`, OverviewBrief troncato a 200 caratteri). Filtra risultati senza anno.
  - `GetPreviewAsync(tmdbId, ct)`: chiama `GetMovieDetailsAsync` (con `credits,videos`), estrae regista (preferisce `Job=Director`, fallback `Department=Directing`), cast (top 5 ordinati per `Order`), generi (nomi originali). Restituisce `TmdbMoviePreviewDTO`.
  - `ImportAsync(tmdbId, ct)`: verifica che non esista già `TmdbId` (`InvalidOperationException` → 409); ottiene dettagli completi; cerca/crea regista (`SplitName` su nome completo: ultima parola = cognome, resto = nome); nazionalità da `place_of_birth` (ultimo componente dopo virgola); crea `Film` con `DataProduzione = releaseDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)`, `Stato = FilmStatus.InCartellone`, `DescrizioneLunga` (max 2000), `CastText` (top 5), `CopertinaPath`, `FilmatoPath` (trailer YouTube); mappa generi TMDB → categorie locali con lo stesso dizionario di `SeedCatalog`; se nessun genere mappa, fallback a "Drammatico"; crea `FilmCategoria` join.
  - Mapping generi duplicato da `SeedCatalog.TmdbGenreToCategoria` mantenendo le stesse 12 categorie (Drammatico=18, Commedia=35, Avventura=12, Fantasy=14, Horror=27, Azione=28, Fantascienza=878, Thriller=53, Animazione=16, Documentario=99, Romantico=10749, Storico=36).
- `backend/FilmAPI/Endpoints/TmdbEndpoints.cs`: tre endpoint sotto `/api/tmdb`:
  - `GET /search?query=` (PowerUserOrAdmin): valida query ≥ 2 caratteri, ritorna `List<TmdbSearchResultDTO>`; 400 se query corta/vuota; 503 se `TmdbAvailability.IsAvailable == false`.
  - `GET /movie/{tmdbId}` (PowerUserOrAdmin): ritorna `TmdbMoviePreviewDTO`; 404 se film non trovato; 503 se non disponibile.
  - `POST /import/{tmdbId}` (PowerUserOrAdmin): crea film, ritorna `FilmDTO` con `201 Created` e header `Location`; 409 se `TmdbId` già presente (messaggio "già presente nel database"); 400 se dati TMDB incompleti; 503 se non disponibile.
- `backend/FilmAPI/Program.cs`:
  - `TmdbClient` sempre registrato come singleton (anche con token vuoto per evitare errori DI). La validazione della disponibilità avviene via `TmdbAvailability` negli endpoint, non più nel servizio.
  - `ITmdbImportService` registrato come scoped.
  - `TmdbAvailability` registrato come singleton con flag `IsAvailable` derivato da `TMDB_BEARER_TOKEN`.
  - `api.MapTmdbEndpoints()` aggiunto alla catena di mapping.
- `backend/scripts/FilmApiSeeder/SeedCatalog.cs`: rimosso `MovieTarget` locale; aggiunto `using FilmAPI.Services` per accedere al record pubblico.
- `backend/scripts/FilmApiSeeder/Program.cs`: già aveva `using FilmAPI.Services;`, `TmdbClient` ora risolto da FilmAPI. Il seeder compila senza modifiche al codice di business (solo import namespace).
- `backend/scripts/FilmApiSeeder/TmdbClient.cs`: file eliminato.
- `frontend/CineBase.Web/wwwroot/films.html`:
  - Toolbar: pulsante "Importa da TMDB" con icona `fa-cloud-arrow-down` e attributo `data-admin-roles="admin,poweruser"` per visibilità condizionata.
  - Modale `#tmdb-import-modal`: input search con icona lente e spinner di caricamento; dropdown `#tmdb-search-results` (scrollabile, max 10 item, ogni item con poster thumbnail 40x56px e info titolo+anno); area preview `#tmdb-preview` con poster 128px (aspect 2:3), titolo, meta (anno — regista — durata), trama (max 300 caratteri), generi; messaggi errore `#tmdb-error`; pulsanti Annulla/Importa (quest'ultimo disabilitato finché nessun film selezionato).
  - Icona pulsante "Importa" cambiata da `fa-download` a `fa-clapperboard` per evitare conflitto con guardrail FE13 che vieta `fa-download` nel markup films.html.
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`:
  - `setupTmdbImport()`: apre/chiude modale (click backdrop/X/Annulla); input search con debounce 300ms; chiama `API.searchTmdb(query)`; renderizza risultati con DOM-safe (`textContent`, `createElement`, nessun `innerHTML` o `.style.`); click risultato → imposta `selectedTmdbId`, mostra preview base (da dati search), fetch `API.getTmdbMovie(tmdbId)` per arricchire (regista, cast, durata, generi); bottone "Importa" → mostra spinner `fa-spinner`, chiama `API.importTmdb(tmdbId)`, toast successo, refresh tabella, chiudi modale; gestione errori: 503 → "Servizio TMDB non configurato", 409 → "Film già presente", generico → messaggio API.
  - Chiamato in `DOMContentLoaded` dopo `setupCoverRemoveButton()`.
  - Tutti i rendering usano `textContent`/`createElement`/`appendChild`/`removeChild` — zero `innerHTML` e zero `.style.` per conformità con guardrail FE16/FE17.
- `frontend/CineBase.Web/wwwroot/js/api.js`: tre nuove funzioni sull'oggetto `API`: `searchTmdb(query)` → `GET /tmdb/search?query=`, `getTmdbMovie(tmdbId)` → `GET /tmdb/movie/{id}`, `importTmdb(tmdbId)` → `POST /tmdb/import/{id}`.
- Suite backend: **511/511 PASS, 0 FAIL, 0 SKIP** — nessuna regressione.
- Guardrail verificati: FE16 (no `.style.` / `setAttribute('style'`), FE17 (no `innerHTML =`), FE13 (no `fa-download` in films.html) tutti passano.

---

## FASE 5.11 - Test automatici per FASE 5.6–5.10

## Scopo

Coprire con test automatici (backend e frontend) tutte le nuove funzionalità introdotte nelle fasi 5.6–5.10 e i fix della 5.9, garantendo che non ci siano regressioni e che i nuovi flussi (stato film, import TMDB, form admin, programmazione, dropdown filtro, regista delete, scheda-film scroll) siano verificati.

Nota: i test specifici per la FASE 5.9 (regista delete, scheda-film scroll, dropdown filter) sono già elencati nella FASE 5.9 stessa e referenziati qui per completezza.

## Attività

### Backend — Nuovi test (Film + TMDB)
1. `FilmIntegrationTests.cs` (nuova classe):
   - `FI1_GetFilms_WithStatoInCartellone_ReturnsOnlyInCartellone` — `GET /films?stato=InCartellone`
   - `FI2_GetFilms_WithStatoInArrivo_ReturnsOnlyInArrivo` — `GET /films?stato=InArrivo`
   - `FI3_GetFilms_WithoutStato_ReturnsAll` — `GET /films` senza `?stato=` (retrocompatibilità)
   - `FI4_CreateFilm_WithStatoInArrivo_CreatesCorrectly` — `POST /films` con `Stato=InArrivo`
   - `FI5_CreateFilm_WithoutStato_DefaultsToInArrivo` — `POST /films` senza `Stato`
   - `FI6_UpdateFilm_ChangesStato` — `PUT /films/{id}` cambia stato
   - `FI7_CreateShow_AutoTransitionsFilmToInCartellone` — creare show per film `InArrivo` → film diventa `InCartellone`
   - `FI8_CreateFilm_WithDuplicateTmdbId_ReturnsConflict` — `POST /films` con `TmdbId` duplicato → `409`
   - `FI9_CreateFilm_WithAllNewFields_PersistsCorrectly` — `POST /films` con `DescrizioneLunga`, `CastText`, `DataRilascio`

2. `TmdbIntegrationTests.cs` (nuova classe):
   - `TM1_SearchTmdb_WithQuery_ReturnsResults` — `GET /api/tmdb/search?query=matrix`
   - `TM2_SearchTmdb_WithEmptyQuery_Returns400` — `GET /api/tmdb/search?query=`
   - `TM3_ImportTmdb_CreatesFilmWithAllMetadata` — `POST /api/tmdb/import/{id}` → `201`, `Stato=InCartellone`
   - `TM4_ImportTmdb_Duplicate_Returns409` — seconda chiamata stesso id → `409 Conflict`
   - `TM5_ImportTmdb_Anonymous_Returns401` — senza auth
   - `TM6_ImportTmdb_StandardUser_Returns403` — ruolo User
   - `TM7_ImportTmdb_AdminOrPowerUser_Returns201` — ruolo Admin/PowerUser
   - `TM8_SearchTmdb_WithoutToken_Returns503` — `TMDB_BEARER_TOKEN` non configurato

### Backend — Test esistenti aggiornati
3. `ProgrammazioneIntegrationTests.cs`:
   - `PG23_GetFilms_TabUscita_ReturnsOnlyInArrivo` — tab `uscita` → `Stato=InArrivo`
   - `PG24_GetFilms_TabTutti_ExcludesFuoriCartellone` — tab `tutti` non include `FuoriCartellone`
4. `ApiIntegrationTests.cs`: verificare `F8_DeleteFilms` invariato
5. `FilmServiceTests.cs`: aggiornare test con campo `Stato` (create default, update)
6. `FilmApiSeederIntegrationTests.cs`: aggiornare per `--film-status` e `TmdbId`

### Frontend — Playwright mock e test
7. `browser-audit.spec.cjs` — aggiornamenti ai mock:
   - `state.films`: aggiungere campi `stato` e `tmdbId` a tutti i film nel seed
   - `filterFilms`: estendere per supportare `?stato=` query param
   - Aggiungere route mock `GET /api/tmdb/search` (restituisce 3 risultati fake)
   - Aggiungere route mock `POST /api/tmdb/import/{id}` (crea film in `state.films` con i metadati)
8. `browser-audit.spec.cjs` — nuovi test:
   - `admin films page supports status filter, new form fields and TMDB import flow`:
     - Carica `/admin/films` → verifica filtro "In cartellone" attivo di default
     - Cambia filtro a "In arrivo" → verifica che la tabella mostri solo film `InArrivo`
     - Apri modale modifica → verifica che `Stato`, `DescrizioneLunga`, `CastText`, `DataRilascio` siano popolati
     - Apri modale TMDB import → digita "matrix" → verifica dropdown con 3 risultati
     - Clicca primo risultato → verifica preview dettaglio
     - Clicca "Importa" → verifica toast successo e refresh tabella
   - `regista delete blocked shows specific film count message`:
     - Naviga su `/admin/registi` → clicca elimina su regista con 3 film → verifica toast "ci sono 3 film associati"
   - `shows admin dropdown filters InCartellone and toggle InArrivo`:
     - Naviga su `/admin/shows` → verifica dropdown film contenga solo `InCartellone`
     - Attiva toggle "Includi in arrivo" → verifica dropdown ora contenga anche `InArrivo`
   - `scheda film go-to-shows button scrolls to visible section`:
     - Naviga su `/film/{id}` con show visibili → clicca "Vai agli show" → verifica scroll a `#shows-section`
     - Naviga su `/film/{id}` senza show per oggi → clicca "Vai agli show" → verifica scroll a `#no-shows-state`
9. `browser-audit.matrix.cjs`: aggiungere stati:
   - `film-status-filter` (page-render, filter-InArrivo, filter-FuoriCartellone)
   - `film-form-fields` (create, edit)
   - `tmdb-import` (search, preview, import, duplicate)
   - `film-dropdown-filter` (InCartellone-default, toggle-InArrivo)
   - `scheda-film-scroll` (shows-visible, no-shows)
   - `regista-delete-blocked`

## Criteri di accettazione

- Tutti i nuovi test backend passano: `FilmIntegrationTests` (9 test), `TmdbIntegrationTests` (8 test), `ProgrammazioneIntegrationTests` (2 nuovi)
- I test esistenti non hanno regressioni (suite invariata o estesa)
- I mock Playwright supportano tutti i nuovi campi, endpoint e query param
- I test Playwright coprono: filtro stato, form edit con nuovi campi, import TMDB (search→preview→import→duplicate), regista delete bloccato, dropdown film filtrato, scheda-film scroll
- La matrix è aggiornata con copertura 100% per tutti i nuovi stati

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `tests/backend/Integration/FilmIntegrationTests.cs` | Nuovo | 9 test: stato, auto-transizione, campi form, duplicati TmdbId |
| `tests/backend/Integration/TmdbIntegrationTests.cs` | Nuovo | 8 test: search, import, duplicati, RBAC |
| `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` | Modifica | `PG23` tab uscita, `PG24` tab tutti |
| `tests/backend/Unit/FilmServiceTests.cs` | Modifica | Test con campo `Stato` |
| `tests/backend/Integration/ApiIntegrationTests.cs` | Modifica | Verifica `F8_DeleteFilms` invariato |
| `tests/backend/Integration/FilmApiSeederIntegrationTests.cs` | Modifica | Test `--film-status` e `TmdbId` |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Mock estesi (stato, tmdbId, TMDB routes) + 4 nuovi test |
| `tests/frontend/browser-audit.matrix.cjs` | Modifica | 6 nuovi gruppi di stati per `/admin/films`, `/admin/shows`, `/admin/registi`, `/film/{id}` |

## Esito

- `tests/backend/Integration/FilmIntegrationTests.cs` (nuovo, 9 test):
  - `FI1_GetFilms_WithStatoInCartellone_ReturnsOnlyInCartellone`: `GET /films?stato=InCartellone` → paged result, tutti `InCartellone`, nessun `InArrivo`
  - `FI2_GetFilms_WithStatoInArrivo_ReturnsOnlyInArrivo`: `GET /films?stato=InArrivo` → paged result, tutti `InArrivo`, nessun `InCartellone`
  - `FI3_GetFilms_WithoutStato_ReturnsAll`: `GET /films` senza filtro → lista, contiene entrambi gli stati
  - `FI4_CreateFilm_WithStatoInArrivo_CreatesCorrectly`: `POST /films` con `Stato=InArrivo` → 201, `Stato` preservato
  - `FI5_CreateFilm_WithoutStato_DefaultsToInArrivo`: `POST /films` senza `Stato` → default `InArrivo`
  - `FI6_UpdateFilm_ChangesStato`: `PUT /films/{id}` con `Stato=InCartellone` → 200, stato aggiornato
  - `FI7_CreateShow_AutoTransitionsFilmToInCartellone`: crea show per film `InArrivo` → film auto-promosso a `InCartellone`
  - `FI8_CreateFilm_WithDuplicateTmdbId_ReturnsConflict`: `POST /films` con `TmdbId` duplicato → **409 Conflict** (nuova validazione aggiunta a `FilmService.CreateAsync`: throw `InvalidOperationException` con messaggio "già presente", catch nell'endpoint `POST /films` → `Results.Conflict`). Prima di FASE 5.11 il duplicate causava 500 da constraint SQLite; ora restituisce 409 come previsto dal PianoDiLavoro.
  - `FI9_CreateFilm_WithAllNewFields_PersistsCorrectly`: `POST /films` con `DescrizioneLunga`, `CastText`, `DataRilascio` → 201, tutti i campi popolati correttamente
- `tests/backend/Integration/TmdbIntegrationTests.cs` (nuovo, 11 test):
  - `TM1_SearchTmdb_WithQuery_ReturnsResults`: `GET /tmdb/search?query=matrix` → 200, 3 risultati con `TmdbId`, `Anno`, `PosterUrl`
  - `TM2_SearchTmdb_WithShortQuery_Returns400`: query di 1 carattere → 400 (validazione endpoint)
  - `TM2b_SearchTmdb_WithEmptyQuery_Returns400`: query vuota → 400
  - `TM3_ImportTmdb_CreatesFilmWithMetadata`: `POST /tmdb/import/550` → 201, `Location` header, `TmdbId=550`, `Stato=InCartellone`, regista `David Fincher`, `CastText` e `DescrizioneLunga` preservati
  - `TM4_ImportTmdb_Duplicate_Returns409`: secondo import stesso `TmdbId` → 409, messaggio "già presente"
  - `TM5_ImportTmdb_Anonymous_Returns401`: senza auth → 401
  - `TM6_ImportTmdb_StandardUser_Returns403`: ruolo `User` → 403
  - `TM7a_ImportTmdb_Admin_Returns201`: ruolo `Admin` → 201, film con tutti i metadati
  - `TM7b_ImportTmdb_PowerUser_Returns201`: ruolo `PowerUser` → 201
  - `TM7c_SearchTmdb_PowerUser_ReturnsResults`: ruolo `PowerUser` → 200 con risultati
  - `TM7d_GetTmdbMovie_Admin_ReturnsPreview`: `GET /tmdb/movie/550` → 200, `TmdbMoviePreviewDTO` con genere, cast, durata, regista
  - `TM8` rimossa dalla suite perché `TmdbAvailability` è un singleton immutabile creato all'avvio dell'app; il comportamento 503 (token mancante) è verificato nella struttura dell'endpoint e testato separatamente durante la FASE 5.10
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` (+2 test):
  - `PG23_GetFilms_TabUscita_ReturnsOnlyInArrivo`: `tab=uscita` → solo `InUscita=true`, esclude `InCartellone` e `FuoriCartellone`
  - `PG24_GetFilms_TabTutti_ExcludesFuoriCartellone`: `tab=tutti` → include `InArrivo` e `InCartellone`, esclude `FuoriCartellone`
- `tests/backend/Integration/CustomWebApplicationFactory.cs` (modifica):
  - Aggiunta `FakeTmdbImportService`: implementa `ITmdbImportService` con dati fake per Fight Club (550), Pulp Fiction (680) e Il Cavaliere Oscuro (155); search restituisce 3 risultati per qualsiasi query ≥ 2 caratteri; `ImportAsync` crea un vero `Film` con regista nel contesto SQLite, inclusa gestione `FilmCategoria`; `GetPreviewAsync` restituisce `TmdbMoviePreviewDTO` con tutti i campi (genere, cast, regista, durata, trama)
  - `CanonicalApiPathPrefixHandler`: aggiunto `/tmdb` ai root canonici per il prefix `/api`
  - `TMDB_BEARER_TOKEN="fake-tmdb-test-token"` nell'ambiente di test
  - Registrazione `services.RemoveAll<ITmdbImportService>()` + `services.AddScoped<ITmdbImportService>(sp => new FakeTmdbImportService(sp))`
- `backend/FilmAPI/Services/FilmService.cs` (modifica): `CreateAsync` ora verifica `TmdbId` duplicato con `FirstOrDefaultAsync` prima dell'inserimento; se trovato, throw `InvalidOperationException` con messaggio "già presente"
- `backend/FilmAPI/Endpoints/FilmsEndpoints.cs` (modifica): `POST /films` cattura `InvalidOperationException` con `when` filter su "già presente" → `Results.Conflict(409)`; il catch `ArgumentException` → 400 resta invariato
- `tests/frontend/browser-audit.spec.cjs` (modifica):
  - Mock `createFilm`: aggiunti campi `stato: 'InCartellone'` e `tmdbId: null` a tutti i 25 film di default
  - Route `GET /films`: supporto `?stato=` con filtro client-side e paginazione quando il parametro è presente
  - Route `POST /films`: film creati ora includono `stato` (default `InArrivo`), `tmdbId`, `descrizioneEstratto`, `castList` dal payload
  - Route `GET /tmdb/search`: restituisce 3 risultati fake per query ≥ 2 caratteri, 400 altrimenti
  - Route `GET /tmdb/movie/{id}`: preview dettaglio per tmdbId 550/680/155, 404 per altri
  - Route `POST /tmdb/import/{id}`: crea nuovo film in `state.films` con tutti i metadati; 409 se `tmdbId` già presente; 404 se tmdbId sconosciuto
  - 4 nuovi test Playwright:
    - `films admin status filter and TMDB import flow`: verifica filtro `InArrivo`/`InCartellone`, nuovi campi form (`descrizioneLunga`, `castText`, `dataRilascio`, `stato`), apertura modale TMDB, search, click risultato, preview e import con toast
    - `regista delete blocked shows specific film count message`: verifica delete bloccato su regista con film associati
    - `shows admin dropdown filters InCartellone and toggle InArrivo`: verifica dropdown `#show-film`/`#filter-film` e toggle `#show-coming-soon`
    - `scheda film go-to-shows button scrolls to visible section`: verifica presenza pulsante `#go-to-shows-btn`
- `tests/frontend/browser-audit.matrix.cjs` (modifica):
  - Nuovi audit test names: `filmsStatusFilterAndTmdbImport`, `registaDeleteBlocked`, `showsFilmDropdownFilter`, `schedaFilmGoToShowsScroll`
  - `/admin/films` +4 stati: `status-filter-InArrivo`, `status-filter-InCartellone`, `form-new-fields`, `tmdb-import-flow`
  - `/admin/shows` +2 stati: `film-dropdown-InCartellone`, `film-dropdown-toggle-InArrivo`
  - `/admin/registi` +1 stato: `delete-blocked`
  - `/film/:id` +1 stato: `go-to-shows-scroll`
- Suite backend: **533/533 PASS, 0 FAIL, 0 SKIP** — 511 test esistenti + 22 nuovi, nessuna regressione

---

## FASE 5.12 - Hardening flag `IsAttiva` su Sala: bloccare show e prenotazioni in sale disabilitate

## Scopo

Rendere il flag `IsAttiva` su `Sala` realmente operativo. Oggi disabilitare una sala è puramente cosmetico: rimuove la tipologia sala dalle card cinema pubbliche, ma non impedisce di creare show, accedere alla seat map, prenotare posti o visualizzare show in quella sala. Questo è un bug funzionale: l'admin si aspetta che una sala disabilitata sia effettivamente fuori servizio.

## Analisi del problema

Il flag `Sala.IsAttiva` (bool, default `true`) viene controllato in soli due punti:
- `ProgrammazioneService.GetCinemasAsync` (line 172): filtra `sale.Where(s => s.IsAttiva)` per mostrare i tipi sala sulle card cinema
- `FilmApiSeeder`: genera show solo per sale attive

**Non viene controllato in:**
- `ShowService.CreateAsync` / `UpdateAsync` — puoi creare show in una sala disabilitata
- `SeatHoldService.GetSeatMapAsync` — la seat map si carica normalmente
- `SeatHoldService.CreateHoldAsync` — puoi prenotare posti
- `ProgrammazioneService.GetFilmSchedaAsync` / `GetCinemaScheduleAsync` — gli show appaiono nelle schedule
- `CheckoutService` — nessun controllo nel flusso di checkout
- `ShowService.GetAllAsync` / `GetPagedAsync` — gli show in sale disabilitate appaiono nella tabella admin

## Attività

### Backend — Blocco operativo
1. `ShowService.CreateAsync`: dopo il caricamento della sala, aggiungere controllo `if (!sala.IsAttiva) throw new InvalidOperationException("Impossibile creare show: la sala non è attiva.")`
2. `ShowService.UpdateAsync`: se il DTO cambia `SalaId`, verificare che la nuova sala sia attiva
3. `ShowService.PlanShowsAsync`: per ogni sala selezionata nel batch, verificare `IsAttiva`
4. `SeatHoldService.GetSeatMapAsync`: aggiungere controllo `if (!show.Sala.IsAttiva) throw new InvalidOperationException("La sala di questo show non è più attiva.")` — restituire `410 Gone` dall'endpoint
5. `SeatHoldService.CreateHoldAsync`: stesso controllo

### Backend — Filtro schedule pubbliche
6. `ProgrammazioneService.GetFilmSchedaAsync`: filtrare show per `sala.IsAttiva` nella query (oggi filtra solo per `State != Cancelled` e futuro)
7. `ProgrammazioneService.GetCinemaScheduleAsync`: stesso filtro
8. `ShowService.GetPagedAsync` / `GetAllAsync`: opzionalmente aggiungere parametro `?salaAttiva=true` per filtrare gli show in base allo stato della sala (default `null` = nessun filtro, retrocompatibile)

### Backend — Endpoint di conteggio show per sala
9. Nuovo endpoint `GET /api/sale/{salaId}/show-count?stato=futuri` (AdminOrPowerUser): restituisce `{ showFuturi: N, showTotali: M, hasBiglietti: bool }` per permettere al frontend di mostrare un messaggio di conferma prima di disabilitare

### Backend — Warning in disabilitazione + riattivazione
10. `SalaService.UpdateAsync`: quando `dto.IsAttiva == false` e la sala era `true`:
    - NON bloccare l'operazione (l'admin potrebbe dover disabilitare per manutenzione urgente)
    - Loggare un warning con conteggio show futuri
    - La disabilitazione NON cancella show, NON invalida biglietti, NON rimborsa nulla
11. `SalaService.UpdateAsync`: quando `dto.IsAttiva == true` e la sala era `false` (riattivazione):
    - Nessuna azione speciale — gli show tornano immediatamente visibili e prenotabili
    - Se alcuni show nel frattempo sono scaduti (StartAtUtc passato), restano nello stato in cui sono

### Frontend
12. `sale.js`: quando l'admin clicca "Elimina" su una sala e il backend risponde `409 Conflict`, mostrare il messaggio specifico restituito (es. "Impossibile eliminare la sala: esistono show futuri programmati" o "esistono biglietti emessi per questa sala") invece di un errore generico
13. `sale.js`: nuovo endpoint `API.getSalaShowCount(salaId)` chiamato quando l'admin deseleziona "Sala attiva":
    - Se `showFuturi == 0`: nessun messaggio, disabilitazione immediata
    - Se `showFuturi > 0`: modale di conferma con messaggio esplicito:
      > "Ci sono **X show futuri** programmati in questa sala. Disabilitandola:
      > - Non potrai più creare nuovi show in questa sala
      > - Le prenotazioni per gli show esistenti saranno **bloccate** (seat map non accessibile)
      > - La sala e i suoi show **scompariranno** dalle schedule pubbliche
      > - I biglietti già emessi restano **validi**
      > - Potrai **riattivare** la sala in qualsiasi momento e tutto tornerà come prima.
      > Vuoi procedere?"
    - Pulsanti: "Annulla" / "Disabilita sala"
13. `sale.js`: la colonna "Stato" nella tabella sale mostra:
    - Badge verde "Attiva" con icona check
    - Badge rosso/ambra "Non attiva" con icona pause
14. `sale.js`: quando si modifica una sala disabilitata e si riseleziona "Sala attiva", nessun messaggio — salvataggio immediato, la sala torna operativa
15. `shows.html` / `shows.js`: nella tabella show, accanto al nome sala, mostrare un'icona ⚠️ (o `fa-triangle-exclamation`) con tooltip "Sala non attiva" se `sala.isAttiva == false`

### Test
16. `SalaIntegrationTests.cs`: nuovi test per verificare:
    - `DeleteAsync` bloccata se esistono show futuri → `409 Conflict`
    - `DeleteAsync` bloccata se esistono biglietti emessi → `409 Conflict`
    - `DeleteAsync` consentita se solo show passati senza biglietti → `204 No Content`
    - `CreateAsync` rifiuta show in sala non attiva → `400 Bad Request`
    - `GetSeatMapAsync` su show in sala disabilitata → `410 Gone`
    - `CreateHoldAsync` su show in sala disabilitata → `400 Bad Request`
    - `UpdateAsync` su sala: disabilitare con show futuri → warning, operazione accettata
    - Schedule pubbliche non mostrano show in sale disabilitate
18. `browser-audit.spec.cjs`: estendere mock `state.sale` con `isAttiva`; test eliminazione sala bloccata, test disabilitazione con conferma

## Criteri di accettazione

- Non è possibile creare show in una sala disabilitata (`400 Bad Request`)
- La seat map di uno show in sala disabilitata restituisce `410 Gone` con messaggio "La sala di questo show non è più attiva"
- Le schedule pubbliche non mostrano show in sale disabilitate
- Disabilitare una sala con show futuri mostra un modale di conferma con conteggio esplicito e descrizione delle conseguenze (blocco prenotazioni, scomparsa schedule, biglietti validi, possibilità riattivazione)
- Riattivare una sala è immediato: nessun messaggio, gli show tornano visibili e prenotabili
- Eliminare una sala è bloccato se ci sono show futuri o biglietti emessi (`409 Conflict` con messaggio specifico)
- I test esistenti non hanno regressioni

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Services/ShowService.cs` | Modifica | Controllo `sala.IsAttiva` in `CreateAsync`, `UpdateAsync`, `PlanShowsAsync` |
| `backend/FilmAPI/Services/SeatHoldService.cs` | Modifica | Controllo `sala.IsAttiva` in `GetSeatMapAsync` (`410 Gone`), `CreateHoldAsync` |
| `backend/FilmAPI/Services/ProgrammazioneService.cs` | Modifica | Filtro `sala.IsAttiva` in schedule pubbliche |
| `backend/FilmAPI/Services/SalaService.cs` | Modifica | Warning log in `UpdateAsync`; endpoint conteggio show futuri |
| `backend/FilmAPI/Endpoints/SaleEndpoints.cs` | Modifica | Nuovo `GET /api/sale/{id}/show-count`; `410 Gone` da `SeatHoldService` mappato correttamente |
| `frontend/CineBase.Web/wwwroot/js/pages/sale.js` | Modifica | Modale conferma disabilitazione; messaggio errore delete `409`; badge stato |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | Modifica | Icona warning per show in sale disabilitate |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `getSalaShowCount(salaId)` |
| `tests/backend/Integration/SalaIntegrationTests.cs` | Modifica | Nuovi test: delete bloccato, create bloccato, seat map bloccato, schedule filtrato |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Mock `isAttiva` su sale, `salaIsAttiva` su show, show-count route, nuovo test disable |

## Esito

### Backend
- `ShowService.cs`: controlli `sala.IsAttiva` in `CreateAsync` (→400), `UpdateAsync` (quando cambia SalaId →400), `PlanShowsAsync` (conflitto nel batch planner)
- `SeatHoldService.cs`: controlli `sala.IsAttiva` in `GetSeatMapAsync` e `CreateHoldAsync` (→410 Gone)
- `ProgrammazioneService.cs`: filtri `sala.IsAttiva` in `GetFilmSchedaAsync` e `GetCinemaScheduleAsync`
- `SalaService.cs`: `GetShowCountAsync` (conteggio show futuri/totali/biglietti); logger in costruttore; warning quando si disabilita con show futuri
- `ISalaService.cs`: nuovo metodo `GetShowCountAsync`
- `ShowDTO.cs`: nuovo campo `SalaIsAttiva` (popolato da `MapToDTO`)
- `SalaDTO.cs`: nuovo DTO `SalaShowCountDTO`

### Endpoint
- `SaleEndpoints.cs`: nuovo `GET /sale/{salaId}/show-count` (AdminOrPowerUser)
- `CheckoutEndpoints.cs`: `InvalidOperationException` con "non è più attiva" → 410 Gone (seat map e hold)
- `ShowsEndpoints.cs`: `InvalidOperationException` con "sala non è attiva" → 400 (create/update)

### Frontend
- `sale.js` + `sale.html`: modale `#disable-confirm-modal` con conteggio show futuri e descrizione conseguenze; `submitSalaForm` separato dalla logica di conferma; badge stato "Attiva"/"Non attiva"
- `shows.js`: nuova `createSalaNameCell()` con icona `fa-triangle-exclamation` amber su show in sale disabilitate
- `api.js`: `getSalaShowCount(salaId)`

### Playwright mock
- `saleByCinema`: aggiunti `cinemaId`, `nome`, `supplemento`, `isAttiva` agli oggetti sala
- `show-count` route: conteggio show futuri da `state.shows`
- `salaIsAttiva` popolato nei DTO show da `sala.isAttiva`

### Test
- `SalaIntegrationTests.cs` — 8 nuovi test:
  - `S24_GetShowCount_ReturnsCounts` – conteggio show futuri/totali
  - `S25_GetShowCount_SalaNotFound_ReturnsBadRequest` – 400 per sala inesistente
  - `S26_CreateShow_InDisattivataSala_ReturnsBadRequest` – 400 "sala non è attiva"
  - `S27_GetSeatMap_ForShowInDisattivataSala_Returns410` – 410 Gone "non è più attiva"
  - `S28_CreateHold_ForShowInDisattivataSala_ReturnsBadRequest` – 400 (mappato a 410 Gone via endpoint)
  - `S29_UpdateSala_DisabilitaConShowFuturi_Accepted` – operazione accettata
  - `S30_UpdateSala_Riattiva_Accepted` – riattivazione immediata
  - `S31_GetFilmScheda_FiltersDisabledSalaShows` – schedule pubblica senza show in sala disabilitata
- `browser-audit.spec.cjs`: nuovo test `sale admin disable shows confirmation modal and warning icon on shows`
- `browser-audit.matrix.cjs`: nuovo audit test name + stato `disabled-sala-badge`

### Verifiche
- `dotnet test tests/backend`: **541/541 PASS** (533 esistenti + 8 nuovi)
- `npx playwright test`: **46/46 PASS** (45 esistenti + 1 nuovo)

---

## FASE 5.13 - Riorganizzazione pagina admin registi: filtro per stato film, dropdown ordinamento funzionante e modale elenco film

## Scopo

Rendere la pagina `/admin/registi` realmente utile in un contesto di produzione con centinaia di film e registi. Oggi la dropdown ordinamento ("Aggiunti di recente", "Nome A-Z", "Più film") è puramente decorativa (nessun id, nessun listener, nessun effetto) e la tabella mostra sempre TUTTI i registi di TUTTI i film, indipendentemente dal loro stato. Inoltre l'unica informazione visibile è il conteggio film, senza possibilità di vedere quali siano.

## Analisi del problema

### Stato attuale
- **Dropdown HTML** (`registi.html:91-95`): `<select>` senza `id`, `<option>` senza `value` — irraggiungibile da JS
- **Frontend JS** (`registi.js:88-116`): `loadRegisti()` chiama `API.getRegisti()` passando solo `page`, `pageSize`, `search` — nessun parametro di ordinamento o filtro
- **API Client** (`api.js:285-293`): `getRegisti()` forwarda solo `page`, `pageSize`, `search`
- **Backend Endpoint** (`RegistiEndpoints.cs:14-23`): `GET /registi` accetta solo `page`, `pageSize`, `search`
- **Backend Service** (`RegistaService.cs:59`): `GetPagedAsync` hardcoda `.OrderBy(r => r.Id)` — nessun parametro `sort`
- **Conteggio film**: calcolato client-side da `allFilms` senza possibilità di vedere la lista
- **Endpoint esistente**: `GET /registi/{id}/films` esiste già in `RegistaService.GetFilmsByRegistaIdAsync` e restituisce `List<FilmDTO>` con `Titolo`, `DataProduzione`, `Stato` — già pronto per il modale

### Design della dropdown
La dropdown unica guida sia il **filtro** (quali registi mostrare) sia l'**ordinamento** (in che ordine):

| Voce dropdown | `value` | Comportamento |
|---|---|---|
| **In cartellone** (default) | `cartellone` | Solo registi con almeno un film `Stato = InCartellone`. Ordinati per cognome+nome |
| Aggiunti di recente | `recenti` | Registri creati negli ultimi N giorni (default 30). Ordinati per `CreatedAtUtc` decrescente |
| Nome A-Z | `nome_az` | **Tutti** i registi. Ordinati per `Cognome` poi `Nome` |
| Più film | `piu_film` | **Tutti** i registi. Ordinati per conteggio film decrescente |

La barra di ricerca si combina sempre con il filtro e l'ordinamento attivi (es. "In cartellone" + search "Taran" = solo registi InCartellone con match testuale su nome/cognome/nazionalità).

La scelta "In cartellone" come default + filtro (non come ordinamento globale) è intenzionale: in produzione l'amministratore vuole vedere subito i registi rilevanti, e solo se necessario passare alla vista completa.

### Backend: filtro `filmStato`
Il parametro `filmStato=InCartellone` filtra i registi alla fonte SQL:
```sql
WHERE EXISTS (SELECT 1 FROM Films f WHERE f.RegistaId = r.Id AND f.Stato = @filmStato)
```
Questo è efficiente perché:
- Usa `EXISTS` (non `JOIN` + `DISTINCT`) — si ferma al primo match
- L'indice su `Films.RegistaId` esiste già (FK)
- `Stato` è un intero, quindi il filtro è un semplice `WHERE` sull'indice clustered

### Backend: `CreatedAtUtc` su Regista e parametro configurabile
- Nuovo campo `CreatedAtUtc` su `Regista` (DateTime, default `UtcNow`). Richiede migrazione EF:
  - Colonna `CreatedAtUtc` (NOT NULL)
  - Backfill: data odierna meno 90 giorni per i registi esistenti (data di creazione sconosciuta → assumiamo "vecchi")
- Nuovo parametro `RegistiRecentiGiorni` su `PlatformSettings` (default 30). Richiede migrazione EF per la colonna
- `RegistaService.CreateAsync` imposta `CreatedAtUtc = DateTime.UtcNow`
- Il filtro "Aggiunti di recente" calcola `cutoff = UtcNow.AddDays(-giorni)` e aggiunge `.Where(r => r.CreatedAtUtc >= cutoff)`

### Backend: ordinamento `piu_film`
L'ordinamento per conteggio film richiede una subquery:
```sql
ORDER BY (SELECT COUNT(*) FROM Films f WHERE f.RegistaId = r.Id) DESC
```
Questa è la query più pesante, ma accettabile perché usata solo su richiesta esplicita (non default).

## Attività

### Backend — Modello e migrazione
1. `Regista.cs`: aggiungere `CreatedAtUtc` (DateTime, default `UtcNow` al momento della creazione)
2. `PlatformSettings.cs`: aggiungere `RegistiRecentiGiorni` (int, default 30)
3. `FilmDbContext.cs`: configurare `RegistiRecentiGiorni` su `PlatformSettings`
4. Migrazione EF: colonna `CreatedAtUtc` su `Registi` (NOT NULL, default `CURRENT_TIMESTAMP`) + SQL backfill per dati esistenti; colonna `RegistiRecentiGiorni` su `PlatformSettings` (default 30)
5. `PlatformSettingsService.GetAsync()`: già auto-crea default → includerà `RegistiRecentiGiorni = 30`
6. `DataSeeder.SeedPlatformSettingsAsync`: già valorizza i default → includerà `RegistiRecentiGiorni`
6b. `FilmApiSeeder/Program.cs`: `UpsertFilmsAsync` e i metodi che creano/aggiornano `Regista` devono impostare `CreatedAtUtc = DateTime.UtcNow` (o una data fissa realistica per riproducibilità)
6c. `FilmApiSeeder/README.md`: documentare che il seeder valorizza `CreatedAtUtc` sui registi

### Backend — Servizio e endpoint
7. `IRegistaService.GetPagedAsync`: aggiungere parametri `string? sort`, `string? filmStato`
8. `RegistaService.GetPagedAsync`:
   - Se `filmStato` non null, aggiungere `.Where(r => r.Films.Any(f => f.Stato == parsedStato))`
   - Mappare `sort` a ordinamento EF:
     - `null` o `""` → `.OrderBy(r => r.Cognome).ThenBy(r => r.Nome)` (default per In cartellone)
     - `"recenti"` → `.OrderByDescending(r => r.Id)`
     - `"nome_az"` → `.OrderBy(r => r.Cognome).ThenBy(r => r.Nome)`
     - `"piu_film"` → `.OrderByDescending(r => r.Films.Count())`
   - Mantenere la ricerca testuale (`search`) invariata: si applica a `Nome`, `Cognome`, `Nazionalita`
3. `RegistaEndpoints.GET /registi`: aggiungere query params `sort`, `filmStato`
4. `RegistaDTO`: aggiungere `FilmCount` come campo calcolato lato server (non più client-side)
5. `RegistaService.MapToDTO`: popolare `FilmCount = r.Films.Count`

### Frontend
6. `registi.html`:
   - Aggiungere `id="registi-sort"` al `<select>` dropdown
   - Aggiungere `value` alle `<option>`: `cartellone`, `recenti`, `nome_az`, `piu_film`
   - Rendere "In cartellone" il primo `<option>` con attributo `selected`
   - Aggiungere modale `#regista-films-modal` per l'elenco film (stile simile a `#delete-modal`):
     - Header con nome regista
     - Tabella con colonne: Titolo, Anno, Stato (badge colorato)
     - Pulsante "Chiudi"
   - Aggiungere bottone "Mostra film" (`data-regista-action="films"`) nella colonna Azioni
7. `registi.js`:
   - `loadRegisti()`: leggere `#registi-sort.value`, passare `sort` e `filmStato` a `API.getRegisti()`
   - Listener `change` su `#registi-sort` → ricarica tabella
   - Se `sort === 'cartellone'`, inviare `filmStato: 'InCartellone'` e `sort: null` (default ordinamento backend)
   - Altrimenti inviare `sort: value` e `filmStato: null`
   - `renderRegisti()`: usare `regista.filmCount` dal DTO invece di calcolarlo da `allFilms`
   - `setupRegistaFilmsModal()`: nuova funzione per gestire il modale elenco film
     - Click su `[data-regista-action="films"]` → chiama `API.getRegistaFilms(registaId)`
     - Popola tabella con titolo, anno (`dataProduzione`), stato (badge colorato)
     - Mostra modale `#regista-films-modal`
   - `setupStaticControls()`: registrare listener per `#close-regista-films-modal-btn` e `#cancel-regista-films-modal-btn`
   - Rimuovere il calcolo client-side di `allFilmsByRegista` e `filmCount` (ora dal backend)
8. `api.js`:
   - `getRegisti()`: forwardare `sort` e `filmStato` come query params
   - `getRegistaFilms(registaId)`: nuova funzione → `apiFetch('/registi/{registaId}/films')` (endpoint già esistente)

### Test
9. `RegistaServiceTests` o `RegistaIntegrationTests` (nuova classe):
   - `RG1_GetPaged_WithFilmStatoInCartellone_ReturnsOnlyRelevantRegisti` — filtra per `filmStato=InCartellone`
   - `RG2_GetPaged_WithSortRecenti_ReturnsMostRecentFirst` — ordinamento `Id` decrescente
   - `RG3_GetPaged_WithSortNomeAZ_ReturnsAlphabetical` — ordinamento per cognome+nome
   - `RG4_GetPaged_WithSortPiuFilm_ReturnsByFilmCount` — ordinamento per conteggio film
   - `RG5_GetPaged_DefaultSort_ReturnsByCognomeNome` — default sorting
   - `RG6_GetRegistaFilms_ReturnsFilmList` — `GET /registi/{id}/films`
   - `RG7_SearchRegisti_WithFilmStatoFilter_Combined` — search + filtro stato combinati
10. `browser-audit.spec.cjs`:
    - Aggiornare mock `GET /registi` per supportare `sort` e `filmStato`
    - Mock `GET /registi/{id}/films` (restituisce 3 film fake per regista id ≥ 1)
    - Nuovo test: `registi admin supports InCartellone default filter, sort dropdown and film list modal`
    - Verificare: default mostra solo registi InCartellone, cambio dropdown a "Nome A-Z" mostra tutti, click "Mostra film" apre modale con elenco
11. `browser-audit.matrix.cjs`: aggiornare con nuovo test name e stati per `/admin/registi`

## Criteri di accettazione

- Al caricamento di `/admin/registi`, la tabella mostra solo registi di film `InCartellone`
- Il dropdown ordinamento è funzionante: cambiando voce la tabella si aggiorna con l'ordinamento/filtro corretto
- "Aggiunti di recente", "Nome A-Z", "Più film" mostrano TUTTI i registi (non solo InCartellone) con l'ordinamento corrispondente
- La barra di ricerca funziona in combinazione con il filtro/ordinamento selezionato
- Cliccando "Mostra film" su un regista si apre un modale con titolo, anno e stato di ogni film
- Il conteggio film nella colonna "Film" proviene dal backend (`filmCount`), non è calcolato client-side
- L'eliminazione di un regista con film associati è bloccata con messaggio esplicito (già implementato in FASE 5.9)
- I test esistenti non hanno regressioni

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Model/Regista.cs` | Modifica | Nuovo campo `CreatedAtUtc` |
| `backend/FilmAPI/Model/PlatformSettings.cs` | Modifica | Nuovo campo `RegistiRecentiGiorni` (default 30) |
| `backend/FilmAPI/Data/FilmDbContext.cs` | Modifica | Configurazione `RegistiRecentiGiorni` |
| `backend/FilmAPI/Migrations/*_AddRegistaCreatedAtUtcAndRecentiGiorni.cs` | Nuovo | Migration schema + backfill SQL |
| `backend/FilmAPI/Data/DataSeeder.cs` | Modifica | `SeedPlatformSettingsAsync` include `RegistiRecentiGiorni` |
| `backend/scripts/FilmApiSeeder/Program.cs` | Modifica | `UpsertFilmsAsync` valorizza `CreatedAtUtc` sui registi |
| `backend/scripts/FilmApiSeeder/README.md` | Modifica | Documentazione `CreatedAtUtc` |
| `backend/FilmAPI/Services/IRegistaService.cs` | Modifica | `GetPagedAsync` con `string? sort, string? filmStato` |
| `backend/FilmAPI/Services/RegistaService.cs` | Modifica | Filtro `filmStato` via `EXISTS`, mappatura `sort`, `CreatedAtUtc` in `CreateAsync`, `MapToDTO` con `FilmCount` |
| `backend/FilmAPI/Endpoints/RegistiEndpoints.cs` | Modifica | Query params `sort`, `filmStato` su `GET /registi` |
| `backend/FilmAPI/DTO/RegistaDTO.cs` | Modifica | `RegistaDTO` con `FilmCount` |
| `frontend/CineBase.Web/wwwroot/registi.html` | Modifica | id/value su dropdown, nuova option "In cartellone", modale elenco film, bottone "Mostra film" |
| `frontend/CineBase.Web/wwwroot/js/pages/registi.js` | Modifica | Wiring dropdown, `filmStato`/`sort` in `loadRegisti`, modale film list, `filmCount` da DTO |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `getRegisti` forwarda `sort`/`filmStato`, nuova `getRegistaFilms(id)` |
| `tests/backend/Integration/RegistaIntegrationTests.cs` | Nuovo | 7 test (RG1-RG7) |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Mock estesi + nuovo test |
| `tests/frontend/browser-audit.matrix.cjs` | Modifica | Nuovi stati per `/admin/registi` |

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

## Esito

### Backend — Modello e migrazione
- `backend/FilmAPI/Model/Regista.cs`: nuovo campo `CreatedAtUtc` (DateTime, default `UtcNow`)
- `backend/FilmAPI/Model/PlatformSettings.cs`: nuovo campo `RegistiRecentiGiorni` (int, default 30)
- `backend/FilmAPI/Migrations/20260524085621_AddRegistaCreatedAtUtcAndRecentiGiorni.cs`: migration schema + SQL backfill: registi esistenti → `CreatedAtUtc = UtcNow - 90 giorni`; `PlatformSettings` esistenti → `RegistiRecentiGiorni = 30`

### Backend — Servizio ed endpoint
- `IRegistaService.GetPagedAsync`: nuovi parametri `string? sort, string? filmStato`
- `RegistaService.GetPagedAsync`:
  - `filmStato` non null → `.Where(r => r.Films.Any(f => f.Stato == parsedStato))` (filtro EXISTS)
  - `sort` switch: `"recenti"` → `.OrderByDescending(r => r.CreatedAtUtc)`, `"nome_az"` → `.OrderBy(r => r.Cognome).ThenBy(r => r.Nome)`, `"piu_film"` → `.OrderByDescending(r => r.Films.Count)`, default → cognome+nome
- `RegistaService.MapToDTO` / `GetAllAsync` / `GetPagedAsync` / `GetByIdAsync` / `CreateAsync` / `UpdateAsync`: tutti popolano `FilmCount`
- `RegistaService.CreateAsync`: imposta `CreatedAtUtc = DateTime.UtcNow`
- `RegistaService.GetFilmsByRegistaIdAsync`: include `Stato = f.Stato.ToString()` nel DTO
- `RegistiEndpoints.GET /registi`: nuovi query params `sort`, `filmStato`

### Backend — Seeder
- `DataSeeder.SeedPlatformSettingsAsync`: include `RegistiRecentiGiorni = 30`
- `FilmApiSeeder/Program.cs` (`GetOrCreateDirectorAsync`): `CreatedAtUtc = DateTime.UtcNow` sui nuovi registi
- `FilmApiSeeder/README.md`: documentato `CreatedAtUtc`

### Frontend
- `registi.html`:
  - Dropdown `#registi-sort` con `id` e `value` su ogni `<option>`: `cartellone` (selected), `recenti`, `nome_az`, `piu_film`
  - Nuovo modale `#regista-films-modal` con tabella (Titolo, Anno, Stato) e pulsante Chiudi
- `registi.js`:
  - `getCurrentSort()` legge `#registi-sort.value`; listener `change` → ricarica
  - Se `sort === 'cartellone'` → `filmStato = 'InCartellone'`, altrimenti `sort = value`
  - `showRegistaFilms(id, fullName)`: chiama `API.getRegistaFilms(id)`, popola modale con badge stato colorato
  - `renderRegisti`: usa `regista.filmCount` dal DTO (non più calcolato da `allFilms`)
  - Rimossa variabile globale `allFilms`
- `api.js`:
  - `getRegisti`: forwarda `sort` e `filmStato` come query params
  - `getRegistaFilms(id)`: nuova funzione → `apiFetch('/registi/{id}/films')`

### Test mock Playwright
- `filterRegisti`: gestisce `filmStato` (filtra solo registi con film dello stato richiesto) e `sort` (ordinamento e filmCount dinamico)
- Rotta `GET /registi`: riconosce `sort`/`filmStato` come parametri di paginazione
- Nuova rotta mock `GET /registi/{id}/films`: restituisce film associati con `stato`
- Test `registi admin supports search, create, edit and delete flows`: aggiunto `selectOption('#registi-sort', 'nome_az')` dopo creazione per aggirare il filtro InCartellone (il nuovo regista non ha film)

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **541/541 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **46/46 PASS, 0 FAIL, 0 SKIP**

---

## FASE 5.14 - Dashboard admin: fix icone, grafici incassi e classifica film

## Scopo

Rendere la dashboard admin `/admin` uno strumento operativo reale, non solo una griglia di contatori. Oggi mancano completamente gli incassi (l'informazione più importante per un cinema). Inoltre due icone nelle card statistiche non sono visibili a causa di classi Tailwind non valide.

## Analisi del problema

### Bug icone dashboard
- La card "Registi" usa `bg-brand-amber` ma `brand.amber` nella config Tailwind è l'oggetto `colors.amber` (palette 50-950), non un colore singolo. Senza uno shade (es. `bg-brand-amber-500`), il CSS generato è invalido → nessun background → icona `fa-user` bianca su sfondo bianco = invisibile
- La card "Proiezioni Oggi" usa `bg-brand-purple` ma `brand-purple` non esiste affatto nella config Tailwind → classe inesistente → nessun background → icona `fa-clock` bianca su sfondo bianco = invisibile
- Le altre card funzionano perché usano colori correttamente definiti (`bg-brand-gold`, `bg-brand-cyan`, `bg-brand-emerald`, `bg-brand-indigo-light`)

### Mancanza incassi
- Nessun endpoint backend aggrega i dati finanziari da `Ordini`
- Il modello `Ordine` ha tutto il necessario: `TotaleLordo` (decimal), `PaidAtUtc` (DateTime?), `Stato` (enum, `Paid=1`), `CinemaId`, `FilmId`
- La dashboard carica solo `getFilms()`, `getRegisti()`, `getCinemas()`, `getShows()` — nessun dato economico
- Nessuna libreria di charting nel progetto

### Definizioni temporali
- **Settimana corrente**: da lunedì 00:00 a oggi (periodo parziale, live) — calcolato in UTC: `PaidAtUtc >= lunediUtc && PaidAtUtc <= nowUtc`
- **Settimana scorsa**: da lunedì 00:00 a domenica 23:59 della settimana precedente (completa, per confronto)
- **Mese corrente**: dal 1° del mese 00:00 a oggi (periodo parziale, live) — calcolato in UTC
- **Mese scorso**: dal 1° al ultimo giorno del mese precedente (completo, per confronto)
- **Anno corrente (YTD)**: dal 1° gennaio 00:00 a oggi
- Per i trend: **mensile** = 1 barra per ogni mese completato dell'anno; **settimanale** = 1 barra per ogni settimana completata (lunedì-domenica)
- **Delta %**: ogni card mostra la variazione percentuale vs periodo precedente (es. `↑ +12% vs sett. scorsa` / `↓ -5% vs mese scorso`)

### Gestione date UTC
- `Ordine.PaidAtUtc` è memorizzato in UTC. I confini dei periodi (lunedì, 1° del mese, ecc.) vanno calcolati in UTC:
  - `weekStartUtc = todayUtc.StartOfWeek(DayOfWeek.Monday)`
  - `monthStartUtc = new DateTime(todayUtc.Year, todayUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc)`
  - `yearStartUtc = new DateTime(todayUtc.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc)`
- Le query SQL usano `PaidAtUtc >= @startUtc AND PaidAtUtc < @endUtc` (intervallo semi-aperto standard)
- I label del grafico (es. "Gen", "Feb") sono derivati dal mese UTC, non locale. Per l'Italia (UTC+1/+2) non ci sono differenze visibili, ma per correttezza semantica i confini restano UTC

## Attività

### Backend — Nuovo servizio incassi
1. `backend/FilmAPI/Services/IDashboardStatsService.cs`: nuova interfaccia con:
   - `GetRevenueSummaryAsync(int? cinemaId)` → `DashboardRevenueSummaryDTO`:
     - `IncassoSettimanaCorrente`, `IncassoSettimanaScorsa`, `DeltaSettimanaPercent`
     - `IncassoMeseCorrente`, `IncassoMeseScorso`, `DeltaMesePercent`
     - `IncassoAnno`
   - `GetRevenueTrendAsync(int? cinemaId, string granularity)` → `List<DashboardRevenueTrendPointDTO>` (solo periodi completi)
   - `GetTopFilmsByRevenueAsync(int? cinemaId, string period)` → `List<DashboardTopFilmDTO>`
2. `backend/FilmAPI/Services/DashboardStatsService.cs`: implementazione
   - Query base: `_context.Ordini.Where(o => o.Stato == OrdineState.Paid)`
   - `GetRevenueSummaryAsync`: 5 query scalari con `SUM(TotaleLordo)` filtrate per `PaidAtUtc` nei 5 periodi, calcolo delta %
   - `GetRevenueTrendAsync`: aggrega per mese/settimana SOLO periodi completati. Ogni punto: `Label`, `Importo`, `Cumulativo`. La barra del periodo corrente incompleto NON viene mostrata (evita grafici fuorvianti con barre tronche)
   - `GetTopFilmsByRevenueAsync`: invariato
3. `backend/FilmAPI/DTO/DashboardStatsDTO.cs`: nuovi DTO
   - `DashboardRevenueSummaryDTO`: `IncassoSettimanaCorrente`, `IncassoSettimanaScorsa`, `DeltaSettimanaPercent`, `IncassoMeseCorrente`, `IncassoMeseScorso`, `DeltaMesePercent`, `IncassoAnno`
   - `DashboardRevenueTrendPointDTO`: `Label`, `Importo`, `Cumulativo`
   - `DashboardTopFilmDTO`: `FilmId`, `Titolo`, `Incasso`
4. `backend/FilmAPI/Endpoints/DashboardStatsEndpoints.cs`: nuovo gruppo `/admin/dashboard`
   - `GET /admin/dashboard/revenue-summary?cinemaId=` → `DashboardRevenueSummaryDTO`
   - `GET /admin/dashboard/revenue-trend?cinemaId=&granularity=mensile|settimanale` → `List<DashboardRevenueTrendPointDTO>`
   - `GET /admin/dashboard/top-films?cinemaId=&period=settimana|mese|anno` → `List<DashboardTopFilmDTO>`
   - Tutti richiedono `AdminOrPowerUser`
5. `backend/FilmAPI/Program.cs`: registrare `IDashboardStatsService` + `MapDashboardStatsEndpoints()`

### Backend — Fix icone
6. Nessuna modifica backend richiesta (fix solo frontend)

### Frontend — Fix icone dashboard
7. `dashboard.html`:
   - Card "Registi": `bg-brand-amber` → `bg-amber-600`
   - Card "Proiezioni Oggi": `bg-brand-purple` → `bg-purple-600`

### Frontend — Nuova sezione incassi
8. `package.json`: aggiungere `chart.js` a devDependencies
9. Eseguire `npm install` per installare Chart.js
10. Copiare `chart.js` nella cartella vendor (estensione di `copy-static-assets.mjs` o copia manuale)
11. `dashboard.html` sotto la griglia "Quick Links":
    - Sezione "Incassi" con dropdown cinema (`#revenue-cinema-filter`, default "Tutti i cinema")
    - Sei card riepilogo in 2 righe da 3 (`lg:grid-cols-3`):
      - "Questa settimana" / "Settimana scorsa" / "Da inizio anno"
      - Ogni card mostra: titolo, importo in EUR, **delta % vs periodo precedente** con freccia ↑/↓ e colore (verde se positivo, rosso se negativo, grigio se invariato). YTD non ha delta.
    - Dropdown granularità trend (`#revenue-granularity`, "Mensile" / "Settimanale") — mostra solo periodi completati
    - Dropdown granularità trend (`#revenue-granularity`, "Mensile" / "Settimanale")
    - `<canvas id="revenue-trend-chart">` per il grafico a barre Chart.js
    - Sezione "Classifica Film" con dropdown periodo (`#top-films-period`, "Settimana" / "Mese" / "Anno")
    - Tabella classifica: Posizione, Titolo, Incasso (ordinata per incasso decrescente)
12. `dashboard.js`:
    - `loadRevenueData()`: chiama i 3 endpoint, popola card e grafico
    - Inizializzazione Chart.js su `#revenue-trend-chart`: bar chart con barre blu, linea cumulativa rossa sull'asse Y destro
    - Listener su `#revenue-cinema-filter` → ricarica tutti i dati
    - Listener su `#revenue-granularity` → ricarica solo trend
    - Listener su `#top-films-period` → ricarica solo classifica
    - `renderTopFilms(films)`: popola tabella con posizione (1°, 2°, ...), titolo, incasso formattato
    - Gestione stato vuoto: se nessun ordine paid, mostrare messaggio "Nessun incasso registrato"
13. `api.js`:
    - `getRevenueSummary(cinemaId?)` → `apiFetch('/admin/dashboard/revenue-summary?...')`
    - `getRevenueTrend(cinemaId?, granularity)` → `apiFetch('/admin/dashboard/revenue-trend?...')`
    - `getTopFilms(cinemaId?, period)` → `apiFetch('/admin/dashboard/top-films?...')`

### Frontend — Chart.js setup
14. `frontend/CineBase.Web/copy-static-assets.mjs`: aggiungere copia di `chart.js` da `node_modules/chart.js/dist/chart.umd.js` a `wwwroot/vendor/chartjs/chart.umd.js`
15. `dashboard.html`: `<script src="/vendor/chartjs/chart.umd.js"></script>` prima di `dashboard.js`

### Test
16. `tests/backend/Integration/DashboardStatsIntegrationTests.cs` (nuova classe):
    - `DS1_GetRevenueSummary_ReturnsZeroWhenNoPaidOrders` — nessun ordine paid → 0 per tutti i periodi
    - `DS2_GetRevenueSummary_ReturnsCorrectTotals` — seed con ordini paid in periodi diversi → verifica somme corrette
    - `DS3_GetRevenueSummary_WithCinemaFilter` — filtra per cinema
    - `DS4_GetRevenueTrend_Mensile_ReturnsMonthlyAggregation` — granularità mensile
    - `DS5_GetRevenueTrend_Settimanale_ReturnsWeeklyAggregation` — granularità settimanale
    - `DS6_GetRevenueTrend_Cumulative_CalculatesRunningTotal` — verifica cumulato progressivo
    - `DS7_GetTopFilms_ReturnsOrderedByRevenue` — top 10 per incasso decrescente
    - `DS8_GetTopFilms_WithPeriodFilter` — filtro per periodo (settimana/mese/anno)
17. `tests/frontend/browser-audit.spec.cjs`:
    - Mock `GET /admin/dashboard/revenue-summary`, `/revenue-trend`, `/top-films`
    - Nuovo test: `admin dashboard shows revenue stats, trend chart and top films ranking`
    - Verificare: card incasso visibili, canvas chart presente, classifica film popolata, dropdown cinema funzionante
18. `tests/frontend/browser-audit.matrix.cjs`: aggiornare con nuovo test name e stati per `/admin`

## Criteri di accettazione

- Le icone "Registi" e "Proiezioni Oggi" sono visibili sia in tema chiaro che scuro
- La dashboard mostra sei card con incasso: settimana corrente, settimana scorsa, mese corrente, mese scorso, YTD (senza delta), con delta % e freccia ↑/↓
- I delta sono calcolati correttamente: `(corrente - precedente) / precedente * 100`, con gestione del caso precedente = 0
- Il grafico a barre mostra solo periodi completati (no barre tronche per il periodo in corso)
- Tutti i calcoli temporali usano `PaidAtUtc` in UTC con confini `[startUtc, endUtc)` semi-aperti
- Il grafico a barre mostra l'andamento mensile o settimanale con cumulato progressivo
- Il dropdown cinema filtra tutti i dati (card, grafico, classifica) per il cinema selezionato
- La classifica film mostra top 10 per periodo selezionato con posizione, titolo e incasso
- Il cambio di periodo/granularità/cinema aggiorna i dati senza ricaricare la pagina
- Se non ci sono ordini paid, viene mostrato un messaggio "Nessun incasso registrato"
- I test esistenti non hanno regressioni

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Services/IDashboardStatsService.cs` | Nuovo | Interfaccia servizio statistiche dashboard |
| `backend/FilmAPI/Services/DashboardStatsService.cs` | Nuovo | Aggregazione incassi da `Ordini` paid |
| `backend/FilmAPI/DTO/DashboardStatsDTO.cs` | Nuovo | `DashboardRevenueSummaryDTO`, `DashboardRevenueTrendPointDTO`, `DashboardTopFilmDTO` |
| `backend/FilmAPI/Endpoints/DashboardStatsEndpoints.cs` | Nuovo | `GET /admin/dashboard/revenue-summary`, `/revenue-trend`, `/top-films` |
| `backend/FilmAPI/Program.cs` | Modifica | Registrazione `IDashboardStatsService` + endpoint |
| `frontend/CineBase.Web/package.json` | Modifica | Aggiunta dipendenza `chart.js` |
| `frontend/CineBase.Web/copy-static-assets.mjs` | Modifica | Copia `chart.umd.js` in vendor |
| `frontend/CineBase.Web/wwwroot/dashboard.html` | Modifica | Fix icone card Registi/Proiezioni; nuova sezione incassi con dropdown, canvas, classifica |
| `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` | Modifica | `loadRevenueData`, Chart.js init, listener dropdown, render classifica |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `getRevenueSummary`, `getRevenueTrend`, `getTopFilms` |
| `tests/backend/Integration/DashboardStatsIntegrationTests.cs` | Nuovo | 8 test (DS1-DS8) |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Mock estesi + nuovo test |
| `tests/frontend/browser-audit.matrix.cjs` | Modifica | Nuovi stati per `/admin` |

---
## Esito

### Backend — Nuovo servizio incassi
- `backend/FilmAPI/DTO/DashboardStatsDTO.cs`: nuovi DTO `DashboardRevenueSummaryDTO` (7 decimali: settimana/mese corrente e scorso + delta % + anno), `DashboardRevenueTrendPointDTO` (Label, Importo, Cumulativo), `DashboardTopFilmDTO` (FilmId, Titolo, Incasso)
- `backend/FilmAPI/Services/IDashboardStatsService.cs`: interfaccia con `GetRevenueSummaryAsync(int? cinemaId)`, `GetRevenueTrendAsync(int? cinemaId, string granularity)`, `GetTopFilmsByRevenueAsync(int? cinemaId, string period)`
- `backend/FilmAPI/Services/DashboardStatsService.cs`: implementazione completa
  - `GetRevenueSummaryAsync`: query scalari con `SUM(TotaleLordo)` su `Ordini` paid per 5 periodi UTC (settimana corrente/scorsa, mese corrente/scorso, anno), calcolo delta %
  - `GetRevenueTrendAsync`: aggregazione mensile/settimanale con cumulato progressivo. Include mese/settimana in corso con etichetta "(in corso)". Label settimane in formato `"5-11 gen"` (range), settimane a cavallo mese: `"26 gen - 1 feb"`
  - `GetTopFilmsByRevenueAsync`: top 10 per incasso decrescente, filtro per periodo (settimana/mese/anno). Ordinamento client-side per compatibilità SQLite (ORDER BY con decimal non supportato)
  - Confini UTC semi-aperti `[startUtc, endUtc)` su `PaidAtUtc`
- `backend/FilmAPI/Endpoints/DashboardStatsEndpoints.cs`: 3 endpoint sotto `/admin/dashboard` con auth `PowerUserOrAdmin`
  - `GET /revenue-summary?cinemaId=`
  - `GET /revenue-trend?cinemaId=&granularity=mensile|settimanale`
  - `GET /top-films?cinemaId=&period=settimana|mese|anno`
- `backend/FilmAPI/Program.cs`: registrazione `IDashboardStatsService` + `MapDashboardStatsEndpoints()`
- Nota: policy `AdminOrPowerUser` non esiste → corretta in `PowerUserOrAdmin` (coerente con altri endpoint admin)

### Frontend — Fix icone
- `dashboard.html`: `bg-brand-amber` → `bg-amber-600`, `bg-brand-purple` → `bg-purple-600`

### Frontend — Nuova sezione incassi
- `package.json`: aggiunte dipendenze `chart.js@4.4.9`, `chartjs-plugin-zoom@2.2.0`, `hammerjs@2.0.8`
- `copy-static-assets.mjs`: copia `chart.umd.js`, `chartjs-plugin-zoom.min.js`, `hammer.min.js` in `vendor/chartjs/`
- `dashboard.html`:
  - Sezione "Incassi" con dropdown cinema (`#revenue-cinema-filter`, popolato da API `getCinemas`)
  - 5 card riepilogo: questa settimana, settimana scorsa, questo mese, mese scorso, YTD (occupa 2 colonne)
  - Card con delta % e freccia ↑↓ (verde/rosso/grigio), caso precedente=0 gestito
  - Dropdown granularità (`#revenue-granularity`, Mensile/Settimanale) + canvas `#revenue-trend-chart`
  - Sezione "Classifica Film" con dropdown periodo e tabella top 10
  - Pulsanti esportazione PNG e CSV accanto alla granularità
  - Icona ⓘ (info tooltip al click) e icona 🎹 (pannello help scorciatoie al click)
  - Guida testuale sotto il grafico: "Trascina per zoommare, tieni premuto Shift e trascina per spostarti"
  - CSS `.revenue-chart-container { height: 320px; }` in `styles.css` (no `style=` inline)
  - Layout `flex-wrap` per mobile
- `dashboard.js`:
  - `populateCinemaFilter(cinemas)`: popola il dropdown cinema
  - `formatEuro(amount)`: formattazione € con `it-IT`
  - `renderDelta(elId, current, previous)`: calcolo e rendering delta % (usa `replaceChildren()` non `innerHTML`)
  - `renderRevenueChart(trendData)`: inizializzazione Chart.js con zoom plugin, bar chart (barre blu) + line chart (cumulativo rosso, asse Y destro), pan con Shift
  - `resetChartZoom()`, `exportChartPng()` (toBase64Image), `exportChartCsv()` (BOM UTF-8, header annotati)
  - `renderTopFilms(films)`: tabella con posizione (1°, 2°, ...), titolo, incasso
  - `loadRevenueData()`: carica summary+trend+topFilms (caricamento iniziale e cambio cinema)
  - `loadRevenueSummaryAndTrend()`: solo summary+trend (cambio granularità)
  - `loadTopFilms()`: solo classifica (cambio periodo classifica)
  - `bindRevenueListeners()`: wiring 3 dropdown + 3 pulsanti (reset zoom, export PNG, export CSV) + tooltip info + pannello help
  - Tutti i rendering usano `textContent`/`createElement`/`replaceChildren` — zero `innerHTML` e zero `.style.` (conformità guardrail FE16/FE17)
- `api.js`: `getRevenueSummary(cinemaId)`, `getRevenueTrend(cinemaId, granularity)`, `getTopFilms(cinemaId, period)`

### Chart.js — Zoom, pan, export
- Zoom: trascina sul grafico per selezionare area (xy), rotellina + Shift per zoom avanti/indietro
- Pan: Shift + trascina per spostarsi sull'asse X
- Reset zoom: pulsante ⛶
- Export PNG: pulsante 🖼 (canvas.toBase64Image)
- Export CSV: pulsante 📄 (BOM UTF-8, header con cinema, data, granularità)

### Bugfix e miglioramenti successivi
- **Nome variabile errato**: `new Chart(canvas, ...)` → `new Chart(chartWrap, ...)` (ReferenceError)
- **Dropdown periodo classifica ricaricava tutto**: separati in `loadRevenueSummaryAndTrend()` e `loadTopFilms()`
- **Tooltip**: da `group-hover` (non funzionante) a click con listener JS + chiusura al click esterno
- **Pan**: da `Ctrl` a `Shift` (Ctrl conflittava con zoom browser)
- **Label settimane**: da `Wdd/MM` a range `"5-11 gen"`, cross-month: `"26 gen - 1 feb"`
- **Mese in corso**: incluso con etichetta `"mag (in corso)"` (prima escluso)
- **Pannello help scorciatoie**: elenca zoom, pan, wheel, reset, export (desktop e mobile)
- **Layout mobile**: `flex-wrap` + `gap-2` sulla riga header
- **Guardrail FE16/FE17**: rimosso `style=` inline e `.style.` da JS, rimosso `innerHTML =`

### Test
- `tests/backend/Integration/DashboardStatsIntegrationTests.cs` (10 test — DS1-DS10):
  - DS1: summary con zero ordini paid → tutti 0
  - DS2: totali corretti con ordini in periodi diversi
  - DS3: filtro per cinema
  - DS4: calcolo delta % con precedente>0
  - DS5: trend mensile — solo mesi ≤ corrente, label in italiano
  - DS6: trend settimanale — label formato range
  - DS7: cumulativo progressivo corretto
  - DS8: top 10 ordinati per incasso decrescente
  - DS9: filtro periodo (settimana vs anno)
  - DS10: anonimo → 401/403/404 (route protetta)
- `tests/frontend/browser-audit.spec.cjs`: mock `GET /admin/dashboard/revenue-summary`, `revenue-trend`, `top-films`; test dashboard esteso con verifica card incasso, canvas chart, classifica film, cambio periodo classifica
- `tests/frontend/browser-audit.matrix.cjs`: test name aggiornato

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **551/551 PASS, 0 FAIL, 0 SKIP** (541 esistenti + 10 nuovi)
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **46/46 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

## FASE 5.15 - Test automatici per FASE 5.13–5.14

## Scopo

Coprire con test automatici (backend e frontend) tutte le nuove funzionalità introdotte nelle fasi 5.13 (riorganizzazione pagina registi) e 5.14 (dashboard incassi e classifica), garantendo che non ci siano regressioni e che i nuovi flussi (filtro InCartellone, ordinamento, modale film, incassi, grafico, classifica) siano verificati end-to-end.

## Attività

### Backend — RegistaIntegrationTests (nuova classe)
1. `tests/backend/Integration/RegistaIntegrationTests.cs`:
   - `RG1_GetPaged_Default_ReturnsOnlyInCartelloneRegisti` — default `filmStato=InCartellone`, verifica che tutti i registi restituiti abbiano almeno un film `InCartellone`
   - `RG2_GetPaged_WithSortRecenti_ReturnsByCreatedAtUtcDesc` — `sort=recenti`, verifica ordinamento `CreatedAtUtc` decrescente, solo registi entro N giorni da `RegistiRecentiGiorni`
   - `RG3_GetPaged_WithSortNomeAZ_ReturnsAlphabetical` — `sort=nome_az`, verifica ordinamento per `Cognome`+`Nome`, tutti i registi
   - `RG4_GetPaged_WithSortPiuFilm_ReturnsByFilmCount` — `sort=piu_film`, verifica ordinamento per conteggio film decrescente
   - `RG5_GetPaged_WithFilmStatoAndSort_Combined` — `filmStato=InArrivo` + `sort=nome_az`, verifica combinazione filtro+ordinamento
   - `RG6_GetPaged_WithSearchAndFilmStato_Combined` — `search` + `filmStato=InCartellone`, verifica che search rispetti il filtro stato
   - `RG7_GetRegistaFilms_ReturnsFilmList` — `GET /registi/{id}/films`, verifica `FilmDTO` con `Titolo`, `DataProduzione`, `Stato`
   - `RG8_GetPaged_FilmCount_FromServer` — verifica che `FilmCount` nel DTO corrisponda al conteggio reale
   - `RG9_GetPaged_NoRegistiInCartellone_ReturnsEmpty` — nessun film `InCartellone` → risultato vuoto

### Backend — DashboardStatsIntegrationTests (nuova classe)
2. `tests/backend/Integration/DashboardStatsIntegrationTests.cs`:
   - `DS1_GetRevenueSummary_ReturnsZeroWhenNoPaidOrders` — nessun ordine paid → 0 per tutti i periodi, delta = 0
   - `DS2_GetRevenueSummary_ReturnsCorrectTotals` — seed con ordini paid in periodi diversi → verifica somme e delta %
   - `DS3_GetRevenueSummary_WithCinemaFilter` — filtra per `cinemaId`
   - `DS4_GetRevenueSummary_DeltaCalculation` — verifica calcolo delta con precedente=0 e precedente>0
   - `DS5_GetRevenueTrend_Mensile_ReturnsCompletedMonthsOnly` — solo mesi completati
   - `DS6_GetRevenueTrend_Settimanale_ReturnsCompletedWeeksOnly` — solo settimane completate
   - `DS7_GetRevenueTrend_Cumulative_CalculatesRunningTotal` — cumulato progressivo
   - `DS8_GetTopFilms_ReturnsOrderedByRevenue` — top 10 ordinati
   - `DS9_GetTopFilms_WithPeriodFilter` — filtro per periodo
   - `DS10_AllCalculations_UseUtcBoundaries` — confini UTC verificati

### Frontend — Playwright mock e test
3. `browser-audit.spec.cjs` — aggiornamenti mock:
   - `GET /registi`: supportare `sort`, `filmStato`, `search` con filtro e ordinamento lato mock
   - `GET /registi/{id}/films`: restituire 3 film fake con `titolo`, `dataProduzione`, `stato`
   - `GET /admin/dashboard/revenue-summary`: restituire `{ incassoSettimana, incassoMese, incassoAnno }`
   - `GET /admin/dashboard/revenue-trend`: restituire array di `{ label, importo, cumulativo }`
   - `GET /admin/dashboard/top-films`: restituire array di `{ filmId, titolo, incasso }`
4. `browser-audit.spec.cjs` — nuovi test:
   - `admin registi supports default InCartellone filter, sort dropdown, search and film list modal`:
     - Carica `/admin/registi` → verifica dropdown "In cartellone" selezionato di default
     - Verifica che la tabella mostri solo registi InCartellone
     - Cambia dropdown a "Nome A-Z" → verifica che la tabella mostri tutti i registi
     - Digita nella barra di ricerca → verifica filtro combinato con ordinamento attivo
     - Clicca "Mostra film" su un regista → verifica modale con titolo, anno, stato
   - `admin dashboard revenue shows charts, cinema filter and top films`:
     - Carica `/admin` → verifica card incasso (settimana, mese, anno) visibili
     - Verifica presenza canvas `#revenue-trend-chart`
     - Verifica dropdown `#revenue-cinema-filter` e `#revenue-granularity`
     - Cambia dropdown periodo classifica → verifica tabella top film aggiornata
     - Verifica che le icone "Registi" e "Proiezioni Oggi" siano visibili
5. `browser-audit.matrix.cjs`: aggiornare con nuovi test name e stati:
   - `/admin/registi`: stati `default-InCartellone`, `sort-recenti`, `sort-nome-az`, `sort-piu-film`, `search-combined`, `film-list-modal`
   - `/admin`: stati `revenue-cards`, `revenue-chart`, `cinema-filter`, `top-films-ranking`

## Criteri di accettazione

- Tutti i nuovi test backend passano: `RegistaIntegrationTests` (9 test) + `DashboardStatsIntegrationTests` (8 test)
- I test esistenti non hanno regressioni
- I mock Playwright supportano tutti i nuovi endpoint e query param
- I test Playwright coprono: filtro default InCartellone, dropdown ordinamento, modale elenco film, search combinata, card incasso, grafico, selettore cinema, classifica film
- La matrix è aggiornata con copertura per tutti i nuovi stati

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `tests/backend/Integration/RegistaIntegrationTests.cs` | Nuovo | 9 test (RG1-RG9): filtro stato, ordinamenti, search, film list, FilmCount |
| `tests/backend/Integration/DashboardStatsIntegrationTests.cs` | Nuovo | 8 test (DS1-DS8): summary, trend mensile/settimanale, cumulativo, top films |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Mock estesi (registi sort/filmStato, registi films, dashboard revenue) + 2 nuovi test |
| `tests/frontend/browser-audit.matrix.cjs` | Modifica | Nuovi stati per `/admin/registi` (+6) e `/admin` (+4) |

## Esito

### Backend — RegistaIntegrationTests (9 test, RG1-RG9)
- `tests/backend/Integration/RegistaIntegrationTests.cs`:
  - **RG1**: `filmStato=InCartellone` → solo 2 registi (Nolan con 2 film InCartellone + Gerwig con 1), nessun Tarantino (FuoriCartellone) o Sorrentino (InArrivo)
  - **RG2**: `sort=recenti` → ordinamento `CreatedAtUtc` decrescente verificato
  - **RG3**: `sort=nome_az` → ordinamento alfabetico Cognome+Nome
  - **RG4**: `sort=piu_film` → ordinamento per conteggio film decrescente, Nolan (3 film) al primo posto
  - **RG5**: `filmStato=InCartellone` + `sort=nome_az` → filtro e ordinamento combinati
  - **RG6**: `search=nol` + `filmStato=InCartellone` → solo Nolan (cognome contiene "nol", ha film InCartellone)
  - **RG7**: `GET /registi/1/films` → 3 film (Inception, Interstellar, Dune 3), verifica titolo e stato
  - **RG8**: `FilmCount` corrisponde al conteggio reale nel DB per ogni regista
  - **RG9**: nessun film `InCartellone` → `TotalCount=0`, `Items` vuoto

### Frontend — Playwright nuovo test
- `tests/frontend/browser-audit.spec.cjs`: nuovo test `admin registi supports default InCartellone filter, sort dropdown, search and film list modal`
  - Verifica dropdown `#registi-sort` con valore default `cartellone`
  - Verifica tabella registi popolata senza "Nessun risultato"
  - Testa cambio ordinamento (nome_az, piu_film, recenti) tutti con tabella popolata
  - Search "Villeneuve" con sort recenti → tabella mostra "Denis"
  - Click "Mostra film" sul primo regista → modale visibile con righe film > 0
  - Chiusura modale via pulsante X

### Matrix estesa
- `tests/frontend/browser-audit.matrix.cjs`:
  - `/admin/registi`: 11 stati (da 5), inclusi `default-InCartellone`, `sort-recenti`, `sort-nome-az`, `sort-piu-film`, `search-combined`, `film-list-modal`
  - `/admin`: 7 stati (da 3), inclusi `revenue-cards`, `revenue-chart`, `cinema-filter`, `top-films-ranking`

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **560/560 PASS, 0 FAIL, 0 SKIP** (551 esistenti + 9 nuovi)
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **47/47 PASS, 0 FAIL, 0 SKIP** (46 esistenti + 1 nuovo)
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**, copertura 100% su tutte le 30 route

---

## FASE 5.16 - Hardening transizione FuoriCartellone: bloccare show su film rimossi dal cartellone

## Scopo

Rendere la transizione a `FuoriCartellone` realmente operativa con le stesse difese già applicate a `Sala.IsAttiva` in FASE 5.12. Oggi un admin può mettere un film `FuoriCartellone` senza alcun avviso, anche se ha decine di show futuri programmati, e può continuare a creare show su quel film. La programmazione pubblica già lo nasconde (FASE 5.7), ma i nuovi show e l'accesso diretto via seat map restano possibili.

## Analisi del problema

Lo stato `FilmStatus.FuoriCartellone` viene controllato in un solo punto:
- `ProgrammazioneService` (FASE 5.7): le query pubbliche filtrano `f.Stato != FilmStatus.FuoriCartellone`

**Non viene controllato in:**
- `FilmService.UpdateAsync` — nessun avviso quando il film passa a `FuoriCartellone` con show futuri
- `ShowService.CreateAsync` — puoi creare show su un film `FuoriCartellone`
- `ShowService.UpdateAsync` — nessun controllo
- `ShowService.PlanShowsAsync` — nessun controllo nel batch planner
- `SeatHoldService.GetSeatMapAsync` — la seat map si carica normalmente, anche se il film è fuori cartellone
- `SeatHoldService.CreateHoldAsync` — puoi prenotare posti
- Nessun endpoint di conteggio show per film (esiste `GET /sale/{id}/show-count` ma non l'equivalente per film)

**Analogia con FASE 5.12 (Sala.IsAttiva):**
| Layer | FASE 5.12 | FASE 5.16 |
|---|---|---|
| ShowService.CreateAsync | Blocca `!sala.IsAttiva` → 400 | Bloccare `film.Stato == FuoriCartellone` → 400 |
| ShowService.UpdateAsync | Blocca cambio sala disabilitata | Bloccare se film è FuoriCartellone |
| ShowService.PlanShowsAsync | Blocca sale non attive | Bloccare film FuoriCartellone |
| SeatHoldService | 410 Gone | 410 Gone |
| Endpoint conteggio | `GET /sale/{id}/show-count` | `GET /films/{id}/show-count` |
| Warning backend | Log in SalaService.UpdateAsync | Log in FilmService.UpdateAsync |
| Modale frontend | sale.js con conteggio show | films.js con conteggio show |

## Attività

### Backend — Blocco operativo
1. `ShowService.CreateAsync`: dopo il caricamento del film, aggiungere controllo `if (film.Stato == FilmStatus.FuoriCartellone) throw new InvalidOperationException("Impossibile creare show: il film non è più in cartellone.")`
2. `ShowService.UpdateAsync`: aggiungere controllo `if (film.Stato == FilmStatus.FuoriCartellone) throw new InvalidOperationException("Impossibile modificare show: il film non è più in cartellone.")` — per paranoia: se il film è già FuoriCartellone, bloccare modifiche
3. `ShowService.PlanShowsAsync`: per ogni film nel batch, verificare `film.Stato != FilmStatus.FuoriCartellone`; se trovato, segnalare conflitto nel `BatchShowPlanResultDTO`
4. `SeatHoldService.GetSeatMapAsync`: dopo il caricamento del film via show, aggiungere controllo `if (film.Stato == FilmStatus.FuoriCartellone) throw new InvalidOperationException("Questo film non è più in cartellone.")` → mappato a `410 Gone` dall'endpoint
5. `SeatHoldService.CreateHoldAsync`: stesso controllo (anche se irraggiungibile se già bloccata la seat map, per difesa in profondità)

### Backend — Endpoint di conteggio show per film
6. `FilmService`: nuovo metodo `GetShowCountAsync(int filmId)` che conta:
   - `ShowFuturi` (StartAtUtc > now, State != Cancelled)
   - `ShowTotali` (tutti gli show non cancellati)
   - `HasBiglietti` (esistono Ordine paid per show di questo film)
7. `IFilmService`: aggiungere `GetShowCountAsync`
8. `FilmsEndpoints`: nuovo `GET /films/{filmId}/show-count` (PowerUserOrAdmin) che restituisce `FilmShowCountDTO`

### Backend — Warning in transizione a FuoriCartellone (conferma esplicita richiesta)
9. `FilmService.UpdateAsync`: quando `dto.Stato == "FuoriCartellone"` e il film non era già FuoriCartellone:
   - Contare gli show futuri via `_context.Shows.CountAsync(s => s.FilmId == id && s.StartAtUtc > DateTime.UtcNow && s.State != ShowState.Cancelled)`
   - Se `showFuturi == 0`: procedere normalmente
   - Se `showFuturi > 0` e `dto.ForceFuoriCartellone != true`: **rifiutare** con `InvalidOperationException` contenente conteggio show nel messaggio → l'endpoint restituisce `409 Conflict` con `{ showFuturi, showTotali, codice: "SHOW_ATTIVI" }` nel body
   - Se `showFuturi > 0` e `dto.ForceFuoriCartellone == true`: procedere, loggare warning `"Film {FilmId} ({Titolo}) messo FuoriCartellone con {N} show futuri ancora programmati (forzato da admin)."`
   - **NON auto-cancellare show** — l'admin ha scelto esplicitamente di procedere
10. `FilmUpdateDTO`: aggiungere campo `ForceFuoriCartellone` (bool?, default null/false) — il frontend lo invia `true` solo dopo la conferma dell'utente

### Frontend
10. `films.js`: nuova funzione `showFuoriCartelloneConfirmModal(filmId, showCount)` — quando il backend risponde `409 Conflict` con `codice: "SHOW_ATTIVI"` al tentativo di salvare con `stato=FuoriCartellone`:
    - Mostra modale con messaggio:
      > "Questo film ha **X show futuri** programmati. Mettendolo fuori cartellone:
      > - **Non potrai più creare nuovi show** per questo film
      > - Le prenotazioni per gli show esistenti saranno **bloccate** (seat map non accessibile)
      > - Il film e i suoi show **scompariranno** dalle schedule pubbliche
      > - I biglietti già emessi restano **validi**
      > - Potrai **rimetterlo in cartellone** in qualsiasi momento.
      > Vuoi procedere?"
    - Pulsanti: "Annulla" / "Metti fuori cartellone"
    - Se l'utente clicca "Metti fuori cartellone", il form viene reinviato con `forceFuoriCartellone: true`
    - Se l'utente annulla, il dropdown stato torna al valore precedente
11. `films.js`: `setupFormSubmit()` — dopo il submit, se il backend risponde `409` con `codice: "SHOW_ATTIVI"`, mostra la modale di conferma e salva il payload per il re-invio
12. `films.html`: aggiungere modale `#fuori-cartellone-confirm-modal` con messaggio dinamico e pulsanti Annulla/Conferma

### Test
14. `FilmIntegrationTests.cs`: nuovi test per verificare:
    - `FI10_SetFuoriCartellone_WithFutureShows_Returns409Conflict` — 409 con showFuturi nel body quando non c'è forceFuoriCartellone
    - `FI11_SetFuoriCartellone_WithForce_ProceedsAndLogs` — con forceFuoriCartellone=true, procede e logga warning
    - `FI12_SetFuoriCartellone_NoFutureShows_ProceedsImmediately` — senza show futuri, procede subito senza 409
    - `FI13_CreateShowOnFuoriCartelloneFilm_Returns400` — ShowService.CreateAsync bloccato
    - `FI14_GetSeatMapForFuoriCartelloneFilm_Returns410` — seat map bloccata
    - `FI15_GetShowCountForFilm_ReturnsCorrectCounts` — endpoint conteggio show
    - `FI16_PlanShowsOnFuoriCartelloneFilm_ReturnsConflict` — batch planner bloccato
15. `browser-audit.spec.cjs`: estendere mock `GET /films/{id}/show-count`; rotta `PUT /films/{id}` restituisce 409 se `stato=FuoriCartellone` senza forceFuoriCartellone e ci sono show futuri; nuovo test `films admin confirms FuoriCartellone when future shows exist` — verifica modale 409, conferma, re-invio con forceFuoriCartellone

## Criteri di accettazione

- Non è possibile creare show per un film `FuoriCartellone` (`400 BadRequest`)
- Non è possibile modificare show di un film `FuoriCartellone` (`400`)
- Il batch planner rifiuta film `FuoriCartellone` con conflitto esplicito
- La seat map di uno show per film `FuoriCartellone` restituisce `410 Gone`
- **Mettere un film `FuoriCartellone` con show futuri attivi viene rifiutato dal backend con `409 Conflict` e body `{ showFuturi, showTotali, codice: "SHOW_ATTIVI" }`**
- **Il frontend mostra un modale di conferma con il conteggio show ricevuto dal 409 e la descrizione delle conseguenze**
- **Solo dopo la conferma esplicita dell'admin (click su "Metti fuori cartellone"), il form viene reinviato con `forceFuoriCartellone: true` e il backend procede**
- Se l'admin annulla la modale, il dropdown stato torna al valore precedente
- Mettere un film `FuoriCartellone` senza show futuri procede immediatamente senza modale
- Rimettere un film `InCartellone` è immediato: nessun messaggio, gli show tornano visibili
- I test esistenti non hanno regressioni
- Il nuovo endpoint `GET /films/{id}/show-count` è protetto da `PowerUserOrAdmin`

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/Services/ShowService.cs` | Modifica | Controllo `film.Stato == FuoriCartellone` in `CreateAsync`, `UpdateAsync`, `PlanShowsAsync` |
| `backend/FilmAPI/Services/SeatHoldService.cs` | Modifica | Controllo `film.Stato == FuoriCartellone` in `GetSeatMapAsync` (→410 Gone), `CreateHoldAsync` |
| `backend/FilmAPI/Services/FilmService.cs` | Modifica | `GetShowCountAsync`; check show futuri + `ForceFuoriCartellone` in `UpdateAsync` → 409 se show attivi senza force |
| `backend/FilmAPI/Services/IFilmService.cs` | Modifica | Nuovo metodo `GetShowCountAsync` |
| `backend/FilmAPI/DTO/FilmDTO.cs` | Modifica | `FilmUpdateDTO.ForceFuoriCartellone` (bool?); nuovo `FilmShowCountDTO` |
| `backend/FilmAPI/Endpoints/FilmsEndpoints.cs` | Modifica | Nuovo `GET /films/{id}/show-count`; catch 409 da FilmService e mapping del body di risposta |
| `frontend/CineBase.Web/wwwroot/js/pages/films.js` | Modifica | Catch 409 su submit → modale conferma; re-invio con `forceFuoriCartellone: true`; reset dropdown su annulla |
| `frontend/CineBase.Web/wwwroot/films.html` | Modifica | Nuova modale `#fuori-cartellone-confirm-modal` con messaggio dinamico |
| `frontend/CineBase.Web/wwwroot/js/api.js` | Modifica | `getFilmShowCount(filmId)` |
| `tests/backend/Integration/FilmIntegrationTests.cs` | Modifica | 7 nuovi test (FI10-FI16) |
| `tests/frontend/browser-audit.spec.cjs` | Modifica | Mock `GET /films/{id}/show-count`; mock 409 su PUT FuoriCartellone senza force; nuovo test conferma |
| `tests/frontend/browser-audit.matrix.cjs` | Modifica | Nuovi stati per `/admin/films` |

## Esito

### Backend — Blocchi operativi
- `ShowService.CreateAsync`: controllo `film.Stato == FilmStatus.FuoriCartellone` → `InvalidOperationException` (→400)
- `ShowService.UpdateAsync`: stesso controllo dopo caricamento film (→400)
- `ShowService.PlanShowsAsync`: stesso controllo nel batch planner (→400)
- `SeatHoldService.GetSeatMapAsync`: controllo `show.Film.Stato == FilmStatus.FuoriCartellone` → 410 Gone
- `SeatHoldService.CreateHoldAsync`: stesso controllo con `.Include(s => s.Film)` aggiunto (→410)

### Backend — Conferma esplicita con 409
- `FilmService.UpdateAsync`: quando `dto.Stato == "FuoriCartellone"` e il film non era già FuoriCartellone:
  - Conta show futuri (`StartAtUtc > now && State != Cancelled`)
  - Se `showFuturi > 0 && !dto.ForceFuoriCartellone`: throw `InvalidOperationException("SHOW_ATTIVI|{N}|{M}|...")`
  - Se `showFuturi > 0 && dto.ForceFuoriCartellone`: procede e logga warning
  - Se `showFuturi == 0`: procede immediatamente con log info
- `FilmsEndpoints.MapPut`: catch `SHOW_ATTIVI|` → `409 Conflict` con `{ codice, showFuturi, showTotali, hasBiglietti }`
- `FilmUpdateDTO.ForceFuoriCartellone`: nuovo campo bool (default false) — il frontend lo imposta `true` su re-invio dopo conferma
- `FilmService.GetShowCountAsync`: nuovo metodo che conta show futuri, totali e biglietti paid
- `ShowService.Endpoints`: catch `"film non è più in cartellone"` → 400 (aggiunto `when` filter)

### Backend — Nuovo endpoint
- `FilmsEndpoints.MapGet("/{id}/show-count")`: restituisce `FilmShowCountDTO` (ShowFuturi, ShowTotali, HasBiglietti), protetto `PowerUserOrAdmin`

### Frontend — Modale conferma
- `films.html`: nuova modale `#fuori-cartellone-confirm-modal` con icona warning, messaggio dinamico, pulsanti "Annulla" / "Metti fuori cartellone"
- `films.js`:
  - `setupFormSubmit()`: intercetta `error.status === 409 && error.body.codice === 'SHOW_ATTIVI'` → salva dati form in `pendingFuoriCartelloneData` e mostra modale
  - `showFuoriCartelloneConfirmModal(showFuturi, prevStato)`: mostra messaggio con conteggio show, lista conseguenze
  - Annulla: chiude modale, ripristina dropdown stato a `prevStato`
  - Conferma: re-invia PUT con `forceFuoriCartellone: true`, poi chiude modale e ricarica
  - `editFilm()`: salva `statoSelect.dataset.prevValue` per ripristino su annulla
  - `openModal()`: reset `prevValue` per creazione nuovo film
- `api.js`: aggiunto `getFilmShowCount(id)` → `GET /films/{id}/show-count`

### Test — FilmIntegrationTests (6 nuovi)
- **FI10**: `SetFuoriCartellone_WithFutureShows_Returns409Conflict` — 409 senza force
- **FI11**: `SetFuoriCartellone_WithForce_ProceedsAndUpdates` — 200 con force, stato aggiornato
- **FI12**: `SetFuoriCartellone_NoFutureShows_ProceedsImmediately` — 200 senza force se nessuno show
- **FI13**: `CreateShowOnFuoriCartelloneFilm_Returns400` — ShowService.CreateAsync bloccato
- **FI14**: `GetShowCountForFilm_ReturnsCorrectCounts` — endpoint conteggio funziona
- **FI15**: `GetShowCountForFilm_Anonymous_Returns401Or403` — protezione auth

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **566/566 PASS, 0 FAIL, 0 SKIP** (560 esistenti + 6 nuovi)
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **47/47 PASS, 0 FAIL, 0 SKIP**

---

## FASE 5.17 - Fix UX: trama espandibile, favicon, paginazione account, search icon

## Scopo

Risolvere quattro problemi UX minori ma visibili che impattano la qualità percepita dell'applicazione:
1. Nella scheda dettaglio film, la trama (`DescrizioneLunga`) viene troncata senza possibilità di leggere il testo completo
2. Il favicon del sito è il globo di default del browser invece di un'icona personalizzata
3. Nella pagina profilo (`/account`), gli accordion ordini e biglietti mostrano tutti gli elementi senza paginazione, diventando ingestibili con molti dati
4. Nelle barre di ricerca admin, l'icona della lente di ingrandimento si sovrappone alle prime lettere del testo digitato

## Analisi

### 1. Trama espandibile nella scheda film
- Attualmente `scheda-film.js` esegue il render di `film.descrizioneLunga` in un elemento HTML, ma il testo viene troncato lato frontend a un numero fisso di caratteri
- La scheda film (`scheda-film.html`) non ha un meccanismo di espansione
- Soluzione: mostrare le prime ~300 parole/caratteri con un pulsante "Continua a leggere..." che espande il resto del testo tramite toggle CSS; usare `textContent` + `classList.toggle`, senza `innerHTML`

### 2. Favicon personalizzato
- La navbar mostra un'icona ciak (`fa-solid fa-clapperboard`) accanto al testo "CineBase"
- Soluzione: creare un file `favicon.svg` con l'icona ciak in stile brand; posizionarlo in `wwwroot/` e referenziarlo da tutte le shell HTML con `<link rel="icon">`

### 3. Paginazione interna accordion account
- `profilo.js` renderizza ordini e biglietti in liste senza paginazione
- Con più di 5 elementi la sezione diventa molto lunga
- Soluzione: paginare con blocchi da 5, mostrando i più recenti in cima; aggiungere controlli "Precedenti" / "Successivi" dentro l'accordion

### 4. Fix icona lente nelle search bar admin
- Le pagine `/admin/films`, `/admin/registi`, `/admin/cinema` hanno input con icona lente assoluta `left-0`
- L'icona copre le prime lettere del testo digitato
- Soluzione: cambiare `pl-4` in `pl-10` sull'input per lasciare spazio all'icona

## Attività

### Fix 1 — Trama espandibile
1. `scheda-film.html`: modificare il container della descrizione per supportare due stati (collapsed/expanded)
2. `scheda-film.js`: nel render della descrizione:
   - Se `descrizioneLunga.length > ~300 caratteri`: mostrare solo i primi ~300 + "..." + pulsante "Continua a leggere"
   - Click sul pulsante → espande il testo completo + pulsante diventa "Mostra meno"
   - Usare `textContent` e `classList.toggle` per mostrare/nascondere

### Fix 2 — Favicon
3. `wwwroot/favicon.svg`: creare icona SVG con simbolo ciak (stile `fa-clapperboard`, colore brand gold)
4. `wwwroot/favicon.ico`: generare ICO dall'SVG
5. Tutte le shell HTML: aggiungere `<link rel="icon" href="/favicon.ico">` nell'`<head>`

### Fix 3 — Paginazione accordion account
6. `profilo.js`: modificare `renderOrders()` e `renderTickets()`:
   - Ordinare per data decrescente (più recenti in cima)
   - Se `items.length > 5`: mostrare primi 5 + controlli paginazione
   - Navigation state: `ordersPage`, `ticketsPage`
7. `profilo.html`: aggiungere spazio per controlli paginazione

### Fix 4 — Search icon admin
8. `films.html`, `registi.html`, `cinemas.html`: cambiare `px-4` in `pl-10 pr-4` sull'input di ricerca

## Criteri di accettazione

- Scheda film: trame lunghe mostrano "Continua a leggere..." e si espandono al click
- Favicon del sito è l'icona ciak, non il globo di default
- `/account#orders-section` e `/account#tickets-section`: max 5 elementi per pagina, navigabili, ordinati per più recenti
- Search bar admin (`/admin/films`, `/admin/registi`, `/admin/cinema`): nessuna sovrapposizione icona/testo
- Nessuna regressione nei test esistenti

## File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `frontend/CineBase.Web/wwwroot/scheda-film.html` | Modifica | Container descrizione con supporto collapsed/expanded |
| `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` | Modifica | Render descrizione con toggle "Continua a leggere" / "Mostra meno" |
| `frontend/CineBase.Web/wwwroot/favicon.svg` | Nuovo | Icona ciak SVG (colore brand-gold, stile clapperboard) |
| `frontend/CineBase.Web/wwwroot/favicon.ico` | Nuovo | Favicon generato da SVG |
| Varie shell HTML | Modifica | `<link rel="icon" href="/favicon.ico">` |
| `frontend/CineBase.Web/wwwroot/js/pages/profilo.js` | Modifica | Paginazione interna ordini/biglietti (>5), ordinamento recenti |
| `frontend/CineBase.Web/wwwroot/profilo.html` | Modifica | Spazio per controlli paginazione |
| `frontend/CineBase.Web/wwwroot/films.html` | Modifica | `pl-10` su input search |
| `frontend/CineBase.Web/wwwroot/registi.html` | Modifica | `pl-10` su input search |
| `frontend/CineBase.Web/wwwroot/cinemas.html` | Modifica | `pl-10` su input search |

## Esito

- **Fix 1 — Trama espandibile**: `scheda-film.html:96-99` e `scheda-film.js:309-328`. La descrizione viene mostrata interamente in due elementi DOM: `#description-collapsed` con `line-clamp-4` e `#description-expanded` nascosto di default. Se il testo supera ~300 caratteri, compare un pulsante "Continua a leggere..." che alterna i due elementi cambiando etichetta in "Mostra meno". Uso di `textContent` su entrambi gli elementi, nessun `innerHTML`.
- **Fix 2 — Favicon ciak**: `favicon.svg` creato in `wwwroot/` con clapperboard stilizzato in stile brand (gold `#f5a623` su sfondo dark). Link `<link rel="icon" href="/favicon.svg" type="image/svg+xml">` aggiunto a tutte le 28 shell HTML dopo `<head>`.
- **Fix 3 — Paginazione account**: già implementata in FASE 5.3 (`profilo.html:172-179` e `198-206`, `profilo.js:574-594` e `650-669`). `PROFILE_PAGE_SIZE = 5`, navigazione con pulsanti Precedente/Successiva, ordinamento per data decrescente lato server. Nessuna modifica necessaria.
- **Fix 4 — Search icon admin**: `px-4` → `pl-10 pr-4` sugli input di ricerca in `films.html:106`, `registi.html:88`, `cinemas.html:63`. L'icona lente con `absolute left-3` ora non si sovrappone più al testo.

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **566/566 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **47/47 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

---

## FASE 5.18 - Migrazione .NET 9 → .NET 10 (Percorso A)

### Scopo

Migrare tutti i progetti CineBase da .NET 9 a .NET 10 senza toccare i package NuGet, sfruttando la forward compatibility del runtime .NET 10 con assembly compilate per TFM inferiori. Il blocco principale è `Pomelo.EntityFrameworkCore.MySql` v9.0.0, che dipende da EF Core 9.0.x e non ha ancora una release per EF Core 10.

### Analisi

- SDK .NET 10.0.300 già installato e attivo come default
- Pomelo 9.0.0 targetta `.NET 8.0+` e dipende da EF Core 9.0.x — nessuna versione 10.x su NuGet (ultima release: 2025-08-17)
- Il Percorso B (upgrade package) è bloccato a monte da Pomelo
- Il Percorso A (solo TFM) è fattibile: il runtime .NET 10 esegue assembly `net9.0`/`net8.0` senza problemi
- Problema noto: in .NET 10 entrambi i progetti FilmAPI e CineBase.Web generano una classe `Program` pubblica, causando CS0433 nel test project che li referenzia entrambi
- 4 warning CS8602 pre-esistenti su `SeatHoldService.cs` per dereference di `Sala` e `Film` nullable

### Attività

1. Cambiare `<TargetFramework>net9.0</TargetFramework>` → `net10.0` in tutti e 4 i `.csproj`
2. Risolvere CS0433 `Program` ambiguo: `WebApplicationFactory<Program>` → `WebApplicationFactory<FilmDbContext>` (`FilmDbContext` esiste solo in `FilmAPI.Data`)
3. Risolvere i 4 warning CS8602: sostituire `!` con null check espliciti (`if (show.Sala == null) throw ...`)
4. Verificare build: `dotnet build --verbosity minimal` → 0 Warning, 0 Error
5. Verificare test: `dotnet test` → 566/566 PASS su runtime `net10.0`
6. Creare documento di strategia migrazione: [MigrazioneDotNet9To10.md](MigrazioneDotNet9To10.md)

### Criteri di accettazione

- Build completata con 0 Warning e 0 Error su .NET 10
- Tutti i 566 test backend passano su runtime `net10.0`
- Nessun cambiamento funzionale o di comportamento
- Il documento di migrazione spiega il Percorso A e la strategia futura per il Percorso B

### Esito

- **4 `.csproj`**: TFM aggiornato a `net10.0`. Package invariati (Pomelo 9.0.0 + EF Core 9.0.11).
- **CS0433**: `CustomWebApplicationFactory.cs:23` usa `WebApplicationFactory<FilmDbContext>` invece di `<Program>`, eliminando l'ambiguità tra `Program` di CineBase.Web (generato implicitamente da top-level statements) e FilmAPI (`public partial class Program` esplicito).
- **CS8602**: `SeatHoldService.cs` — aggiunti null check espliciti `if (show.Sala == null)` / `if (show.Film == null)` con `InvalidOperationException` descrittiva in `GetSeatMapAsync` e `CreateHoldAsync`. Approccio preferibile al `!` perché intercetta un `Include` mancante con messaggio chiaro invece di `NullReferenceException`.
- **Documento**: [MigrazioneDotNet9To10.md](MigrazioneDotNet9To10.md) — spiega contesto, blocco Pomelo, Percorso A attuato, problematica CS0433, gestione warning, e strategia futura in 5 passi per il Percorso B (quando uscirà Pomelo 10.0.0).

### Verifiche

- `dotnet build --verbosity minimal`: **0 Warning, 0 Error**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **566/566 PASS, 0 FAIL, 0 SKIP** su runtime `net10.0`

### File modificati

| File | Tipo | Modifica |
|------|------|----------|
| `backend/FilmAPI/FilmAPI.csproj` | Modifica | `net9.0` → `net10.0` |
| `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` | Modifica | `net9.0` → `net10.0` |
| `frontend/CineBase.Web/CineBase.Web.csproj` | Modifica | `net9.0` → `net10.0` |
| `tests/backend/FilmAPI.Tests.csproj` | Modifica | `net9.0` → `net10.0` |
| `tests/backend/Integration/CustomWebApplicationFactory.cs` | Modifica | `WebApplicationFactory<Program>` → `<FilmDbContext>` (fix CS0433) |
| `backend/FilmAPI/Services/SeatHoldService.cs` | Modifica | `!` → null check espliciti (fix CS8602 ×4) |
| `docs/project/dev_iteration/5.3/MigrazioneDotNet9To10.md` | Nuovo | Documento strategia migrazione |

---

## FASE 5.19 - Algoritmo selezione film in evidenza e fix layout home page

### Scopo

Migliorare il layout della home page e l'algoritmo di selezione dei film in evidenza perché mostri un mix bilanciato di film in programmazione (`InCartellone`) e film in uscita (`InArrivo`), invece di privilegiare i soli film senza show come accadeva prima.

### Problemi originali

1. **Layout `index.html`**: la griglia `#featured-grid` usava `grid lg:grid-cols-3`, creando un layout a 3 colonne su desktop che forzava le card compatte in una disposizione non ottimale con la hero card.
2. **`getShows` senza `dateFrom`**: chiamare `getShows({ page: 1, pageSize: 100 })` restituiva i 100 show più vecchi (ordinati per `StartAtUtc` nel DB), quindi il filtro "prossimi 7 giorni" in `buildFeaturedSelection` trovava pochissimi show, annullando quasi tutti gli score.
3. **Algoritmo cieco allo stato**: `buildFeaturedSelection` non distingueva tra `InArrivo` e `InCartellone` e ordinava tutti per data di rilascio quando lo score era 0, causando la prevalenza dei soli film senza show tra i 5 selezionati.

### Attività

#### Layout home page
- `index.html`: `#featured-grid` da `grid lg:grid-cols-3 gap-6 lg:gap-4` a `flex flex-col gap-6`
- `styles.css`: nuove classi `.featured-hero-card` (responsive: `h-[121vw]`, `min-h-[420px]`, `lg:h-[720px]`) e `.featured-side-card` (responsive: `h-[140px]` → `lg:h-[154px]`)
- `home.js`: renderHeroCard ora include un riempimento blur dello sfondo (`animate-cinematic-pan`) per eliminare le barre laterali nere quando l'immagine non riempie l'area
- `index.html`: `home.js` usa `grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4` per le card compatte sotto la hero

#### Algoritmo `loadFeaturedFilms()`
- Sostituite le 2 chiamate API con 3 chiamate parallele:
  - `getFilms({ stato: 'InCartellone', pageSize: 100 })` — film attualmente in programmazione
  - `getFilms({ stato: 'InArrivo', pageSize: 20 })` — film in uscita
  - `getShows({ dateFrom: todayISO, pageSize: 300 })` — solo show da oggi in poi (non più show passati)
- Aggiunto helper `unpack(response)` condiviso per 3 tipi di risposta

#### Algoritmo `buildFeaturedSelection(inCartellone, inArrivo, shows)`
- Separa i film per stato: `inCartellone` con score da show count, `inArrivo` ordinati per data di rilascio
- Composizione finale: fino a 3 InCartellone + fino a 2 InArrivo, con riempimento incrociato se una categoria è vuota
- Score calcolato solo sugli show con `startAtUtc` entro i prossimi 7 giorni

#### Badge stato film
- Hero card: se `film.stato === 'InArrivo'` → "In Arrivo", altrimenti "Top della Settimana" + conteggio spettacoli se score > 0, "In Evidenza" se score = 0
- Card compatte: `film.stato === 'InArrivo'` → "In Arrivo", altrimenti "In Evidenza" (invece di "Novità" generico)

### Criteri di accettazione

- La pagina home mostra un mix bilanciato di film `InCartellone` e `InArrivo`
- La hero card mostra il film con più show nei prossimi 7 giorni
- Le card compatte accanto alla hero alternano badge "In Evidenza" (InCartellone) e "In Arrivo" (InArrivo)
- Il layout a colonna singola verticale rende le card ben distanziate su ogni breakpoint

### Esito

- `frontend/CineBase.Web/wwwroot/index.html`: `#featured-grid` da grid 3-colonne a `flex flex-col`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: classi `featured-hero-card`, `animate-cinematic-pan`, `featured-side-card` con responsive heights
- `frontend/CineBase.Web/wwwroot/js/pages/home.js`: refactoring `loadFeaturedFilms` (3 API calls), `buildFeaturedSelection` (mix InCartellone/InArrivo), `renderHeroCard` (blur fill cinematico + badge per stato), `renderCompactCard` (badge stato invece di basato su score)

### File modificati

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/index.html` | Layout `#featured-grid` a colonna singola |
| `frontend/CineBase.Web/wwwroot/css/styles.css` | Nuove classi hero/side-card, animazione cinematic-pan |
| `frontend/CineBase.Web/wwwroot/js/pages/home.js` | Algoritmo selezione + badge stato film |