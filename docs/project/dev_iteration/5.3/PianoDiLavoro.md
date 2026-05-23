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
| FASE 5 - Test automatici, smoke multi-topologia e checklist finale | **Completata** | 2026-05-22 | Deliverable: `FASE5_TestAutomaticiSmokeMultiTopologiaEChecklistFinale.md`; 8 nuovi test (A15 + FE19 + AL1-AL6); suite backend **493/493 PASS**; checklist produzione/preview con 19 verifiche |
| FASE 5.1 - Fix UX modale copertina film admin | **Completata** | 2026-05-23 | Anteprima e URL copertina editabile nei modali Aggiungi/Modifica Film di `/admin/films`; risolta ambiguità tra upload file e URL manuale |
| FASE 5.2 - Batch planner show multi-sala | **Completata** | 2026-05-23 | Planner modale con griglia per-sala (slot 10 min), occupancy API con tooltip film sugli slot occupati, validazione sovrapposizione completa, supporto fasce notturne, per-room pricing override, cancellazione rapida dal planner con modale conferma in stile sito; fix timezone per orari CEST; suite backend **493/493 PASS**, browser audit **37/37 PASS** |
| FASE 5.3 - Fix orari UTC su PDF, email e tutto il frontend | **Completata** | 2026-05-23 | Correzione sistematica gestione date UTC: `ShowDateTimeFormatter` ripristina UTC→Europe/Rome per PDF/email; ~30 `new Date()` in 13 file JS → `parseUtcDateTime()`; planner grid occupancy UTC corretto; `parseUtcDate` duplicato rimosso; bug latente `prepare-edge-deploy.mjs` fixato; 10 suite unit test `parseUtcDateTime` + browser audit con bare-UTC; suite backend **500/500 PASS**, browser audit **40/40 PASS** |
| FASE 5.4 - Pagina impostazioni piattaforma e parametri globali configurabili | **Completata** | 2026-05-23 | Nuova pagina `/admin/settings` con form per prezzo base default, buffer planner, sovrapprezzo VIP e sconto Access; backend `PlatformSettings` con modello, servizio, endpoint API AdminOnly, migrazione e seed; pricing seat-based reso configurabile da DB; planner show carica default dalle impostazioni; icona ingranaggio sidebar ora funzionale; fix spaziatura mobile menu tra Programmazione e Area Admin; 9 test backend (SET1-SET9) + test Playwright + matrix |
| FASE 5.5 - Fix paginazione `/admin/shows` con range date e default da oggi | **Completata** | 2026-05-23 | Sostituito filtro data singolo con range `dateFrom`/`dateTo` (backend `GetPagedAsync`, endpoint `GET /shows`, frontend con due input Data Da/Data A); `filter-date-from` pre-popolato alla data odierna così per default si vedono solo show odierni e futuri (non ~800 pagine di seed); rimossa `innerHTML =` da `settings.js` con `createElement` + `createTextNode`; mock Playwright `filterShows` aggiornato; backend **509/509 PASS** |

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
