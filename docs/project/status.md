# Stato Progetto

Data aggiornamento: 2026-06-03

## Completato in sessione 2026-06-03 — Riscrittura rate limiter autenticazione + test automatici

### Rate limiter riscritto: partition composita IP+email, SlidingWindow, IP reale via X-Forwarded-For, risposta 429 custom
- **Problema:** il rate limiter precedente usava `FixedWindowLimiter` con partition solo su `RemoteIpAddress` (10 login/60s per IP). Con più utenti dietro lo stesso proxy aziendale/NAT venivano tutti bloccati dopo 10 login cumulativi. Inoltre non rispettava `X-Forwarded-For` (dietro reverse proxy l'IP era sempre quello del proxy).
- **Soluzione:**
  - **IP reale:** lettura header `X-Forwarded-For` (primo IP a sinistra), fallback `RemoteIpAddress`.
  - **Partition composita:** `{IP}|{SHA256(email)}` per login e forgot-password. L'email viene estratta dal body JSON tramite middleware asincrono (`ReadToEndAsync`) posizionato prima di `UseRateLimiter()` e salvata in `HttpContext.Items["RateLimitEmail"]`.
  - **SlidingWindowLimiter** per login: 10 tentativi per coppia IP-email in 60s (4 segmenti, rigenerazione graduale ogni 15s). Previene sia il brute force su una singola utenza sia l'effetto "burst al confine" del FixedWindow.
  - **FixedWindowLimiter** per forgot-password: 3 tentativi per coppia IP-email in 300s.
  - **Fallback anonimo:** se il body non contiene email valida, partition `{IP}|__anon__` con limite ridotto (5 per login, 1 per forgot-password).
  - **Risposta 429 custom:** `{"message":"Troppi tentativi. Riprova tra {N} secondi."}` + header `Retry-After` dinamico letto dal metadata del lease.
  - **Configurazione via `builder.Configuration`** (non più `Environment.GetEnvironmentVariable` diretto): permette override per-test senza mutare stato globale di processo. La factory di test usa `AddInMemoryCollection` per iniettare limiti alti (10000/1) e la factory derivata `TightRateLimitWebApplicationFactory` per i test specifici del rate limiter (6/60).
- **File modificati:** `backend/FilmAPI/Program.cs` (`builder.Configuration`), `tests/.../CustomWebApplicationFactory.cs` (rimosse env var globali, aggiunta config in-memory, classe resa non-sealed), `tests/.../FilmAPI.Tests.csproj` (+`Microsoft.Extensions.Configuration`).
- **Test:** 7 nuovi test (RL1-RL7) in `RateLimiterIntegrationTests.cs`. Suite completa: **639/639 PASS**.

### Test rate limiter (7 test case)
| # | Descrizione |
|---|---|
| RL1 | Login rate limit scatta dopo N tentativi con stessa email |
| RL2 | Email diversa → contatore separato (partition composita) |
| RL3 | Risposta 429 ha body JSON e header `Retry-After` |
| RL4 | Forgot-password rate limit scatta dopo 3 tentativi |
| RL5 | Forgot-password: email diversa → contatore separato |
| RL6 | `X-Forwarded-For` diverso → contatore separato |
| RL7 | Body JSON senza campo `email` → fallback anonimo (limite ridotto) |

## Iterazione 6 — COMPLETATA (2026-06-03)

L'iterazione 6 è ufficialmente conclusa. Tutte le 14 fasi sono state completate e verificate.

### Riepilogo risultati

- **Stack locale containerizzato (FASI 1-7.1):** `docker compose` con MariaDB, backend, frontend, seeder, mailpit. Devcontainer VS Code. Smoke browser containerizzato con Playwright. 632 test backend PASS.
- **Infrastruttura Azure (FASI 8-13):** Resource Group `rg-cinebase-aca` (italynorth), ACR `crcinebaseaca`, ACA Environment `cae-cinebase`, container app `mariadb` (interna), `filmapi` (pubblica), `cinebase-web` (pubblica), job `filmapi-seeder`, Storage Account con Azure Files, Managed Identity.
- **Integrazioni cloud:** domini `www.cinebase.it` + `api.cinebase.it` con TLS gestito Azure, SMTP Aruba `smtps.aruba.it:465`, Google/Microsoft OAuth, Stripe test mode con webhook, redirect apex `cinebase.it`.
- **FASI 12.7-12.9:** hardening UTC, lifecycle film `InArrivo -> InCartellone`, show non pubblici con `IsPublished`/`PublishAtUtc`, auto-publish, blocco checkout, `includeHidden` backoffice. 632/632 test PASS.
- **FASE 13 — Verifica finale ACA:** test manuali su Azure ACA (2026-06-03) — tutti i flussi verificati e funzionanti (programmazione, login, checkout, OAuth, email, Stripe, disclaimer, lifecycle, persistenza, resilienza).

### Stato fasi

| Fase | Stato |
| --- | --- |
| FASE 0 - Analisi architetturale | Completata |
| FASE 1 - Dockerfile FilmAPI | Completata |
| FASE 2 - Dockerfile CineBase.Web | Completata |
| FASE 3 - Dockerfile FilmApiSeeder | Completata |
| FASE 4 - docker-compose.yml | Completata |
| FASE 5 - .env.docker.example | Completata |
| FASE 6 - Adattamento codice containerizzato | Completata |
| FASE 7 - Test docker-compose | Completata |
| FASE 7.1 - Devcontainer VS Code | Completata |
| FASE 8 - Infrastruttura Azure | Completata |
| FASE 9 - MariaDB su ACA | Completata |
| FASE 10 - FilmAPI e seeder su ACA | Completata |
| FASE 11 - Frontend su ACA | Completata |
| FASE 12 - Dominio, email, OAuth, Stripe | Completata |
| FASE 12.1-12.9 - Fix post-deploy e lifecycle | Completate |
| FASE 13 - Test e verifica finale ACA | Completata |

### Prossimi passi

- L'iterazione 6 è conclusa. Il progetto CineBase è ora completamente containerizzato e distribuito su Azure Container Apps con tutte le integrazioni attive. La pianificazione della prossima iterazione (iterazione 7) sarà definita separatamente.

---

## Completato in sessione 2026-06-03 — Blocco acquisto post orario e visualizzazione spettacoli passati

### Spettacoli passati visibili ma disabilitati + soglia acquisto configurabile
- **Problema:** la pagina di programmazione cinema mostrava anche spettacoli già passati come acquistabili, aprendo la prenotazione posti senza alcun controllo.
- **Soluzione:** gli show già iniziati restano visibili nella programmazione ma appaiono disabilitati con stile grigio e `cursor: not-allowed`. Lato backend, il `SeatHoldService` rifiuta le richieste di prenotazione se lo show ha superato la soglia di `ShowPurchaseLockMinutes`.
- `CinemaScheduleShowItemDTO`: aggiunto `bool IsPast` calcolato da `ProgrammazioneService.GetCinemaScheduleAsync` (il backend continua a restituire tutti gli show della giornata).
- `SeatHoldService.ValidateShowNotLockedAsync()`: interroga `PlatformSettings.ShowPurchaseLockMinutes` e blocca con 410 Gone se `nowUtc > startAtUtc + soglia`.
- `PlatformSettings`: nuova colonna `ShowPurchaseLockMinutes` (default 0, range 0-120).
- Admin settings (`/admin/settings`): nuovo input "Blocco acquisto post inizio show (minuti)"; validazione backend e frontend.
- Frontend `renderTimeButton()` in `my-cinemas.js` e `scheda-film.js`: se `show.isPast`, bottone `disabled + show-time-btn--past`.
- CSS: classe `.show-time-btn--past` (opacità 0.4, cursor not-allowed).
- Migrazione EF: `AddShowPurchaseLockMinutes`.
- Test: **632/632 PASS** — date dei test adattate a future per evitare il nuovo blocco.

### UX — Filtro di ricerca nella pagina lista cinema
- **Aggiunta:** nella pagina `/cinema`, dopo il controllo di ordinamento per distanza, è ora presente un campo di ricerca che filtra l'elenco dei cinema per nome, città o indirizzo. Il filtro è lato client (debounce 200 ms) e lavora sulla lista già caricata, offrendo feedback immediato senza latenza di rete.
- **Comportamento:** se il filtro non restituisce risultati, il messaggio "Nessun cinema corrisponde alla ricerca" sostituisce quello generico. Il campo di ricerca appare solo quando ci sono cinema da mostrare.
- **Responsive:** su desktop (`md:`) la barra di ricerca è limitata a `max-w-md` e centrata con `mx-auto`, in modo da non essere troppo larga rispetto al contenuto.
- **File modificati:**
  - `frontend/CineBase.Web/wwwroot/my-cinemas.html` (input `#cinema-search-input` con icona lente)
  - `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` (`renderCinemaList` filtra su `nome|citta|indirizzo`, `setupStaticActions` aggiunge listener debounced, `showLocationButton` inserisce geo-control prima del filtro)

### Fix — Ordinamento per distanza: timeout geolocation troppo breve su mobile
- **Problema:** nelle pagine `/programmazione` e `/cinema` (e indirettamente `/film`), cliccando su "Usa la mia posizione per ordinare i cinema per distanza", su terminale mobile il messaggio "Posizione non disponibile" appariva anche quando il GPS era semplicemente lento a rispondere. Al secondo click funzionava perché la posizione era ormai in cache.
- **Causa:** `getUserLocation()` usava `navigator.geolocation.getCurrentPosition` con `timeout = 10000` ms (10 secondi) quando il permesso era già `granted`. Su mobile il rilevamento della posizione (anche via rete/cell) può richiedere più di 10 secondi, specialmente con GPS freddo, facendo scattare il timeout e mostrando l'errore.
- **Soluzione:** aumentato il timeout di default da 10000 ms a **20000 ms** in tutti e tre i file che definiscono `getUserLocation`: `programmazione.js`, `my-cinemas.js` e `scheda-film.js`. Il timeout per stato `prompt` o `permissions` non supportato resta 30000 ms.
- **File modificati:**
  - `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`

### Fix — Toggle "Continua a leggere..." duplicava il primo paragrafo
- **Problema:** nella pagina cinema (`/cinema/:id`), cliccando su "Continua a leggere..." nelle card film della programmazione, il primo paragrafo di descrizione rimaneva visibile anche dopo l'espansione, creando un'apparente duplicazione del testo.
- **Causa:** conflitto di specificità CSS. La classe `.line-clamp-2` (definita in `styles.css` con `display: -webkit-box`) sovrascriveva la classe `.hidden` di Tailwind (`display: none`) quando entrambe erano presenti sullo stesso elemento. Il JavaScript aggiungeva correttamente `hidden` al paragrafo collassato, ma il browser continuava a renderizzarlo con `-webkit-box`.
- **Soluzione:** aggiunta regola `.line-clamp-2.hidden, .line-clamp-4.hidden { display: none !important; }` in `styles.css` subito dopo `.line-clamp-2`, forzando `display: none` quando `hidden` è presente insieme a una classe line-clamp. Il fix copre anche `.line-clamp-4` per prevenire regressioni.
- **File modificati:**
  - `frontend/CineBase.Web/wwwroot/css/styles.css`

### UX — Card film nella pagina cinema: immagini più grandi e link verso scheda film
- **Problema:** nella pagina dettaglio cinema (`/cinema/:id`), le immagini dei film nella programmazione erano molto piccole (`4rem x 6rem`, circa 64x96px), rendendo difficile riconoscere il poster. Inoltre, immagine e titolo non erano cliccabili.
- **Soluzione:**
  - **Mobile (`<640px`):** le card diventano verticali (`flex-direction: column`), l'immagine è un poster grande centrato (`width: min(16rem, 75vw)`, `aspect-ratio: 2/3`) che riempie il wrapper con `object-fit: cover` senza tagli strani, perché il wrapper ha esattamente le stesse proporzioni 2:3 del poster.
  - **Desktop (`>=640px`):** layout orizzontale mantenuto ma immagine ingrandita a `7rem x 10.5rem` (da `4rem x 6rem`).
  - **Link a scheda film:** immagine e titolo sono ora cliccabili con un link `<a>` che porta alla scheda film con il cinema pre-selezionato (`/film/:id-:slug?cinema=:cinemaId`). Il meccanismo riusa lo stesso pattern di `programmazione.js` e integra con `scheda-film.js` che già legge il parametro `cinema=`.
  - **Hover:** effetto `scale(1.04)` sull'immagine e colore oro sul titolo al passaggio del mouse.
- **File modificati:**
  - `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` (costruzione URL, `<a>` su cover e titolo, fix ID `film.filmId`)
  - `frontend/CineBase.Web/wwwroot/css/styles.css` (responsive card, dimensioni immagine, stili link)

### Modifiche
- `backend/FilmAPI/Model/PlatformSettings.cs`: +`ShowPurchaseLockMinutes`
- `backend/FilmAPI/Endpoints/AdminSettingsEndpoints.cs`: campo in DTO + validazione
- `backend/FilmAPI/Services/PlatformSettingsService.cs`: assegnazione in `UpdateAsync`
- `backend/FilmAPI/Data/DataSeeder.cs`: default 0
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`: +`IsPast` in `CinemaScheduleShowItemDTO`
- `backend/FilmAPI/Services/ProgrammazioneService.cs`: calcolo `IsPast` con `nowUtc`
- `backend/FilmAPI/Services/SeatHoldService.cs`: `ValidateShowNotLockedAsync` + chiamate in `GetSeatMapAsync` e `CreateHoldAsync`
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: 410 per "non è più acquistabile"
- `backend/FilmAPI/Migrations/20260602185805_AddShowPurchaseLockMinutes.cs`: nuova migrazione
- `tests/backend/Integration/TicketIntegrationTests.cs`: date show future, asserzione dinamica
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: disable past buttons
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: disable past buttons
- `frontend/CineBase.Web/wwwroot/css/styles.css`: `.show-time-btn--past`
- `frontend/CineBase.Web/wwwroot/settings.html`: nuovo input lock minutes
- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`: read/write/validate `showPurchaseLockMinutes`

### UX — Poster film desktop nella pagina dettaglio cinema raddoppiati
- **Problema:** nella pagina `/cinema/:id`, su desktop i poster dei film nella programmazione erano troppo piccoli (`7rem x 10.5rem`), rendendo difficile apprezzare i dettagli dell'immagine.
- **Soluzione:** su viewport desktop (`>=640px`) le dimensioni sono state raddoppiate a `14rem x 21rem`, mantenendo esattamente l'aspect ratio `2:3` del poster. Il layout mobile (`<640px`) resta invariato con il poster grande centrato.
- **File modificato:** `frontend/CineBase.Web/wwwroot/css/styles.css`

### Fix — Warning geolocation "Only request geolocation information in response to a user gesture"
- **Problema:** nelle pagine `/programmazione`, `/cinema` e `/film`, la console mostrava il warning `[Violation] Only request geolocation information in response to a user gesture` perché `restoreUserLocationFromPreference` chiamava `navigator.geolocation.getCurrentPosition` automaticamente al caricamento della pagina (`DOMContentLoaded`), senza un gesto esplicito dell'utente.
- **Causa:** Chrome/Edge loggano questo violation quando `getCurrentPosition` viene invocato fuori da un handler di click/tap/touch. Anche se il permesso era già `granted`, il warning rimaneva visibile.
- **Soluzione:**
  - `geolocation-preferences.js`: aggiunti `getLastLocation()`, `setLastLocation(lat, lng)` e `clearLastLocation()` che salvano/leggono l'ultima posizione nota in `localStorage` (chiave `cb_geo_last_location`).
  - `getUserLocation()` in `programmazione.js`, `my-cinemas.js` e `scheda-film.js`: al successo della geolocalizzazione, la posizione viene salvata via `setLastLocation`.
  - `restoreUserLocationFromPreference()` nei 3 file: invece di chiamare `getUserLocation()` automaticamente al load (che genera il warning), legge l'ultima posizione dal cache locale. Solo quando l'utente clicca esplicitamente sul bottone "Usa la mia posizione" viene chiamato `getCurrentPosition`, e poiché è dentro un click handler non genera alcun warning.
  - Se il permesso viene revocato (`denied`), il cache viene cancellato via `clearLastLocation`.
- **File modificati:**
  - `frontend/CineBase.Web/wwwroot/js/geolocation-preferences.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- **Nota:** il warning `[Intervention] Images loaded lazily and replaced with placeholders` che appare sulla stessa pagina è un'intervention informativa di Chrome/Edge relativa all'ottimizzazione `loading="lazy"` delle immagini. Non è un errore né un bug del nostro codice; il browser sostituisce temporaneamente le immagini fuori viewport con placeholder per migliorare le performance di caricamento.

## Completato in sessione 2026-06-02 — Stripe checkout con carrello itemizzato

### Carrello biglietti su pagina Stripe
- **`StripeGateway.cs`**: aggiunta `StripeLineItemData` con `Name`, `Description`, `UnitAmount`, `Quantity`; `StripeCreateCheckoutSessionRequest` accetta lista opzionale `LineItems`; metodo `BuildLineItems()` invia line item multipli a Stripe se popolati, fallback al vecchio singolo aggregato.
- **`PagamentoService.cs`**: `CreateCheckoutSessionAsync` chiama `BuildStripeLineItems(holdStates, show, total, cardAmount)` per costruire un line item per ogni biglietto: nome `{Film} - {Settore} F{Fila} P{Numero}`, descrizione `{Categoria} | {dd/MM/yyyy HH:mm}`. In pagamento misto carta/credito, importo distribuito proporzionalmente con correzione arrotondamento sull'ultimo item.
- **Test:** suite backend completa **632/632 PASS**.

### Completato in sessione 2026-06-02 — Seeder dinamico, planner viola e fix header tabella

### Scheduling dinamico basato su durata film
- Algoritmo `GetDailySlots` sostituito con loop iterativo che calcola spaziatura show in base a `durata_film + SHOW_PRESHOW_MINUTES + SHOW_INTERVAL_MINUTES + SHOW_TURNAROUND_MINUTES` (default 15+15+30). Parametri configurabili via env var propagate a tutti i file di configurazione.
- **Fixed bug TimeOnly wrap-around:** `DateTime` al posto di `TimeOnly` per evitare wrap a mezzanotte che creava show fantasma sovrapposti.
- Show totali passati da ~7,968 a ~41,859 con palinsesto pulito e zero sovrapposizioni verificate.

### Planner: show non pubblici in viola
- `OccupiedSlotDTO` + `GetOccupancyAsync` estesi con `IsPublished`. Frontend `renderPlanGrids` distingue gli slot occupati non pubblici con sfondo viola e icona `fa-eye-slash`.

### Fix header tabella admin shows
- Aggiunta colonna `Pubblicazione` nell'header e corretto `colspan` 8→9.

### Chiusura implementativa FASI 12.7, 12.8, 12.9

### FASE 12.7 - Hardening contratto UTC date/time
- **Backend UTC hardening:** introdotti `UtcDateTime.cs` e `UtcDateTimeJsonConverter.cs`, registrata serializzazione JSON UTC esplicita in `backend/FilmAPI/Program.cs`, rimossi i punti fragili basati su `ToUniversalTime()` ambiguo nei servizi più sensibili.
- **Frontend UTC parsing:** riallineati i punti già auditati (`settings.js`, `dashboard.js`) all'uso di `parseUtcDateTime(...)` come contratto client-side.
- **Verifiche:** build backend `0 warning / 0 error`, test mirati UTC confluiti nella suite backend completa **632/632 PASS**.

### FASE 12.8 - Hotfix lifecycle film Step A
- **Catalog lifecycle:** introdotti `ICatalogLifecycleService`, `CatalogLifecycleService` e `CatalogLifecycleHostedService`.
- **Promozione automatica:** i film `InArrivo` con `DataRilascio <= todayUtc` vengono promossi a `InCartellone` sia a startup sia tramite job periodico, senza alterare `DataRilascio`.
- **Verifiche:** test lifecycle aggiornati per casi `ieri`, `oggi`, `domani`, assenza show e idempotenza; inclusi nella suite backend completa **632/632 PASS**.

### FASE 12.9 - Lifecycle completo film/show e publish differito
- **Modello show:** esteso con `IsPublished` e `PublishAtUtc`; generata migration EF `AddShowPublicationFields` con default DB `IsPublished=true` per preservare gli show esistenti.
- **Visibilita' e sicurezza:** endpoint pubblici filtrati sui soli show pubblici; `includeHidden` per il backoffice; `/shows/occupancy` autenticato; `seat-map`, `hold`, `ordine`, pagamento diretto e hosted checkout bloccati sugli show non pubblici.
- **Seeder Step B:** eliminato definitivamente l'uso di `DateOnly.MinValue`; gli show dei film `InArrivo` nascono non pubblici con `PublishAtUtc` coerente con la `DataRilascio` reale.
- **Frontend backoffice:** `api.js`, `shows.js`, `shows.html` e `dashboard.js` riallineati a `includeHidden`, badge publish e controlli publish nel modal show e nel planner batch.
- **Verifiche:** build backend/frontend `0 warning / 0 error`, syntax check JS sui file toccati e suite backend completa **632/632 PASS**.

### Piano e documentazione riallineati
- **`docs/project/dev_iteration/6/PianoDiLavoro.md`** aggiornato: `FASE 12.7`, `FASE 12.8` e `FASE 12.9` risultano ora **Completate** a livello implementativo; `FASE 13` resta aperta come rollout e verifica finale su ACA.
- **Checklist ACA preparata:** creato `docs/project/dev_iteration/6/FASE13_ReportTestACA.md` come checklist/report operativo per il deploy e la validazione di UTC, lifecycle film/show e publish differito su Azure Container Apps.
- **Smoke ACA operativo:** creato `infra/azure/aca/99-smoke.ps1` come smoke script PowerShell riutilizzabile per health, routing e controlli base post-deploy.

### Gate locale containerizzato eseguito sulle ultime modifiche
- **Stack standard locale:** eseguito `docker compose --env-file ".env.docker.example" --env-file ".env.docker" down -v --remove-orphans` seguito da `up -d --build`; stato finale coerente con `mariadb`, `mailpit`, `filmapi`, `cinebase-web` healthy e `seeder` in `Exited (0)`.
- **Check minimi manuali/tecnici:** `http://localhost:5000/api/health/ready` -> `200`, `http://localhost:5001/healthz` -> `200`, `http://localhost:5001/programmazione` -> `200`, provider auth locali letti correttamente con l'override `.env.docker`.
- **Smoke browser containerizzato:** eseguito stack `docker-compose.e2e.yml` + runner Playwright containerizzato; smoke `docker-compose.smoke.spec.cjs` passato con esito **1/1 PASS**.
- **Ripristino finale:** riportato lo stack alla topologia standard locale con `.env.docker.example` + `.env.docker`, nuovamente healthy dopo il test E2E.

### Documentazione allineata a codice attuale (seeder dinamico + IsPublished)
- **`README.md` (seeder):** corretto meccanismo esclusione graduation; sostituita descrizione generazione show (slot fissi → scheduling dinamico); aggiunte env var `SHOW_PRESHOW_MINUTES`, `SHOW_INTERVAL_MINUTES`, `SHOW_TURNAROUND_MINUTES`; aggiornata stima show; documentato `IsPublished`/`PublishAtUtc` per film InArrivo.
- **`TutorialCicloSviluppoDeployACASenzaCICD.md` §13.10:** aggiunta descrizione scheduling dinamico, env var show e comportamento `IsPublished` durante append.
- **`TutorialDebugESviluppoContainerizzatoConVSCode.md` §11.9:** aggiunta tabella env var scheduling e descrizione `IsPublished`/`PublishAtUtc` in append mode.

### Append mode test multi-step verificato localmente
- Seed iniziale 28gg: 80 film (72 InCartellone + 8 InArrivo), 9 329 show.
- Simulato acquisto, poi append +2 settimane (8 graduati, 0 nuovi InArrivo, riserva esaurita, auto-detect 30/06 corretto, ordine/biglietto preservati).
- Append +1 settimana (0 da graduare, warning riserva con invito TMDB, auto-detect 14/07 corretto).
- Continuità show senza gap verificata; `IsPublished`/`PublishAtUtc` corretti per show ex-InArrivo.

### Stato corrente
- **Codice e test:** `FASE 12.7`, `12.8` e `12.9` chiuse localmente con **632/632 test PASS**.
- **Cloud:** deploy ACA eseguito e test manuali completati (2026-06-03) — tutti i flussi verificati e funzionanti.
- **FASE 13:** completata con verifica manuale su ACA di UTC, lifecycle, publish, OAuth, email, Stripe, persistenza e resilienza.
- **Iterazione 6:** ufficialmente conclusa.

## Completato in sessione 2026-06-02 — Redeploy ACA, fix script IaC e verifica completa configurazione

### Fix definitivo redirect apex `cinebase.it` su ACA
- **Problema risolto:** `cinebase.it` ora redirige correttamente a `https://www.cinebase.it` con certificato TLS valido su ACA. Il record A Aruba per `@` punta unicamente a `9.235.139.40`.
- **Diagnosi:** per il dominio apex `cinebase.it` il flusso corretto su Azure Container Apps CLI e' `HTTP`, non `TXT`. I precedenti tentativi con token TXT lasciavano il certificato in `Pending` senza errori espliciti.
- **Fix applicato:** eliminato il certificato apex `Pending`, rieseguito `az containerapp hostname bind --validation-method HTTP` su `cinebase-redirect`, atteso `Succeeded`, poi bind esplicito del certificato emesso e disabilitato `allowInsecure`.
- **Stato finale ACA:** `cinebase.it` -> `bindingType: SniEnabled`, certificato gestito `mc-cae-cinebase-cinebase-it-3948`, `allowInsecure: false`.
- **Verifiche:** `http://cinebase.it` -> `301` verso `https://cinebase.it/`; `https://cinebase.it` -> `301` verso `https://www.cinebase.it/`; `https://www.cinebase.it/healthz` -> `200`.

### Documentazione domini custom consolidata
- **`TutorialCicloSviluppoDeployACASenzaCICD.md`**: aggiunta nuova sezione operativa dedicata ai custom domain ACA con distinzione esplicita tra:
  - dominio di secondo livello / apex (`cinebase.it`) -> record `A` + validazione `HTTP`;
  - domini di terzo livello / sottodomini (`www.cinebase.it`, `api.cinebase.it`) -> record `CNAME` + validazione `CNAME`.
- Aggiunti i **comandi esatti** realmente usati in produzione, due **runbook rapidi** (`solo cinebase.it`, `solo www/api`) e un **glossario** dei termini principali (`apex`, `SniEnabled`, `allowInsecure`, `asuid`, ecc.).
- **`FixRedirectApexCinebaseIt.md`** aggiornato con la procedura finale corretta che ha funzionato e con lo stato risolto.

### Miglioramento FilmApiSeeder: append non distruttivo e seed da data specifica
- **`Program.cs`**: aggiunti 4 nuovi flag CLI (`--append-schedule`, `--start-date`, `--days`, `--weeks`), 2 nuovi metodi (`ResolveSeedDays`, `ResolveStartDate`), logica auto-detect `MAX(StartAtUtc)` in fuso Roma per append mode, skip `PrepareComingSoonFilmsAsync` in append. `UpsertShowsAsync` e `PrepareComingSoonFilmsAsync` ora accettano parametri `startDate`/`days`.
- **Test**: 11 nuovi test in `FilmApiSeederIntegrationTests.cs` (parsing flag, validazioni conflitti, resolve giorni/date, auto-detect FK-aware). Suite: **609/609 PASS** (da 596).
- **`README.md`**: riscritto integralmente (170→270 righe) con tutte le 7 modalità operative, tabella riepilogativa CLI, vincoli di combinazione, tabella entità generate, pipeline di seed in 10 step, esempi ACA job, sicurezza operativa ampliata.
- **Tutorial**: `TutorialCicloSviluppoDeployACASenzaCICD.md` aggiornato con sezioni 13.9-13.11 (riseed catalogo, append programmazione, seed da data specifica) e tabella operazioni rapide nel Riassunto Finale.
- **`changelog.md`**: nuova entry dettagliata.

### Documentazione consolidata
- **`PianoDiLavoro.md`**: aggiunta FASE 12.5 con esito dettagliato (refactor Program.cs, bug script IaC, verifica ACA), aggiornato diagramma dipendenze e tabella stato avanzamento.
- **`TutorialDeploymentACAReale_PassoPasso.md`**: aggiunte sezioni 11 (FASE 12.4 regressioni + redeploy) e 12 (FASE 12.5 script IaC fix + verifica), aggiornata data esecuzione a 2026-06-02, aggiunta colonna Revisione alla tabella stack ACA, nuova tabella riepilogativa "Bug script IaC corretti".
- **`TutorialCicloSviluppoDeployACASenzaCICD.md`**: nuovo tutorial di 18 sezioni che copre il ciclo completo locale → ACR → ACA senza CI/CD: build/test locale, docker compose, build immagini, push ACR, deploy ACA, verifica post-deploy, varianti per scenario, comandi rapidi, check-list pre-deploy, troubleshooting e rollback.
- **`status.md`** e **`changelog.md`**: aggiornati con tutte le sessioni.

### Nuova pianificazione post-FASE 12.6: UTC hardening + lifecycle film/show
- **Nuova sequenza approvata nel `PianoDiLavoro.md`** prima della FASE 13 finale:
  - **FASE 12.7 - Hardening contratto UTC date/time**: blindare il contratto server UTC / client local-display, con fix backend sui range temporali, uniformazione parsing frontend e valutazione serializzazione JSON UTC esplicita.
  - **FASE 12.8 - Hotfix lifecycle film Step A**: promozione automatica `InArrivo -> InCartellone` alla `DataRilascio`, preservando la vera `DataRilascio`.
  - **FASE 12.9 - Lifecycle completo film/show e publish differito**: show pianificati ma non pubblici, autopublish/manual publish, visibilita' backoffice estesa a `CinemaStaff`, `/shows/occupancy` autenticato, rimozione definitiva dell'uso di `DateOnly.MinValue` nel seeder.
- **Documenti tecnici creati**:
  - `docs/project/dev_iteration/6/HardeningContrattoUtcDateTime.md`
  - `docs/project/dev_iteration/6/StudioFattibilitaLifecycleFilmInArrivoEShowPianificati.md`
  - `docs/project/dev_iteration/6/PianoOperativoImplementazioneLifecycleFilmEShowPianificati.md`
- **Decisione operativa consolidata**: prima mini-patch UTC trasversale, poi Step A, poi Step B; la FASE 13 resta la fase finale di test e verifica ACA.

### Redeploy Docker e aggiornamento ACA
- Immagini Docker `filmapi:latest` e `cinebase-web:latest` ricostruite con i refactor di Program.cs (backend e frontend), pushate su `crcinebaseaca.azurecr.io`.
- ACA container apps aggiornate: `filmapi` revision `--0000012`, `cinebase-web` revision `--0000007`.
- Corretto manualmente `CORS_ALLOWED_ORIGINS`/`FRONTEND_PUBLIC_BASE_URL` su backend (sovrascritti a FQDN da script frontend) e `API_BASE_URL`/`MEDIA_BASE_URL` su frontend.

### Fix script IaC — `40-deploy-frontend.ps1`
- **API_BASE_URL/MEDIA_BASE_URL**: ora rispettano valori esistenti da `00-variables.ps1` (`if (-not $VAR)`), come già faceva il backend script.
- **Backend CORS update**: eseguito solo al primo deploy (quando non ci sono domini custom); con domini configurati, il backend non viene toccato.
- **Salvataggio variabili**: URL salvati in `00-variables.ps1` solo se auto-rilevati (primo deploy).
- **Regex save-to-variables**: corretto bug `\`\$varName` che non matchava le righe esistenti causando duplicati in coda al file. Usato pattern costruito via concatenazione con apici singoli.

### Fix script IaC — `20-deploy-filmapi.ps1` + YAML template
- **`$STRIPE_SECRET` → `$STRIPE_SECRET_API_KEY`**: allineato al nome in `00-variables.ps1`. Senza questo fix, il secret ACA rimaneva `placeholder` (stesso bug FASE 12.1).
- **Regex save-to-variables**: stesso fix del frontend script.
- **Secret Stripe su ACA**: aggiornato `stripe-secret` col valore reale `sk_test_...`, riavviato filmapi.

### Verifica completa configurazione ACA
- Tutti i 9 secret verificati contro `00-variables.ps1` — match completo.
- 56 env var backend verificate — tutte corrette.
- 6 env var frontend verificate — tutte corrette.
- Stripe checkout: **OK**.
- Google OAuth login: **OK**.
- Microsoft OAuth login: **OK**.
- Invio email via Aruba SMTP: **OK**.

### Pulizia `00-variables.ps1`
- Rimossi 18 duplicati in coda causati dal bug regex.
- Aggiunto `JWT_SECRET` nella sezione FASE 10.

## Completato in sessione 2026-06-01 — Refactor cosmetico frontend Program.cs

### Refactor `frontend/CineBase.Web/Program.cs`
- **Estratte 6 classi in file separati:**
  - `Services/SecurityPolicyDefaults.cs` — `internal static class` con campi readonly `EnforcedContentSecurityPolicy` (string), `PermissionsPolicy` (const) e `RemovedLegacyPagePaths` (HashSet)
  - `Services/RuntimeConfigService.cs` — `internal static class RuntimeConfigService` con `BuildRuntimeConfigScript(webRootPath, IConfiguration)` + 5 helper privati (`ReplaceOrThrow`, `NormalizeDeploymentMode`, `NormalizeBaseUrl`, `IsAbsoluteUrl`, `EscapeJsString`)
  - `Services/PageMapper.cs` — `internal static class PageMapper` con extension method `MapPages(this IEndpointRouteBuilder, string webRootPath, params PageRoute[])` + `PageRoute` record struct
  - `Middleware/OpenGraphUrlResolverMiddleware.cs` — `internal sealed class` middleware Response-rewriting URL OG (buffer, sostituzione path relativi→assoluti) + extension `UseOpenGraphUrlResolver()` + helper privato `ResolveOpenGraphUrls`
  - `Middleware/SecurityHeadersMiddleware.cs` — `internal sealed class` middleware security headers + runtime config + legacy pages (6 parametri nel costruttore) + extension `UseSecurityHeaders()` + metodi privati `ApplySecurityHeaders`, `WriteRuntimeConfigAsync`
  - `Endpoints/FilmDetailEndpoint.cs` — `internal static class` con metodo `Map(IEndpointRouteBuilder, string webRootPath)` + `InjectFilmOpenGraphTags` + 4 helper privati (`BuildOpenGraphDescription`, `ReplaceMetaContent`, `EscapeHtmlAttribute`, `ResolveMediaUrl`)
- `Program.cs` passato da 382 a 70 righe (solo wiring: variabili locali, Use* middleware, UseStaticFiles, MapGet, Map endpoints, MapPages, app.Run()).
- Nessun cambiamento funzionale: tutte le logiche di policy, middleware, endpoint e page mapping sono invariate.

### Verifiche
- Build: **0 warning, 0 error**
- Backend: **596/596 PASS**
- Frontend browser-audit matrix: **30/30 routes, 100% coverage** (PASS)
- Frontend Playwright: **51/51 browser-audit PASS** (1 compose smoke atteso — Docker required)

## Completato in sessione 2026-06-01 — Fix CSP Report-Only e refactor Program.cs

### Rimozione header `Content-Security-Policy-Report-Only` (Firefox warning)
- **Problema:** Firefox mostrava il warning "Content-Security-Policy: Questo sito ha un criterio Report-Only senza una direttiva report-uri né una direttiva report-to". Chrome/Edge non mostravano il warning.
- **Causa:** L'header `Content-Security-Policy-Report-Only` era impostato con la stessa policy di `Content-Security-Policy` ma senza endpoint di reporting (`report-uri`/`report-to`), rendendolo inutile.
- **Fix:** Rimosso completamente l'header `Content-Security-Policy-Report-Only` da tutti e 4 i punti di emissione: `Program.cs` (ASP.NET), `edge/_headers`, `edge/prepare-edge-deploy.mjs` (Cloudflare), `edge/vercel.json`.
- **Test:** Aggiornati `FrontendHostedSmokeTests.cs` rimuovendo le asserzioni sull'header report-only e la costante `ReportOnlyContentSecurityPolicy`.

### Refactor `backend/FilmAPI/Program.cs`
- **Estratte 5 classi in file separati:**
  - `Services/FrontendRuntimeConfig.cs` — `public sealed record FrontendRuntimeConfig`
  - `Services/BackendBootstrapState.cs` — `internal sealed class BackendBootstrapState`
  - `Services/BackendStartupOptions.cs` — `internal sealed record BackendStartupOptions` + `Load()`
  - `Services/DefaultCoverSvgBuilder.cs` — `internal static class DefaultCoverSvgBuilder` con metodo `Build()`
  - `Data/DatabaseBootstrap.cs` — `internal static class DatabaseBootstrap` con `BootstrapAsync()`, `HasConfiguredValue()`, `IsSqliteProvider()`
- **Rimosso** `public partial class Program;` (non più necessario in ASP.NET Core: la classe generata è già pubblica di default; warning ASP0027 risolto).
- **Rimosso** `using Microsoft.Extensions.Configuration;` non più necessario in `Program.cs`.
- `Program.cs` passato da 516 a 336 righe.
- Aggiunto `using FilmAPI.Services;` in `ContainerBootstrapIntegrationTests.cs` per risolvere il riferimento a `BackendBootstrapState`.

### Verifiche
- Backend: **596/596 PASS**
- Frontend browser-audit: **51/51 PASS**
- Frontend compose smoke (Docker): **1/1 PASS**

## Completato in sessione 2026-06-01 — FASE 12: Domini, email, OAuth e Stripe su ACA

### Domini personalizzati e certificati
- **`www.cinebase.it`** (frontend) e **`api.cinebase.it`** (backend) configurati su ACA con certificati TLS gestiti Azure (`SniEnabled`).
- DNS Aruba: CNAME `www` → `cinebase-web.proudbeach...`, CNAME `api` → `filmapi.proudbeach...`, TXT `asuid.www`/`asuid.api` per verifica dominio Azure.
- Redirect apex `cinebase.it` → `www.cinebase.it` da impostare su Aruba (il record A `@` esistente punta ancora agli IP Aruba).

### Integrazioni configurate su ACA
- **SMTP Aruba:** `smtps.aruba.it:465`, `noreply@cinebase.it`, `SslOnConnect`. Secret `smtp-password` su filmapi.
- **Google OAuth:** client ID e secret configurati, redirect URI `https://api.cinebase.it/auth/external/google/callback`.
- **Microsoft OAuth:** client ID e secret configurati, redirect URI `https://api.cinebase.it/auth/external/microsoft/callback`.
- **Stripe:** secret key, publishable key e webhook secret configurati. Webhook endpoint `https://api.cinebase.it/payments/stripe/webhook`. Eventi: `payment_intent.*` + `checkout.session.*`.

### Verifiche
- `GET /api/auth/external/providers` → Google + Microsoft attivi.
- `GET /api/config/frontend` → `stripeCheckoutEnabled: true`.
- Login admin `admin@cinebase.it` → JWT OK.
- Home, programmazione, accedi su `www.cinebase.it` → 200.
- `runtime-config.js` → `apiBaseUrl: https://api.cinebase.it/api`.

### File creati/modificati
- `infra/azure/aca/50-configure-custom-domains.ps1`: script di configurazione completa (domini + SMTP + OAuth + Stripe), idempotente (salta prompt se valori già in `00-variables.ps1`).
- `infra/azure/aca/51-deploy-redirect.ps1`: script deploy container nginx per redirect apex `cinebase.it` → `www.cinebase.it`.
- `infra/azure/aca/redirect/Dockerfile` e `nginx.conf`: container nginx minimale per redirect 301.
- `infra/azure/aca/00-variables.ps1`: aggiornato con tutte le credenziali reali (SMTP, OAuth, Stripe) e URL pubblici.
- `infra/azure/aca/00-variables.example.ps1`: aggiornato con sezioni FASE 12 (cleanup, redirect URI, SMTP Aruba).

### Fix post-deploy (FASE 12.4): Regressioni e deploy aggiornato su ACA
- **3 regressioni scoperte e corrette:** `innerHTML` in `disclaimer-banner.js` (violava guardrail XSS `FE17_SourceGuards_BlockHtmlStringSinkRegression`), `landing-hero-frame` in `index.html` perso durante FASE 12.2 (commit `1407413` aveva ripristinato la versione pre-hero-animata di `a6931f7`), immagine Docker obsoleta.
- **Backend 596/596 PASS**, **frontend 52/52 PASS** (incluso docker-compose smoke dopo rebuild).
- **Immagini Docker** `filmapi:latest` e `cinebase-web:latest` ricostruite e pushate su `crcinebaseaca.azurecr.io`.
- **ACA container apps** aggiornate: `filmapi` (revision `--0000009`), `cinebase-web` (revision `--0000003` con `SHOW_DISCLAIMER=true`).
- **Infrastruttura come codice:** aggiunto `SHOW_DISCLAIMER` al YAML template `40-cinebase-web.containerapp.yaml` e al deploy script `40-deploy-frontend.ps1`.

### Fix post-deploy (FASE 12.3): Disclaimer banner + fix linter
- **Disclaimer banner:** overlay modale "app dimostrativa didattica" al primo accesso su ogni pagina. Controllato da env var `SHOW_DISCLAIMER` (true su ACA, false in locale) esposta via `runtime-config.js`. Salva in `localStorage` per non ripresentarsi. Caricato da `template-loader.js` come il cookie banner.
- **Fix linter HTML:** `rel="noopener"` su link esterni in `privacy.html`, `aria-label` e `title` sul bottone chiudi modale in `programmazione.html`.

### Fix post-deploy (FASE 12.2): Open Graph e Twitter Card
- **OG image default:** generato PNG 512×512 e 1200×630 dal favicon SVG. Aggiunti tag `og:image` + `og:image:width/height` + `twitter:image` a tutte le 29 pagine HTML con path relativi.
- **Middleware response-rewriting:** converte `og:image/og:url/twitter:image` relativi in URL assoluti a runtime, `X-Forwarded-Proto` aware. Dominio mai hardcodato nei file HTML.
- **Scheda film:** middleware dedicato chiama `GET /api/films/{id}/scheda` e inietta titolo, descrizione, poster (`og:type=video.movie`, `twitter:card=summary_large_image`). Fallback statico se API non risponde.
- **Test:** 17 nuovi test (FE25-FE29 + fix LA3 pre-esistente). Suite: **596/596 PASS**.
- **Verificato:** Facebook Sharing Debugger mostra anteprima con immagine. WhatsApp mostra icona per nuovi URL.

### Fix post-deploy (FASE 12.1): mappa posti mobile e schermo centrato
- **Mappa posti mobile:** rimossa regola CSS `@media (max-width: 900px)` che collassava i settori a colonna singola. La mappa ora mantiene il layout multi-colonna (Platea SX/Centro/DX, Galleria SX/Centro/DX) con scroll orizzontale su tutti i dispositivi.
- **Schermo centrato:** spostato da HTML statico a rendering JS dentro `.seat-map-layout` (scrolla con la mappa, centrato sulla larghezza totale sala). Larghezza `66.66%` senza tetto massimo, proporzionale alla sala.

### Fix post-deploy (FASE 12.1-12.4)
- **Microsoft OAuth:** `MICROSOFT_AUTHORITY` conteneva URL completo ma il codice antepone già `https://login.microsoftonline.com/`. Corretto a `common` su ACA e aggiunto `NormalizeAuthority()` nel codice per gestire entrambi i formati.
- **Stripe checkout:** il secret `stripe-secret` (referenziato dall'env var) conteneva `placeholder`; il secret reale era in `stripe-secret-api-key` non referenziato. Aggiornato `stripe-secret` col valore reale + restart container. Aggiunto `catch (Exception)` nell'endpoint checkout per evitare risposte 500 senza CORS.
- **Cleanup ordini Pending:** il `ExpiredHoldCleanupService` puliva solo ordini in `CheckoutInProgress`. Aggiunta pulizia ordini `Pending` senza sessione Stripe dopo `PENDING_ORDER_MAX_AGE_MINUTES` (default 30 min). Nuova env var propagata a tutti i file di configurazione (`docker-compose.yml`, `.env.docker.example`, `backend/.env*`, `00-variables*`, ACA).
- **Redirect apex `cinebase.it`:** container `cinebase-redirect` (nginx) con 301 → `www.cinebase.it`. In attesa di fix Aruba per record A bloccato `62.149.189.55`. Documentato in `FixRedirectApexCinebaseIt.md`.

### Documentazione aggiuntiva
- `docs/project/dev_iteration/6/FixRedirectApexCinebaseIt.md`: analisi problema, cronologia tentativi, soluzione adottata, testo per assistenza Aruba, procedura follow-up.
- `docs/project/dev_iteration/6/TutorialDeploymentACAReale_PassoPasso.md`: guida passo passo dell'intero deployment reale (FASE 8-12) con comandi esatti, problemi e soluzioni.

## Completato in sessione 2026-06-01 — FASE 11: Frontend su ACA

### Manifest YAML e script deploy
- `infra/azure/aca/40-cinebase-web.containerapp.yaml`: manifest YAML container app `cinebase-web` con ingress esterno HTTPS, pull da ACR via admin credentials, env `API_BASE_URL`/`MEDIA_BASE_URL` verso backend, probe HTTP su `/healthz` (startup/liveness/readiness), single replica, 0.5 CPU / 1.0 GiB RAM.
- `infra/azure/aca/40-deploy-frontend.ps1`: script PowerShell idempotente con `-DryRun`/`-SkipConfirmation`/`-SkipImageBuild`, rebuild/push immagine Docker `cinebase-web`, generazione YAML da template, creazione/aggiornamento container app, aggiornamento automatico CORS/`FRONTEND_PUBLIC_BASE_URL` sul backend.

### Deploy e verifiche
- **Container App `cinebase-web`** creata in `rg-cinebase-aca` (italynorth), provisioning `Succeeded`, stato `Running`.
- **FQDN:** `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io`
- **Ingress:** esterno HTTPS (porta 8080), traffico all'ultima revision.
- **Health:** `GET /healthz` -> `{"status":"ok"}` (200).
- **Home:** `GET /` -> 200, **Programmazione:** `GET /programmazione` -> 200.
- **`runtime-config.js`:** `apiBaseUrl` e `mediaBaseUrl` puntano correttamente al backend ACA.
- **CORS:** `CORS_ALLOWED_ORIGINS` e `FRONTEND_PUBLIC_BASE_URL` aggiornati sul backend al FQDN del frontend.

### Note tecniche
- Il frontend non ha secret: solo env var pubbliche (`API_BASE_URL`, `MEDIA_BASE_URL`, `DEPLOYMENT_MODE=direct-backend`).
- Il deploy script aggiorna automaticamente il backend dopo aver creato il frontend, così CORS e URL sono coerenti.
- Le variabili `API_BASE_URL` e `MEDIA_BASE_URL` vengono salvate in `00-variables.ps1` per futuri redeploy.

## Completato in sessione 2026-06-01 — FASE 10: FilmAPI e seeder su ACA

### Manifest YAML e script deploy
- `infra/azure/aca/20-filmapi.containerapp.yaml`: manifest YAML container app `filmapi` con ingress esterno HTTPS, pull da ACR via admin credentials, volume `media-uploads`, secrets (`jwt-secret`, `admin-seed-password`, `db-password` + placeholder OAuth/Stripe/SMTP), env vars complete (DB, JWT, CORS, SMTP, OAuth, Stripe, rate limiting, TTL, legali), probe HTTP su `/api/health/live` (startup) e `/api/health/ready` (readiness/liveness), single replica, 0.5 CPU / 1.0 GiB RAM.
- `infra/azure/aca/30-filmapi-seeder.job.yaml`: manifest YAML job ACA `filmapi-seeder` con trigger Manual, replica timeout 1800s, retry 1, pull da ACR, env DB + seed (`SEED_SOURCE_MODE=snapshot`).
- `infra/azure/aca/20-deploy-filmapi.ps1`: script PowerShell idempotente con `-DryRun`, `-SkipConfirmation`, `-SkipImageBuild`, `-SkipSeeder`; rebuild e push immagini Docker su ACR, generazione placeholder YAML, salvataggio variabili in `00-variables.ps1`, deploy container app + job, verifica stato `Running`.

### Deploy e verifiche
- **Container App `filmapi`** creata in `rg-cinebase-aca` (italynorth), provisioning `Succeeded`, stato `Running`.
- **FQDN:** `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io`
- **Ingress:** esterno HTTPS (porta 8080), traffico all'ultima revision.
- **Health:** `GET /api/health/ready` -> `{"status":"ok"}` (200), `GET /api/health/live` -> 200.
- **Bootstrap:** backend auto-migrante ha applicato migrazioni EF, creato admin `admin@cinebase.it` e platform settings.
- **Seeder Job:** `filmapi-seeder` eseguito manualmente, completato con stato `Succeeded`. Catalogo: 50 film, 20 cinema.
- **OAuth:** provider list vuota `[]` — client ID vuoti, provider non esposti.
- **Storage:** volume `media-uploads` -> `/app/wwwroot/media/covers` montato.

### Note tecniche
- **ACR pull via admin credentials** (non Managed Identity): il YAML-based deploy con user-assigned identity non è stato accettato da ACA. Usate credenziali admin come fallback documentato. La Managed Identity resta disponibile per switch futuro.
- **ACA Job vs YAML:** la creazione del job seeder via YAML (`az containerapp job create --yaml`) falliva per mancanza di trigger configuration. Creato via CLI con parametri espliciti.
- **Placeholder secrets:** i secret OAuth/Stripe/SMTP non configurati usano valore `placeholder` (ACA richiede secret non-empty). Le env var pubbliche (client ID) sono vuote, così il backend non espone i provider.
- **Password e JWT** salvati automaticamente in `00-variables.ps1` (non committato).

### Documentazione aggiornata
- `GuidaDeploymentACA.md`: sezioni 4 e 5 espanse con dettagli reali (panoramica, tabella caratteristiche, comandi deploy/verify, opzioni snapshot/live, rimozione).
- `PianoDiLavoro.md`, `status.md`, `changelog.md`: aggiornati con esito FASE 10.
- `00-variables.example.ps1`: aggiunte sezioni FASE 10 (filmapi/seeder credentials, SMTP, seed mode).

### Manifest YAML e script deploy
- `infra/azure/aca/10-mariadb.containerapp.yaml`: manifest YAML con ingress TCP interno (porta 3306, `external: false`), singola replica, storage Azure Files `mariadb-data` -> `/var/lib/mysql`, env `MYSQL_DATABASE=film-api-db` e `MYSQL_USER=cinebase`, secret per password, probe TCP per startup/liveness/readiness, risorse 0.5 CPU / 1.0 GiB RAM.
- `infra/azure/aca/10-deploy-mariadb.ps1`: script PowerShell idempotente con `-DryRun` e `-SkipConfirmation`, check prerequisiti, generazione password, sostituzione placeholder, creazione/aggiornamento container app.

### Deploy e verifiche
- **Container App `mariadb`** creata in `rg-cinebase-aca` (italynorth), stato `Running`.
- **Ingress:** solo interno (TCP 3306), FQDN `mariadb.internal.*` — non esposto su internet.
- **Storage:** volume Azure Files `mariadb-data` montato su `/var/lib/mysql`, verificato con InnoDB buffer pool caricato da volume persistente.
- **Persistenza:** restart revision eseguito, dati conservati.
- **Utente applicativo:** `cinebase` (non root), database `film-api-db`, coerentemente con docker-compose locale.

### Documentazione aggiornata
- `GuidaDeploymentACA.md`: sezione 3 espansa con panoramica, tabella caratteristiche, comandi operativi.
- `PianoDiLavoro.md`, `status.md`, `changelog.md`: aggiornati con esito FASE 9.

### Fix — Salvataggio password MariaDB in `00-variables.ps1`
- Le password generate dal deploy (`MARIADB_ROOT_PASSWORD`, `MARIADB_USER_PASSWORD`) ora vengono salvate automaticamente in `00-variables.ps1` dal script `10-deploy-mariadb.ps1`, pronte per il riuso in FASE 10 (backend/seeder).
- `00-variables.example.ps1`: aggiunta sezione `MARIADB CREDENZIALI (FASE 9)` con placeholder vuoti come template.
- `00-variables.ps1`: popolato con le password reali recuperate dai secret ACA.

## Completato in sessione 2026-05-31 (FASE 8 - Infrastruttura Azure di base)

### Script e documentazione infrastruttura
- Cartella IaC creata come `infra/azure/aca/` (spostata da `azure/aca/` per allinearsi alle best practice, con `infra/` come root per futuri provider cloud).
- `infra/azure/aca/README.md`: overview della struttura, quickstart, risorse create, architettura ACA.
- `infra/azure/aca/00-variables.example.ps1`: template variabili di provisioning con valori di default per RG, ACR, Log Analytics, ACA Environment, Storage, Managed Identity e Image Tag.
- `infra/azure/aca/01-provision-infra.ps1`: script PowerShell idempotente con dry-run, skip image build, skip confirmation, check prerequisiti e riepilogo finale.
- `docs/project/dev_iteration/6/GuidaDeploymentACA.md`: guida operativa completa FASE 8-13 (architettura, provisioning, deploy servizi, troubleshooting).

### Provisioning Azure eseguito
- **Resource Group:** `rg-cinebase-aca` in `italynorth`.
- **ACR:** `crcinebaseaca.azurecr.io` (SKU Basic), con 3 repository: `filmapi`, `cinebase-web`, `cinebase-seeder` (tag `latest`).
- **Log Analytics Workspace:** `log-cinebase-aca`.
- **ACA Environment:** `cae-cinebase`.
- **Storage Account:** `stcinebaseaca` (Standard_LRS) con file share `mariadb-data` (5 GB) e `media-uploads` (5 GB), entrambe associate all'ambiente ACA.
- **Managed Identity:** `id-cinebase-aca` (user-assigned, clientId `e1ab479c-3257-464d-92d0-7626ac19a84e`) con ruolo `AcrPull` su ACR.

### Operazioni collaterali
- Eliminato RG `DotnetDemos` (contenteva ACA Environment `managedEnvironment-DotnetDemos-9da4` e container app `malafronte-api` non più necessari) per superare il limite di 1 ACA Environment per region nella sottoscrizione Azure per studenti.
- Fixato bug script: doppio ACR evitato spostando il check esistenza prima del name uniqueness check.

### Documentazione aggiornata
- `PianoDiLavoro.md`: 18 path `azure/aca/` → `infra/azure/aca/`, stato FASE 8 completata, esito dettagliato.
- `status.md` e `changelog.md`: questa voce.

## Completato in sessione 2026-05-31 (follow-up serale) — Override locale, env completeness, fix social login e cinema preferito

### Override locale `.env.docker` con integrazioni reali
- `.env.docker`: configurato con SMTP Aruba (`noreply@cinebase.it`, porta 465 `SslOnConnect`), Google OAuth, Microsoft OAuth, TMDB token e Stripe test keys. Gmail commentato come alternativa.
- Supporto multi-provider SMTP verificato: Mailpit (dev), Gmail `StartTls:587`, Aruba `SslOnConnect:465` — il codice non ha richiesto modifiche grazie a `SmtpDeliverySettings.ParseSecureSocketOptions`.
- `backend/.env`: Gmail attivo, Aruba commentato. `backend/.env.example`: aggiunti esempi Aruba e SendGrid nella documentazione.

### `docker-compose.yml`: 22 variabili propagate a `filmapi`
- Aggiunte al servizio `filmapi` le variabili Stripe, Google OAuth, Microsoft OAuth, oltre a `GOOGLE_REQUIRE_EMAIL_VERIFIED`, `MICROSOFT_REQUIRE_EMAIL_CLAIM`, rate limiting, TTL token, versioni legali e cleanup intervals che il backend leggeva ma non riceveva.

### Fix social login: ripristinato obbligo privacy e termini
- `backend/FilmAPI/Services/ExternalAuthService.cs`: i nuovi utenti creati via Google/Microsoft non hanno più privacy/termini auto-accettati. Il frontend mostra correttamente l'interstitial con le checkbox obbligatorie.

### Fix cinema preferito: eliminata pre-selezione fantasma
- `my-cinemas.js`, `profilo.js`, `programmazione.js`, `scheda-film.js`: `localStorage` `cb_selected_cinema` ora viene cancellato quando il backend conferma che non c'è un cinema preferito, evitando che valori residui da sessione guest causino pre-selezioni fantasma.

### Verifiche
- `docker compose --env-file ".env.docker.example" --env-file ".env.docker" config`: **OK**, tutte le variabili propagate.
- `docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build`: **OK**, tutti i servizi healthy.
- Invio email via Aruba (`noreply@cinebase.it`): **OK**, email ricevute correttamente.
- Registrazione Google: interstitial legale funzionante. /cinema: nessuna pre-selezione fantasma.

## Completato in sessione 2026-05-31 (follow-up pomeridiano) — Snapshot italiano, pulizia script e sezione comandi Docker

### Ripristino hero landing page
- `frontend/CineBase.Web/wwwroot/index.html`: hero section riportata a sfondo statico Unsplash (`bg-[url('https://images.unsplash.com/photo-1489599849927-2ee91cede3ba?w=1920')] bg-cover bg-center`) rimuovendo i layer `landing-hero-frame`/`backdrop`/`media`/`vignette` con effetto blur e `animate-cinematic-pan` che rendevano l'immagine brutta e quasi invisibile.

### Seeder: titoli dei film in italiano
- `backend/scripts/FilmApiSeeder/Program.cs` `BuildOfflineSnapshotMoviesAsync`: corretto `Title = target.Title.Trim()` → `Title = details.Title.Trim()` per usare il titolo italiano restituito da TMDB (`language=it-IT`) invece del titolo inglese del target di ricerca.
- `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`: snapshot rigenerato con `--refresh-snapshot` — tutti i 50 titoli ora in italiano (es. "Il cavaliere oscuro", "Il padrino", "La città incantata", "Orgoglio e pregiudizio").
- `backend/FilmAPI/wwwroot/media/posters/snapshot/`: poster rigenerati con nomi file derivati dai titoli italiani.

### Catalogo seeder: sostituzioni film
- Rimossi dal catalogo: `Parasite`, `A Quiet Place` (2018), `Povere creature!`, `Cena con delitto - Knives Out`, `Coco`.
- Aggiunti al catalogo: `Joker` (2019), `Forrest Gump` (1994), `Fight Club` (1999), `The Departed` (2006), `Up` (2009).

### Pulizia duplicazione script Docker
- Eliminato `scripts/docker/compose-smoke.ps1`: rimosso per evitare duplicazione di manutenzione; resta solo `scripts/docker/compose-smoke.sh` (Bash).
- Aggiornati tutti i riferimenti documentali in `docs/project/dev_iteration/6/` (InventarioScript, TutorialDebug, StudioDevContainer, PianoDiLavoro), `docs/project/status.md` e `docs/project/changelog.md`.

### Nuova sezione comandi Docker e seeder
- `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`:
  - Aggiunta **Sezione 19 — Guida Rapida Comandi Docker E Docker Compose** (17 sottosezioni): bootstrap da zero, rebuild con volumi, rebuild container singolo, stop/riavvio, ingresso container, log, health check, diagnostica, pulizia, snapshot, debug.
  - Aggiunta **Sezione 19.14 — Seeder: opzioni complete e comportamento** con tabella CLI, regole di combinazione, esempi pratici, variabili d'ambiente e descrizione dettagliata di ciò che accade durante ogni operazione (`--reset-shows`, `--reset-all`, `--refresh-snapshot`, run default).

### Verifiche
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot`: **OK**, 50 film rigenerati.
- `docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force`: **OK**, 50 film, 20 cinema, 83 sale.
- `docker compose --env-file ".env.docker.example" up -d --build`: **OK**, tutti i servizi healthy, poster Joker e Forrest Gump 200 OK.

## Completato in sessione 2026-05-31 — Fix hero cinematografica, Stripe-disabled baseline e copertura smoke

### Ripristino effetto cinematografico hero "In Evidenza"
- `frontend/CineBase.Web/wwwroot/js/pages/home.js` `renderHeroCard`: keyframe `cinematic-pan` ripristinato a `scale(1.25)` costante (commit `02cd0c8`), `blur-sm` (4px, appena accennato), `opacity-70`, `object-center`; rimossi `inset-[-6%] w-[112%] h-[112%]` a favore di `inset-0 w-full h-full`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: keyframe `cinematic-pan` ripristinato a `scale(1.25)` + `translate(-2%/2%)`, durata `12s`, rimosso `translate3d`
- chip categorie sulla hero grande: `bg-white/90 text-gray-900` invece di `bg-brand-surface/80 text-brand-on-surface` — contrasto garantito su sfondo scuro in tema chiaro

### Hero introduttiva landing page animata
- `frontend/CineBase.Web/wwwroot/index.html`: hero section in cima convertita da sfondo statico Unsplash a tre layer animati (`landing-hero-backdrop` blur + `landing-hero-media` nitido + `landing-hero-vignette`) con `animate-cinematic-pan`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: nuove classi `.landing-hero-frame`, `.landing-hero-backdrop`, `.landing-hero-media`, `.landing-hero-vignette` con background-image, filtri, opacità e responsive tuning mobile

### Baseline Stripe disabilitato e smoke esteso
- Aggiunto `stripeCheckoutEnabled` in `/api/config/frontend`, gateway Stripe non fallisce più al bootstrap
- Pagine `pagamento` e `refund-review` degradano con avvisi espliciti senza stack trace raw
- `tests/frontend/docker-compose.smoke.spec.cjs`: riusa o crea ordine pendente reale, verifica hero animata, pagamento Stripe-disabled e refund-review consultabile
- `tests/frontend/browser-audit.spec.cjs`: verifica `#landing-hero-media` e `#landing-hero-backdrop`

### Verifiche
- `docker compose --env-file ".env.docker.example" up -d --build`: **OK**, tutti i servizi healthy
- `npm --prefix frontend/CineBase.Web run test:browser -- --grep "compose smoke|home page renders featured films"` su stack reale: **2/2 PASS**

## Branch di lavoro
- `dev_iteration_6` (corrente — iterazione 6, containerizzazione locale e bootstrap container-aware)
- `main` (baseline principale dopo migrazione `.sln` → `.slnx`, rinomina CineBase e fix test DashboardStats)
- `dev_iteration_5_4` (iterazione 5.4 - ottimizzazione performance frontend, mergiato su main)
- `dev_iteration_5` (iterazione 5 - autenticazione e identità)
- `dev_iteration_5_1` (iterazione 5.1 - MPA SEO-friendly, clean URLs, `/api` namespace)
- `dev_iteration_5_2` (iterazione 5.2 - riallineamento API-first, cleanup compat layer e strategia static-first)

## Pianificazione successiva

- **Iterazione 6** pianificata in `docs/project/dev_iteration/6/PianoDiLavoro.md` (ora estesa con FASE 7.1 su devcontainer, workflow VS Code container-first e runner Playwright containerizzato)
- Chiusura FASE 0 6 in `docs/project/dev_iteration/6/FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md`
- Tutorial auth multi-container, refresh cookie e antiforgery con diagrammi Mermaid compatibili con anteprima in `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`
- Tutorial passo passo del Dockerfile backend FASE 1 in `docs/project/dev_iteration/6/TutorialDockerfileFilmAPI_PassoPasso.md`
- Tutorial passo passo del Dockerfile frontend FASE 2 in `docs/project/dev_iteration/6/TutorialDockerfileCineBaseWeb_PassoPasso.md`
- Tutorial passo passo del Dockerfile seeder FASE 3 in `docs/project/dev_iteration/6/TutorialDockerfileFilmApiSeeder_PassoPasso.md`
- Tutorial passo passo del `docker-compose.yml` FASE 4 in `docs/project/dev_iteration/6/TutorialDockerComposeCineBase_PassoPasso.md`
- Tutorial complementare FASE 6 su modifiche codice container-aware e opzioni operative `docker compose` in `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md`
- Chiusura FASE 7 con report smoke reale in `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md`
- Inventario script/test containerizzati in `docs/project/dev_iteration/6/InventarioScriptTestEVerificheContainerizzate.md`
- Tutorial debug e sviluppo containerizzato con VS Code in `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`, ora esteso come guida operativa principale passo per passo per `devcontainer`, task VS Code, override Compose, debug, smoke e test browser
- Studio di fattibilità e decisioni Dev Containers in `docs/project/dev_iteration/6/StudioDevContainerEWorkflowVSCode.md`
- Smoke versionati FASE 7: `scripts/docker/compose-smoke.sh`, `tests/frontend/docker-compose.smoke.spec.cjs`
- Override compose opzionale senza `seeder` per bootstrap minimale in `docker-compose.no-seeder.yml`
- Override E2E con Playwright containerizzato in `docker-compose.e2e.yml`
- Override debug backend dal devcontainer in `docker-compose.debug.devcontainer-backend.yml`
- Devcontainer condiviso e workflow VS Code versionati in `.devcontainer/devcontainer.json`, `.vscode/tasks.json`, `.vscode/launch.json`, `.vscode/extensions.json`
- Nel tutorial FASE 6 è ora documentato anche lo scenario `no-seeder + OAuth + email reale + TMDB` per import manuale film dal backoffice admin
- Iterazione 5.3 pianificata in `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- Chiusura requisiti e threat model 5.3 in `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- Chiusura FASE 1 5.3 in `docs/project/dev_iteration/5.3/FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`
- Audit sicurezza autenticazione e hardening in `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`
- Tutorial operativo 5.3 con diagrammi Mermaid e glossario in `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`
- Approfondimento flussi auth/API/media e topologie deploy in `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md`
- Proposta tecnica pricing seat-based con `SeatCategory` e listino show in `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`
- Proposta implementation-ready del pricing seat-based in `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`
- Checklist tecnica di implementazione pricing seat-based in `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`
- Review critica preventiva della proposta pricing seat-based in `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`
- Chiusura FASE 2.3.4 - regression suite e documentazione pricing in `docs/project/dev_iteration/5.3/FASE2_3_4_RegressionSuiteDocumentazionePricing.md`
- Chiusura FASE 2.3.5 - distinzione visiva stati mappa posti in `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- Tutorial sulla prenotazione posti con hold immediato, timeout, cleanup backend e confronto pessimista/ottimista in `docs/tutorials/TUTORIAL_PRENOTAZIONE_POSTI_HOLD_PESSIMISTA_CINEBASE.md`
- Tutorial introduttivo su produzione vs preview nei deploy frontend Vercel/Cloudflare in `docs/project/dev_iteration/5.3/TutorialDeployFrontendVercelCloudflare_ProduzioneVsPreview.md`
- Tutorial su frontend ASP.NET Core, reverse proxy e container in `docs/project/dev_iteration/5.3/TutorialFrontendAspNetCoreReverseProxyEContainer_ConcettiEFlussi.md`
- Guida decisionale topologie deploy/auth in `docs/project/dev_iteration/5.3/GuidaDecisionaleTopologieDeployEAuth.md`
- Direzione 5.3 proposta: hardening auth e sicurezza in coerenza con lo standard 5.2, senza reintrodurre proxy applicativo, BFF o sessione server-side; target preferito `access token` in memoria + `refresh token` `HttpOnly`

Nota futura di percorso didattico:

- la containerizzazione locale con `docker compose` e il deployment reale su `Azure Container Apps (ACA)` sono confermati come filone della futura iterazione 6, non come runbook della 5.3.

Riferimenti architetturali 5.2 che restano autorevoli:

- Iterazione 5.2 pianificata in `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- Decisione architetturale 5.2 in `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- Baseline FASE 0 5.2 in `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`
- Contratto runtime e topologie FASE 1 in `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
- Backend canonical-only FASE 2 in `docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md`
- Frontend canonical-only FASE 3 in `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`
- Frontend hosted minimale FASE 4 in `docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md`
- CORS first-class FASE 5 in `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- Contratto runtime API-first FASE 6 in `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
- Allineamenti applicativi e seed post-FASE 6 in `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`
- Deploy recipe Vercel/Cloudflare FASE 7 in `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- Guida operativa deploy Vercel/Cloudflare in `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- SEO/static parity FASE 8 in `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`
- Test automatici e smoke multi-topologia FASE 9 in `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`
- Consuntivo finale e standard API-first FASE 10 in `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- Strategia SEO edge-compatible dettagliata in `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md` e `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- Tutorial di confronto architetturale: `docs/tutorials/TUTORIAL_CONFRONTO_ARCHITETTURA_CINEBASE_API_FIRST_VS_SPA_REACT.md`
- Direzione fissata: target API-first, rimozione completa del compat layer legacy, frontend static-first, backend canonical-only e strategia SEO edge-compatible con `robots.txt`/`sitemap.xml` generati in pipeline, prerender build-time per i detail pubblici e preview deploy `noindex`
- Nota di continuità documentale: le raccomandazioni hosted/proxy raccolte nei documenti 5.1 restano la fotografia corretta dello stato a fine 5.1, ma risultano ora superate come target di progetto dalla pianificazione 5.2

## Pianificazione successiva

- Iterazione 5.4 pianificata in `docs/project/dev_iteration/5.4/PianoDiLavoro.md`
- FASE 1 5.4: caricamento non bloccante pagina `/cinema`

## Stato Iterazione 6 — Containerizzazione e deployment ACA (piano definitivo)

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Analisi architetturale e chiusura decisioni | **Completata** | 2026-05-28 | Deliverable `FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md`; chiusi bootstrap `MigrateAsync()` -> `SeedAsync()` -> readiness, seeder `snapshot/live` env-only, `runtime-config.js` dinamico, email locale `mailpit`, persistenza DB/media e topologia ACA; `Data Protection` e `session affinity` escluse |
| FASE 1 - Dockerfile FilmAPI (backend multistage) | **Completata** | 2026-05-28 | Creati `backend/FilmAPI/Dockerfile` e root `.dockerignore`; build root-based verificata con runtime `aspnet:10.0` non-root (`User 1654`) e porta `8080`. Il `HEALTHCHECK` iniziale su `/api/health/live` è stato poi riallineato in FASE 6 a `http://127.0.0.1:8080/api/health/ready` |
| FASE 2 - Dockerfile CineBase.Web (frontend multistage) | **Completata** | 2026-05-28 | Creato `frontend/CineBase.Web/Dockerfile`; build root-based verificata con stage asset npm/Tailwind e runtime `aspnet:10.0` non-root (`User 1654`) su `8080`. Il probe iniziale su `/` è stato poi riallineato in FASE 6 a `http://127.0.0.1:8080/healthz` con `runtime-config.js` dinamico |
| FASE 3 - Dockerfile FilmApiSeeder (one-shot snapshot/live) | **Completata** | 2026-05-29 | Creati `backend/scripts/FilmApiSeeder/Dockerfile` e `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`; il seeder supporta `SEED_SOURCE_MODE=snapshot` (default, offline) e `live` con `TMDB_BEARER_TOKEN`, non dipende più da repository root o `backend/.env` per il bootstrap containerizzato; il retry DB esplicito è stato completato in FASE 6. Follow-up 2026-05-31: introdotto `--refresh-snapshot` per rigenerare snapshot JSON e poster locali sotto `backend/FilmAPI/wwwroot/media/posters/snapshot/`, così la baseline committata usa trailer reali e copertine offline senza token nel bootstrap standard |
| FASE 4 - docker-compose.yml (5 servizi) | **Completata** | 2026-05-29 | Creato `docker-compose.yml` root-level con `mariadb`, `mailpit`, `seeder`, `filmapi` e `cinebase-web`; volumi named `mariadb-data` e `media-uploads`, porte pubbliche `5000`, `5001`, `8025` e MariaDB non esposto su host. La topologia operativa corrente, riallineata in FASE 6, è `mariadb` healthy -> `filmapi` healthy (`/api/health/ready`) -> `seeder` one-shot -> `cinebase-web` |
| FASE 5 - `.env.docker.example` e normalizzazione configurazione | **Completata** | 2026-05-29 | Creato `.env.docker.example` root-level con baseline locale realmente eseguibile e sezioni per DB, JWT, URL/CORS, seed, email locale, OAuth e Stripe opzionali; `.gitignore` aggiornato per ignorare `.env.docker` ma tracciare `.env.docker.example`; `docker-compose.yml` normalizzato con env residue riallineate a `${VAR:-default}` e strategia di override esplicita via `docker compose --env-file .env.docker.example --env-file .env.docker ...`; `backend/.env.example` allineato a `SEED_SOURCE_MODE`, retry DB e baseline `mailpit`, ora consumati realmente dalla FASE 6 |
| FASE 6 - Adattamento codice per container | **Completata** | 2026-05-29 | Backend container-aware con caricamento `.env` opzionale, bootstrap `MigrateAsync()` -> `DataSeeder.SeedAsync()` con retry e `GET /api/health/ready`; frontend con `runtime-config.js` dinamico e `/healthz`; supporto SMTP locale `mailpit` no-auth/plaintext; provider OAuth esposti solo se configurati; seeder con retry DB. Verifiche eseguite: `dotnet build` **OK**, `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` **577/577 PASS**, `docker compose --env-file .env.docker.example config` **OK**, `docker compose --env-file .env.docker.example up -d --build` **OK**, smoke `health/ready`, `/healthz`, `runtime-config.js`, provider list ed email su Mailpit **OK**; disponibile anche override opzionale `docker-compose.no-seeder.yml` per avvio minimale senza catalogo seedato; tutorial complementare: `TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md` |
| FASE 7 - Test docker-compose e simulazione clone | **Completata** | 2026-05-30 | Smoke end-to-end versionati PowerShell + Bash con porte isolate, report reale clone-and-run, Playwright contro stack compose, persistenza upload, Mailpit, baseline OAuth vuota e reset finale `down -v` + `up -d` verificati; deliverable aggiuntivi: inventario script/test containerizzati e tutorial VS Code. Follow-up 2026-05-31: baseline snapshot rigenerata e riverificata con `docker compose --env-file .env.docker.example up -d --build`, poster statico `200 OK`, smoke browser della scheda film con poster locale + trailer **OK** e compose smoke esteso con verifica reale di hero home animata, pagamento Stripe disabilitato e `refund-review` consultabile senza stack trace raw |
| FASE 7.1 - Devcontainer e workflow VS Code container-first | **Completata** | 2026-05-30 | Devcontainer condiviso validato con `@devcontainers/cli` (.NET 10, Node 20, Docker Compose); task/launch VS Code versionati; override `docker-compose.e2e.yml` con runner Playwright containerizzato same-site (`app.cinebase.test` / `api.cinebase.test`); smoke FASE 7 rieseguito con browser completamente containerizzato **OK**; validator browser matrix verificato **OK** anche nel devcontainer dopo hardening CRLF-safe del rilevamento file modificati; guida operativa principale VS Code/devcontainer ampliata con spiegazione dettagliata di container, file, modalità di lancio, debug e operazioni quotidiane |
| FASE 8 - Infrastruttura Azure di base | **Completata** | 2026-05-31 | Creati `infra/azure/aca/README.md`, `00-variables.example.ps1`, `01-provision-infra.ps1` e `GuidaDeploymentACA.md`; provisioning eseguito: RG `rg-cinebase-aca`, ACR `crcinebaseaca.azurecr.io` con 3 immagini, Log Analytics `log-cinebase-aca`, ACA Environment `cae-cinebase`, Storage `stcinebaseaca` con file share `mariadb-data`/`media-uploads`, Managed Identity `id-cinebase-aca` con AcrPull. Eliminato RG `DotnetDemos` per superare limite 1 ACA Env/region. Cartella IaC spostata in `infra/azure/aca/` |
| FASE 9 - MariaDB su ACA | **Completata** | 2026-05-31 | Container app `mariadb` interna (TCP 3306), storage Azure Files su `/var/lib/mysql`, MariaDB 10.11, DB `film-api-db`, utente `cinebase`. Verificato running, internal-only, persistenza dopo restart. Script deploy `10-deploy-mariadb.ps1` e manifest `10-mariadb.containerapp.yaml` |
| FASE 10 - FilmAPI e seeder su ACA | **Completata** | 2026-06-01 | Backend pubblico `filmapi` (HTTPS, FQDN `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io`), job seeder snapshot (50 film, 20 cinema), volume media-uploads, probe e bootstrap verificati |
| FASE 11 - Frontend su ACA | **Completata** | 2026-06-01 | Frontend pubblico `cinebase-web` (HTTPS, FQDN `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io`), `runtime-config.js` dinamico verso backend, CORS aggiornato |
| FASE 12 - Dominio, email, OAuth e Stripe su ACA | **Completata** | 2026-06-01 | `www.cinebase.it` + `api.cinebase.it` TLS, SMTP Aruba, Google/MS OAuth, Stripe test mode. Fix authority Microsoft, secret Stripe, CORS 500, cleanup Pending. Redirect apex con container nginx. Doc: `FixRedirectApexCinebaseIt.md`, `TutorialDeploymentACAReale_PassoPasso.md` |
| FASE 12.1 - Fix post-deploy: mappa posti e schermo | **Completata** | 2026-06-01 | Mappa posti: layout multi-colonna senza wrap su mobile con scroll orizzontale. Schermo: centrato sulla sala (66.66% larghezza), dentro `.seat-map-layout`, scrolla con la mappa |
| FASE 12.2 - Open Graph e Twitter Card per condivisione social | **Completata** | 2026-06-01 | OG image PNG 512px su 29 pagine HTML. Middleware rewriting URL relativi→assoluti (domain-agnostic). Scheda film: titolo+descrizione+poster via API backend. 17 test backend. Suite **596/596 PASS** |
| FASE 12.3 - Disclaimer banner "app dimostrativa didattica" | **Completata** | 2026-06-01 | Overlay modale al primo accesso. Env var `SHOW_DISCLAIMER=true` su ACA. `disclaimer-banner.js` + CSS. Caricato via `template-loader.js`. Fix linter HTML (`rel=noopener`, `aria-label`) |
| FASE 12.4 - Fix regressioni e deploy aggiornato su ACA | **Completata** | 2026-06-01 | Risolte 3 regressioni: `innerHTML` in `disclaimer-banner.js`, `landing-hero-frame` perso in `index.html`. Backend **596/596 PASS**, frontend **52/52 PASS**. Immagini rebuild/push su ACR, ACA container apps aggiornate, `SHOW_DISCLAIMER` nel YAML template |
| FASE 13 - Test e verifica finale ACA | **Pianificata** | — | Test E2E, resilienza, persistenza, osservabilità |

## Stato Iterazione 5.4

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 1 - Caricamento non bloccante pagina /cinema | **Completata** | 2026-05-25 | `restoreUserLocationFromPreference()` e `loadCinemaList()` ora in parallelo; i cinema appaiono subito, l'ordinamento per distanza arriva dopo se la geolocalizzazione è disponibile |
| FASE 2 - Descrizione espandibile card programmazione cinema | **Completata** | 2026-05-25 | Toggle "Continua a leggere" / "Mostra meno" nelle card show del dettaglio cinema; backend invia descrizione completa senza troncamento a 200 caratteri |

## Stato Iterazione 5.3

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Chiusura requisiti e threat model 5.3 | **Completata** | 2026-05-17 | `FASE0_ChiusuraRequisitiEThreatModel.md`; produzione fissata su `direct-backend` same-site, preview auth-sensitive su `edge-rewrite`, `SameSite=Strict` approvato come target default e HTTPS locale richiesto per la chiusura delle fasi cookie-based |
| FASE 1 - Riduzione superficie XSS e rimozione pattern DOM pericolosi | **Completata** | 2026-05-17 | `FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`; chiusi sink critici, render errore HTML e handler inline dei flussi principali; validazione finale chiusa con guardrail FE17, matrice pagina/stati/test su **48/48** file pagina modificati, `FrontendHostedSmokeTests` a **33/33 PASS** e browser audit Playwright/Edge a **33/33 PASS** |
| FASE 2 - Security headers, CSP e dipendenze terze | **Completata** | 2026-05-18 | Header verificabili su host ASP.NET ed edge/static, asset UI localizzati (`tailwind.css`, Inter, Font Awesome), CSP enforced/report-only riallineate senza CDN remoti e senza `unsafe-inline` lato `style-src`; verifica finale 2026-05-19: build asset OK, grep strutturali puliti, browser audit **33/33 PASS** e smoke hosted **33/33 PASS** |
| FASE 2.1 - Bugfix applicativi post-hardening frontend | **Completata** | 2026-05-19 | Dashboard admin riallineata ai prossimi show con paginazione sintetica e rimozione placeholder vuoti; CRUD admin (`cinema`, `categorie`, `registi`, `films`, `sale`, `shows`) hardenizzate con binding click diretti; checkout Stripe hosted non più bloccato indefinitamente in `CheckoutInProgress` dopo abbandono/scadenza, con messaggi esito espliciti sul rilascio posti |
| FASE 2.2 - Fix UX auth post-verifica email | **Completata** | 2026-05-20 | UX pubblica di `/registrati` e `/accedi` riallineata: modale di conferma registrazione visibile senza scroll, notice auth ad alto contrasto light/dark, feedback esplicito sul reinvio link e fix CSS perché `hidden` non venga sovrascritta dalle classi custom |
| FASE 2.3.0 - Chiusura modello pricing per tipologia posto | **Completata** | 2026-05-20 | Decisione documentale chiusa: categorie `Platea/Galleria/Vip/Access`, default `base/base/+20%/-20%`, mapping marker esistenti e separazione esplicita tra listino base e futuro layer sconti |
| FASE 2.3.1 - Modello dati e migrazione listino show | **Completata** | 2026-05-20 | `SeatCategory` enum, `ShowSeatPrice` entità, snapshot hold, migration schema + migration dati di backfill; `ShowService`, `SeatHoldService`, `CheckoutService`, `BigliettoService`, `PagamentoService` riallineati; DTO estesi; suite **456/456 PASS** |
| FASE 2.3.2 - CRUD show admin e rigenerazione programmazione | **Completata** | 2026-05-20 | Modale show admin con 4 input listino (Platea/Galleria/Vip/Access), tabella con range `da X a Y` e policy centralizzata condivisa con il seeder; follow-up review chiuso con fix su payload parziali/default, update di `Prezzo Base` che rigenera i prezzi default-derived senza perdere gli override custom e rerun seeder che riallinea sempre `ShowSeatPrice`; regressioni mirate backend **34/34 PASS** e browser **1/1 PASS** |
| FASE 2.3.3 - Checkout, ordini, ticket e frontend prenotazione | **Completata** | 2026-05-20 | Seat map e totale ordine passano da prezzo unico show-wide a prezzo reale per posto, con snapshot su hold per congelare il prezzo durante il flusso; follow-up chiuso su range pubblico calcolato dai posti reali, caso `€0` e, il 2026-05-21, su resume ordine pendente, riallineamento `HeldByMe`/riepilogo, rilascio corretto dei posti rimossi e fix del timeout immediato causato da `ScadeAtUtc` non normalizzato come UTC |
| FASE 2.3.4 - Regression suite e documentazione pricing | **Completata** | 2026-05-20 | Test e documentazione consolidano il nuovo listino base e lasciano esplicito il confine rispetto a future campagne sconto, coupon e loyalty. Deliverable: `FASE2_3_4_RegressionSuiteDocumentazionePricing.md`, 14 nuovi test, guardrail FE18. Suite backend: **476/476 PASS**. Follow-up 2026-05-21: browser audit Playwright **34/34 PASS**, `PG22` rafforzato sul range atteso, `FilmApiSeeder --reset-all --force` stabilizzato end-to-end e nuovo guardrail `CH29` sul timestamp UTC della seat map |
| FASE 2.3.5 - Distinzione visiva stati mappa posti | **Completata** | 2026-05-21 | La piantina pubblica `/prenotazione/posti/{showId}` usa ora colori ad alto contrasto in light/dark per `Disponibile`, `Riservato in attesa` e `Venduto`, con simboli grafici distinti per hold e venduto, marker accessibilità compatibile con tutti gli stati e nuovo guardrail browser sul rendering; browser audit Playwright completo **34/34 PASS** |
| FASE 3 - Hardening backend auth, segreti, log e token storage | **Completata** | 2026-05-21 | Chiusi fail-fast su `JWT_SECRET` con validazione all'avvio, `EnableSensitiveDataLogging()`/`EnableDetailedErrors()` solo in `Development`, refresh token hashed con backfill legacy safe, `ClockSkew=TimeSpan.Zero` e logout riallineato alla revoca server-side; suite backend completa **483/483 PASS** |
| FASE 4 - Migrazione auth a memoria + cookie HttpOnly | **Completata** | 2026-05-21 | Access token solo in memoria, refresh token via cookie `HttpOnly` host-only `SameSite=Strict` su `/api/auth`, `credentials: include` limitato agli endpoint auth cookie-based, guard `Origin/Referer` su refresh/logout, CORS con credenziali; follow-up bugfix su redirect loop pagine protette con `Auth.whenReady()` e nuovi test cookie-only Playwright. Regressioni backend: **111/111 PASS** subset auth; browser audit: **37/37 PASS** |
| FASE 5 - Test automatici, smoke multi-topologia e checklist finale | **Completata** | 2026-05-22 | 8 nuovi test (A15 + FE19 + AL1-AL6); suite backend **493/493 PASS**; deliverable `FASE5_TestAutomaticiSmokeMultiTopologiaEChecklistFinale.md` con checklist produzione/preview |
| FASE 5.1 - Fix UX modale copertina film admin | **Completata** | 2026-05-23 | Anteprima e URL copertina editabile nei modali Aggiungi/Modifica Film di `/admin/films`; risolta ambiguità tra upload file e URL manuale; bugfix: il pulsante "Rimuovi copertina" ora funziona anche dopo input manuale dell'URL (registrato listener all'avvio); nuovo test Playwright `filmsAdminCoverPreview`; browser audit **39/39 PASS** |
| FASE 5.2 - Batch planner show multi-sala | **Completata** | 2026-05-23 | Planner modale con griglia per-sala (slot 10 min), occupancy API con tooltip film sugli slot occupati, validazione sovrapposizione completa, supporto fasce notturne, per-room pricing override, cancellazione rapida dal planner con modale conferma in stile sito; fix timezone per orari CEST; 7 nuovi test backend (SH29-SH35) per occupancy e batch planner, 1 nuovo test Playwright `showsAdminPlanner`; suite backend **500/500 PASS**, browser audit **39/39 PASS** |
| FASE 5.3 - Fix orari UTC su PDF, email e frontend | **Completata** | 2026-05-23 | Correzione sistematica della gestione date UTC nell'intero codice: `ShowDateTimeFormatter` ripristina conversione UTC→Europe/Rome per PDF/email biglietti; ~30 `new Date(campoUtc)` in 13 file JS migrati a `parseUtcDateTime`; planner batch: confronto occupancy/slot UTC corretto; `parseUtcDate` duplicato rimosso da `acquista.js`; bug latente in `prepare-edge-deploy.mjs` fixato; unit test `parseUtcDateTime` (10 suite) + browser audit test con stringhe bare-UTC (senza `Z`); suite backend **500/500 PASS**, browser audit **40/40 PASS** |
| FASE 5.4 - Pagina impostazioni piattaforma e parametri globali configurabili | **Completata** | 2026-05-23 | Nuova pagina `/admin/settings` con form per prezzo base default, buffer planner, sovrapprezzo VIP e sconto Access; backend `PlatformSettings` con modello, servizio, endpoint API e migrazione; pricing seat-based reso configurabile da DB; planner show ora carica i default dalle impostazioni; 9 test backend (SET1-SET9) + test Playwright + matrix; icona ingranaggio sidebar admin ora funzionale |
| FASE 5.5 - Fix paginazione `/admin/shows` con range date e default da oggi | **Completata** | 2026-05-23 | Sostituito filtro data singolo con range `dateFrom`/`dateTo` (backend + frontend); `filter-date-from` pre-popolato alla data odierna per default (~800 pagine ridotte a poche decine); rimossa `innerHTML =` da `settings.js` (usa `createElement` + `createTextNode`); backend **509/509 PASS** |
| FASE 5.6 - Modello FilmStatus, migrazione, DTO e servizio backend | **Completata** | 2026-05-23 | Enum `FilmStatus` (InArrivo/InCartellone/FuoriCartellone), colonna `TmdbId` con indice univoco, migrazione EF con backfill SQL, DTO estesi, `GET /films?stato=`, default create `InArrivo`, auto-transizione `InArrivo→InCartellone` in `ShowService`, seeder valorizza `TmdbId` e `Stato`; suite backend **509/509 PASS** |
| FASE 5.7 - Programmazione pubblica con FilmStatus | **Completata** | 2026-05-23 | Tab `uscita` → `Stato = InArrivo` (non più `DataRilascio+14gg`); tab `tutti` esclude `FuoriCartellone`; query principale filtrata |
| FASE 5.8 - Frontend admin films: colonna stato, filtro e 3 nuovi campi form | **Completata** | 2026-05-23 | Colonna "Stato" con badge colorato; filtro per stato; form edit con `DescrizioneLunga`, `CastText`, `DataRilascio` e dropdown `Stato` |
| FASE 5.9 - Dropdown film, fix Vai agli show, dashboard, seeder e regista delete | **Completata** | 2026-05-23 | Dropdown `/admin/shows` filtrano `InCartellone` + toggle `InArrivo`; fix scroll "Vai agli show"; dashboard contatori per stato; seeder `--film-status` e `TmdbId`; messaggio esplicito eliminazione regista con film |
| FASE 5.10 - Import film da TMDB con modale ricerca autocomplete | **Completata** | 2026-05-24 | `TmdbClient` spostato in FilmAPI; servizio `TmdbImportService` (search/preview/import); endpoint `GET /tmdb/search`, `GET /tmdb/movie/{id}`, `POST /tmdb/import/{id}`; modale frontend con debounce 300ms, risultati, preview e import one-click |
| FASE 5.11 - Test automatici per FASE 5.6–5.10 | **Completata** | 2026-05-24 | 22 nuovi test backend (`FilmIntegrationTests` FI1-FI9, `TmdbIntegrationTests` TM1-TM7d, `ProgrammazioneIntegrationTests` PG23-PG24); `TmdbId` duplicate validation in `FilmService.CreateAsync` con 409 nei film CRUD; fake `ITmdbImportService` nel test factory; TMDB mock routes in Playwright con supporto `?stato=`; 4 nuovi test browser + 6 nuovi gruppi matrix; suite **533/533 PASS** |
| FASE 5.12 - Hardening flag `IsAttiva` su Sala: bloccare show e prenotazioni in sale disabilitate | **Completata** | 2026-05-24 | `ShowService`/`SeatHoldService` bloccano sale non attive (400/410); schedule pubbliche filtrate (`sala.IsAttiva`); endpoint `GET /sale/{id}/show-count`; modale conferma disabilitazione con conteggio show futuri; riattivazione immediata; icona warning su show in sale disabilitate; colonna stato in tabella sale; 8 nuovi test backend (S24-S31) + 1 test Playwright; suite **541/541 PASS**, browser **46/46 PASS** |
| FASE 5.13 - Riorganizzazione pagina admin registi: filtro In cartellone, dropdown funzionante e modale film | **Completata** | 2026-05-24 | Default mostra solo registi di film `InCartellone`. Dropdown ordinamento con `value` funzionante (`cartellone`/`recenti`/`nome_az`/`piu_film`). Modale elenco film con titolo, anno, stato (badge). Backend: `GetPagedAsync` con `sort`+`filmStato`, `FilmCount` server-side, `CreatedAtUtc` su Regista con migrazione+backfill, `RegistiRecentiGiorni` su PlatformSettings. Frontend: dropdown wiring, search+sort+filtro combinati. Suite backend **541/541 PASS**, browser **46/46 PASS** |
| FASE 5.14 - Dashboard admin: fix icone, grafici incassi e classifica film | **Completata** | 2026-05-24 | Fix icone Registi e Proiezioni Oggi (classi Tailwind non valide). Nuova sezione incassi con Chart.js: 5 card (corrente+precedente con delta %), grafico barre mensile/settimanale con cumulato e zoom/pan, esportazione PNG/CSV, selettore cinema, classifica film top 10 con dropdown periodo indipendente. Nuovo `DashboardStatsService` backend con calcoli UTC. 10 test backend (DS1-DS10) + Playwright. Suite backend **551/551 PASS**, browser **46/46 PASS** |
| FASE 5.15 - Test automatici per FASE 5.13–5.14 | **Completata** | 2026-05-24 | `RegistaIntegrationTests` (RG1-RG9): filtro InCartellone, sort recenti/nome-az/piu-film, search+stato combinati, film list modale, FilmCount, no-cartellone vuoto. Playwright: nuovo test registi filter/sort/modal. Matrix: +6 stati `/admin/registi`, +4 stati `/admin`. Suite backend **560/560 PASS**, browser **47/47 PASS** |
| FASE 5.16 - Hardening transizione FuoriCartellone: bloccare show su film rimossi dal cartellone | **Completata** | 2026-05-24 | ShowService/SeatHoldService bloccano create/update/plan/seatmap per film FuoriCartellone (400/410). FilmService.UpdateAsync restituisce 409 con `SHOW_ATTIVI` se show futuri senza `forceFuoriCartellone`. Nuovo `GET /films/{id}/show-count`. Frontend: modale conferma con conteggio show e re-invio con force. 6 test backend (FI10-FI15). Suite **566/566 PASS** backend, **47/47 PASS** browser |
| FASE 5.17 - Fix UX: trama espandibile, favicon, paginazione account, search icon | **Completata** | 2026-05-24 | Trama scheda film con toggle "Continua a leggere" / "Mostra meno". Favicon SVG ciak brand-gold su 28 shell HTML. Paginazione ordini/biglietti già presente in profilo (PROFILE_PAGE_SIZE=5). Input search admin: `pl-10` per evitare overlap icona lente. Suite: **566/566 PASS** backend, **47/47 PASS** browser |
| FASE 5.18 - Migrazione .NET 9 → .NET 10 (Percorso A) | **Completata** | 2026-05-24 | Cambio TFM `net10.0` su 4 progetti senza upgrade package (Pomelo 9.0.0 bloccato su EF Core 9.x). Fix CS0433: `WebApplicationFactory<FilmDbContext>`. Warning CS8602 → null check espliciti. Build: 0 Warning, 0 Error. Documento: [MigrazioneDotNet9To10.md](MigrazioneDotNet9To10.md) |
| FASE 5.19 - Algoritmo featured films e fix layout index.html | **Completata** | 2026-05-24 | `home.js` algoritmo rifatto: 3 API calls parallele (InCartellone + InArrivo + shows con `dateFrom`), `buildFeaturedSelection` distingue per stato (fino a 3 InCartellone + 2 InArrivo), badge "In Evidenza"/"In Arrivo" su stato film. `index.html` layout `flex flex-col`, `styles.css` nuove classi hero/side-card responsive + blur fill cinematico |

## Completato in sessione 2026-05-24 (FASE 5.19 - Algoritmo selezione film in evidenza e layout home page)

### Algoritmo featured selection
- `frontend/CineBase.Web/wwwroot/js/pages/home.js` `loadFeaturedFilms()`: 3 chiamate API in parallelo — `getFilms({ stato: 'InCartellone' })`, `getFilms({ stato: 'InArrivo' })`, `getShows({ dateFrom: todayISO, pageSize: 300 })`; aggiunto helper condiviso `unpack(response)`
- `home.js` `buildFeaturedSelection(inCartellone, inArrivo, shows)`: separazione per stato film (InCartellone con score da show count entro 7 giorni, InArrivo per data di rilascio), composizione mista (fino a 3 InCartellone + 2 InArrivo) con riempimento incrociato
- `home.js` `renderHeroCard` e `renderCompactCard`: badge derivati da `film.stato` ("In Evidenza" / "In Arrivo" / "Top della Settimana") invece della vecchia logica basata su score

### Layout index.html e stili CSS
- `frontend/CineBase.Web/wwwroot/index.html`: `#featured-grid` da `grid lg:grid-cols-3` a `flex flex-col gap-6`; card compatte su `grid sm:grid-cols-2 lg:grid-cols-4`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: nuove classi `.featured-hero-card` (responsive: `h-[121vw]`, `min-h-[420px]`, `lg:h-[720px]`), `.featured-side-card` (responsive: `h-[140px]` → `lg:h-[154px]`), `.animate-cinematic-pan` (keyframe `scale(1.25)` con `translate`)
- `home.js` `renderHeroCard`: aggiunto `<img>` blur fill (`blur-2xl opacity-40 animate-cinematic-pan`) per eliminare barre nere laterali su immagini non 16:9

### Documentazione
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: aggiunta FASE 5.19 con Scopo, Problemi originali, Attività, Esito e File modificati
- `docs/project/changelog.md`: voce 2026-05-24 FASE 5.19 con dettagli algoritmo, layout, CSS

## Completato in sessione 2026-05-23 (FASE 5.2 - Batch planner show multi-sala)

### Batch planner multi-sala
- `frontend/CineBase.Web/wwwroot/shows.html` e `js/pages/shows.js`: modale "Pianifica Show" con selezione film, cinema, sale multiple, range date, buffer, prezzo base, percentuali Vip/Access e griglia per-sala con slot ogni 10 minuti
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getShowsOccupancy` e `planBatchShows`
- `backend/FilmAPI/DTO/ShowDTO.cs`: `ShowOccupancyDTO`, `OccupiedSlotDTO`, `BatchShowPlanRequestDTO`, `BatchShowEntryDTO`, `BatchShowPlanResultDTO`, `BatchShowConflictDTO`
- `backend/FilmAPI/Services/ShowService.cs`: `GetOccupancyAsync` e `PlanShowsAsync` con controllo sovrapposizione
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: `GET /shows/occupancy` e `POST /shows/batch`

### Tooltip film e cancellazione rapida
- `OccupiedSlotDTO` include `FilmTitolo`; `GetOccupancyAsync` carica `.Include(s => s.Film)`
- Gli slot occupati nel planner mostrano tooltip con titolo del film e orario; click apre modale di conferma in stile sito per cancellare lo show e liberare lo slot

### Fix timezone e orari
- `utils.js`: `parseUtcDateTime` forza interpretazione UTC anche quando il backend serializza senza suffisso `Z`
- Rimosso limite mezzanotte artificiale nel planner

### Test aggiunti in questa sessione
- **Backend** (`tests/backend/Integration/ShowIntegrationTests.cs`): 7 nuovi test per occupancy e batch planner:
  - `SH29_GetOccupancy_ReturnsOccupiedSlots`, `SH30_GetOccupancy_EmptyWhenNoShows`, `SH31_PlanShows_CreatesMultipleShows`, `SH32_PlanShows_DetectsOverlapWithExisting`, `SH33_PlanShows_DetectsInternalOverlap`, `SH34_PlanShows_RequiresAdminOrPowerUser`, `SH35_GetOccupancy_UnknownSala_ReturnsBadRequest`
- **Frontend** (`tests/frontend/browser-audit.spec.cjs`): 2 nuovi test:
  - `shows admin planner supports multi-sala grid, slot selection and batch submit` (FASE 5.2)
  - `films admin cover preview supports URL input, file preview and remove` (FASE 5.1 — bugfix listener "Rimuovi copertina" incluso)
- **Frontend mock** (`tests/frontend/browser-audit.spec.cjs`): aggiunte route mock per `GET /shows/occupancy` e `POST /shows/batch` con logica di sovrapposizione completa
- **Frontend matrix** (`tests/frontend/browser-audit.matrix.cjs`): aggiornata con `showsAdminPlanner` e `filmsAdminCoverPreview`

### Verifiche finali
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **500/500 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **39/39 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

## Pianificazione in corso — 2026-05-23 (FASI 5.6–5.12)

Le fasi 5.6–5.12 sono state pianificate nel dettaglio in `docs/project/dev_iteration/5.3/PianoDiLavoro.md`. Riassumono il lavoro di analisi e progettazione su:

- **Ciclo di vita film**: enum `FilmStatus` (InArrivo/InCartellone/FuoriCartellone), colonna `TmdbId`, migrazione backfill, auto-transizione `InArrivo→InCartellone` alla creazione del primo show
- **Allineamento form admin con seeder TMDB**: 3 nuovi campi nel modale CRUD (`DescrizioneLunga`, `CastText`, `DataRilascio`)
- **Import da TMDB**: modale con ricerca autocomplete, preview dettaglio, import one-click con tutti i metadati
- **Dropdown e UX**: dropdown film in `/admin/shows` filtrano `InCartellone`; fix pulsante "Vai agli show" su scheda film (già applicato); messaggio esplicito eliminazione regista con film associati
- **Sala**: hardening flag `IsAttiva` (oggi puramente cosmetico) per bloccare show, seat map e prenotazioni in sale disabilitate; modale conferma; riattivazione immediata
- **Test**: ~25 nuovi test backend, 4 nuovi test Playwright, matrix estesa

### Fix già applicati in questa sessione
- `scheda-film.js` + `scheda-film.html`: pulsante "Vai agli show" ora scrolla alla prima sezione visibile (non solo `#shows-section` che può essere `display: none`)
- `PianoDiLavoro.md`: ristrutturata la FASE 5.6 originale in 7 sotto-fasi (5.6–5.12) con ~100 task dettagliati

## Completato in sessione 2026-05-23 (FASE 5.5 - Fix paginazione `/admin/shows` con range date e default da oggi)

### Filtro date a range (dateFrom/dateTo)
- `backend/FilmAPI/Services/ShowService.cs` e `IShowService.cs`: `GetPagedAsync` usa `dateFrom` (>=) e `dateTo` (<+1) indipendenti, ciascuno opzionale
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: `GET /shows` accetta `dateFrom`/`dateTo` al posto di `date`
- `frontend/CineBase.Web/wwwroot/shows.html`: "Data Da" + "Data A" al posto dell'input singolo; griglia `lg:grid-cols-5`
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getShows` invia `dateFrom`/`dateTo`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: `filter-date-from` pre-popolato alla data odierna in `setupFilters()`; `loadShows()` invia entrambi i campi
- `tests/frontend/browser-audit.spec.cjs`: `filterShows` mock aggiornato per `dateFrom`/`dateTo`

### Fix `innerHTML` in `settings.js`
- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`: stato di salvataggio pulsante ora usa `createElement('i')` + `appendChild` + `createTextNode` invece di `innerHTML =`

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **509/509 PASS, 0 FAIL, 0 SKIP**

## Completato in sessione 2026-05-23 (FASE 5.4 - Pagina impostazioni piattaforma)

### Pagina impostazioni e parametri globali
- Nuova pagina `/admin/settings` con form per prezzo base default (8.50 EUR), buffer planner (15 min), sovrapprezzo VIP (20%) e sconto Access (20%)
- `backend/FilmAPI/Model/PlatformSettings.cs`: entità singleton (Id=1)
- `backend/FilmAPI/Services/PlatformSettingsService.cs`: `IPlatformSettingsService` con `GetAsync()`/`UpdateAsync()`
- `backend/FilmAPI/Endpoints/AdminSettingsEndpoints.cs`: `GET/PUT /api/admin/settings` (AdminOnly) con validazione input
- `backend/FilmAPI/Data/DataSeeder.cs`: `SeedPlatformSettingsAsync` rispetta `DEFAULT_TICKET_PRICE` da env
- Migrazione EF `AddPlatformSettings` creata e applicata al database

### Pricing reso configurabile
- `ShowSeatPricingPolicy`: metodi `BuildDefaults`/`BuildDefaultForCategory`/`BuildResolvedPriceMap` accettano `vipPercent`/`accessPercent`
- `ShowService`: iniettato `IPlatformSettingsService`; `CreateAsync` e `PlanShowsAsync` usano `settings.DefaultBaseTicketPrice` (non più hardcoded `10m`)

### Frontend
- `settings.html` + `js/pages/settings.js`: nuova pagina admin con form, validazione client e toast feedback
- `admin-shell.js`: icona ingranaggio → `/admin/settings` (con `data-admin-roles="admin"`)
- `shows.js`: planner carica default da `PlatformSettings` via `loadPlanSettings()`
- `api.js`: `getSettings()` e `updateSettings()`
- `frontend/CineBase.Web/Program.cs`: registrata route `/admin/settings`; `routes.js`, `route-guard.js`, `template-loader.js` aggiornati

### Fix spaziatura mobile menu
- `template-loader.js` e `navbar-landing.html`: `space-y-1` → `space-y-4` nel container navigazione mobile
- `styles.css`: regola `#mobile-menu .btn-outline-brand:not(.hidden), #mobile-menu .btn-gold:not(.hidden)` con `display: block; width: 100%`

### Test aggiunti
- **Backend**: `SettingsIntegrationTests.cs` — 9 test (SET1-SET9): GET default, PUT update, validazione 400, RBAC 401/403, persistenza
- **Frontend**: mock `state.settings` + test `admin settings page loads and saves platform configuration`
- **Matrix**: `/admin/settings` 2 stati coperti al 100%

### Verifiche
- `dotnet test --filter "SettingsIntegrationTests"`: **9/9 PASS**
- `npm run test:browser:matrix`: **passed** (`/admin/settings` 100%)

## Completato in sessione 2026-05-23 (FASE 5.3 - Fix orari UTC su PDF, email e frontend)

### Analisi e root cause
- Il database memorizza `StartAtUtc` effettivamente in UTC (convertito dal frontend via `.toISOString()`), non come wall-clock locale come erroneamente ipotizzato dal commento precedente
- `ShowDateTimeFormatter.Format()` era stato "fixato" per rimuovere la conversione di timezone (causando lo slittamento 20:15→22:15), ma questo ha rotto il caso reale in cui il valore è UTC: il PDF mostrava l'orario UTC invece di quello locale (es. 12:45 invece di 14:45)

### Fix backend — `ShowDateTimeFormatter.cs`
- Ripristinata conversione UTC → Europe/Rome per PDF ed email biglietti
- Risoluzione cross-platform del timezone: prova IANA `Europe/Rome` (Linux), poi Windows `W. Europe Standard Time`, fallback su ricerca per offset UTC+1 con DST
- Seed data `TicketIntegrationTests.cs`: valori `StartAtUtc` corretti da wall-clock 20:15 a UTC 18:15 (= 20:15 Italy CEST); assertion PDF invariata

### Fix frontend — `parseUtcDateTime()` su tutte le pagine
- **13 file JS** aggiornati (~30 occorrenze di `new Date(campoUtc)` → `parseUtcDateTime(campoUtc)`):
  - `esito-acquisto.js` (2), `pagamento.js` (1), `home.js` (3), `dashboard.js` (3)
  - `validazione-biglietti.js` (3), `refund-review.js` (2), `profilo.js` (7)
  - `my-cinemas.js` (1), `utenti.js` (2), `programmazione.js` (1), `scheda-film.js` (1)
  - `shows.js` (6 — planner grid: `isSlotOccupied`, `getExistingOccupant`, `togglePlanSlot`, sorting, display)
- `acquista.js`: `parseUtcDate` duplicato rimosso e sostituito da `parseUtcDateTime`
- `prepare-edge-deploy.mjs`: `formatDateTime()` (codice morto) fixato con pattern `parseUtcDateTime`

### Nuovi test
- `tests/frontend/unit/parse-utc-datetime.test.cjs`: **10 suite di test** che verificano parsing UTC bare-ISO, regressione `new Date()` vs `parseUtcDateTime()`, tutti i campi UTC del backend reale
- `tests/frontend/browser-audit.spec.cjs`: nuovo test `utc date handling displays correct time across dashboard and profilo with bare UTC strings` che mocka risposte API **senza suffisso Z** (simulando il backend reale) e verifica formattazione date su dashboard e profilo
- `tests/frontend/browser-audit.matrix.cjs`: aggiunto `utcDateHandling` con stati `utc-date-display` su `/admin` e `/account`

### Verifiche finali
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **500/500 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **40/40 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/unit/parse-utc-datetime.test.cjs`: **10/10 PASS**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

## Completato in sessione 2026-05-22 (FASE 5 - Test automatici, smoke multi-topologia e checklist finale)

### Nuovi test backend e guardrail
- `tests/backend/Integration/AuthIntegrationTests.cs`: aggiunto `A15_LoginCookie_DoesNotIncludeSecureFlag_InDevelopment` per verificare che il flag `Secure` sia condizionato dall'ambiente (`!isDevelopment`), coprendo l'ultimo gap sui cookie flags (HttpOnly e SameSite già testati da A13).
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE19_SourceGuards_BlockInlineEventHandlerRegression` per bloccare la ricomparsa di handler inline event (`onclick=`, `onchange=`, `onload=`, `onsubmit=`, `onerror=`, `oninput=`, `onfocus=`, `onblur=`) nelle shell HTML. Completa la triade di guardrail sorgente: FE16 (style inline/CSP), FE17 (innerHTML sink) e FE19 (handler inline HTML).
- `tests/backend/Integration/AuthLifecycleSmokeTests.cs`: nuova classe dedicata con 6 test (AL1-AL6) che coprono l'intero ciclo di vita auth in modalità cookie `HttpOnly`: refresh token rotation, logout idempotente, cookie scaduto, Origin/Referer CSRF guard, accesso non autenticato e assenza di `refreshToken` nel body JSON.

### Deliverable e checklist finale
- `docs/project/dev_iteration/5.3/FASE5_TestAutomaticiSmokeMultiTopologiaEChecklistFinale.md`: nuovo deliverable che consolida la copertura test 5.3, elenca i 19 guardrail automatici per produzione `direct-backend` (12 verifiche) e preview `edge-rewrite` (7 verifiche), e riepiloga lo stato finale della suite.
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: FASE 5 marcata completata con sezione Esito e riferimento al nuovo deliverable.
- `docs/project/changelog.md`: aggiunta voce 2026-05-22 con riepilogo dei nuovi test, guardrail e documentazione.

### Verifiche finali
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **493/493 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthLifecycleSmokeTests" --verbosity minimal`: **6/6 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests.A15" --verbosity minimal`: **1/1 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests.FE19" --verbosity minimal`: **1/1 PASS**.

## Completato in sessione 2026-05-21 (FASE 4 - Follow-up redirect loop pagine protette)

### Fix race condition restore sessione via cookie
- `frontend/CineBase.Web/wwwroot/js/auth.js`: aggiunto `Auth.whenReady()` che restituisce una promise risolta dopo il tentativo di restore sessione iniziale; l'evento `auth:ready` viene ora emesso solo dopo il restore, non più in modo immediato
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`, `profilo.js`, `pagamento.js`, `esito-acquisto.js`: aggiunto `await (Auth?.whenReady?.() || Promise.resolve())` prima del controllo `isLoggedIn()`, così il restore silenzioso via cookie ha il tempo di completarsi prima di decidere il redirect a login
- `tests/frontend/browser-audit.spec.cjs`: aggiunta `seedCookieOnlyAuth(...)` per il seed con solo cookie valido e `cb_user` ma senza access token in memoria; aggiunti 3 nuovi test:
  - `protected pages restore session from cookie and render without redirect loop`: navigazione su `/account` con solo cookie valido -> pagina profilo renderizzata senza loop
  - `acquista restores session from cookie and renders seat map`: navigazione su `/prenotazione/posti/100` con solo cookie valido -> seat map visibile senza redirect
  - `expired cookie on protected route redirects to login`: cookie scaduto su `/account` -> redirect a `/accedi?redirect=%2Faccount`

**Verifiche**:
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js && node --check frontend/CineBase.Web/wwwroot/js/api.js && node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests" --verbosity minimal`: **111/111 PASS**.
- `npm run test:browser -- browser-audit.spec.cjs` in `frontend/CineBase.Web`: **37/37 PASS**.

### Test e harness
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: il client di integrazione conserva ora correttamente i cookie `Set-Cookie`/`Cookie` anche con il prefix canonical `/api`, grazie all'ordine corretto degli handler.
- `tests/backend/Integration/AuthIntegrationTests.cs`, `ExternalAuthIntegrationTests.cs`, `ApiCanonicalNamespaceIntegrationTests.cs`, `AdminUserSecurityIntegrationTests.cs`, `PasswordCredentialsIntegrationTests.cs`, `CorsConfigurationIntegrationTests.cs`: suite riallineata al contratto cookie-based, a `Origin/Referer`, all'assenza di `refreshToken` nel body JSON e a `Access-Control-Allow-Credentials: true`.
- `tests/frontend/browser-audit.spec.cjs`: mock auth riallineati a `Set-Cookie`, refresh via cookie, access token solo in memoria, seed browser senza token persistiti in `localStorage` e CORS mock compatibile con `credentials: include`.

**Verifiche**:
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js && node --check frontend/CineBase.Web/wwwroot/js/api.js && node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests" --verbosity minimal`: **111/111 PASS**.
- `npm run test:browser -- browser-audit.spec.cjs` in `frontend/CineBase.Web`: **34/34 PASS**.

## Completato in sessione 2026-05-21 (FASE 3 - Hardening backend auth, segreti, log e token storage)

### Backend auth, segreti, log e token storage
- `backend/FilmAPI/Services/JwtAuthSettings.cs` e `backend/FilmAPI/Program.cs`: il backend fallisce ora in avvio se `JWT_SECRET` manca, è placeholder o è troppo corto; `JWT_ISSUER`/`JWT_AUDIENCE` restano configurabili, mentre la validazione JWT usa `ClockSkew = TimeSpan.Zero` per allinearsi alla semantica client
- `backend/FilmAPI/Program.cs`: EF Core abilita `LogTo(Console.WriteLine, ...)`, `EnableSensitiveDataLogging()` e `EnableDetailedErrors()` solo in `Development`, chiudendo il leakage non necessario su staging/prod
- `backend/FilmAPI/Services/AuthService.cs` e `backend/FilmAPI/Services/ExternalAuthService.cs`: login locale e social generano ora refresh token raw solo per la risposta al client, ma persistono nel DB esclusivamente l'hash SHA-256; `refresh` e `logout` confrontano hash a riposo con rollout legacy sicuro anche per token raw già esistenti
- `backend/FilmAPI/Data/DataSeeder.cs`: aggiunto backfill automatico dei refresh token legacy ancora persistiti in chiaro, così i database locali esistenti vengono riallineati senza reset manuale
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: `POST /auth/logout` non dipende più da un bearer `Authorization` che il frontend non inviava; la revoca server-side del refresh token torna quindi affidabile anche nel flusso attuale pre-cookie
- `backend/FilmAPI/Services/AccountEmailService.cs` e `backend/FilmAPI/Services/AuthService.cs`: ridotto il rumore sensibile nei log, rimuovendo email/IP impropri dai warning e dall'audit `PasswordChanged`
- `tests/backend/Integration/AuthIntegrationTests.cs`: rafforzati i guardrail su refresh token hashed a riposo, rotazione, logout idempotente e backfill legacy del seeder; `tests/backend/Integration/CustomWebApplicationFactory.cs` imposta ora esplicitamente i segreti JWT richiesti dal fail-fast

**Verifiche**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~AccountDeletionIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests" --verbosity minimal`: **129/129 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **483/483 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-21 (FASE 2.3.5 - Distinzione visiva stati mappa posti)

### Fix UI/UX seat map
- `frontend/CineBase.Web/wwwroot/css/styles.css`: la seat map pubblica è ora scoped su `#seat-map` e `#seat-map-legend`, così gli stili di prenotazione non collidono più con quelli del seat editor admin; i colori di `Disponibile`, `Riservato in attesa` e `Venduto` sono stati separati nettamente sia in tema chiaro sia in dark mode
- `frontend/CineBase.Web/wwwroot/css/styles.css`: aggiunti simboli grafici distinti per gli stati non selezionabili della piantina (`hourglass` per posto riservato in attesa, `xmark` per posto venduto)
- `frontend/CineBase.Web/wwwroot/css/styles.css`: il marker accessibilità `seat-wheelchair` è ora un overlay compatibile con tutti gli stati della piantina e non sostituisce più il colore semantico del posto
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: la composizione classi della seat map combina ora stato reale e marker accessibilità, evitando che i posti disabili risultino tutti uguali indipendentemente da disponibilità, hold o vendita
- `frontend/CineBase.Web/wwwroot/acquista.html`: legenda aggiornata con etichetta `Riservato in attesa` e container dedicato `#seat-map-legend`
- `tests/frontend/browser-audit.spec.cjs`: aggiunto guardrail browser che verifica colori distinti e simboli diversi per `Disponibile`, `Riservato in attesa` e `Venduto`, sia in tema chiaro sia in dark mode

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle, resume state and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-21 (Follow-up regression suite browser, PG22, reset completo seeder e prenotazione posti)

### Fix e riallineamenti
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/registrati` è stato riallineato al flusso reale con modale `#registration-success-modal`, email mostrata e redirect a `/accedi` solo dal bottone login
- `tests/frontend/browser-audit.spec.cjs`: l'helper mock `iso(...)` usa ora il giorno locale invece del giorno UTC, chiudendo i falsi negativi date-sensitive che lasciavano vuote le schedule di `scheda-film` e `my-cinemas` subito dopo mezzanotte locale
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: `PG22` ora verifica il range seedato `PrezzoMinimo=8`, `PrezzoMassimo=12`, oltre a `PrezzoBase=10` e `SupplementoSala=0`
- `docs/project/status.md`, `docs/project/changelog.md` e `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: tracking riallineato per distinguere il follow-up 2026-05-21 dalla chiusura originale della FASE 2.3.4
- `backend/scripts/FilmApiSeeder/Program.cs`: la creazione `SalaPosto` valorizza ora `SeatCategory` tramite `ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair(...)`, così i posti rigenerati da `--reset-all` mantengono il pricing per categoria corretto
- `backend/scripts/FilmApiSeeder/Program.cs`: `ResetAllAsync` rimuove prima le `UserCinemaAssignments` e continua ad azzerare `CinemaPreferitoId`, evitando l'errore FK che bloccava `--reset-all --force` sui DB locali con staff assegnato ai cinema seedati
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aggiunti i guardrail `SeederStyleSeatLayout_AssignsSeatCategoryFromSettoreAndWheelchair` e `ResetAllAsync_RemovesUserCinemaAssignmentsBeforeDeletingCinemas`
- `backend/FilmAPI/DTO/CheckoutDTO.cs` e `backend/FilmAPI/Services/SeatHoldService.cs`: `SeatMapDTO` espone ora `HoldToken`, `OrdineAttivoId` e `OrdineAttivoStato`; `GetSeatMapAsync` normalizza gli hold attivi dell'utente sullo show e `CreateHoldAsync` rilascia anche i posti rimossi dalla nuova selezione dello stesso utente
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: il riepilogo viene ricostruito dai posti `HeldByMe`, il ritorno su uno show con ordine `Pending`/`CheckoutInProgress` mostra `Riprendi pagamento`, il toast di timeout non compare più fuori contesto, i due pulsanti back sono allineati e il rilascio best-effort su unload usa `fetch(..., { method: 'DELETE', keepalive: true })`
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunti `CH26`, `CH27` e `CH28` per rilascio posti rimossi, resume ordine pendente e normalizzazione di hold token legacy multipli
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/prenotazione/posti/{showId}` copre ora anche `HeldByMe`, ritorno da pagamento e CTA `Riprendi pagamento`
- `backend/FilmAPI/Services/SeatHoldService.cs`: follow-up finale sul bug reale di `/prenotazione/posti/19528`; `SeatMapDTO.ScadeAtUtc` viene ora normalizzato esplicitamente come UTC prima della serializzazione, evitando che il frontend rilegga subito una scadenza già passata
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: aggiunto parsing difensivo UTC per `scadeAtUtc` nelle risposte `seat-map`, `createHold` e `refreshHold`, così la pagina non entra più in raffica di popup `Tempo scaduto!...` appena si seleziona un posto
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunto `CH29_GetSeatMap_WithHold_SerializesScadeAtUtcAsUtcTimestamp` per bloccare regressioni sul contratto JSON della seat map
- Smoke reale utente confermato su `http://localhost:5001/prenotazione/posti/19528`: il flusso posti ora funziona correttamente anche fuori dall'harness di test

**Verifiche**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ProgrammazioneIntegrationTests.PG22_GetFilmScheda_IncludesPrezzoMinimoAndPrezzoMassimoFromShowSeatPrices" --verbosity minimal`: **1/1 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CheckoutIntegrationTests" --verbosity minimal`: **29/29 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **482/482 PASS**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **3/3 PASS**.
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force`: **OK** (`64 film`, `20 cinema`, `83 sale`).
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: **OK**.
- Rerun completo finale post-fix countdown UTC: `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS** (il precedente `ERR_CONNECTION_REFUSED` si è confermato transitorio del web server Playwright).
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle, resume state and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**.

## Completato in sessione 2026-05-20 (FASE 2.3.4 - Regression suite e documentazione pricing)

### Regressione automatica e guardrail
- `tests/backend/Integration/CheckoutIntegrationTests.cs` - CH23 (ordine misto Platea+Vip), CH24 (posto Access), CH25 (snapshot immutability dopo cambio listino)
- `tests/backend/Integration/TicketIntegrationTests.cs` - TK4 (BigliettoDetailDTO con SeatCategory), TK5 (PDF prezzi differenziati)
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs` - CH8P (hosted checkout carta con pricing misto), CH8Q (split credito/carta con tre categorie)
- `tests/backend/Integration/ValidazioneTicketIntegrationTests.cs` - VT4 (validation lookup Platea), VT5 (validation lookup Vip)
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` - PG22 (FilmScheda con PrezzoMinimo/PrezzoMassimo da ShowSeatPrice)
- `tests/backend/Integration/SalaIntegrationTests.cs` - S21 (SeatCategory esplicito preservato), S22 (SeatCategory da persistenza), S23 (inferenza da settore)
- `tests/backend/Integration/FrontendHostedSmokeTests.cs` - FE18 (guardrail anti-regressione acquista.js: no unitPrice, no length*price, no Prezzo unitario, presenza prezzoTotale/prezzoMinimo/prezzoMassimo/seatCategory)

### Documentazione operativa
- `docs/project/dev_iteration/5.3/FASE2_3_4_RegressionSuiteDocumentazionePricing.md`: nuovo deliverable con copertura riepilogativa, confine esplicito tra listino base e futuro layer sconti, guardrail architetturali e schema concettuale PrezzoTotalePosto → TotaleLordo → [futuro] PrezzoNetto

### Decisioni tecniche
- La separazione tra backend (snapshot su hold, già completi in 2.3.1) e frontend (visualizzazione per posto, completata in 2.3.3) è ora coperta da test automatici che bloccano regressioni in entrambe le direzioni.
- I 14 nuovi test coprono il flusso completo: seat map → hold → ordine → pagamento → ticket → PDF → validazione, con categorie miste (Platea, Vip, Access, Galleria).
- Il guardrail FE18 impedisce che future modifiche al frontend acquista.js reintroducano `unitPrice` globale o `length * price` al posto del calcolo per-posto.
- Il documento di chiusura formalizza che il listino base (`ShowSeatPrice` + `SupplementoSala`) è separato dal futuro layer sconti: gli sconti non dovranno mai riscrivere `ShowSeatPrice` ma aggiungere campi dedicati (es. `TotaleSconti`, `PrezzoNetto`, `CouponCode`).

**Verifiche**:
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **476/476 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **34/34 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~Checkout"`: **47/47 PASS**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **33/34 PASS** (1 failure pre-esistente su registrazione non correlato al pricing).

## Completato in sessione 2026-05-20 (FASE 2.3.3 - Checkout, ordini, ticket e frontend prenotazione)

### Frontend prenotazione pubblica (`/prenotazione/posti/{showId}`)
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`:
  - `renderShowInfo()`: non usa più `seatMap.prezzoBase + supplementoSala` come `unitPrice` globale. Mostra invece il range `Prezzo: da €min a €max/posto` usando `seatMap.prezzoMinimo` e `seatMap.prezzoMassimo`, con gestione corretta anche del caso `€0,00`. Se minimo e massimo coincidono, mostra un prezzo singolo.
  - `createSelectedSeatItem(seat)`: non accetta più un parametro `unitPrice` esterno. Usa `seat.prezzoTotale` per il prezzo del singolo posto e include `seat.seatCategory` nell'etichetta.
  - `updateSummary()`: il totale è calcolato come `reduce((sum, seat) => sum + seat.prezzoTotale, 0)` invece di `selected.length * unitPrice`.
- `frontend/CineBase.Web/wwwroot/acquista.html`: rimossa la riga "Prezzo unitario" dal riepilogo, perché fuorviante con listino differenziato per categoria.

### Backend pricing e follow-up review
- `SeatHoldService.GetSeatMapAsync` ora restituisce `PrezzoMinimo` e `PrezzoMassimo` calcolati dai `posti` reali presenti nella sala, non dal listino completo dello show; `SeatInfoDTO` continua a esporre prezzi per singolo posto.
- `SeatHoldService.CreateHoldAsync` già snapshotizzava `SeatCategory`, `PrezzoBase`, `SupplementoSala` e `PrezzoTotale` su `ShowPostoStato`.
- `CheckoutService.CreateOrdineAsync` già sommava `PrezzoTotaleSnapshot` per il totale ordine.
- `PagamentoService.CalculateTotalFromHoldStates` già usava i prezzi snapshot per il totale pagamento.
- `BigliettoService.EmitTicketsForOrderAsync` già emetteva ticket con prezzi snapshot e `SeatCategory`.
- Il follow-up review ha chiuso anche il bug UX sul range pubblico fuorviante quando in sala non esistono tutte le categorie del listino show e il caso con minimo `€0,00`.

### Decisioni tecniche
- La separazione tra backend (snapshot su hold, già fatti in 2.3.1) e frontend (visualizzazione per posto, fatta in 2.3.3) ha consentito un rollout pulito: il backend serviva già tutti i dati necessari al frontend per mostrare prezzi differenziati.
- Il range `PrezzoMinimo/PrezzoMassimo` nello header show dà all'utente un'indicazione immediata della forbice di prezzo prima ancora di selezionare i posti.
- La rimozione del "Prezzo unitario" dal riepilogo evita di comunicare un prezzo unico fuorviante quando i posti selezionati appartengono a categorie diverse.

**Verifiche**:
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **460/460 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CheckoutIntegrationTests.CH1_GetSeatMap_ReturnsSeatMapWithAvailableSeats|FullyQualifiedName~CheckoutIntegrationTests.CH21_GetSeatMap_PriceRange_UsesOnlySeatCategoriesPresentInSala|FullyQualifiedName~CheckoutIntegrationTests.CH22_GetSeatMap_PriceRange_IncludesZeroPricedSeatsPresentInSala" --verbosity minimal`: **3/3 PASS**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**.

## Completato in sessione 2026-05-20 (FASE 2.3.2 - CRUD show admin e rigenerazione programmazione)

### Backend
- `backend/FilmAPI/FilmAPI.csproj`: aggiunto `InternalsVisibleTo` per `FilmApiSeeder`, così il seeder può usare la policy centralizzata `ShowSeatPricingPolicy`.
- `backend/FilmAPI/Services/ShowService.cs`: `BuildSeatPricesToPersist(...)` completa ora i payload `SeatPrices` parziali con i default server-side, così la CRUD admin può lasciare vuote le categorie non override senza finire in errore di validazione; in update, quando cambia `Prezzo Base`, i prezzi ancora derivati dai default vengono rigenerati, mentre gli override davvero custom restano invariati.
- `backend/scripts/FilmApiSeeder/Program.cs`: `UpsertShowsAsync` non si limita più agli show privi di listino; ogni show toccato dal rerun rigenera ora l'intero `ShowSeatPrice` dal `PrezzoBase` corrente usando `ShowSeatPricingPolicy.BuildDefaults()`, evitando drift tra base price e listino categoria.

### Frontend `/admin/shows`
- `frontend/CineBase.Web/wwwroot/shows.html`: aggiunta sezione "Listino Prezzi per Categoria Posto" nella modale show, con quattro input numerici per `Platea`, `Galleria`, `Vip` e `Access`; placeholder descrittivi (`Base`, `+20%`, `-20%`) e nota che i campi vuoti attivano i default server-side.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: oltre agli helper iniziali, la modale edit distingue ora tra nessun cambiamento, override espliciti e reset ai default per categoria; cambiare solo `Prezzo Base` aggiorna `Platea/Galleria/Access` se non erano custom e lascia invariati gli override espliciti già presenti (per esempio `Vip`).

### Decisioni tecniche
- La logica `Vip = +20%` e `Access = -20%` non vive né nel solo frontend né nel solo seeder: è centralizzata in `ShowSeatPricingPolicy.BuildDefaults()` (già introdotta in 2.3.1), ora accessibile anche al seeder via `InternalsVisibleTo`.
- La review post-implementazione della FASE 2.3.2 ha chiuso tre regressioni reali: payload `SeatPrices` parziali che finivano in errore, update di `Prezzo Base` che congelava i prezzi categoria già derivati dai default e rerun seeder che lasciava `ShowSeatPrice` stale sui dati toccati.
- `seatPrices: null` in update continua a significare “mantieni il listino esistente”; quando invece il client invia un payload parziale, il backend completa le categorie mancanti dai default correnti invece di rifiutare la richiesta.

### Regression suite aggiunta nel follow-up review
- `tests/backend/Integration/ShowIntegrationTests.cs`: aggiunti test per create con `SeatPrices` parziali, update con refresh dei prezzi default-derived e update con `seatPrices: null` che preserva il listino esistente.
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aggiunto test che blocca il drift tra `PrezzoBase` e `ShowSeatPrice` sui rerun seeder per gli show toccati.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: aggiunto guardrail browser per `/admin/shows` che verifica il caso “cambia solo `Prezzo Base`, mantieni override custom, rigenera i default-derived”.

**Verifiche**:
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **456/456 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~Show"`: **81/81 PASS**.
- Verifiche aggiuntive del follow-up review: `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ShowIntegrationTests|FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **34/34 PASS, 0 FAIL, 0 SKIP**.
- Verifiche aggiuntive del follow-up review: `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "shows admin edit keeps custom seat prices and refreshes default-derived ones when base price changes"` in `frontend/CineBase.Web`: **1/1 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-20 (FASE 2.3.0 - Chiusura modello pricing seat-based)

### Deliverable e decisioni chiuse
- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`: nuova proposta tecnica dettagliata del modello `SeatCategory + ShowSeatPrice`, con schema suggerito, regole default `Platea/Galleria/Vip/Access`, mapping di backfill dai marker attuali delle piantine e strategia di snapshot prezzo sul hold per evitare che cambi listino alterino ordini o ticket già avviati.
- La proposta formalizza anche la separazione tra `Settore` come dato di layout, `IsWheelchair` come dato di accessibilità e `SeatCategory` come dato di pricing, così il prezzo non dipende più dal parsing di stringhe libere.
- Il documento lascia inoltre esplicito che il listino base per posto deve restare separato dal futuro layer di campagne sconto, coupon e punti fedeltà.
- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`: traduce la proposta in un piano più vicino al codice reale, con schema EF target, sequenza migration consigliata, DTO transitori e finali, servizi da toccare e rollout pratico consigliato.
- `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`: checklist tecnica fase per fase per guidare l'implementazione, il rollout e le verifiche minime su modello dati, CRUD admin, checkout, discovery pubblica e test.
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`: review critica preventiva dei rischi principali della proposta, con focus su doppia fonte di verità, immutabilità del prezzo nel tempo, blast radius su test e coerenza tra seeder, admin e checkout.

### Decisioni di fase consolidate
- Categorie canoniche chiuse: `Platea`, `Galleria`, `Vip`, `Access`.
- Policy default chiusa: `Platea = base`, `Galleria = base`, `Vip = +20%`, `Access = -20%`, con persistenza di prezzi assoluti e non di percentuali.
- Mapping di backfill iniziale chiuso: `IsWheelchair => Access`, `ACCESS* => Access`, `VIP* => Vip`, `GALLERIA* => Galleria`, fallback `Platea`.
- Guardrail architetturale chiuso: `Settore` resta layout, `IsWheelchair` resta accessibilità, `SeatCategory` diventa la sorgente di verità del pricing.
- Guardrail di prodotto chiuso: il listino base per posto resta separato da future campagne sconto, coupon e loyalty e le superfici pubbliche non dovranno continuare a mostrare un prezzo unico scorretto dopo il rollout seat-based.

### Tracking 5.3 riallineato
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: `FASE 2.3.0` marcata completata con sezione `Esito`, mentre `FASE 2.3.1 -> 2.3.4` erano la roadmap implementativa (ora tutte completate).
- `docs/project/status.md` e `docs/project/changelog.md`: aggiornati per riflettere la chiusura documentale della `FASE 2.3.0` e i deliverable tecnici che la sostengono.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

## Completato in sessione 2026-05-20 (FASE 2.2 - Fix UX auth post-verifica email)

### Frontend pubblico e feedback utente
- `frontend/CineBase.Web/wwwroot/registrazione.html` e `js/pages/registrazione.js`: il successo registrazione non usa più un alert inline poco visibile in cima al form; la pagina apre ora una modale di conferma con messaggio di attivazione, email usata, chiusura accessibile e CTA diretta verso `/accedi`.
- `frontend/CineBase.Web/wwwroot/login.html` e `js/pages/login.js`: gli alert auth sono stati riallineati a un pattern visivo unico e leggibile; la CTA `Reinvia link` mostra ora uno stato di invio esplicito (`Invio...` -> `Link inviato`) con cooldown breve per ridurre i click ripetuti e chiarire che la richiesta è partita.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: introdotte classi condivise per notice/modale auth e corretto il conflitto tra `display:flex` dei nuovi componenti e `hidden`, che causava la comparsa di un badge errore vuoto già all'apertura di `/registrati`.

### Documentazione riallineata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: introdotta `FASE 2.2 - Fix UX auth post-verifica email` con scopo, attività, criteri di accettazione ed esito.
- `docs/project/status.md` e `docs/project/changelog.md`: tracking aggiornato per distinguere il follow-up UX pubblico dal lavoro backend della `FASE 3`.

**Verifiche**:
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-19 (FASE 2.1 - Bugfix applicativi post-hardening frontend)

### Dashboard admin e backoffice CRUD
- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` e `dashboard.html`: la dashboard `/admin` mostra ora i prossimi show futuri ordinati correttamente, con paginazione sintetica a 5 elementi; rimosse anche le sezioni placeholder `Registi in Evidenza` e `Analisi Cinema`.
- `frontend/CineBase.Web/wwwroot/js/pages/cinemas.js` e `categorie.js`: corretti i pulsanti `Aggiungi`, `Modifica` ed `Elimina`, sostituendo il wiring più fragile con binding diretti sui controlli e impedendo che la modale di delete si chiuda quando il backend rifiuta l'operazione.
- `frontend/CineBase.Web/wwwroot/js/pages/registi.js`, `films.js`, `sale.js` e `shows.js`: applicato lo stesso hardening minimo ai binding delle CRUD admin per uniformare il comportamento su tutte le pagine omogenee del backoffice.

### Checkout hosted Stripe e stato ordine
- `backend/FilmAPI/Services/CheckoutService.cs`: `GetOrdineByIdAsync` e `GetOrdiniByUserAsync` auto-convergono ora gli ordini hosted checkout già scaduti verso `Expired`, con rilascio degli hold posti e del credito riservato quando presente.
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: il ritorno Stripe con `cancelled=true` annulla subito l'ordine se ancora annullabile, il polling usa `checkout-status` per gli stati `CheckoutInProgress` e i messaggi `Cancelled` / `Expired` chiariscono che i posti riservati sono stati rilasciati.

### Documentazione riallineata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: introdotta `FASE 2.1 - Bugfix applicativi post-hardening frontend` con scopo, attività, criteri ed esito.
- `docs/project/status.md` e `docs/project/changelog.md`: tracking aggiornato con i bugfix applicativi e il follow-up sul checkout hosted.

**Verifiche**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests|C3_GetCinemasById_ReturnsEntity_WhenExists|C4_PutCinemas_UpdatesEntity_WhenExists|C5_DeleteCinemas_DeletesEntity_WhenExists"`: **36/36 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests|R5_PutRegisti_UpdatesEntity_WhenExists|R7_DeleteRegisti_DeletesEntity_WhenExists|F6_PutFilms_UpdatesEntity_WhenExists|F8_DeleteFilms_DeletesEntity_WhenExists"`: **37/37 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests|R5_PutRegisti_UpdatesEntity_WhenExists|R7_DeleteRegisti_DeletesEntity_WhenExists|F8_DeleteFilms_DeletesEntity_WhenExists|S9_UpdateSala_UpdatesFields|S11_DeleteSala_DeletesEntity|SH17_UpdateShow_UpdatesFields|SH20_DeleteShow_DeletesEntity"`: **40/40 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "CheckoutHostedIntegrationTests|FrontendHostedSmokeTests"`: **48/48 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-20 (FASE 3 - Attivazione account locale via verifica email)

### Backend auth e lifecycle account locale
- `backend/FilmAPI/Services/AuthService.cs`: `RegisterAsync(...)` crea ora un account locale non verificato e restituisce `RegisterResponseDTO` senza token/sessione; il backend genera un token monouso `EmailVerification`, invia la mail di attivazione e blocca `LoginAsync(...)` finché `EmailVerifiedAtUtc` non è valorizzata.
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: aggiunti `POST /auth/email-verification/confirm` e `POST /auth/email-verification/resend`; il login locale restituisce un `403` strutturato con codice `email_verification_required` quando la password è corretta ma l'account non è ancora attivato.
- `backend/FilmAPI/Services/AccountEmailService.cs`, `IAccountEmailService.cs` e `Model/AccountActionTokenPurpose.cs`: nuovo invio mail di verifica e nuovo purpose `EmailVerification` sull'infrastruttura token monouso già esistente.
- `backend/FilmAPI/Services/ExternalAuthService.cs`: il linking social può marcare verificato un account locale esistente solo quando il provider esterno garantisce `EmailVerified=true`.
- `backend/FilmAPI/Data/DataSeeder.cs`: introdotto backfill legacy per gli account locali creati prima del cutoff `LOCAL_EMAIL_VERIFICATION_ENFORCED_SINCE_UTC` (default `2026-05-19T00:00:00Z`), evitando regressioni sui login degli utenti già presenti.

### Frontend pubblico e UX attivazione
- `frontend/CineBase.Web/wwwroot/registrazione.html` e `js/pages/registrazione.js`: la registrazione non effettua più auto-login né redirect immediato; la UX mostra ora una modale esplicita di attivazione pendente via email, sempre visibile senza scroll.
- `frontend/CineBase.Web/wwwroot/login.html` e `js/pages/login.js`: in caso di `email_verification_required` viene mostrato un alert dedicato con CTA `Reinvia link`, feedback di invio esplicito e stato visivo confermato anche dopo il reinvio.
- `frontend/CineBase.Web/wwwroot/conferma-email.html`, `js/pages/conferma-email.js`, `js/routes.js`, `js/seo.js`, `js/route-guard.js`, `js/template-loader.js` e `frontend/CineBase.Web/Program.cs`: introdotta la nuova route pubblica `/account/verifica-email` per consumare il token di attivazione.

### Documentazione 5.3 riallineata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: `FASE 3` portata a `In corso` con formalizzazione del sotto-flusso di verifica email locale già implementato, mentre il follow-up UX pubblico è stato isolato in `FASE 2.2`.
- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md` e `TutorialHardeningAutenticazioneApiFirst.md`: i riferimenti al comportamento auth attuale sono stati riallineati, distinguendo login locale da registrazione con attivazione via email.
- `docs/project/changelog.md`: nuove voci 2026-05-20 dedicate sia all'attivazione account locale sia al follow-up UX auth pubblico.

**Verifiche**:
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "AuthIntegrationTests|PasswordCredentialsIntegrationTests|LegalAcceptanceIntegrationTests|ApiCanonicalNamespaceIntegrationTests|ExternalAuthIntegrationTests|AdminUserSecurityIntegrationTests|AccountTokenIntegrationTests|AccountDeletionIntegrationTests"`: **164/164 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-19 (Verifica finale FASE 2 frontend e formalizzazione copertura browser)

### Controllo finale sul perimetro frontend modificato rispetto a `HEAD`
- `tests/frontend/browser-audit.matrix.cjs`: aggiunta una matrice strutturata `pagina -> stati -> test`, con target minimi espliciti per importanza (`critical=90%`, `high=80%`, `standard=70%`).
- `tests/frontend/validate-browser-audit-matrix.cjs`: introdotto il validatore automatico che verifica tre condizioni: tutte le pagine frontend modificate rispetto a `HEAD` sono rappresentate in matrice, ogni stato coperto punta a un test Playwright realmente esistente e le soglie minime per pagina risultano rispettate.
- `tests/frontend/README.md` e `frontend/CineBase.Web/package.json`: documentati e cablati i comandi `npm run test:browser:matrix` e `npm run test:browser:full` per rendere la copertura browser misurabile e mantenibile nei prossimi giri.
- Perimetro finale rappresentato in matrice: **48/48 file pagina modificati rispetto a `HEAD`**, includendo superfici pubbliche/discovery (`index`, `programmazione`, `scheda-film`, `my-cinemas`), checkout/account (`acquista`, `pagamento`, `profilo`, `esito-acquisto`, login/registrazione/reset/forgot/social callback, conferma cancellazione), backoffice (`dashboard`, `films`, `cinemas`, `categorie`, `registi`, `sale`, `shows`, `utenti`, `validazione-biglietti`, `refund-review`, `ricarica-credito`) e pagine legali (`privacy`, `cookie`, `termini-condizioni`).

### Bug prodotto reali emersi e chiusi nel final sweep
- `frontend/CineBase.Web/wwwroot/css/styles.css`: confermato e chiuso il conflitto tra classi custom `display:inline-flex|flex` e utility `hidden`, che manteneva visibili bottoni/toggle nonostante `classList.add('hidden')`.
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: corretti due errori runtime reali emersi dal browser audit esteso; mancavano helper DOM condivisi (`createIcon`, `setButtonContent`, badge cinema/tipo sala) e il render del dettaglio cinema trattava una stringa come contenitore DOM per i blocchi show.

### Verifica finale FASE 2 richiesta dal controllo conclusivo
- `npm run build:assets` in `frontend/CineBase.Web`: **OK**.
- grep `<script(?![^>]*src=)` su `frontend/CineBase.Web/wwwroot/*.html`: nessun match.
- grep `style="` su `frontend/CineBase.Web/wwwroot/*.html`: nessun match.
- grep `cdn.tailwindcss.com|fonts.googleapis.com|fonts.gstatic.com|fontawesome.com|use.fontawesome` su `frontend/CineBase.Web/wwwroot/*.html`: nessun match.
- grep `.style.|createElement('style')|setAttribute('style')|unsafe-inline` su `frontend/CineBase.Web`: nessun match applicativo residuo.
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: **OK** (`48/48` file pagina modificati rappresentati, soglie rispettate).
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **33/33 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **33/33 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-18 (Validazione browser-based hardening frontend 5.3)

### Browser audit in repo e fix prodotto reale emerso dal browser
- `frontend/CineBase.Web/package.json`, `frontend/CineBase.Web/package-lock.json`, `.gitignore`, `tests/frontend/playwright.config.cjs` e `tests/frontend/browser-audit.spec.cjs`: introdotta e poi estesa una suite browser-based in repo con Playwright, `webServer` su `http://localhost:5001` e Microsoft Edge di sistema come browser reale, ora allargata dalle superfici high-risk iniziali anche a home, programmazione, scheda film, cinema, acquisto, pagamento, dashboard, cataloghi admin, auth-adjacent e pagine legali modificate.
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js` e `frontend/CineBase.Web/wwwroot/js/template-loader.js`: hardening DOM della famiglia target confermato anche da audit browser-based reale su profilo e shared components.
- `frontend/CineBase.Web/wwwroot/css/styles.css` e `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: corretti i bug prodotto emersi dal browser audit; le classi custom con `display: inline-flex|flex` non sovrascrivono più la semantica di `hidden` e il dettaglio cinema non va più in errore per helper DOM mancanti o per un render che usava una stringa al posto di un `DocumentFragment`.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE17_SourceGuards_BlockHtmlStringSinkRegression` per bloccare il ritorno di `innerHTML`, `insertAdjacentHTML`, `outerHTML`, `createContextualFragment`, `document.write` e `return div.innerHTML` nelle sorgenti frontend.
- `tests/frontend/browser-audit.matrix.cjs`, `tests/frontend/validate-browser-audit-matrix.cjs`, `tests/frontend/README.md` e `frontend/CineBase.Web/package.json`: formalizzata una matrice misurabile `pagina -> stati -> test` e introdotti i comandi di validazione automatica della copertura browser.

### Reclassificazione esplicita dei failure residui
- I failure residui della prima run Playwright non erano tutti regressioni prodotto: alcuni erano mismatch della suite rispetto al comportamento atteso in mobile (`md:hidden` navbar desktop), ad attese su `<option>` non visibili di per sé, e al rumore di mock/intercettazione su richieste API negative o `204`/DELETE.
- Dopo il cleanup dell'harness sono rimaste solo regressioni browser-reproduced concrete: il conflitto CSS tra classi custom `display:*` e utility `hidden` e due errori runtime in `my-cinemas.js`, tutti corretti nel final sweep.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **33/33 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **33/33 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-18 (FASE 2 - Security headers, CSP e dipendenze terze)

### Header browser reali, asset self-hosted e CSP riallineata
- `frontend/CineBase.Web/Program.cs`: aggiunti `Content-Security-Policy`, `Content-Security-Policy-Report-Only`, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy` e `Permissions-Policy` su host ASP.NET di sviluppo/smoke, mantenendo `Cache-Control` esplicito su `/js/runtime-config.js`.
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`, `edge/_headers` e `edge/vercel.json`: policy allineata anche agli output Vercel/Cloudflare e agli artefatti committed di esempio, inclusi header preview `noindex` per `/_prerender/*`.
- `frontend/CineBase.Web/package.json`, `tailwind.config.cjs`, `tailwind.input.css` e `copy-static-assets.mjs`: introdotta una toolchain npm minima per compilare Tailwind in locale e copiare Inter/Font Awesome sotto `wwwroot/vendor/`.
- Le shell HTML pubbliche, account e admin referenziano ora solo `/css/tailwind.css`, `/vendor/inter/inter.css` e `/vendor/fontawesome/css/all.min.css`; le allowlist CDN UI sono state rimosse anche dalla CSP.
- La CSP enforced e la `Report-Only` ora coincidono sulla policy effettiva self-hosted e includono anche il tightening sugli stili: `style-src 'self'` e `style-src-attr 'none'`, dopo la rimozione degli ultimi `element.style.*` e del foglio `<style>` runtime del route guard.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto anche `FE16_SourceGuards_BlockInlineStyleAndUnsafeInlineRegression`, che blocca reintroduzioni di `style=`, `<style>`, `.style`, `createElement('style')`, `setAttribute('style', ...)` e `unsafe-inline` nelle sorgenti frontend/CSP.

### Riduzione blocker interni alla CSP
- `frontend/CineBase.Web/wwwroot/dashboard.html`, `films.html`, `cinemas.html`, `categorie.html`, `registi.html`: rimossi gli ultimi script inline admin e spostati nei rispettivi file sotto `wwwroot/js/pages/`.
- `frontend/CineBase.Web/wwwroot/privacy.html`, `cookie.html`, `termini-condizioni.html` e `wwwroot/js/legal-config.js`: rimossi gli script inline delle pagine legali con inizializzazione spostata in JS esterno.
- `frontend/CineBase.Web/wwwroot/index.html`, `programmazione.html`, `my-cinemas.html`, `scheda-film.html` e `wwwroot/js/seo.js`: rimossi i blocchi JSON-LD inline dalle shell statiche e sostituiti con structured data generata via runtime SEO.
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`, `js/theme.js`, `sale.html`, `shows.html`, `ricarica-credito.html`: eliminati i residui `style="display:none"` nelle shell HTML, sostituiti con `class="hidden"` e toggle via classi.

### Limiti residui espliciti
- I CDN UI (`cdn.tailwindcss.com`, Google Fonts, Font Awesome CDN) non sono più dipendenze runtime del frontend applicativo.
- Gli ultimi dependency runtime su stili inline sono stati rimossi e ora c'è anche un guardrail automatico dedicato; il follow-up utile resta mantenerlo allineato se cambieranno i percorsi/file coperti dalla suite.

**Verifiche**:
- grep `<script(?![^>]*src=)` su `frontend/CineBase.Web/wwwroot`: nessun match.
- grep `style="` su `frontend/CineBase.Web/wwwroot`: nessun match.
- grep `.style.|createElement('style')|setAttribute('style')|unsafe-inline` su `frontend/CineBase.Web`: nessun match applicativo residuo.
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/legal-config.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/dashboard.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/categorie.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/registi.js`: **OK**.
- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: **OK**.
- `npm run build:assets` in `frontend/CineBase.Web`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **32/32 PASS, 0 FAIL, 0 SKIP**.

### Hardening frontend DOM/XSS
- `docs/project/dev_iteration/5.3/FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`: nuovo deliverable di chiusura della fase con scopo, perimetro, verifiche e limiti residui esplicitati.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`, `components/navbar-landing.html`, `components/footer-landing.html` e `js/navbar.js`: rimossi script inline e dipendenze da handler `on*` nei componenti caricati dinamicamente; il comportamento passa a listener espliciti.
- Le superfici pubbliche, account e admin prioritarie sono state riallineate a rendering DOM-safe e binding espliciti, includendo i flussi principali di programmazione, scheda film, cinema, acquisto, profilo, utenti, cataloghi admin, shows, sale, validazione biglietti, rimborsi e ricarica credito.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js` e `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`: chiusi anche gli ultimi render errore che interpolavano `error.message` in `innerHTML`, sostituiti con helper basati su `textContent`.

### Documentazione riallineata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: `FASE 1` marcata completata con riferimento al nuovo deliverable e alle verifiche di chiusura.
- `docs/project/status.md` e `docs/project/changelog.md`: tracking aggiornato alla chiusura formale della fase.

**Verifiche**:
- grep `onclick=|onchange=` su `frontend/CineBase.Web/wwwroot`: nessun match.
- grep `\.onclick\s*=|onclick\s*=|insertAdjacentHTML\(` su `frontend/CineBase.Web/wwwroot/js`: nessun match.
- grep `innerHTML\s*=.*(error\.message|err\.message)` su `frontend/CineBase.Web/wwwroot/js`: nessun match.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **30/30 PASS, 0 FAIL, 0 SKIP**.
- Smoke browser manuali/E2E completi non ancora eseguiti: follow-up utile ma non bloccante per i criteri della FASE 1.

## Completato in sessione 2026-05-17 (Approfondimento flussi architetturali 5.3)

### Nuovo documento di spiegazione dettagliata
- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md`: nuovo approfondimento dedicato ai giri reali di login, refresh, logout, API e `/media` nelle topologie con frontend ASP.NET Core e nei deploy Vercel/Cloudflare.
- Il documento distingue esplicitamente tra produzione `direct-backend` e preview `edge-rewrite`, chiarendo dove passano browser, frontend host, backend, provider esterni, DB e storage media.

### Chiarimenti architetturali fissati
- `frontend/CineBase.Web` viene descritto nel ruolo corretto della 5.2/5.3: host minimale di pagine e asset, non proxy applicativo canonico.
- Viene chiarita la differenza tra `same-origin` e `same-site`, con spiegazione esplicita del perché `https://www.cinebase.example` e `https://api.cinebase.example` sono cross-origin ma same-site, mentre una preview `*.vercel.app` rispetto a `api-preview.cinebase.example` è cross-site.
- Viene spiegato in modo esplicito che l'assenza di HTTPS browser-facing rende inadeguato il modello cookie `Secure` come deployment finale, mentre HTTP interno tra reverse proxy e container non è di per sé incompatibile con il modello 5.3 se il browser vede comunque HTTPS.
- Viene chiarito che la preview `edge-rewrite` risolve bene il problema cookie/CORS, ma non elimina da sola il vincolo delle redirect URI stabili richieste dai provider esterni Google/Microsoft.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

## Completato in sessione 2026-05-17 (Tutorial introduttivo deploy frontend Vercel/Cloudflare)

### Nuovo tutorial per chi parte da zero
- `docs/project/dev_iteration/5.3/TutorialDeployFrontendVercelCloudflare_ProduzioneVsPreview.md`: nuovo tutorial pensato esplicitamente per chiarire a un lettore non esperto che cosa significhino produzione, preview, build output, edge, rewrite, `direct-backend`, `edge-rewrite`, `runtime-config.js` e `noindex`.
- Il tutorial spiega in modo separato e progressivo che cosa succede in produzione e che cosa succede in preview, sia dal punto di vista del provider sia dal punto di vista del browser.
- Il tutorial è stato esteso con un esempio end-to-end `branch -> preview -> merge -> produzione` e con un confronto riga per riga a URL complete tra `direct-backend` ed `edge-rewrite`.

### Chiarimenti fissati
- Produzione e preview non sono solo due URL diverse: rappresentano due scopi diversi e, nel caso CineBase, anche due topologie diverse (`direct-backend` in produzione, `edge-rewrite` in preview auth-sensitive).
- Viene chiarito che su Vercel/Cloudflare non si deploya il frontend ASP.NET Core come server di prodotto, ma un output statico generato da `prepare-edge-deploy.mjs` e distribuito sulla rete edge del provider.
- Viene spiegato anche che avere più edge node non significa replicare lo stato login su tanti server frontend: l'edge serve file e regole, mentre la sessione reale continua a vivere tra browser, backend e DB.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

## Completato in sessione 2026-05-17 (Tutorial scenario ASP.NET Core/reverse proxy e guida decisionale topologie)

### Nuovi documenti 5.3
- `docs/project/dev_iteration/5.3/TutorialFrontendAspNetCoreReverseProxyEContainer_ConcettiEFlussi.md`: nuovo tutorial dedicato allo scenario con frontend ASP.NET Core, reverse proxy e servizi containerizzati, con distinzione esplicita tra `direct-backend` e same-origin via reverse proxy.
- `docs/project/dev_iteration/5.3/GuidaDecisionaleTopologieDeployEAuth.md`: nuova guida sintetica per scegliere la topologia corretta in base allo scenario reale, distinguendo produzione, preview edge, same-origin via reverse proxy e percorso futuro della iterazione 6.

### Chiarimenti fissati
- I documenti chiariscono che il futuro scenario `docker compose locale -> Azure Container Apps` è coerente con il progetto, ma il suo runbook operativo viene rinviato esplicitamente all'iterazione 6.
- Viene spiegato in modo esplicito che lo stesso stack a container può essere esposto sia come `direct-backend` sia come same-origin via reverse proxy: la differenza la decide l'architettura pubblica vista dal browser, non il fatto di usare container in sé.
- Viene fissata una bussola decisionale per distinguere il modello canonico di prodotto dalle topologie infrastrutturali utili per preview, laboratorio locale o staging.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

## Completato in sessione 2026-05-17 (FASE 0 - Chiusura requisiti e threat model 5.3)

### Requisiti di topologia e cookie-auth fissati
- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`: nuovo deliverable della fase con chiusura del perimetro 5.3, topologie approvate e threat model sintetico.
- Produzione confermata su `direct-backend` con frontend e backend HTTPS sotto lo stesso `site` registrabile, in coerenza con il modello 5.2.
- Preview che devono testare login, refresh e logout confermati su `edge-rewrite`, evitando di indebolire la strategia cookie/CORS solo per accomodare preview cross-site del provider.
- `SameSite=Strict` approvato come target default del refresh cookie; scelta host-only confermata per evitare `Domain` troppo ampi e per mantenere compatibilità sia con produzione `direct-backend` sia con preview `edge-rewrite`.

### Regola locale e threat model
- I profili locali HTTP attuali restano accettabili per le fasi preparatorie, ma la chiusura delle fasi cookie-based richiederà HTTPS locale reale per frontend e backend.
- La minaccia 5.3 viene chiusa esplicitamente su: XSS, CSRF su refresh/logout, leakage di token lato browser o DB/log, segreti mancanti/deboli e drift di topologia nei preview.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: FASE 0 solo documentale.

## Completato in sessione 2026-05-17 (Preparazione Iterazione 5.3 - audit sicurezza e piano di hardening)

### Audit, piano e tutorial
- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`: nuova review di sicurezza sull'autenticazione web con findings, impatto architetturale e raccomandazione esplicita sul passaggio a `access token` in memoria + `refresh token` `HttpOnly`.
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: nuovo piano 5.3 con fasi ordinate per riduzione XSS, security headers/CSP, hardening backend auth, migrazione auth e verifiche finali.
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`: tutorial operativo di supporto con diagrammi Mermaid, spiegazione della CSP, glossario e collegamenti interni ai termini chiave.

### Direzione proposta
- La review considera non più sufficiente lo stato attuale con token in `localStorage`, dato il combinato disposto tra token leggibili da JavaScript e sink XSS concreti nel frontend.
- La 5.3 proposta resta coerente con la 5.2: hardening senza tornare al modello hosted/proxy come target di prodotto.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: fase solo documentale.

## Stato Iterazione 5.2

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Baseline 5.2 e inventario residui | **Completata** | 2026-05-16 | `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`; baseline build/test fissata; matrice residui su frontend, backend, edge, test e docs; **432/432 PASS** |
| FASE 1 - Decisione architetturale API-first e contratto runtime | **Completata** | 2026-05-16 | `DecisioneArchitetturale.md` esteso; nuovo `FASE1_ContrattoRuntimeETopologie.md`; topologie supportate ed esempi runtime/backend formalizzati |
| FASE 2 - Backend canonico puro `/api` e `/media` | **Completata** | 2026-05-16 | `FASE2_BackendCanonicalOnly.md`; rimossi alias root legacy API e `/config/frontend` root; callback tecniche root residue documentate; follow-up grep chiuso su runtime frontend (`sendBeacon` API canonico e fallback media same-origin rimossi); **434/434 PASS** |
| FASE 3 - Frontend canonical-only e rimozione compat layer | **Completata** | 2026-05-16 | `FASE3_FrontendCanonicalOnly.md`; rimossi mapping `.html` e query fallback legacy da `routes.js` e page script; il frontend hosted non redirige più le page route legacy e i path dinamici incompleti; **438/438 PASS** |
| FASE 4 - Refactor e alleggerimento di `frontend/CineBase.Web/Program.cs` | **Completata** | 2026-05-16 | `FASE4_HostMinimaleFrontendHosted.md`; host frontend ridotto a serving statico canonico; rimossi proxy `/api` e `/media`, `robots.txt`, `sitemap.xml`, header SEO runtime e detail server-assisted; **437/437 PASS** |
| FASE 5 - CORS first-class e separazione configurazione frontend/backend | **Completata** | 2026-05-16 | `FASE5_CorsFirstClassESeparazioneConfig.md`; introdotti `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS`; helper condiviso backend; test su origini allowed/disallowed e preflight; **442/442 PASS** |
| FASE 6 - Contratto runtime corretto per `/api` e `/media` | **Completata** | 2026-05-16 | `FASE6_RuntimeConfigApiFirst.md`; `runtime-config.js` ora default `direct-backend`; `api.js`/`auth.js`/`acquista.js` senza fallback impliciti same-origin; artefatti edge allineati a `edge-rewrite` esplicito; **442/442 PASS** |
| FASE 6.1 - Allineamenti applicativi e dati seed post-FASE 6 | **Completata** | 2026-05-17 | `FASE6_1_AllineamentiApplicativiESeed.md`; trailer TMDB in `scheda-film`, semantica `In uscita` senza show, hardening cambio cinema, seeder esteso a 28 giorni e palinsesto rigenerato; **443/443 PASS** |
| FASE 7 - Deploy recipe Vercel/Cloudflare come opzione reale | **Completata** | 2026-05-17 | `FASE7_DeployRecipeVercelCloudflare.md`; generator deploy static-first per Vercel/Cloudflare, `runtime-config.js` riscritto per topologia, esempi committed `direct-backend`, preview `noindex` tecnico e smoke compatibili con output isolati; **443/443 PASS** |
| FASE 8 - SEO/static parity senza dipendenze hosted-only | **Completata** | 2026-05-17 | `FASE8_SeoStaticParitySenzaHostedOnly.md`; `robots.txt` e `sitemap.xml` build-time, prerender detail pubblici in `/_prerender/`, canonical assolute stabili anche dopo l'idratazione e smoke end-to-end del generator; **444/444 PASS** |
| FASE 8.1 - Fix backoffice catalogo film e KPI reali | **Completata** | 2026-05-17 | `/admin/films` senza bottone `Export` inattivo, KPI summary riallineati a metriche reali del catalogo e smoke FE12 dedicato sulla shell admin; **445/445 PASS** |
| FASE 9 - Test automatici e smoke multi-topologia | **Completata** | 2026-05-17 | `FASE9_TestAutomaticiESmokeMultiTopologia.md`; completata la matrice automatica Cloudflare/Vercel e `direct-backend`/`edge-rewrite`, con guardrail strutturali contro proxy legacy frontend e alias root backend; **447/447 PASS** |
| FASE 10 - Documentazione finale e consuntivo 5.2 | **Completata** | 2026-05-17 | `FASE10_ConsuntivoFinaleEStandardApiFirst.md`; standard finale 5.2 formalizzato, distinzione esplicita tra canonico/opzionale/rimosso e chiusura degli 8 criteri di iterazione; consuntivo basato su **447/447 PASS** |

## Completato in sessione 2026-05-17 (FASE 10 - Documentazione finale e consuntivo 5.2)

### Standard finale 5.2 formalizzato
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`: nuova fonte unica di chiusura iterazione con decisione finale sul modello API-first, static-first ed edge-compatible.
- Formalizzato come comportamento canonico il modello `direct-backend`, il backend browser-consumato sotto `/api` e `/media`, la separazione `FRONTEND_PUBLIC_BASE_URL` / `CORS_ALLOWED_ORIGINS`, la SEO build-time e i preview `noindex`.
- Formalizzato come opzionale il solo `edge-rewrite` same-origin su Vercel/Cloudflare, limitato a preview o scelte infrastrutturali deliberate.
- Formalizzato come rimosso/superato il modello hosted/proxy della 5.1, inclusi proxy frontend `/api` e `/media`, compat layer `.html`, marker legacy in `routes.js` e responsabilità SEO request-time del dev host frontend.

### Documentazione riallineata
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`: FASE 10 marcata completata, con esito implementazione e chiusura formale degli 8 criteri di accettazione.
- `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`: aggiunto il consuntivo finale tra i documenti autorevoli da leggere sempre nella 5.2.
- `docs/project/changelog.md`: aggiunta la voce di chiusura della FASE 10.

**Verifiche**:
- Nessuna nuova build o suite test eseguita: fase solo documentale.
- Consuntivo finale basato sulle verifiche verdi della FASE 9: **447/447 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-17 (FASE 9 - Test automatici e smoke multi-topologia)

### Smoke multi-topologia e guardrail
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE13_PrepareEdgeDeploy_CoversRemainingProviderTopologyMatrix` per coprire anche Cloudflare production `direct-backend` e Vercel preview `edge-rewrite`, verificando `runtime-config.js`, rewrite provider-specifiche, prerender route e preview `noindex`.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE14_SourceGuards_BlockLegacyProxyAndRootAliasRegression` per bloccare il ritorno di proxy `/api` e `/media` nel frontend hosted, endpoint hosted-only rimossi e alias root backend fuori da `/api`.

### Documentazione riallineata
- `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`: nuovo deliverable operativo della FASE 9.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `README_AGENT_5.2.md` e `docs/project/changelog.md`: marcata completata la FASE 9 e aggiornati i riferimenti autorevoli della 5.2.

**Verifiche**:
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **43/43 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **447/447 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-17 (FASE 8.1 - Fix backoffice catalogo film)

### Workspace admin film
- `frontend/CineBase.Web/wwwroot/films.html`: rimosso il bottone `Export` privo di azione e sostituite le label placeholder con KPI coerenti (`In uscita`, `Con trailer`, `Categorie attive`).
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`: ricerca, filtro categoria e paginazione operano ora sul catalogo completo; i KPI usano dati reali e il conteggio `In uscita` arriva da `API.getProgrammazioneFilms({ tab: 'uscita' })`, quindi resta allineato alla semantica backend già fissata.

### Guardrail test
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE12_AdminFilmsShell_RemovesDeadExport_And_UsesRealStatLabels` per bloccare la ricomparsa di CTA non cablate e card fake sulla shell `/admin/films`.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **445/445 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-17 (FASE 8 - SEO/static parity senza hosted-only)

### SEO/static build-time
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: ora richiede `--frontend-origin`, genera `robots.txt` e `sitemap.xml` in produzione, prerenderizza `/film/{idSlug}` e `/cinema/{idSlug}` in `/_prerender/` e aggiunge rewrite dedicate verso i file HTML build-time generati.
- `frontend/CineBase.Web/edge/routes-manifest.json` e `edge/README.md`: documentano `/_prerender/`, gli artefatti SEO di produzione, il nuovo parametro `--frontend-origin` e il fatto che la FASE 8 è stata chiusa.

### Runtime canonico post-idratazione
- `frontend/CineBase.Web/wwwroot/js/seo.js`: legge l'origine canonica da `meta name="x-cinebase-site-origin"` e, in preview, rispetta `meta name="x-cinebase-force-robots"`, così canonical e robots non tornano sull'host corrente del browser dopo `SEO.applyCurrentPage()`.
- `frontend/CineBase.Web/wwwroot/js/routes.js`: aggiunto `Routes.toSlug(...)` per produrre slug coerenti con i detail prerenderizzati.
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`, `scheda-film.js`, `my-cinemas.js`: i link, le canonical e il JSON-LD dei detail usano ora `/film/{id}-{slug}` e `/cinema/{id}-{slug}` invece dei path solo numerici.

### Test e documentazione riallineati
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: nuovo smoke end-to-end con backend mockato per eseguire davvero il generator in produzione e preview e verificare `robots.txt`, `sitemap.xml`, rewrite prerender, canonical assolute e preview `noindex`.
- `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`: nuovo deliverable operativo della fase con scopo, dettagli implementativi e verifiche.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `README_AGENT_5.2.md` e `docs/project/changelog.md`: riallineati al completamento della FASE 8.

**Verifiche**:
- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **444/444 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-17 (FASE 7 - Deploy recipe Vercel/Cloudflare)

### Edge/static deploy
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: nuovo generator che copia `wwwroot`, rigenera `js/runtime-config.js` per `direct-backend` o `edge-rewrite`, genera `vercel.json` oppure `_redirects` + `_headers` e, in preview, emette `robots.txt` bloccante.
- `frontend/CineBase.Web/edge/_redirects`, `_headers` e `vercel.json`: ora rappresentano gli esempi committed di produzione `direct-backend`, senza rewrite `/api` e `/media` implicite come default di prodotto.
- `frontend/CineBase.Web/edge/routes-manifest.json` e `edge/README.md`: distinguono esempi committed, generator, topologie supportate, policy preview `noindex` e separazione tra runtime frontend e infrastruttura edge.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: repo-root resolution irrigidita con supporto a `CINEBASE_REPO_ROOT`, così la suite resta eseguibile anche con `--artifacts-path` e bin del workspace lockati.

### Documentazione riallineata
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`: nuovo deliverable operativo della fase con scopo, modifiche, topologie coperte, verifiche e limiti residui rimasti alla FASE 8.
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`: runbook passo passo per setup provider-side su Vercel e Cloudflare Pages, con build command, variabili ambiente e checklist finale di verifica.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md` e `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`: FASE 7 marcata completata e inserita nel set di documenti autorevoli della 5.2.
- `docs/project/changelog.md`: nuova voce 2026-05-17 per la chiusura della FASE 7.

**Verifiche**:
- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology direct-backend --environment production --backend-origin https://api.cinebase.example --output-dir <temp>`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --output-dir <temp>`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology direct-backend --environment production --backend-origin https://api.cinebase.example --output-dir <temp>`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --output-dir <temp>`: **OK**.
- `$env:CINEBASE_REPO_ROOT = <workspace>; dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal --artifacts-path <temp> -p:UseAppHost=false`: **443/443 PASS, 0 FAIL, 0 SKIP**.

## Completato in sessione 2026-05-17 (Trailer TMDB, scheda film e seeder palinsesto 28 giorni)

### Backend e frontend
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs` e `backend/FilmAPI/Services/ProgrammazioneService.cs`: `FilmSchedaDTO` include ora `FilmatoPath`; `In uscita` significa film con `DataRilascio` entro 14 giorni e senza show schedulati nella rete.
- `frontend/CineBase.Web/wwwroot/scheda-film.html` e `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: trailer click-to-load in scheda film, embed lazy per YouTube/Vimeo, fallback ad apertura esterna per altri provider validi, cambio cinema senza doppio reload e protezione da risposte stale.

### Seeder e seed data
- `backend/scripts/FilmApiSeeder/TmdbClient.cs`: recupero `videos` da TMDB e selezione del trailer preferito con priorità a YouTube, trailer ufficiale e lingua `it`/`en`.
- `backend/scripts/FilmApiSeeder/Program.cs`: seed programmazione esteso da 7 a 28 giorni; quota dedicata di film `in uscita` senza show; i film `coming soon` vengono scelti in modo compatibile con eventuali show/ticketing già presenti.
- `backend/scripts/FilmApiSeeder/README.md`: documentato quando usare seed standard e quando preferire `--reset-shows --force` per rigenerare un palinsesto pulito.

### Documentazione riallineata
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`: introdotta `FASE 6.1` come coda esplicita post-FASE 6 con riferimento al documento dedicato.
- `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`: nuovo deliverable operativo della `FASE 6.1` con scopo, modifiche, verifiche e riferimenti del delta emerso in questa sessione.
- `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`: elenco documenti e prompt di avvio agent aggiornati per includere la nuova `FASE 6.1`.
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: semantica `In uscita` aggiornata a "film in arrivo senza show schedulati".
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: il requisito privacy/consenso sui trailer embedded è ora formulato come regola attiva, non più come ipotesi futura.
- `docs/tutorials/TUTORIAL_INDEX_PROGRAMMAZIONE_FRONTEND_CINEBASE.md`: indicatore `In uscita` riallineato alla presenza di data rilascio e assenza di show pianificati.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **443/443 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 6 - Contratto runtime API-first

Data: 2026-05-16

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: il default condiviso usa ora `http://localhost:5000/api`, `http://localhost:5000/media` e `deploymentMode = 'direct-backend'`; la modalità `/api` e `/media` relative resta disponibile solo come `edge-rewrite` esplicito.
- `frontend/CineBase.Web/wwwroot/js/api.js`, `auth.js` e `pages/acquista.js`: rimossi i fallback impliciti a `'/api'`; tutte le URL backend passano dal contratto runtime condiviso.
- `frontend/CineBase.Web/edge/README.md` e `edge/routes-manifest.json`: separati il default shared `direct-backend` e l'override opzionale `edge-rewrite` per le recipe same-origin.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiornati gli smoke per verificare il nuovo default runtime e l'assenza di `same-origin-proxy` negli artefatti frontend/edge.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **442/442 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 5 - CORS first-class e configurazione separata

Data: 2026-05-16

- `backend/FilmAPI/Services/FrontendEnvironment.cs`: nuovo helper condiviso per distinguere URL pubblica frontend e allowlist CORS, con normalizzazione centralizzata di entrambe le superfici.
- `backend/FilmAPI/Program.cs`: la policy `AllowCineBaseFrontend` legge ora `CORS_ALLOWED_ORIGINS` invece di derivare le origini browser dalla stessa variabile usata per i link frontend.
- `backend/FilmAPI/Services/AuthService.cs`, `AccountDeletionService.cs`, `ExternalAuthService.cs`, `UserAdminService.cs`, `PagamentoService.cs`, `BigliettoService.cs` e `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: i link/redirect frontend pubblici sono ora composti a partire da `FRONTEND_PUBLIC_BASE_URL`.
- `backend/.env` e `backend/.env.example`: contratto ambiente riallineato a `FRONTEND_PUBLIC_BASE_URL` + `CORS_ALLOWED_ORIGINS`.
- `tests/backend/Integration/CorsConfigurationIntegrationTests.cs`: aggiunte verifiche su origin consentite/non consentite, preflight `OPTIONS`, header `Authorization`/`Content-Type`, fetch autenticati e upload media senza `AllowCredentials()`.
- `frontend/CineBase.Web/edge/README.md`: chiarito che le preview edge same-origin possono evitare aperture CORS non-prod lato backend.

**Verifiche**:
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~AccountDeletionIntegrationTests|FullyQualifiedName~AccountTokenIntegrationTests|FullyQualifiedName~CheckoutHostedIntegrationTests|FullyQualifiedName~BigliettoServiceTests" --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **442/442 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 4 - Frontend hosted minimale

Data: 2026-05-16

- `frontend/CineBase.Web/Program.cs`: riscritto come host minimale che serve solo asset statici e route canoniche, senza dipendenza runtime dal backend.
- Rimosse dal frontend hosted tutte le responsabilità fuori target 5.2: proxy `/api/*` e `/media/*`, `robots.txt`, `sitemap.xml`, header `Link`/`X-Robots-Tag` e SEO request-time dei detail.
- `frontend/CineBase.Web/appsettings.Development.json`: eliminata la configurazione `CineBase.BackendBaseUrl`, non più necessaria a un dev host static-first.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: smoke riallineati per verificare shell canoniche, `404` sulle superfici backend/SEO rimosse e disponibilità degli asset statici locali utili allo sviluppo.
- `frontend/CineBase.Web/edge/README.md` e `edge/routes-manifest.json`: chiarito che il frontend hosted è ora solo un host minimale, mentre recipe edge e pipeline SEO completa restano lavori delle fasi successive.

**Verifiche**:
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **437/437 PASS, 0 FAIL, 0 SKIP**.

### Aggiornamento post-FASE 2 — Hardening runtime frontend API-first

Data: 2026-05-16

- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: il `sendBeacon` di rilascio hold non usa più un path hardcoded `/api/...`, ma la risoluzione canonica via runtime config.
- `frontend/CineBase.Web/wwwroot/js/pages/home.js`, `scheda-film.js`, `programmazione.js`, `my-cinemas.js`, `films.js`: rimossi i fallback che forzavano `/media` same-origin; i page script delegano ora a `window.CineBaseRuntime.buildMediaUrl(...)` senza reintrodurre assunzioni nascoste di topologia.
- Verifica grep finale sul runtime pubblico: nessun hardcoded `/api/...` residuo nei page script; residui intenzionali solo in `runtime-config.js` per la normalizzazione media e in `api.js` per l'endpoint canonico `buildApiRequestUrl('/media/covers')`.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/home.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**.

### Riepilogo FASE 3 - Frontend canonical-only

Data: 2026-05-16

- `frontend/CineBase.Web/wwwroot/js/routes.js`: rimossi `LEGACY_TO_NAME`, `NAME_TO_LEGACY`, `toCanonicalUrl(...)` e la risoluzione delle route dinamiche senza identificativo; il runtime riconosce solo path canonici.
- `frontend/CineBase.Web/wwwroot/js/auth.js` e `route-guard.js`: i redirect interni non accettano più target `.html`, quindi login e social callback non ricostruiscono compatibilità legacy nascosta.
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js`, `esito-acquisto.js`: eliminato il parsing dei vecchi query param route-based (`id`, `IdCinema`, `showId`, `orderId`).
- `frontend/CineBase.Web/Program.cs`: rimosso il redirect automatico delle vecchie page route `.html`; le vecchie entry page ora restituiscono `404`, e i fallback senza identificativo `/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito` non sono più serviti.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: riallineati gli smoke per verificare `404` sulle superfici legacy rimosse e `200` sulle sole route canoniche ancora supportate.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **438/438 PASS, 0 FAIL, 0 SKIP**.
- Grep strutturali su `frontend/CineBase.Web/wwwroot/js`: nessun riferimento residuo a page route `.html`, `LEGACY_TO_NAME`, `NAME_TO_LEGACY`, `toCanonicalUrl(...)` o parsing query route-based legacy.

## Stato Iterazione 5.1

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Preflight, baseline e inventario rotte | **Completata** | 2026-05-14 | 28 pagine, ~90 route API, ~130 ref `.html`, 46 `window.location`, matrice collisioni compilata; baseline 398/398 PASS; vedi `docs/project/dev_iteration/5.1/FASE0_Inventario.md` |
| FASE 1 - URL strategy e route manifest | **Completata** | 2026-05-14 | `routes.js` creato (31 route canoniche, mapping legacy, helper); `route-guard.js`, `auth.js`, `admin-shell.js`, `navbar.js` adottano Routes; 27 HTML aggiornati con `<script src="/js/routes.js">`; 398/398 PASS | |
| FASE 2 - Namespace API `/api` e compat layer | **Completata** | 2026-05-14 | 16 endpoint file rifattorizzati a `IEndpointRouteBuilder`; `app.MapGroup("/api")` in `Program.cs`; legacy root alias preservati; Stripe webhook e OIDC callback immutati; frontend `api.js`/`auth.js`/page JS con `/api` prefix; `API_BASE_URL='/api'`; 0 hardcoded `localhost:5000` residui; 398/398 PASS |
| FASE 3 - Clean routes frontend ASP.NET Core | **Completata** | 2026-05-14 | `CineBase.Web` serve route canoniche pulite, redirect 301 legacy `.html` con query preservate, path dinamici `/film`, `/cinema`, `/prenotazione` supportati, `/api/*` e asset esclusi; route guard/template loader allineati; 398/398 PASS |
| FASE 4 - Migrazione helper shared e navigazione | **Completata** | 2026-05-14 | Helper Routes estesi; route guard/auth/admin shell/navbar/footer e flussi checkout/account/admin migrati a URL canoniche; `.html` residuo solo in compat/component layer; 398/398 PASS |
| FASE 4.1 - Audit frontend post-migrazione e consolidamento routing | **Completata** | 2026-05-15 | Audit consolidato nella fonte unica; corretti loader/admin shell, rimossi residui frontend verificati, refactor minimo di `Program.cs`; frontend build OK, backend test 398/398 PASS |
| FASE 5 - Hardening SEO tecnico | **Completata** | 2026-05-15 | Metadata minimi su pagine canoniche, `seo.js` per detail dinamici, `robots.txt`, `sitemap.xml`, canonical header e `noindex` coerente |
| FASE 6 - SEO reale superfici pubbliche | **Completata** | 2026-05-16 | Home e programmazione con HTML iniziale più utile; detail film/cinema con metadata e structured data server-assisted; 398/398 PASS |
| FASE 7 - Predisposizione deploy dual-mode | **Completata** | 2026-05-16 | `runtime-config.js`, proxy same-origin `/media`, artefatti edge (`_redirects`, `vercel.json`, manifest, README`) e CORS backend derivabile dal dominio frontend; 398/398 PASS |
| FASE 8 - Strategia alternativa conservativa | **Non necessaria** | 2026-05-16 | Piano B già documentato nel piano, ma non attivato: `/api` è stato introdotto con successo in FASE 2 e consolidato nelle fasi successive |
| FASE 9 - Test, smoke routing, verifiche | **Completata** | 2026-05-16 | Build/test/smoke/grep verdi; 427/427 PASS; Edge headless OK su route pubbliche/protette/admin; limiti dual-mode classificati: query -> path `accettato`, SEO detail hosted-only `follow-up`, `robots`/`sitemap` hosted-only `pre-cutover edge` |
| FASE 10 - Documentazione finale e cutover | **Completata** | 2026-05-16 | Cutover hosted approvato; target edge/static predisposto ma non ancora approvato per parità SEO; phase-out del compat layer e rollback documentati |

### Riepilogo FASE 3 — Clean routes frontend ASP.NET Core

Data: 2026-05-14

- `frontend/CineBase.Web/Program.cs`: introdotti mapping espliciti per tutte le route pagina canoniche senza `.html`; rimossi `UseDefaultFiles()` e redirect `/ -> /index.html`.
- Redirect legacy 301 da tutte le pagine `.html` alle URL canoniche, con query preservate e parametri principali trasformati nel path (`id`, `IdCinema`, `showId`, `orderId`).
- `routes.js`: `Routes.getPath()` passa ai path canonici e riconosce route dinamiche pulite.
- `route-guard.js`, `template-loader.js`, `api.js`, `navbar.js`: riconoscimento dei path canonici per permessi, layout, admin area e active state.
- `scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js`, `esito-acquisto.js`: parsing minimo dei parametri da path canonico per non rompere detail e checkout dopo redirect legacy.

**Verifiche**:
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `node --check` sui JS modificati: **OK**.
- Smoke HTTP frontend: **OK** su route canoniche, redirect legacy, asset statici e isolamento `/api/*`.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 4 — Migrazione helper shared, navigazione e flussi critici

Data: 2026-05-14

- `routes.js`: aggiunti helper per query/hash e normalizzazione canonica dei redirect legacy interni.
- `route-guard.js`: permessi basati su route names canonici; legacy riconosciuto solo tramite manifest Routes.
- `auth.js` e URL generati dal backend: redirect login/post-login/social, link email account, validazione biglietti e ritorni Stripe normalizzati su route pulite (`/accedi`, `/accesso/social/callback`, `/password/reimposta`, `/account/cancellazione/conferma`, `/admin/biglietti/validazione`, `/prenotazione/esito/{orderId}`).
- `api.js`, `template-loader.js`, `admin-shell.js`, `navbar.js`: detection/admin shell/sidebar/logout/active state allineati a `/admin/*`, `/account` e `/`.
- `navbar-landing.html`, `footer-landing.html` e link statici HTML aggiornati alle route canoniche.
- Flussi programmazione/film/cinema/checkout/profilo/shows migrati a `/film/{id}`, `/cinema/{id}`, `/prenotazione/*/{id}` e `/admin/rimborsi/revisioni`.
- Residui `.html` attesi: solo mapping legacy in `routes.js` e fetch componenti `/components/*.html` in `template-loader.js`.

**Verifiche**:
- `node --check` sui JS modificati: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- Grep strutturali: **OK**; nessun host locale hardcoded, nessun redirect `window.location` diretto a `.html`, residui `.html` solo compat/component.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.

### Fix post-FASE 4 — Runtime dev `/api` e social login

Data: 2026-05-14

- `frontend/CineBase.Web/Program.cs`: aggiunto proxy same-origin `/api/{**path}` verso il backend configurato, con esclusione degli header hop-by-hop e forwarding di query/body/header.
- `frontend/CineBase.Web/appsettings.Development.json`: aggiunta configurazione `CineBase.BackendBaseUrl = http://localhost:5000`, con supporto a override via environment variable `CINEBASE_BACKEND_BASE_URL`.
- `frontend/CineBase.Web/Program.cs`: aggiunto handler `GET /favicon.ico` che risponde `204 No Content` per evitare 404 locali non significativi.
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`: salvataggio sessione anticipato prima di `API.acceptLegalDocuments()`, cleanup auth su failure e fallback redirect finale alla route canonica home `/`.
- Root cause corretti: richieste browser a `/api/*` su porta frontend senza proxy e legal acceptance social eseguita senza bearer token persistito lato client.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.

### FASE 4.1 — Audit frontend post-migrazione e consolidamento routing

Data completamento: 2026-05-15

- Obiettivo: classificare il frontend tra codice attivo, compat layer temporaneo, codice probabilmente morto e codice morto verificato, senza rimuovere alla cieca il layer legacy.
- Perimetro iniziale: `frontend/CineBase.Web/Program.cs`, `wwwroot/js/routes.js`, `route-guard.js`, `template-loader.js`, `api.js`, `auth.js`, componenti HTML e page script che partecipano al routing.
- Output atteso: inventario dei residui legacy, raccomandazioni di cleanup sicuro, proposta di consolidamento di `Program.cs` e riduzione dei punti di drift con `routes.js`.
- Vincolo operativo: nessuna rimozione indiscriminata del compat layer; ogni eventuale cleanup deve essere preceduto da classificazione e verifica.
- Impatto atteso: baseline più stabile per FASE 5 (SEO tecnico), FASE 7 (dual-mode), FASE 9 (smoke/grep) e FASE 10 (documentazione finale e phase-out legacy).

**Esito**:
- Fonte unica dettagliata: `docs/project/dev_iteration/5.1/FASE4_1_AuditFrontend.md`.
- Nessun metodo morto in `Program.cs`; compat layer ancora parzialmente necessario e documentato come residuo temporaneo.
- Cleanup applicato: rimossi `footer-admin.html`, reference runtime a `navbar-admin.html`/`footer-admin.html`, export non consumati di `routes.js`, eventi `routeguard:*` senza listener e `API.getAccountSecurity()` ridondante.
- Consolidamento applicato: `template-loader.js` ora tratta coerentemente anche `/admin` come `admin shell`; `Program.cs` raggruppa i mapping pagina via `MapPages(...)` senza cambiare comportamento.

**Verifiche**:
- `node --check` su `routes.js`, `route-guard.js`, `template-loader.js`, `api.js`, `auth.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 5 — Hardening SEO tecnico

Data: 2026-05-15

- `frontend/CineBase.Web/wwwroot/js/seo.js`: nuovo helper condiviso per `title`, `description`, `canonical`, `robots`, Open Graph e Twitter card coerenti con le route canoniche.
- Pagine pubbliche indicizzabili aggiornate con metadata SEO minimi direttamente nell'HTML; pagine utility/account/checkout/admin marcate con `noindex,nofollow` e canonical coerente.
- `frontend/CineBase.Web/Program.cs`: aggiunti `robots.txt`, `sitemap.xml`, header `Link rel="canonical"` su tutte le pagine e `X-Robots-Tag` sulle superfici non indicizzabili.
- `scheda-film.js` e `my-cinemas.js`: metadata raffinati con titolo e descrizione reali quando vengono caricati i dati del detail.
- La route di sicurezza `/film` senza identificativo non è più candidabile all'indice: resta disponibile come fallback tecnico ma viene esplicitamente marcata `noindex` lato server.
- `sitemap.xml` pubblica sempre le superfici statiche indicizzabili e aggiunge i detail dinamici quando il backend canonico è raggiungibile.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.
- Smoke HTTP su istanza temporanea frontend: `robots.txt` **200**, `sitemap.xml` **200**, `X-Robots-Tag` su `/film` e `Link rel="canonical"` su `/film` e `/programmazione` verificati.

### Riepilogo FASE 6 — SEO reale superfici pubbliche

Data: 2026-05-16

- `frontend/CineBase.Web/Program.cs`: introdotto un layer server-assisted minimo per le superfici detail `/film/{id}` e `/cinema/{id}`; la risposta iniziale può ora includere `title`, `description`, `canonical`, social metadata e structured data coerenti con la risorsa richiesta.
- `frontend/CineBase.Web/wwwroot/index.html`: hero e contenuto introduttivo riscritti in ottica utente finale; aggiunto structured data `WebSite` per dare al crawler una home meno povera e meno dipendente dal fetch client-side.
- `frontend/CineBase.Web/wwwroot/programmazione.html`: aggiunta intro semantica con `h1`, testo reale e linking interno utile; la pagina resta client-driven per cinema selezionato, filtri e geolocalizzazione opzionale, ma non è più una shell SEO-povera.
- `frontend/CineBase.Web/wwwroot/scheda-film.html` e `my-cinemas.html`: aggiunti hook per preface HTML e structured data; `scheda-film.js` e `my-cinemas.js` rifiniscono metadata e JSON-LD quando l'idratazione client completa i dati.
- `frontend/CineBase.Web/wwwroot/js/seo.js`: esteso per gestire anche `application/ld+json`, così le superfici pubbliche possono evolvere verso prerender leggero o structured data più ricca senza introdurre un nuovo helper parallelo.

**Decisione documentata sulle pagine client-driven**:
- Home: resta static-first con featured grid idratata lato client, perché la priorità della fase era arricchire l'HTML iniziale senza accoppiare la home a query runtime complesse.
- Programmazione: resta client-driven perché dipende da cinema selezionato, ricerca, categoria, tab dinamiche e geolocalizzazione opzionale.
- Scheda film e dettaglio cinema: ricevono invece un supporto server-assisted mirato, perché sono le superfici più condivisibili e più adatte a metadata deterministici basati su ID.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.
- Smoke HTTP dedicato su istanze temporanee backend/frontend: detail film e cinema restituiscono HTML iniziale con titolo/nome reali e header `Link rel="canonical"` coerente.

### Aggiornamento operativo — copy home e refresh palinsesto locale

Data: 2026-05-16

- `frontend/CineBase.Web/wwwroot/index.html`: raffinato il copy della card "Scelta rapida" sostituendo la formulazione tecnica `superficie pubblica` con `pagina del sito`.
- Verifica DB reale: la programmazione seedata due settimane prima risultava scaduta, con `0` show futuri disponibili e ultima data `2026-05-15`.
- `backend/scripts/FilmApiSeeder/Program.cs`: corretto il reset `--reset-shows` per includere anche `ManualRefundReviews`, `OrdineRefunds` e `ShowCancellations`, così la rigenerazione del palinsesto torna compatibile con lo schema corrente.
- Rigenerazione completata con `FilmApiSeeder`: ripristinati `1992` show futuri tra `2026-05-16` e `2026-05-22`, distribuiti su `20` cinema e `64` film.

**Verifiche**:
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force`: **OK**.
- `mysqlsh` su DB locale: prossimo show `2026-05-16 08:30:00 UTC`, ultimo show `2026-05-22 20:00:00 UTC`.

### Riepilogo FASE 7 — Predisposizione deploy dual-mode hosted + edge

Data: 2026-05-16

- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: introdotta una sorgente runtime condivisa per `apiBaseUrl`, `mediaBaseUrl` e modalità di deploy, con default same-origin (`/api`, `/media`) ma override possibili per hosting separato.
- Tutte le pagine HTML del frontend caricano ora `runtime-config.js`; `api.js`, `auth.js` e gli helper che risolvono le copertine film usano la configurazione runtime invece di assumere un host implicito o un path media fisso.
- `frontend/CineBase.Web/Program.cs`: il proxy same-origin del frontend hosted non copre più solo `/api/*`, ma anche `/media/*`, così la build resta coerente anche quando il browser parla con il frontend ASP.NET Core anziché direttamente con il backend.
- `backend/FilmAPI/Program.cs`: la policy CORS del backend deriva ora dal dominio `FRONTEND_BASE_URL` e può essere estesa con `FRONTEND_ALLOWED_ORIGINS`, così il dual-mode non si ferma a rewrite teorici ma resta compatibile con frontend servito su un origin separato.
- `backend/.env.example`: documentata la nuova variabile `FRONTEND_ALLOWED_ORIGINS`.
- Aggiunti gli artefatti `frontend/CineBase.Web/edge/_redirects`, `edge/vercel.json`, `edge/routes-manifest.json` ed `edge/README.md` per descrivere rewrites, redirect legacy, proxy `/api` + `/media`, caching prudente e limiti residui del pure static export.
- Limiti documentati esplicitamente: la promozione query -> path dei legacy detail resta piena solo in hosted mode ASP.NET Core; l'enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}` resta hosted-only finché non verrà introdotto prerender o generazione statica dedicata.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/home.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**.
- Parsing JSON di `frontend/CineBase.Web/edge/vercel.json`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.
- Grep strutturale su `frontend/CineBase.Web/wwwroot`: nessun `http://localhost:5000` o `http://localhost:5001` residuo nel runtime frontend pubblico.

### Aggiornamento documentale — indirizzo FASE 9/10 sui limiti dual-mode residui

Data: 2026-05-16

- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: FASE 9 e FASE 10 chiarite per trattare esplicitamente i tre limiti residui del dual-mode, non come nota generica ma come decisione operativa da verificare e classificare.
- Priorità raccomandata per un futuro cutover edge reale: prima `robots.txt` e `sitemap.xml`, poi l'eventuale promozione completa query -> path dei legacy detail solo se il traffico legacy lo giustifica; l'enrichment SEO hosted-only dei detail resta invece follow-up dedicato, non micro-fix da infilare nella FASE 9.
- Criterio documentale introdotto: a chiusura iterazione i limiti residui devono risultare marcati come `accettati`, `pre-cutover edge` o `follow-up`, così il passaggio hosted -> edge non resta ambiguo.

### Decisione FASE 8 — fallback plan non attivato

Data: 2026-05-16

- La FASE 8 non richiede ulteriori cambi codice: il suo scopo era documentare un piano B solo per il caso in cui l'introduzione di `/api` risultasse troppo costosa o bloccante.
- Quel piano B risulta già descritto in `docs/project/dev_iteration/5.1/PianoDiLavoro.md` (`§3.4` e `§17`), quindi il deliverable documentale esiste già.
- Poiché la FASE 2 ha introdotto con successo il namespace `/api` e le FASI 3-7 lo hanno consolidato nel runtime hosted/dual-mode, il fallback `/app/*` + `/backoffice/*` resta solo come opzione storica di mitigazione e viene marcato come **non necessario** per questa iterazione.

### Riepilogo FASE 9 — smoke routing, parita `/api` e classificazione gap dual-mode

Data: 2026-05-16

- `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`: aggiunti 6 test per fissare la parita del namespace canonico `/api` su auth, external exchange, catalogo pubblico, checkout, profilo, admin utenti e header `Location` delle create.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunti 23 smoke test hosted su route canoniche, redirect legacy `.html`, promozione query -> path in hosted mode, `robots.txt`, `sitemap.xml`, header SEO, detail server-assisted e artefatti edge.
- `tests/backend/FilmAPI.Tests.csproj`: aggiunto riferimento a `frontend/CineBase.Web/CineBase.Web.csproj`; `frontend/CineBase.Web/FrontendAssemblyMarker.cs` introdotto per hostare il frontend direttamente nella suite test.
- `backend/FilmAPI/Endpoints/EndpointRouteLocation.cs` + endpoint POST interessati: corretti gli header `Location` in modo che, quando la richiesta entra da `/api/*`, la risposta non torni ai path legacy root ma resti coerente con il namespace canonico.
- `frontend/CineBase.Web/Program.cs`: corretto il rendering JSON-LD dei detail hosted, che nei nuovi smoke FASE 9 ha evidenziato la perdita di chiavi `@context` e `@type`; ora `Movie` e `MovieTheater` risultano serializzati correttamente nel primo HTML.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: rimossi riferimenti `.html` non runtime nei commenti, così il grep finale separa meglio i residui compat intenzionali dal rumore documentale.

**Verifiche**:
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **427/427 PASS, 0 FAIL, 0 SKIP**.
- `node --check` sui 14 file JS richiesti dalla fase: **OK**.
- Grep strutturali: nessun host locale hardcoded residuo; nessun redirect hardcoded `window.location` verso `.html`; riferimenti `.html` residui solo nei compat layer intenzionali (`routes.js` per mapping legacy, `template-loader.js` per componenti statici).
- Smoke browser reale via Microsoft Edge headless: **OK** su home, programmazione, route protette (`/account` anonimo -> login; utente autenticato su `/account`), guard admin (`/admin` utente -> home con `forbidden` consumato da `home.js`), deep link utente (`/prenotazione/posti/{showId}`, `/prenotazione/pagamento/{orderId}`, `/prenotazione/esito/{orderId}`) e route admin principali.

**Classificazione esplicita dei 3 limiti dual-mode residui**:
- Promozione query -> path dei legacy detail: **accettata per il cutover hosted e anche per un primo cutover edge**, perché in hosted mode la promozione resta completa e negli artefatti edge il fallback degradato verso path canonico base con query preservata e documentato risulta coerente e funzionale.
- Enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}` in pure static mode: **follow-up esplicito**, non blocker della chiusura FASE 9; la parità richiede una fase dedicata di prerender/static generation o edge rendering leggero.
- `robots.txt` e `sitemap.xml` hosted-only: **da chiudere prima di un cutover edge reale orientato all'indicizzazione**; finché il target produttivo resta hosted ASP.NET Core, il gap può restare documentato senza bloccare la chiusura della fase.

### Riepilogo FASE 10 — documentazione finale, cutover e rollback

Data: 2026-05-16

- `docs/project/status.md`, `docs/project/changelog.md`, `docs/project/dev_iteration/5.1/PianoDiLavoro.md` e `frontend/CineBase.Web/edge/README.md`: allineati per chiudere formalmente l'iterazione 5.1.
- Decisione di cutover: approvato il target produttivo hosted ASP.NET Core con proxy same-origin; il target edge/static resta predisposto per preview o follow-up tecnico, ma non è approvato come cutover orientato alla parità SEO.
- Fonti autorevoli delle route canoniche: `frontend/CineBase.Web/wwwroot/js/routes.js`, `docs/project/dev_iteration/5.1/PianoDiLavoro.md` (`§4`) e `frontend/CineBase.Web/edge/routes-manifest.json`.
- Route legacy da deprecare ma ancora attive: pagine `.html` con redirect 301, alias API root pre-`/api`, fallback senza identificativo (`/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito`) e parsing query legacy nei page script.
- Durata prevista del compat layer: mantenerlo per l'intera prima finestra di stabilizzazione successiva al cutover hosted; nessuna rimozione nella 5.1, con revisione solo in una fase dedicata supportata da smoke e osservabilità.
- Esito sintetico FASE 4.1: routing/frontend classificati come `attivo` con `compat layer temporaneo`; candidati morti verificati già rimossi (`footer-admin.html`, reference admin orfane, export `routes.js` non consumati, eventi `routeguard:*`, `API.getAccountSecurity()`).
- Ordine raccomandato di phase-out: prima gli alias API root legacy, poi i fallback senza identificativo e il parsing query legacy ormai non usato; mantenere invece più a lungo i redirect 301 delle `.html`, che sono il layer meno costoso e più utile per link esterni e rollback.
- Rollback minimo documentato: tenere attivi gli alias API legacy, poter deviare temporaneamente le route canoniche verso gli HTML legacy, disattivare solo i redirect più invasivi se rompono flow critici e non rimuovere mai insieme canonical e legacy nello stesso rollback.
- Decisione finale sui gap dual-mode: `query -> path` accettato per il cutover, SEO server-assisted detail classificato come follow-up, `robots.txt`/`sitemap.xml` da chiudere prima di un cutover edge reale orientato all'indicizzazione.
- Hardening post-FASE 10: `BigliettoService` ora normalizza `TICKET_VALIDATION_BASE_URL` sia assoluto sia relativo; nel caso standard `.env` e `.env.example` mantengono il path relativo `/admin/biglietti/validazione`, che viene composto automaticamente con `FRONTEND_BASE_URL`.
- Verifiche aggiuntive FASE 10: nessuna nuova build o suite test, perché la fase è solo documentale; le decisioni si basano sulle verifiche verdi della FASE 9 (`427/427 PASS`, smoke hosted e browser Edge headless).

## Stato Iterazione 5

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 1 - Modello dati credenziali, provider esterni e audit | **Completata** | 2026-05-09 | Migration `AddAccountSecurityAndExternalLogins`; User esteso (PasswordHash nullable, NormalizedEmail, AuthVersion, IsDisabled); 5 nuove entità; 2 nuovi enum; migration applicata al DB reale; 198/198 PASS |
| FASE 2 - Infrastruttura email account e token temporanei | **Completata** | 2026-05-09 | `AccountTokenService` con SHA-256; `AccountEmailService` SMTP; `UserSecurityAuditService`; `RedirectUrlValidator`; fake email nei test; 227/227 PASS |
| FASE 3 - Backend cambio password e recupero password | **Completata** | 2026-05-09 | `POST /auth/change-password`, `forgot-password`, `reset-password`, `set-password/request`, `GET /auth/security/me`; rate limiting; revoca sessioni; 28 nuovi test; 255/255 PASS |
| FASE 4 - Backend social login Google/Microsoft per utenti `User` | **Completata** | 2026-05-10 | OIDC Authorization Code + PKCE; Google aperto a email verificate; Microsoft aperto ad account personali e work/school; exchange code one-time; 20 nuovi test; 275/275 PASS |
| FASE 5 - Backend admin utenti: creazione, invito, elevazione e hardening ruoli | **Completata** | 2026-05-10 | `IUserAdminService` esteso; `UserAdminService` con listing paginato/filtrato, inviti PowerUser/Admin, cambio ruolo con validazioni forti, invio setup password; `AuthVersion` incrementato su cambio ruolo; `ResetPasswordAsync` supporta token `AdminInvite`; 30 nuovi test; 305/305 PASS |
| FASE 6 - Frontend login, recupero password e sicurezza profilo | **Completata** | 2026-05-10 | Bottoni social login/registrazione, pagine recupero/reset/social complete, sezione sicurezza profilo, redirect frontend hardenizzati; fix runtime OIDC reali Google/Microsoft; backend 305/305 PASS; frontend build OK |
| FASE 6.1 - Fix e miglioramenti profilo, cinema preferito e UX account | **Completata** | 2026-05-10 | Recupero password anti-enumerazione rifinito; cinema preferito persistente da `my-cinemas`; profilo riorganizzato in dashboard con accordion; ordini/biglietti paginati; navbar Biglietti apre la sezione dedicata; backend 305/305 PASS; frontend build OK |
| FASE 7 - Frontend admin gestione utenti elevati | **Completata** | 2026-05-10 | Nuova pagina `utenti.html` con tabella paginata/filtrata, modali invito PowerUser/Admin, cambio ruolo hardenizzato, dettaglio sicurezza, invio setup password; sidebar link visibile solo Admin; route guard AdminOnly; UI theme-aware con brand token; 305/305 PASS; frontend build OK |
| FASE 7.1 - GDPR: cancellazione account, portabilità dati e anonimizzazione | **Completata** | 2026-05-10 | `AccountDeletionService` con export/anonymize/delete/disable; 7 endpoint (3 self-service + 4 admin); `AnonymizedAtUtc` su User; `DeleteAccount` token purpose; colonna Stato in `utenti.html`; pagina `conferma-cancellazione.html`; 22 nuovi test; 327/327 PASS; smoke test reale Microsoft ri-registrazione OK |
| FASE 7.2 - CinemaStaff scoped per cinema e permessi operativi | **Completata** | 2026-05-10 | Nuovo ruolo `CinemaStaff` (enum value 3) senza rinumerare ruoli esistenti; `UserCinemaAssignment` con capability `CanValidateTickets`, `CanTopUpCredit`, `CanManageShows`; `ICinemaAccessService` enforcement backend; policy `CinemaStaffOrPowerUserOrAdmin` + `GlobalBackoffice`; validazione ticket, ricarica credito e show scoped per cinema; `GET /staff/me/cinemas`; endpoint assegnazioni admin; blocco social per CinemaStaff; integrazione GDPR; frontend route guard/sidebar/utenti aggiornati; fix post-smoke su invito staff, ruoli dinamici, redirect, navbar, dropdown cinema e filtro sala show; 11 nuovi test; 338/338 PASS |
| FASE 7.3 - Hardening frontend pagine protette e UX route guard | **Completata** | 2026-05-10 | `route-guard-pending` globale, attesa `auth:ready`, `RouteGuard.whenReady()` e bootstrap differito di shell/API/template; template statico accettato; no flicker percepibile nei test manuali; frontend build OK |
| FASE 7.4 - GDPR web compliance: informative legali, cookie/tecnologie e trasparenza frontend | **Completata** | 2026-05-10 | `privacy.html`, `cookie.html`, `termini-condizioni.html` con placeholder centralizzati; inventario `localStorage` documentato; geolocalizzazione opt-in con preferenza temporanea 7 giorni senza persistenza coordinate; link legali footer/login/registrazione/pagamento; banner cookie leggero; registrazione con checkbox e salvataggio versioni; social login con interstitial condizionato da `RequiresLegalAcceptance`; `POST /auth/me/legal-acceptance`; migration `AddLegalAcceptanceFields`; 338/338 PASS |
| FASE 7.5 - Annullamento show, rimborsi e notifiche utenti | **Completata** | 2026-05-10 | `ShowState`, `ShowCancellation`, `OrdineRefund`, `ManualRefundReview`, `RefundStatus`; 8 endpoint `GlobalBackoffice`; `ShowCancellationService` con preview, cancel, process/retry refund, retry email, manual reviews e fix post-review; Stripe `CreateRefundAsync`/`ExpireCheckoutSessionAsync`/`CustomerEmail` prefill; blocchi SeatHold/Checkout/Pagamento/Validazione su show `Cancelled`; UI `shows.html` con badge stato, modale annullamento, dettaglio cancellation, CTA retry/manual review e fix UX post-smoke per toast/errori inline; ricerca manual review per ordine/email/film; review post-implementazione completata; **370/370 PASS**, poi **35/35 PASS** su suite ShowCancellation post-fix UX; rebuild test project **0 warning / 0 error** |
| FASE 8 - Test automatici estesi auth/security | **Completata** | 2026-05-11 | 28 nuovi test (10 CinemaStaff, 3 ExternalAuth, 3 AdminUserSecurity, 3 AccountDeletion, 3 ShowCancellation, 6 LegalAcceptance); estesi i file test esistenti e creato `LegalAcceptanceIntegrationTests.cs`; 398/398 PASS; build backend/frontend/test OK; node --check OK; grep mirati coerenti |
| FASE 9 - Smoke test runtime e verifica manuale sicurezza | **Completata** | 2026-05-11 | Build backend/frontend/test: 0w/0e; 398/398 PASS; node --check OK; 20 aree grep sicurezza superate; verifica browser reale OK (Google/Microsoft login, Stripe test mode, SMTP) — tutti i flussi Admin/Power/CinemaStaff/User/anonimo funzionanti |
| FASE 10 - Documentazione finale | **Completata** | 2026-05-11 | `.env.example` aggiornato (+8 variabili: rate limiting, cleanup intervals); `.env` allineato (+10 variabili); 4 tutorial verificati; consuntivo iterazione con metriche e verifica 18 vincoli sicurezza; 398/398 PASS |

### Aggiornamento FASE 7.5 — UX annullamento show e verifica rimborso Stripe

Data: 2026-05-11

- Root cause UX: il backend di annullamento show risultava coperto e funzionante, ma gli avvisi frontend erano mostrati tramite toast con priorità visiva non sufficiente rispetto al modale; l'utente poteva quindi non vedere errori come checkbox di conferma rimborso non selezionata o messaggi backend.
- `frontend/CineBase.Web/wwwroot/js/utils.js`: il container toast viene portato sopra i modali (`z-index: 9999`) e marcato con `aria-live`.
- `frontend/CineBase.Web/wwwroot/shows.html`: aggiunto un messaggio inline nel modale di annullamento show.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: validazioni e fallimenti API vengono mostrati nel modale e come toast; il riepilogo di successo espone anche conteggi email inviate/non inviate.
- Verifica DB reale con `mysqlsh`: show `8960` annullato, ordine `ORD-20260511155700-eb69cdf8`, refund Stripe `re_3TVwDBKia25E7J9L190ZC9Dq` in stato `succeeded`, biglietti `Cancelled`, email tracciata senza errore.

**Verifiche**:
- `node --check frontend/CineBase.Web/wwwroot/js/utils.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter ShowCancellation`: **35/35 PASS, 0 FAIL, 0 SKIP**.

### Aggiornamento biglietti e-mail/PDF — orario show locale

Data: 2026-05-11

- Caso verificato su DB reale con `mysqlsh`: ordine `ORD-20260511155700-eb69cdf8`, utente `info.malafronte@gmail.com`, show `8960`, film `Lei`, `CineBase Bergamo Orio - Sala 3`, posto `GALLERIA-CENTRO` fila 9 posto 7; `StartAtUtc` risulta salvato correttamente come `2026-05-12 20:15:00`.
- Root cause: e-mail e PDF interpretavano il valore dello show come UTC e lo riconvertivano in `Europe/Rome`; a maggio la conversione aggiungeva due ore, stampando `22:15` al posto di `20:15`.
- `backend/FilmAPI/Services/ShowDateTimeFormatter.cs`: introdotto formatter condiviso per stampare l'orario spettacolo come wall-clock locale del cinema, coerente con i dati persistiti.
- `backend/FilmAPI/Services/EmailService.cs` e `backend/FilmAPI/Services/PdfService.cs`: rimossa la conversione timezone dai template e dal PDF biglietti.
- `tests/backend/Integration/TicketIntegrationTests.cs`: aggiunta assert sul PDF per garantire la stampa di `Data e ora show: 12/05/2026 20:15`.

**Verifiche**:
- `dotnet test "tests\\backend\\FilmAPI.Tests.csproj" --filter "FullyQualifiedName~TicketIntegrationTests"`: **6/6 PASS, 0 FAIL, 0 SKIP**.

### Riferimenti GDPR Iterazione 5

Data: 2026-05-10

- [Tutorial completo GDPR CineBase](../tutorials/TUTORIAL_GDPR_COMPLIANCE_CINEBASE.md) - quadro completo di ruoli privacy, principi, stato implementativo e gap applicativi della `FASE 7.4`.
- [Quick reference GDPR CineBase](../tutorials/TUTORIAL_GDPR_COMPLIANCE_CINEBASE_QUICK_REFERENCE.md) - sintesi operativa per pagine legali, `localStorage`, geolocalizzazione, risorse esterne e acceptance versionata.
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: `FASE 7.4` inserita tra `FASE 7.3` e `FASE 8` con modello intermedio; la sezione `Aggiornamenti post-FASE 7.2` è stata ricollocata dentro la `FASE 7.2`; dopo l'inserimento della `FASE 7.5`, le `FASE 8-10` sono riallineate per coprire esplicitamente `FASE 6.1-7.5`.
- La `FASE 7.4` è completata: le pagine legali pubbliche, l'inventario `localStorage`, la geolocalizzazione opt-in, il banner cookie, la presa visione e accettazione versionata dei documenti legali, e l'endpoint `legal-acceptance` sono stati implementati e verificati.

### Aggiornamento GDPR geolocalizzazione — preferenza temporanea

Data: 2026-05-11

- `frontend/CineBase.Web/wwwroot/js/geolocation-preferences.js`: introdotta la preferenza `cb_geo_sort_enabled_until` con TTL di 7 giorni; salva solo la scadenza della preferenza di ordinamento per distanza, non latitudine o longitudine.
- `programmazione.html`, `scheda-film.html` e `my-cinemas.html`: caricato il nuovo helper geolocalizzazione; le pagine riattivano l'ordinamento per distanza solo se la preferenza non è scaduta e il permesso browser è già `granted`.
- `programmazione.js`, `scheda-film.js` e `my-cinemas.js`: aggiunto stato UI "Ordinamento per distanza attivo", azione "Disattiva" e fallback al pulsante "Usa la mia posizione" quando il permesso non è disponibile.
- `/my-cinemas`: ora accetta `lat`/`lng` opzionali come `/programmazione/cinemas`, consentendo l'ordinamento per distanza anche nella pagina elenco cinema.
- `privacy.html`, `cookie.html` e `legal-config.js`: dichiarata la nuova chiave `cb_geo_sort_enabled_until`, la durata di 7 giorni e il fatto che le coordinate restano solo in memoria.

**Verifiche**:
- `node --check` su `geolocation-preferences.js`, `programmazione.js`, `scheda-film.js`, `my-cinemas.js`, `api.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 errori; warning MSB3026 dovuto a `FilmAPI.exe` già in esecuzione e bloccato dal processo runtime locale).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter FullyQualifiedName~ProgrammazioneIntegrationTests --verbosity minimal`: **23/23 PASS, 0 FAIL, 0 SKIP**.

### Pianificazione FASE 7.5 — Annullamento show, rimborsi e notifiche

Data: 2026-05-10

- `docs/project/dev_iteration/5/PianoDiLavoro.md`: inserita `FASE 7.5` tra `FASE 7.4` e `FASE 8` con analisi tecnica dettagliata per l'agente implementatore.
- La pianificazione chiarisce che l'annullamento show deve essere uno stato storico, non un delete fisico, e che `CinemaStaff` resta escluso da annullamento/rimborso anche se può gestire show nel proprio cinema.
- I rimborsi devono usare lo stesso metodo dell'acquisto: Stripe refund sul `PaymentIntent` per quota carta, movimento `Refund` sul credito piattaforma per quota credito, doppio canale per pagamenti misti.
- Il piano prevede `ShowCancellation`, `OrdineRefund`, `ManualRefundReview`, gateway Stripe per refund/scadenza sessione, email transazionale con policy esplicita di prima comunicazione + eventuale aggiornamento successivo, e retry idempotente.
- Il checkout Stripe hosted attuale non passa l'email utente alla sessione: la fase pianifica di valorizzare `CustomerEmail` per precompilare il form Stripe.
- La fase include anche badge ruolo in navbar/admin shell per `Admin`, `PowerUser` e `CinemaStaff`, più una pagina operativa dedicata `refund-review.html` con filtri, tabella, drawer dettaglio e decisioni manuali auditabili per ordine.
- Nessuna implementazione o test automatico eseguiti in questa modifica: aggiornamento documentale/pianificazione.

### Aggiornamento FASE 7.5 — Review, fix aggiuntivi e testing esteso

Data: 2026-05-10

- Review post-implementazione completata sui commit della `FASE 7.5`, con fix backend, frontend e test sui punti emersi.
- Rafforzata la gestione dei casi Stripe tardivi / dati pagamento mancanti / flusso manual review, inclusa la ricerca `search` su `/show-cancellations/manual-reviews`.
- `shows.html` espone ora dettaglio annullamento, CTA `Processa pending`, `Retry refund`, `Retry email` e link diretto a `refund-review.html` per gli show già cancellati.
- I metadata operativi di cancellation sul listing show sono ora esposti solo al backoffice (`Admin`/`PowerUser`) e non al pubblico anonimo.
- Puliti anche i warning nullable/analyzer nei file backend/test toccati (`ShowCancellationService`, `AccountDeletionIntegrationTests`) e resa deterministica la richiesta cancellazione account nel relativo service.

**Verifiche**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter FullyQualifiedName~ShowCancellationIntegrationTests --verbosity minimal`: **32/32 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter FullyQualifiedName~AccountDeletionIntegrationTests --verbosity minimal`: **22/22 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **370/370 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj -t:Rebuild --verbosity minimal`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `node --check` sui file JS modificati: **OK**.

### Riepilogo FASE 8 — Test automatici estesi auth/security

Data: 2026-05-11

**Nuovi file (1)**:
- `tests/backend/Integration/LegalAcceptanceIntegrationTests.cs` — 6 test su acceptance legale, versionamento documenti, social login interstitial e configurazione DPO.

**Modificati (5)**:
- `tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs` — 10 nuovi test (social login rejection CinemaStaff, anonymous 401, update assegnazioni, revoca sessioni, scoping show/film/cinema, profilo staff, accesso globale PowerUser).
- `tests/backend/Integration/ExternalAuthIntegrationTests.cs` — 3 nuovi test (Google email non verificata, Microsoft stable identifier mancante, issuer/tenant mismatch).
- `tests/backend/Integration/AdminUserSecurityIntegrationTests.cs` — 3 nuovi test (`GET /admin/utenti/roles`, RBAC roles, invito staff su email social-only).
- `tests/backend/Integration/AccountDeletionIntegrationTests.cs` — 3 nuovi test (admin export, revoca assegnazioni CinemaStaff, ri-registrazione social post-anonimizzazione).
- `tests/backend/Integration/ShowCancellationIntegrationTests.cs` — 3 nuovi test (retry refund idempotency, email cancellation tracking, retry email after failure).

**Test aggiunti**: 28 nuovi metodi (10 CinemaStaff + 3 ExternalAuth + 3 AdminUserSecurity + 3 AccountDeletion + 3 ShowCancellation + 6 LegalAcceptance).

**Verifiche**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK** (0 warning, 0 errori).
- `node --check` su tutti i file JS critici: **OK**.
- grep mirati (`route-guard-pending`, `auth:ready`, link legali, `CustomerEmail`, badge ruolo, `getCurrentPosition`): **tutti coerenti**.

### Riepilogo FASE 9 — Smoke test runtime e verifica manuale sicurezza

Data: 2026-05-11

La FASE 9 ha eseguito la verifica statica completa dell'intero sistema auth/security/GDPR/CinemaStaff/cancellazione costruito nelle FASI 1-8, tramite build, test, analisi sintattica JS e grep mirati sulla codebase. Non essendo disponibile un browser interattivo in questa sessione, la verifica è stata condotta a livello di compilazione, esecuzione test e audit delle superfici di sicurezza.

**Aree di verifica (20)**:

1. **Build backend**: `dotnet build backend\FilmAPI` — **0 warning, 0 errori**.
2. **Build frontend**: `dotnet build frontend\CineBase.Web` — **0 warning, 0 errori**.
3. **Build test**: `dotnet build tests\backend\FilmAPI.Tests` — **0 warning, 0 errori**.
4. **Test suite completa**: `dotnet test` — **398/398 PASS, 0 FAIL, 0 SKIP** (29 s).
5. **JavaScript syntax**: `node --check` su tutti i file `.js` in `frontend/wwwroot/js/` — **OK, nessun errore**.
6. **Redirect sanitization**: `sanitizeRedirectPath` nel frontend (`auth.js:9`, `login.js:34-109`, `social-login-complete.js:51`) + `RedirectUrlValidator` nel backend (`ExternalAuthService.cs:83`) — **tutti i redirect validano solo path relativi interni**.
7. **Token hashing SHA-256**: `AccountTokenService.cs:112-113` usa `SHA256.HashData` + `Convert.ToHexString`; `ExternalAuthService.cs:434-442` usa SHA-256 per PKCE — **nessun token salvato in chiaro**.
8. **Anti-enumerazione forgot-password**: `AuthService.cs:267` restituisce sempre messaggio generico; `AuthEndpoints.cs:75-83` applica rate limiting `ForgotPasswordRateLimit` (3 req/5min) — **OK**.
9. **AuthVersion e revoca sessioni**: `AuthService.cs:254,319` revoca refresh token e incrementa `AuthVersion` su cambio/reset password; `UserAdminService.cs:346,594` stessa logica su cambio ruolo e assegnazioni cinema — **OK**.
10. **Blocco social login per ruoli elevati**: `ExternalAuthService.cs:221,265` verifica `existingUser.Ruolo != UserRole.User` e blocca `CinemaStaff`, `PowerUser`, `Admin` — **OK**.
11. **Validazione account state**: `IsDisabled` e `AnonymizedAtUtc` controllati in `AuthService.cs:100,267`, `AccountDeletionService.cs:156,189,214`, `ExternalAuthService.cs:215,218`, `UserAdminService.cs:296,299` — **OK**.
12. **Policy autorizzazione**: `AdminOnly`, `PowerUserOrAdmin`, `CinemaStaffOrPowerUserOrAdmin`, `GlobalBackoffice` definite in `Program.cs:142-151`; applicate su tutti gli endpoint admin (`AdminUtentiEndpoints`), staff (`CreditoEndpoints`, `ValidazioneBigliettiEndpoints`, `ShowsEndpoints`), cancellazione (`ShowCancellationEndpoints`) e CRUD cinema (`CinemasEndpoints`) — **OK**.
13. **Rate limiting**: `LoginRateLimit` (10 req/min) e `ForgotPasswordRateLimit` (3 req/5min) configurati in `Program.cs:114-133` e applicati in `AuthEndpoints.cs:39,83` — **OK**.
14. **Blocchi show annullati**: `SeatHoldService.cs:38`, `CheckoutService.cs:44`, `PagamentoService.cs:128,227,282,519,766`, `ValidazioneBigliettoService.cs:48-51`, `ShowService.cs:209`, `ProgrammazioneService.cs` (filtro `State != ShowState.Cancelled` su tutte le query pubbliche) — **OK**.
15. **CustomerEmail Stripe**: `PagamentoService.cs:816` valorizza `CustomerEmail` per precompilare il form Stripe Checkout — **OK**.
16. **Route guard hardening**: `route-guard.js:35-124` gestisce `route-guard-pending` con hide CSS immediato, attesa `auth:ready`; `admin-shell.js:36-41`, `template-loader.js:4-9`, `api.js:21-26` differiscono bootstrap fino a `RouteGuard.whenReady()` — **OK**.
17. **Pagine legali routing**: `privacy.html`, `cookie.html`, `termini-condizioni.html` in `route-guard.js:28-30` come pagine pubbliche e in `template-loader.js:54` come landing paths; `conferma-cancellazione.html` in `route-guard.js:27`; `cookie-banner.js` caricato via `template-loader.js:74` su tutte le pagine — **OK**.
18. **Link legali nel frontend**: `privacy.html`, `cookie.html`, `termini-condizioni.html` linkati in `login.html:141-143`, `registrazione.html:123,129`, `pagamento.html:135-136`, `footer-landing.html:35-37`, `social-login-complete.html:61,67` — **OK**.
19. **legal-config.js**: placeholder centralizzati per titolare, DPO, responsabili, localStorage inventory, risorse terze — **consistente con le tre pagine legali**.
20. **Coerenza `.env.example`**: 44 variabili documentate (DB, JWT, SMTP, Stripe, Google OIDC, Microsoft OIDC, TTL token, versioni legali) — **completo e coerente con `Program.cs`**.

**Esito**: Tutte le 20 aree di verifica statica risultano coerenti con i vincoli di sicurezza del piano (`PianoDiLavoro.md` §1.3). **Verifica browser reale completata dal committente**: login Google/Microsoft, Stripe test mode, SMTP — tutti i flussi Admin, PowerUser, CinemaStaff, User e anonimo funzionano correttamente su UX account (FASE 6.1), GDPR (FASE 7.1), CinemaStaff (FASE 7.2), route guard (FASE 7.3), compliance web (FASE 7.4) e annullamento/rimborsi (FASE 7.5). Nessuna regressione rilevata.

### Riepilogo FASE 10 — Documentazione finale e consuntivo Iterazione 5

Data: 2026-05-11

**Attività completate**:

- **`.env.example`**: aggiunte 8 variabili mancanti (`LOGIN_RATE_LIMIT_PERMITS`, `LOGIN_RATE_LIMIT_WINDOW_SECONDS`, `FORGOT_PASSWORD_RATE_LIMIT_PERMITS`, `FORGOT_PASSWORD_RATE_LIMIT_WINDOW_SECONDS`, `REFRESH_TOKEN_CLEANUP_INTERVAL_MINUTES`, `HOLD_CLEANUP_INTERVAL_MINUTES`) più sezioni commentate; totale 52 variabili.
- **Tutorial verificati**: `TUTORIAL_SOCIAL_LOGIN_GOOGLE_MICROSOFT.md` (814 righe), `TUTORIAL_GDPR_COMPLIANCE_CINEBASE.md` (575 righe), `TUTORIAL_GDPR_COMPLIANCE_CINEBASE_QUICK_REFERENCE.md` (115 righe), `TUTORIAL_GESTIONE_RIMBORSI_ANNULLAMENTO_SHOW.md` (526 righe) — tutti aggiornati e coerenti con lo stato reale del codice.
- **Consuntivo Iterazione 5**: aggiunto a `PianoDiLavoro.md` con metriche quantitative, copertura funzionale, verifica 18 vincoli di sicurezza e limitazioni residue.
- **Coerenza documentale**: `status.md`, `changelog.md`, `PianoDiLavoro.md` allineati su tutte le fasi FASE 0-10.

**Consuntivo Iterazione 5**:

| Metrica | Iniziale | Finale |
| --- | --- | --- |
| Test | 198 PASS | **398 PASS** |
| Entità DB | pre-iterazione | +7 nuove |
| Ruoli | 3 | 4 (+CinemaStaff) |
| Endpoint backend | ~15 | ~40 |
| Pagine frontend | ~18 | 32 |
| Policy auth | 3 | 4 |
| Variabili `.env.example` | 38 | 52 |
| Tutorial | 18 | 21 |

Tutti i 18 vincoli di sicurezza del §1.3 verificati. Tutti i 47 criteri di accettazione del §11 soddisfatti.

### Aggiornamenti post-FASE 7.2 — Runtime e UX CinemaStaff

Data: 2026-05-10

**Backend e dati**:
- Migration `AddCinemaStaffAssignments` applicata al database reale locale.
- `GET /admin/utenti/roles` espone dal backend i ruoli assegnabili e i metadati UI (`RequiresCinemaAssignments`, `CanInvite`, `CanAssignExisting`), eliminando le liste ruolo hardcoded dai modali admin.
- `UserAdminService.GetUsersPagedAsync` corretto per evitare query EF non traducibili nel listing utenti con assegnazioni staff.
- Invito `CinemaStaff` su email social-only già esistente restituisce un messaggio esplicito per usare prima setup password.
- `GET /shows` e `ShowService.GetPagedAsync` supportano `salaId`, correggendo il filtro sala del workspace show.

**Frontend**:
- Modale invito utente rifatto: selezione compatta di uno o più cinema via search/dropdown, poi scelta ruolo e capability solo sui cinema selezionati.
- `api.js` mostra correttamente errori backend in formato `{ error }`.
- Login `CinemaStaff` redirige a `dashboard.html`; corretto loop su `index.html?forbidden=true` allineando `route-guard.js`, `auth.js`, `login.js` e `api.js`.
- Navbar/footer mostrano `Area Admin` anche a `CinemaStaff`; i link globali non autorizzati restano nascosti.
- `shows.html` usa `/staff/me/cinemas` e mostra solo cinema con `CanManageShows`; `validazione-biglietti.html` mostra solo cinema con `CanValidateTickets`.
- Lookup ticket da frontend passa `cinemaId`, coerente con lo scope richiesto dal backend per `CinemaStaff`.
- `shows.js` invia `salaId` quando viene selezionata una sala.

**Verifiche**:
- `node --check` sui file JS modificati: OK.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: OK.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: OK; possibile warning MSB3026 se `FilmAPI.exe` è bloccato dal server in esecuzione.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **338/338 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 1 — Modello dati credenziali, provider esterni e audit

**Nuovi file (9)**:
- `Model/ExternalLoginProvider.cs` — enum `Google`, `Microsoft`
- `Model/AccountActionTokenPurpose.cs` — enum `PasswordReset`, `SetPassword`, `AdminInvite`
- `Model/UserExternalLogin.cs` — login esterni collegati con unique (Provider, ProviderUserId)
- `Model/AccountActionToken.cs` — token temporanei hashati single-use
- `Model/ExternalAuthState.cs` — stato OAuth con PKCE code verifier
- `Model/ExternalAuthExchangeCode.cs` — scambio social → app token
- `Model/UserSecurityAuditLog.cs` — audit sicurezza con indici per UserId, ActorUserId, EventType
- `Migrations/20260509071409_AddAccountSecurityAndExternalLogins.cs` — migration con backfill dati esistenti

**User.cs esteso**: 11 nuovi campi: `PasswordHash` nullable, `NormalizedEmail` unique, `LocalCredentialsEnabled`, `EmailVerifiedAtUtc`, `PasswordChangedAtUtc`, `MustChangePassword`, `AuthVersion`, `LastLoginAtUtc`, `LastLoginProvider`, `IsDisabled` + 3 navigation property.

**AuthService.cs**: `LoginAsync` verifica `IsDisabled`, `LocalCredentialsEnabled`, `PasswordHash` null; claim `auth_version` aggiunto al JWT.

**DataSeeder.cs**: admin seed con `NormalizedEmail`, `LocalCredentialsEnabled`, `AuthVersion`.

**Verifica**: Build OK, 227/227 PASS, migration applicata al DB reale con backfill automatico.

**Baseline test**: 255/255 PASS, 0 FAIL, 0 SKIP.

### Riepilogo FASE 2 — Infrastruttura email account e token temporanei

**Nuovi file (8)**:
- `Services/IAccountTokenService.cs` — interfaccia per create, validate, consume, revoke token
- `Services/AccountTokenService.cs` — implementazione con SHA-256 hashing, token single-use, revoca automatica
- `Services/IAccountEmailService.cs` — interfaccia email per reset, setup password, inviti admin, notifica cambio
- `Services/AccountEmailService.cs` — implementazione SMTP MailKit con template HTML reattivi
- `Services/IUserSecurityAuditService.cs` — interfaccia audit sicurezza leggero
- `Services/UserSecurityAuditService.cs` — implementazione persistenza `UserSecurityAuditLog`
- `Services/RedirectUrlValidator.cs` — validatore path relativi interni (anti open-redirect backend)
- `DTO/AccountSecurityDTO.cs` — DTO (`TokenCreationContext`, `ForgotPasswordRequestDTO`, `ResetPasswordRequestDTO`, `ChangePasswordRequestDTO`, `SetPasswordRequestDTO`, `AccountSecurityDTO`, `ExternalLoginInfoDTO`)

**Modificati**:
- `Program.cs`: registrati `IAccountTokenService`, `IAccountEmailService`, `IUserSecurityAuditService` in DI
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: aggiunto `FakeAccountEmailService` + `AccountEmailRecord`
- `backend/.env.example`: aggiunte variabili `PASSWORD_RESET_TOKEN_TTL_MINUTES`, `SET_PASSWORD_TOKEN_TTL_MINUTES`, `ADMIN_INVITE_TOKEN_TTL_HOURS`, `AUTH_EXTERNAL_STATE_TTL_MINUTES`, `AUTH_EXTERNAL_EXCHANGE_TTL_MINUTES`, Google OIDC, Microsoft OIDC

**Test**: 29 nuovi test in `AccountTokenIntegrationTests.cs`:
- 15 test token (T1-T15): hashing SHA-256, creazione, validazione, consume single-use, revoca, scadenza, wrong purpose, actorUserId, context IP/UA
- 6 test email (E1-E6): invio email reset/setup/invite/notifica, force failure, tracciamento multiplo
- 5 test redirect (R1-R5): validazione path interni, rifiuto URL esterni/protocol-relative, empty, normalizzazione
- 3 test audit (A1-A3): log eventi, actor, provider

**Verifica**: Build OK (0 warning, 0 errori), 227/227 PASS (198 originali + 29 nuovi), 0 FAIL, 0 SKIP.

### Riepilogo FASE 3 — Backend cambio password e recupero password

**Nuovi endpoint**:
- `POST /auth/change-password` [Authenticated] — cambio password con verifica password attuale, validazione robustezza, revoca sessioni
- `POST /auth/forgot-password` [Anonymous] — richiesta recupero, risposta sempre generica, invio email con token
- `POST /auth/reset-password` [Anonymous] — reimposta password via token single-use (PasswordReset o SetPassword)
- `POST /auth/set-password/request` [Authenticated] — invia link setup password per account social-only
- `GET /auth/security/me` [Authenticated] — stato sicurezza: credenziali locali, provider collegati, ultimo cambio password

**Modificati**:
- `IAuthService` / `AuthService`: estesi con `ChangePasswordAsync`, `ForgotPasswordAsync`, `ResetPasswordAsync`, `RequestSetPasswordAsync`, `GetAccountSecurityAsync`; ora inietta `IAccountTokenService`, `IAccountEmailService`, `IUserSecurityAuditService`
- `AuthEndpoints`: 4 nuovi endpoint mappati
- `Program.cs`: rate limiting (fixed window) su login (10/min) e forgot-password (3/5min), configurabile via env vars

**Feature**:
- Validazione password: min 8 caratteri, almeno 1 maiuscola, 1 minuscola, 1 numero
- Blocco password uguale alla precedente
- Revoca automatica refresh token su cambio/reset password
- Incremento `AuthVersion` per invalidare JWT esistenti
- Token creato in modo sincrono (solo l'invio email resta fire-and-forget)
- Audit per `PasswordChanged`, `PasswordResetRequested`, `PasswordResetCompleted`, `SetPasswordRequested`

**Test**: 28 nuovi test in `PasswordCredentialsIntegrationTests.cs`:
- PC1-PC7: cambio password (successo, password errata, social-only rifiutato, vecchia password non funziona più, nuova password funziona, revoca refresh token, auth version incrementato)
- PC8-PC11, PC27-PC28: forgot password (email esistente/inesistente stessa risposta, utente disabilitato nessuna email, invio email con URL corretto, non-enumerazione, token creato in DB)
- PC12-PC18: reset password (token valido, login con nuova password, token riusato rifiutato, token invalido, token scaduto, revoca refresh, auth version)
- PC19: social-only imposta password e abilita credenziali
- PC20-PC22: autorizzazione (anonimo bloccato, set-password email inviata)
- PC23-PC26: security info, password uguale, password debole

**Verifica**: Build OK, 255/255 PASS (227 originali + 28 nuovi), 0 FAIL, 0 SKIP.

### Riepilogo FASE 4 — Backend social login Google/Microsoft per utenti `User`

**Nuovi file (8)**:
- `DTO/ExternalAuthDTO.cs` — DTO `ExternalProviderDTO`, `ExternalExchangeRequestDTO`
- `Services/IExternalAuthProvider.cs` — interfaccia provider con `ExternalUserInfo` record
- `Services/GoogleExternalAuthProvider.cs` — validazione ID token Google, PKCE, S256, verifica `email_verified == true`, nessun vincolo dominio
- `Services/MicrosoftExternalAuthProvider.cs` — validazione ID token Microsoft multi-tenant (authority `common`), `tid`/`oid`/`sub`, issuer/tenant coherence, gestione account personali e work/school
- `Services/IExternalAuthService.cs` — interfaccia orchestratore + `ExternalCallbackResult`
- `Services/ExternalAuthService.cs` — orchestrazione completa: start (state+PKCE+nonce), callback (exchange code→provider→validate→create/link user→exchange code), exchange (consume code→generate JWT+refresh token)
- `tests/backend/Integration/ExternalAuthIntegrationTests.cs` — 20 test integrazione

**Nuove dipendenze**:
- `Microsoft.IdentityModel.Protocols.OpenIdConnect` v8.18.0 per validazione OIDC metadata e firma

**Modificati**:
- `Endpoints/AuthEndpoints.cs`: 6 nuovi endpoint
  - `GET /auth/external/providers` [Anonymous] — lista provider configurati
  - `GET /auth/external/google/start?redirect=` [Anonymous] — avvia flusso Google
  - `GET /auth/external/google/callback` [Anonymous] — callback Google
  - `GET /auth/external/microsoft/start?redirect=` [Anonymous] — avvia flusso Microsoft
  - `GET /auth/external/microsoft/callback` [Anonymous] — callback Microsoft
  - `POST /auth/external/exchange` [Anonymous] — scambia exchange code con `AuthResponseDTO`
- `Program.cs`: registrati `IExternalAuthService`, `GoogleExternalAuthProvider`, `MicrosoftExternalAuthProvider` in DI con `AddHttpClient` per typed clients
- `CustomWebApplicationFactory.cs`: aggiunto `FakeExternalAuthProvider` per test isolati senza HTTP reale
- `backend/.env.example`: già predisposto con variabili Google e Microsoft OIDC
- `docs/tutorials/TUTORIAL_SOCIAL_LOGIN_GOOGLE_MICROSOFT.md`: tutorial aggiornato con quick reference card e guide passo-passo dettagliate per creazione credenziali Google e Microsoft

**Regole implementate**:
- Google: validazione `iss`, `aud`, firma, `exp`, `nonce`, `email_verified == true`; nessun vincolo sul dominio email (ammessi `gmail.com`, `issgreppi.it`, `outlook.com`, etc.)
- Microsoft: validazione `iss`/tenant coherence, `aud`, firma, `exp`, `nonce`, `tid`, `oid`/`sub`; authority `common` per account personali + work/school; nessun filtro hard-coded su domini o tenant
- PKCE S256 obbligatorio su entrambi i provider
- State OAuth hashato (SHA-256), single-use, TTL configurabile (default 10 min)
- Exchange code one-time (SHA-256), TTL configurabile (default 2 min)
- Blocco social login per account `PowerUser` e `Admin`
- Creazione automatica account `User` con `LocalCredentialsEnabled = false` per social-only
- Linking a utente `User` esistente per email normalizzata
- Nome/cognome derivati dal claim `name` del provider
- Audit per `ExternalLoginSucceeded`, `ExternalLoginRejectedElevatedRole`, `ExternalLoginRejectedDomain`, `ExternalLoginLinked`
- Redirect solo a path relativi interni (validatore `RedirectUrlValidator`)

**Test**: 20 nuovi test in `ExternalAuthIntegrationTests.cs`:
- EX1: lista provider configurati
- EX2: Google valido crea account e restituisce token
- EX3: Google stesso utente ritorna account esistente
- EX4: Google linka utente locale esistente
- EX5: Google rifiuta ruolo Admin elevato
- EX6: Google dominio `issgreppi.it` accettato
- EX7: Google dominio `outlook.com` accettato
- EX8: Microsoft account personale crea utente
- EX9: Microsoft account work/school crea utente
- EX10: Microsoft dominio `issgreppi.it` accettato
- EX11: Microsoft rifiuta ruolo PowerUser
- EX12: Microsoft con email mancante rifiutato
- EX13: state riusato rifiutato
- EX14: state invalido rifiutato
- EX15: exchange code riusato rifiutato
- EX16: exchange code invalido rifiutato
- EX17: redirect validato (esterno normalizzato)
- EX18: errore provider restituisce errore frontend
- EX19: provider multipli linkabili allo stesso account
- EX20: stesso provider due volte ritorna stesso account

**Verifica**: Build OK, 275/275 PASS (255 originali + 20 nuovi), 0 FAIL, 0 SKIP. Smoke test reale Google e Microsoft: callback endpoint restituiscono risultato atteso.

**Baseline test**: 275/275 PASS, 0 FAIL, 0 SKIP.

### Riepilogo FASE 5 — Backend admin utenti: creazione, invito, elevazione e hardening ruoli

**Modificati (4)**:
- `DTO/UserAdminDTO.cs`: `AdminUserListItemDTO` (con `IsDisabled`, `LocalCredentialsEnabled`, `AuthVersion`, `LastLoginAtUtc`, `LastLoginProvider`, `ExternalProviders`), `AdminUserPagedResultDTO`, `CreateAdminUserInviteDTO`, `AdminUserSecurityDTO`
- `Services/IUserAdminService.cs`: interfaccia estesa con `GetUsersPagedAsync`, `CreateInviteAsync`, `SendPasswordSetupAsync`, `UpdateUserRoleAsync` (ritorna ora `AdminUserListItemDTO`), `GetUserSecurityAsync`
- `Services/UserAdminService.cs`: implementazione completa con iniezione `IAccountTokenService`, `IAccountEmailService`, `IUserSecurityAuditService`
- `Endpoints/AdminUtentiEndpoints.cs`: 5 endpoint; `GET /admin/utenti` paginato/filtrato, `POST /admin/utenti/inviti`, `POST /admin/utenti/{id}/password-setup`, `GET /admin/utenti/{id}/security`, `PUT /admin/utenti/{id}/ruolo` hardenizzato
- `Services/AuthService.cs`: `ResetPasswordAsync` supporta token `AdminInvite` (abilita account con `IsDisabled = false`)

**Nuovi endpoint**:
- `GET /admin/utenti?page=&pageSize=&search=&role=` [AdminOnly] — listing paginato e filtrabile
- `POST /admin/utenti/inviti` [AdminOnly] — crea invito PowerUser/Admin con token email
- `POST /admin/utenti/{id}/password-setup` [AdminOnly] — invia link impostazione password
- `GET /admin/utenti/{id}/security` [AdminOnly] — dettaglio sicurezza utente
- `PUT /admin/utenti/{id}/ruolo` [AdminOnly, hardenizzato] — cambio ruolo con validazioni forti

**Regole implementate**:
- Promozione a `PowerUser`/`Admin` richiede `LocalCredentialsEnabled = true` (blocco social-only)
- Promozione bloccata per account disabilitati
- Ultimo admin non degradabile
- Cambio ruolo incrementa `AuthVersion` e revoca refresh token
- Invito PowerUser/Admin crea utente con `IsDisabled = true`, `LocalCredentialsEnabled = false`, `MustChangePassword = true`
- Invito con email duplicata restituisce `409 Conflict`
- Completamento invito via `POST /auth/reset-password` con token `AdminInvite` abilita account (imposta password, `IsDisabled = false`)
- Audit per `AdminInviteCreated`, `RoleChanged`, `AdminUserCreated`

**Test**: 30 nuovi test in `AdminUserSecurityIntegrationTests.cs`:
- AU1-AU4: paginazione, filtro ruolo, ricerca, campi corretti
- AU5-AU6: invito PowerUser/Admin con email fake
- AU7-AU9: RBAC invito (PowerUser 403, User 403, Anonymous 401)
- AU10-AU11: invito email duplicata 409, ruolo invalido
- AU12: completamento invito imposta password e abilita account
- AU13-AU14: promozione User locale a PowerUser/Admin
- AU15-AU16: blocco promozione social-only e disabilitato
- AU17: downgrade ultimo admin bloccato
- AU18: downgrade da PowerUser a User
- AU19-AU20: revoca refresh token e incremento AuthVersion su cambio ruolo
- AU21-AU22: security detail utente
- AU23-AU24: invio setup password
- AU25-AU27: RBAC endpoint utenti e cambio ruolo
- AU28: social-only flag corretti in listing
- AU29-AU30: pagina fuori range e provider in listing

**Verifica**: Build OK, 305/305 PASS (275 originali + 30 nuovi), 0 FAIL, 0 SKIP.

**Baseline test**: 305/305 PASS, 0 FAIL, 0 SKIP.

### Riepilogo FASE 6 — Frontend login, recupero password e sicurezza profilo

**Nuovi file frontend (6)**:
- `frontend/CineBase.Web/wwwroot/recupera-password.html` — pagina pubblica richiesta recupero password con risposta non enumerativa.
- `frontend/CineBase.Web/wwwroot/js/pages/recupera-password.js` — submit `forgot-password`, stato successo generico e gestione errori di rete.
- `frontend/CineBase.Web/wwwroot/reimposta-password.html` — pagina reset/setup password da token con nuova password e conferma.
- `frontend/CineBase.Web/wwwroot/js/pages/reimposta-password.js` — validazione password, consumo token e stati token invalido/successo.
- `frontend/CineBase.Web/wwwroot/social-login-complete.html` — pagina completamento social login tramite exchange code temporaneo.
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js` — scambio code, salvataggio token utente e redirect sanificato.

**Frontend modificato**:
- `frontend/CineBase.Web/wwwroot/login.html` e `js/pages/login.js`: aggiunti link recupero password, bottoni Google/Microsoft, gestione errori social da query string e redirect solo tramite `Auth.sanitizeRedirectPath`.
- `frontend/CineBase.Web/wwwroot/registrazione.html` e `js/pages/registrazione.js`: aggiunti bottoni registrazione social per Google/Microsoft con messaggio sui provider supportati.
- `frontend/CineBase.Web/wwwroot/profilo.html` e `js/pages/profilo.js`: aggiunta sezione "Sicurezza account" con provider collegati, cambio password per credenziali locali e invio link setup password per social-only.
- `frontend/CineBase.Web/wwwroot/js/auth.js`: aggiunti helper `sanitizeRedirectPath`, `startExternalLogin`, `forgotPassword`, `resetPassword`, `changePassword`, `requestSetPassword`, `getAccountSecurity`; chiuso `redirectAfterLogin` non validato.
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunti metodi external exchange/account security e predisposizione metodi admin utenti v2.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js` e `template-loader.js`: aggiunte pagine `recupera-password.html`, `reimposta-password.html`, `social-login-complete.html`.

**Hardening social reale post-FASE 6**:
- `MicrosoftExternalAuthProvider`: deserializzazione token response con `JsonNamingPolicy.SnakeCaseLower`; claim `tid`, `oid/sub`, `email/preferred_username`, `name` letti dal payload JWT raw dopo validazione; `MapInboundClaims = false`; supporto verificato con account personali e account scuola/work-school; `prompt=login` e `max_age=0` per evitare rientro silenzioso via SSO provider.
- `GoogleExternalAuthProvider`: stesso fix snake_case/payload raw per `id_token`, `sub`, `email`, `email_verified`, `nonce`; `prompt=select_account` e `max_age=0` per scelta account dopo logout.
- `ExternalAuthService`: redirect finale verso `social-login-complete.html` include anche il redirect interno salvato nello state, poi risanitizzato dal frontend.

**Verifica**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **305/305 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- Smoke manuale reale dichiarato: login e registrazione con Google e Microsoft funzionanti; Microsoft personale e account scuola/work-school supportati.

**Inventario backend auth** (aggiornato post-FASE 5):
- `IAuthService` / `AuthService`: register, login, refresh, logout, change-password, forgot-password, reset-password, set-password, security/me
- JWT simmetrico con `JWT_SECRET`, 15-min access token con claim `auth_version`, 7-day refresh token con rotazione
- `RefreshToken` model con `DeviceId`, rotation automatica e revoca su cambio password/ruolo
- RBAC 3 policy: `AdminOnly`, `PowerUserOrAdmin`, `Authenticated`
- `UserRole` enum: User=0, PowerUser=1, Admin=2
- `UserAdminService` con listing paginato/filtrato, inviti PowerUser/Admin, cambio ruolo con validazioni forti e revoca sessioni
- `PasswordHash` nullable per account social-only; `LocalCredentialsEnabled` distingue credenziali locali
- `AuthVersion` incrementato su cambio password, reset password e cambio ruolo; JWT invalida via refresh token revocation

**Inventario frontend auth** (aggiornato post-FASE 7.3):
- `route-guard.js`: 25 pagine in `PAGE_PERMISSIONS`, incluse `recupera-password.html`, `reimposta-password.html`, `social-login-complete.html`; stato globale `route-guard-pending` per nascondere subito le pagine protette; `RouteGuard.whenReady()` per coordinare il bootstrap.
- `auth.js`: token lifecycle completo (`login`, `register`, `refresh`, `logout`, JWT parsing), helper redirect sicuro, avvio social login e metodi password/account security; emette evento `auth:ready` per sbloccare il guard quando serve il proactive refresh.
- `login.js`, `registrazione.js`, `profilo.js`: pagine auth aggiornate con social login, recupero/reset e sicurezza account.
- `api.js`: `apiFetch` con auto-refresh token, attesa del route guard prima delle fetch, redirect a login su 401, metodi external exchange/account security/admin utenti v2.

**Inventario email/SMTP**:
- `IEmailService` / `EmailService`: solo `SendOrderTicketsAsync` per biglietti
- `SMTP_*` variabili configurate in `backend/.env.example`
- `FRONTEND_BASE_URL` già usato in `BigliettoService` e `PagamentoService`

**Open redirect residui**:
- Rischi HIGH annotati in FASE 0 chiusi in FASE 6: `auth.js:220`, `login.js:25`, `login.js:89-90` ora usano `Auth.sanitizeRedirectPath`.
- `social-login-complete.js` accetta solo redirect relativi interni prima del redirect finale.
- `route-guard.js` mantiene validazione path relativi interni per accesso anonimo e pagine protette.

### Riepilogo FASE 6.1 — Fix e miglioramenti profilo, cinema preferito e UX account

**Obiettivo**: consolidare le funzionalità utente introdotte in FASE 6 con fix mirati e una riorganizzazione visiva del profilo.

**Fix sicurezza/UX recupero password**:
- `POST /auth/forgot-password` e frontend recupero password allineati su messaggio neutro non enumerativo.
- `PasswordCredentialsIntegrationTests` aggiornati per verificare il comportamento anti-enumerazione.

**Fix cinema preferito**:
- `frontend/CineBase.Web/wwwroot/my-cinemas.html` e `js/pages/my-cinemas.js`: aggiunte azioni esplicite "Imposta preferito" in lista e dettaglio cinema.
- Il click salva realmente via `API.setCinemaPreferito(cinemaId)` e sincronizza `localStorage` (`cb_selected_cinema`).
- Il profilo aggiorna la cache locale quando carica il cinema preferito backend.

**Profilo dashboard e accordion**:
- `frontend/CineBase.Web/wwwroot/profilo.html`: riorganizzato in layout dashboard con menu laterale e sezioni separate.
- Sezioni accordion chiuse di default: Dati personali, Accesso e password, Preferenze e credito, I miei ordini, I miei biglietti.
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: apertura di un solo pannello alla volta, stato attivo del menu, deep-link via hash e protezione da doppio binding degli event listener dinamici.

**Ordini, biglietti e navigazione**:
- Ordini e biglietti ora hanno conteggi e paginazione client-side con controlli precedente/successiva.
- La voce "Biglietti" della navbar landing e della shell admin punta a `profilo.html#tickets-section` e apre direttamente il pannello dei biglietti anche quando l'utente è già su `profilo.html`.

**Verifica**:
- `node --check frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **305/305 PASS, 0 FAIL, 0 SKIP**.

### Riepilogo FASE 7 — Frontend admin gestione utenti elevati

**Nuovi file frontend (2)**:
- `frontend/CineBase.Web/wwwroot/utenti.html` — pagina admin con tabella utenti (ricerca email/nome, filtro ruolo, paginazione), modale invito PowerUser/Admin, modale cambio ruolo con blocco social-only/disabilitati, modale dettaglio sicurezza, modale conferma personalizzato.
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js` — logica completa: caricamento paginato via `API.getUtenti`, creazione inviti via `API.createAdminInvite`, cambio ruolo via `API.updateRuolo`, setup password via `API.sendPasswordSetup`, dettaglio sicurezza via `API.getUserSecurity`, modale conferma custom (`showConfirm`) invece di `confirm()` nativo.

**Modificati (4)**:
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: aggiunto `utenti.html` a `ADMIN_PATHS` e `PAGE_TITLES`; link sidebar con `data-admin-roles="admin"` visibile solo ad Admin tramite `applyRoleVisibility`.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: aggiunto `utenti.html` con `{ roles: ['admin'], authRequired: true }`.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunto `utenti.html` a `adminShellPaths`.
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunto `utenti.html` a `isAdminAreaPath`.

**Feature implementate**:
- Tabella utenti con colonne: ID, Email, Nome, Ruolo, Provider, PW Locale, Data Reg., Azioni.
- Badge ruolo theme-aware (Admin: `brand-error`, PowerUser: `brand-gold-dark`, User: `brand-cyan`).
- Badge provider: Google (`brand-error`), Microsoft (`fa-microsoft` blu).
- Badge password locale: credenziali attive (`brand-emerald`), solo social (`brand-gold-dark`).
- Badge stato account disabilitato (`brand-outline`).
- Ricerca per email/nome e filtro per ruolo con paginazione completa (prima/precedente/successiva/ultima).
- Modale "Invita Nuovo Utente": email, nome, cognome, ruolo PowerUser/Admin, validazione campi, gestione errori (email duplicata 409, ruoli invalidi).
- Modale "Cambia Ruolo": selettore ruoli con blocco automatico per account social-only e disabilitati, warning sessioni revocate, gestione errori (ultimo admin, credenziali mancanti).
- Modale "Dettaglio Sicurezza": griglia con email, ruolo, credenziali locali, stato account, AuthVersion, ultimo cambio PW, ultimo login, provider, data registrazione, provider esterni collegati.
- Azione "Invia link setup password" con modale di conferma personalizzato.
- UI theme-aware: tutti i colori (warning, errori, badge, icone) usano variabili brand CSS (`--brand-error`, `--brand-gold-dark`, `--brand-emerald`, `--brand-cyan`, `--brand-outline`) che cambiano automaticamente tra tema chiaro e scuro.

**Verifica**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **305/305 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).

### Riepilogo FASE 7.2 — CinemaStaff scoped per cinema e permessi operativi

**Nuovi file backend (3)**:
- `Model/UserCinemaAssignment.cs` — entità assegnazione staff a cinema
- `Services/ICinemaAccessService.cs` + `Services/CinemaAccessService.cs` — autorizzazione scoped per cinema
- `DTO/CinemaStaffDTO.cs` — DTO `CinemaStaffAssignmentDTO`, `OperationalCinemaDTO`, `StaffOperationalCinemasResponseDTO`

**Modificati backend (15)**:
- `Model/UserRole.cs`: aggiunto `CinemaStaff = 3` senza rinumerare
- `Model/User.cs`: aggiunta navigation `CinemaAssignments`
- `Data/FilmDbContext.cs`: aggiunto `DbSet<UserCinemaAssignment>` con unique index e FK configuration
- `Program.cs`: policy `CinemaStaffOrPowerUserOrAdmin` e `GlobalBackoffice`; registrato `ICinemaAccessService` in DI
- `Services/IUserAdminService.cs` + `UserAdminService.cs`: estesi con `GetUserCinemaAssignmentsAsync`, `UpdateUserCinemaAssignmentsAsync`, supporto CinemaStaff in inviti e cambio ruolo
- `DTO/UserAdminDTO.cs`: supporto CinemaStaff in regex ruolo; aggiunti `StaffAssignmentsCount`, `StaffAssignedCinemaNames`, `StaffAssignments`
- `DTO/UserDataExportDTO.cs`: aggiunto `CinemaStaffAssignments`
- `Endpoints/AdminUtentiEndpoints.cs`: aggiunti `GET/PUT /admin/utenti/{id}/cinema-assignments` e `GET /staff/me/cinemas`
- `Endpoints/ValidazioneBigliettiEndpoints.cs`: policy `CinemaStaffOrPowerUserOrAdmin`, scoping `cinemaId` obbligatorio per staff, verifica ticket-cinema
- `Endpoints/CreditoEndpoints.cs`: policy `CinemaStaffOrPowerUserOrAdmin`, scoping `CinemaId` obbligatorio per staff, storico filtrato
- `Endpoints/ShowsEndpoints.cs`: policy `CinemaStaffOrPowerUserOrAdmin`, verifica cinema su POST/PUT/DELETE
- `Services/CreditoService.cs`: aggiunto `GetTopUpsFilteredAsync` per staff
- `Services/AccountDeletionService.cs`: anonimizzazione revoca assegnazioni staff; export include assegnazioni

**Migrations**:
- `AddCinemaStaffAssignments`: tabella `UserCinemaAssignments` con unique (UserId, CinemaId) e indici

**Modificati frontend (6)**:
- `js/route-guard.js`: normalizzato ruolo `cinemastaff`; `PAGE_PERMISSIONS` estese per CinemaStaff
- `js/api.js`: normalizzato ruolo `cinemastaff`; aggiunti metodi `getOperationalCinemas`, `getUserCinemaAssignments`, `updateUserCinemaAssignments`
- `js/admin-shell.js`: sidebar con `data-admin-roles` filtrati; Film/Registi/Cinema/Categorie/Sale hidden per CinemaStaff
- `utenti.html`: filter ruolo include CinemaStaff; modale assegnazioni cinema con capability
- `js/pages/utenti.js`: badge CinemaStaff, label Staff, azione Gestisci Assegnazioni, modale con checkbox per capability

**Test**:
- `tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs`: 11 test (CS1-CS11) coprono enum, modello, inviti, assegnazioni, RBAC, endpoint staff

**Verifica**:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **338/338 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).

### Riepilogo FASE 7.3 — Hardening frontend pagine protette e UX route guard

**Modificati (5)**:
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: introdotti `route-guard-pending`, attesa `auth:ready`, `RouteGuard.whenReady()`, redirect uniformati con `window.location.replace(...)` e risoluzione del guard prima del rendering visibile.
- `frontend/CineBase.Web/wwwroot/js/auth.js`: emesso evento `auth:ready` dopo l'inizializzazione di `window.Auth`.
- `frontend/CineBase.Web/wwwroot/js/api.js`: `apiFetch` ora aspetta l'esito del route guard prima di eseguire fetch su pagine protette.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: navbar/footer attendono l'autorizzazione prima di caricare il layout.
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: la shell admin viene montata solo dopo autorizzazione confermata.

**Decisione confermata**:
- Il template statico servito da `wwwroot` resta accettato come parte del modello frontend.
- Il requisito di sicurezza riguarda il rendering visibile, i contenuti dinamici e l'enforcement backend/API, non il blocco del download del file HTML.

**Verifica**:
- `node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/template-loader.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- Verifica manuale utente sulle pagine protette: esito positivo dichiarato in sessione.

### Riepilogo FASE 7.1 — GDPR: cancellazione account, portabilità dati e anonimizzazione

**Nuovi file backend (4)**:
- `Services/IAccountDeletionService.cs` — interfaccia export, richiesta/conferma cancellazione, admin delete/export/toggle
- `Services/AccountDeletionService.cs` — export JSON, anonimizzazione (ShowPostoStato DELETE, FK SET NULL, ExternalLogins DELETE, RefreshToken revoca, sostituzione PII), conferma email, protezione ultimo admin
- `DTO/UserDataExportDTO.cs` — `UserDataExportDTO`, `UserProfileExportDTO`, `OrdineExportDTO`, `BigliettoExportDTO`, `MovimentoCreditoExportDTO`, `ExternalLoginExportDTO`
- `Migrations/20260510101610_AddAccountDeletionFields.cs` — colonna `AnonymizedAtUtc` su `Users`

**Modificati backend (10)**:
- `Model/User.cs`: aggiunto `AnonymizedAtUtc`
- `Model/AccountActionTokenPurpose.cs`: aggiunto `DeleteAccount = 3`
- `Services/AuthService.cs`: `LoginAsync`/`ForgotPasswordAsync` bloccano account con `AnonymizedAtUtc != null`
- `Services/ExternalAuthService.cs`: check `IsDisabled`/`AnonymizedAtUtc`/`Ruolo` anche su percorso `existingLogin`
- `Services/UserAdminService.cs`: blocco ruolo per anonimizzati; DTO includono `AnonymizedAtUtc`
- `Services/IAccountEmailService.cs` / `AccountEmailService.cs`: `SendAccountDeletionConfirmationAsync`
- `DTO/AccountSecurityDTO.cs` / `UserAdminDTO.cs`: aggiunto `AnonymizedAtUtc`
- `Endpoints/AuthEndpoints.cs`: 3 endpoint (`/me/export`, `/me/delete/request`, `/me/delete/confirm`)
- `Endpoints/AdminUtentiEndpoints.cs`: 4 endpoint (`DELETE /{id}`, `/export`, `/disable`, `/enable`)
- `Program.cs`: `IAccountDeletionService` in DI

**Nuovi file frontend (2)**:
- `conferma-cancellazione.html` + `js/pages/conferma-cancellazione.js`

**Modificati frontend (5)**:
- `profilo.js`: sezione "Privacy e dati" (export JSON, cancellazione con modale)
- `utenti.js`: colonna Stato, azioni GDPR (Esporta/Disabilita/Cancella), `showConfirm` → `innerHTML`
- `utenti.html`: colonna "Stato", colspan 9
- `api.js`: 7 metodi GDPR
- `route-guard.js` / `template-loader.js`: `conferma-cancellazione.html`

**Bug fix in corso d'opera**:
- `showConfirm` usava `.textContent` → `.innerHTML`
- Azioni GDPR passavano callback ignorato → pattern `.then()`
- `FindOrCreateUserAsync` mancava check su `existingLogin` → aggiunti
- `AnonymizeUserInternalAsync` revocava ExternalLogins → ora `RemoveRange` fisico

**Test**: 22 test in `AccountDeletionIntegrationTests.cs` (AD1-AD21D)
**Verifica**: 327/327 PASS, backend build OK, frontend build OK. Smoke test reale ri-registrazione Microsoft OK.

## Stato Iterazione 4.1

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Preflight e mappa dipendenze legacy | **Completata** | 2026-05-05 | Riferimenti legacy mappati in backend, frontend, seeder, test e snapshot |
| FASE 1 - Migrazione frontend residuo | **Completata** | 2026-05-05 | Home migrata a `/shows`, API legacy rimosse da `api.js`, workspace admin rinominato a `shows.html`/`shows.js` |
| FASE 2 - Aggiornamento `FilmApiSeeder` | **Completata** | 2026-05-05 | Rimossi reset su `dbContext.Proiezioni` e `dbContext.Prenotazioni`; seeder build OK |
| FASE 3-5 - Rimozione backend runtime legacy | **Completata** | 2026-05-05 | Rimossi endpoint, DI, service, DTO, model, navigation property e configurazioni EF legacy |
| FASE 6 - Migration drop tabelle legacy | **Completata** | 2026-05-05 | Migration `DropLegacyProiezionePrenotazioneTables` creata e applicata; `Prenotazioni` droppata prima di `Proiezioni`; snapshot pulito; assenza tabelle verificata con `mysqlsh` |
| FASE 7 - Pulizia test legacy | **Completata** | 2026-05-05 | Rimossi test legacy/skipped e aggiunta copertura `POST /shows` anonimo non autorizzato |
| FASE 8 - Build e test completi | **Completata** | 2026-05-05 | Backend, frontend, seeder e test project build OK; `198/198 PASS`, `0 FAIL`, `0 SKIP` |
| FASE 9 - Smoke runtime mirato | **Completata** | 2026-05-05 | Pagine `index`, `programmazione`, `shows`, `profilo`, `acquista`, `validazione-biglietti` 200; API `/shows` 200, `/proiezioni` 404, `/prenotazioni` 404; test manuale admin/user OK |
| FASE 10 - Ricerca finale riferimenti | **Completata** | 2026-05-05 | Nessun riferimento legacy in runtime backend, frontend, seeder, test e snapshot; migration storiche escluse |
| FASE 11 - Documentazione | **Completata** | 2026-05-05 | `status.md`, `changelog.md` e piano 4.1 aggiornati |

## Stato Iterazione 4

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 1 - Modello dati v2 e compat layer | **Completata** | 2026-04-16 | - |
| FASE 2 - Migration, seed e data migration legacy | **Completata** | 2026-04-16 | Migration `AddMultisalaTicketing` applicata con data migration legacy, seed dev esteso, conflitti sala gestiti |
| FASE 3 - Backend catalogo pubblico, scheda film e cinema preferito | **Completata** | 2026-04-16 | DTO film estesi, endpoint programmazione, scheda film, my-cinemas, cinema preferito, 20 test integrazione |
| FASE 4 - Backend sale e piantina posti | **Completata** | 2026-04-17 | DTO, service, endpoint CRUD Sala, gestione piantina SalaPosto, validazioni, 20 test integrazione |
| FASE 5 - Backend show e bridge legacy proiezioni | **Completata** | 2026-04-17 | DTO, service, endpoint ShowsEndpoints, anti-overlap, bridge proiezioni, 38 test |
| FASE 6 - Backend seat map, hold posti e ordine pendente | **Completata** | 2026-04-17 | DTO checkout, SeatHoldService su ShowPostoStato, CheckoutService, 7 endpoint, background cleanup, limite 10 posti, 20 test (inclusi concorrenza) |
| FASE 7 - Backend pagamento, credito piattaforma e finalizzazione checkout | **Completata** | 2026-04-18 | Stripe.net integrato, finalizzazione ordine idempotente, webhook replay-safe, credito piattaforma e liste ordini/ticket |
| FASE 8 - Backend ticketing digitale, PDF/email e validazione biglietti | **Completata** | 2026-04-18 | Ticketing digitale backend completato: emissione ticket, PDF multipagina, email SMTP provider-agnostic, download PDF ordine, validazione biglietti, 6 test integrazione e smoke test SMTP reale |
| FASE 9 - Frontend `programmazione.html` v2 + modale scelta cinema | **Completata** | 2026-04-19 | Pagina film-centric con tabs, search, filtro categoria, modale cinema, persistenza cinema preferito, affinamenti UX/performance (geolocalizzazione non bloccante, caroselli, load more) e paginazione backend |
| FASE 9.1 - Progetto `FilmApiSeeder` e seed realistico database | **Completata** | 2026-04-18 | Creato progetto console standalone sotto `backend/scripts/FilmApiSeeder`, integrato con `backend/.env`, TMDB, reset sicuri, 64 film, 20 cinema, 83 sale, show e piantine posti verificati |
| FASE 10 - Frontend `scheda-film.html` + `my-cinemas.html` | **Completata** | 2026-04-19 | Rail date orizzontale riusabile, show raggruppati per tipologia sala, bottoni orario auth-aware, route guard e template loader aggiornati |
| FASE 11 - Frontend `acquista.html`, `pagamento.html`, `esito-acquisto.html`, `profilo.html` v2 | **Completata** | 2026-04-19 | Seat-map interattiva con countdown, keep-alive, layout desktop compatto e zoom avanzato; Stripe Elements embedded con pagamento credito/carta/misto, finalizzazione backend post-Stripe, annullamento ordine pendente, prezzi coerenti lato backend e profilo evoluto al nuovo dominio |
| FASE 11.1 - Migrazione da Stripe Elements a Stripe Checkout hosted | **Completata** | 2026-04-19 | Checkout Session hosted con webhook come source of truth, supporto robusto a credito piattaforma, pagamento misto con credito riservato/rilasciato, cleanup automatico ordini hosted scaduti, riconciliazione backend al ritorno da Stripe e 13 test integrazione dedicati |
| FASE 12 - Frontend admin: sale, show, ricarica credito, validazione ticket | **Completata** | 2026-04-25 | Tutti i workspace admin operativi sul nuovo dominio multisala: `sale.html` con editor visuale piantina, `proiezioni.html` rifatta come workspace show, `ricarica-credito.html` con ricerca e storico, `validazione-biglietti.html` con scanner QR/barcode e modalità Auto Click; navigazione admin estesa con sidebar aggiornata, route guard e template loader allineati; dashboard aggiornata con quick link e migrata a `/shows` |
| FASE 12.1 - Hotfix e UX enhancement post-FASE 12 | **Completata** | 2026-04-25 | Fix API error parsing, fix form ricarica credito, modalità Auto Click validazione, persistenza cinema via `localStorage` per cross-tab QR |
| FASE 13 - Test finali, cleanup legacy, hardening e documentazione | **Completata** | 2026-04-25 | Suite 231/231 PASS; RBAC/idempotenza/webhook verificati; fix sicurezza open redirect; legacy Proiezione/Prenotazione mantenute deprecate con debito tecnico documentato |
| FASE 13.1 - Cleanup frontend legacy e rimozione codice deprecato | **Completata** | 2026-04-25 | Rimossi API metodi e UI prenotazioni legacy da frontend; dashboard semplificata; backend mantenuto intatto come compat layer read-only |
| FASE 13.2 - Cleanup backend compat layer e rimozione endpoint legacy | **Completata** | 2026-04-25 | Rimossi POST/PUT/DELETE /proiezioni; smontato MapPrenotazioniEndpoints; 23 test skipped con documentazione; 208/231 PASS |

## Stato generale
- Iterazione 2.1 media upload: **completata**
- Iterazione 2.2 UI redesign (Stitch design system): **completata**
- Iterazione 3 Fase 1 (Modello Dati, JWT, Migration, Seed): **completata**
- Iterazione 3 Fase 2 (Categorie CRUD + Film many-to-many): **completata**
- Iterazione 3 Fase 3 (Auth Service e endpoint autenticazione): **completata**
- Iterazione 3 Fase 4 (Enforcement RBAC globale): **completata**
- Iterazione 3 Fase 5 (Area Personale, Prenotazioni, Gestione Utenti Admin): **completata**
- Iterazione 3 Fase 6 (Aggiornamento e ampliamento test backend): **completata**
- Iterazione 3 Fase 7 (Frontend Auth reale e token lifecycle): **completata**
- Iterazione 3 Fase 8 (Route guard e navigazione per ruolo): **completata**
- Iterazione 3 Fase 9 (Programmazione pubblica + gestione categorie admin): **completata**
- Iterazione 3 Fase 10 (Area Personale utente - profilo + prenotazioni): **completata**
- Iterazione 3 Fase 11 (Verifica finale, hardening e documentazione): **completata**
- Backend API: **stabile**, 198/198 test automatici verdi, 0 skip legacy
- Backend pagamento, credito e ticketing digitale: **stabile**, PDF/email e validazione biglietti operativi, invio SMTP reale collaudato
- Frontend: **stabile**, dual-theme light/dark funzionante, responsive mobile, auth reale con token lifecycle, route guard attivi e navigazione role-aware, programmazione pubblica film-centric con caroselli e paginazione, pagine `scheda-film.html` e `my-cinemas.html` operative, flusso acquisto completo (`acquista.html` → `pagamento.html` → `esito-acquisto.html`) operativo con seat-map interattiva, countdown, keep-alive, sidebar sticky, zoom `+`/`-`/`Reset`, supporto `Ctrl + wheel` o pinch-trackpad, Stripe Checkout hosted per carta e misto, pagamento solo credito lato backend, riconciliazione ordine al ritorno da Stripe, annullamento ordine pendente e riepilogo ordine/ticket, `profilo.html` evoluto al nuovo dominio ordini/biglietti/credito/cinema preferito, listing admin con ricerca + paginazione server-side
- RBAC backend/frontend: **verificato**, tutti i redirect coerenti con matrice permessi
- Area admin operativa: **completata**, `sale.html` con editor piantina, `shows.html` workspace show multi-sala, `ricarica-credito.html` con ricerca e storico, `validazione-biglietti.html` con scanner QR/barcode e modalità Auto Click per validazione rapida, sidebar admin unificata con nuova sezione operativa
- **Iterazione 4 completata al 100%** — tutte le 17 fasi (1-13.2 incluse 9.1, 11.1, 12.1, 13.1, 13.2) completate e verificate
- **Iterazione 4.1 completata al 100%** — debito tecnico `Proiezione`/`Prenotazione` chiuso: endpoint `/proiezioni` e `/prenotazioni` rimossi, codice runtime rimosso, tabelle legacy droppate da migration dedicata, zero skip legacy residui
- Database locale `film-api-db`: verificato con `mysqlsh`; tabelle `Proiezioni` e `Prenotazioni` assenti

## Completato in sessione 2026-04-19 (Iterazione 4 — Fase 11.1: Stripe Checkout hosted, credito riservato e hardening finale)

### Backend — Checkout hosted e riconciliazione
- `backend/FilmAPI/Model/OrdineState.cs`: aggiunto stato `CheckoutInProgress`
- `backend/FilmAPI/Model/Ordine.cs`: aggiunti `StripeCheckoutSessionId`, `CheckoutExpiresAtUtc`, `CheckoutCompletedAtUtc`, `LastPaymentError`, `CreditoRiservato`
- `backend/FilmAPI/Services/StripeGateway.cs`: creazione/lettura `Checkout Session` hosted e parsing webhook `checkout.session.*`
- `backend/FilmAPI/Services/PagamentoService.cs`: creazione sessione Stripe hosted, pagamento misto con credito riservato, riconciliazione backend, finalizzazione idempotente da webhook/session status, rilascio credito su expire/cancel, fix handling `payment_intent.failed/canceled` durante sessione hosted aperta
- `backend/FilmAPI/Services/CreditoService.cs`: aggiunti metodi `ReserveOrderCreditAsync` e `ReleaseReservedOrderCreditAsync`
- `backend/FilmAPI/Services/ExpiredHoldCleanupService.cs`: esteso per scadere automaticamente anche ordini `CheckoutInProgress` e rilasciare il credito riservato
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: aggiunti `POST /checkout/orders/{orderId}/stripe-checkout-session`, `GET /checkout/orders/{orderId}/checkout-status`, `POST /checkout/orders/{orderId}/reconcile-checkout-session`

### Frontend — Pagamento ed esito
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`: rimosso flusso `Stripe Elements`; carta e misto ora creano `Checkout Session` e reindirizzano a Stripe hosted, solo credito resta backend-only
- `frontend/CineBase.Web/wwwroot/pagamento.html`: rimossa form embedded Stripe, aggiunta UX informativa sul redirect hosted
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: riconciliazione automatica al ritorno da Stripe con `?success=true`, polling backend fino a convergenza ordine, fix listener duplicati sul download PDF
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunti metodi API `createStripeCheckoutSession`, `getCheckoutStatus`, `reconcileCheckoutSession`
- `frontend/CineBase.Web/wwwroot/pagamento.html` e `esito-acquisto.html`: aggiunto cache-busting querystring sugli asset JS coinvolti nel nuovo flusso

### Test e verifiche
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs`: aggiunti 13 test dedicati per sessione hosted carta/misto, webhook completed/expired, riconciliazione, duplicate webhook, cancel, rilascio credito, no double debit e regressioni `payment_intent.failed/canceled`
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: fake Stripe esteso con `Checkout Session` hosted
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**
- verifica manuale reale del flusso hosted: **OK** per solo carta e per misto credito + carta

## Completato in sessione 2026-04-25 (Iterazione 4 — Fase 12: Frontend admin sale, show, ricarica credito, validazione ticket)

### Frontend — Gestione Sale con editor visuale piantina
- `frontend/CineBase.Web/wwwroot/sale.html`: pagina admin con filtro cinema, tabella sale (numero progressivo, nome, tipologia 2D/3D/ISENSE/XL, supplemento, stato attivo/non attivo, conteggio posti), modale crea/modifica sala con validazione campi
- `frontend/CineBase.Web/wwwroot/js/pages/sale.js`: CRUD completo via endpoint `SaleEndpoints`, editor piantina interattivo:
  - generazione griglia per settore (es. PLATEA), numero file, posti per fila
  - anteprima clickabile con stati visivi (disponibile, disattivato, posto disabile)
  - pulsanti toggle per attivare/disattivare posti e marcare posti wheelchair
  - salvataggio completo configurazione via `PUT /sale/{salaId}/posti`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: stili `.seat-btn`, `.seat-available`, `.seat-inactive`, `.seat-wheelchair` con hover e transizioni

### Frontend — Workspace Show multi-sala
- `frontend/CineBase.Web/wwwroot/proiezioni.html`: rifatta come workspace show con colonne (ID, Film, Cinema, Sala, Tipologia, Inizio, Prezzo), cascading dropdown cinema→sala nel form, filtri per cinema/sala/film/data, paginazione
- `frontend/CineBase.Web/wwwroot/js/pages/proiezioni.js`: riscritto per consumare endpoint `/shows` con `normalizeCollection`, `normalizePaged`, `datetime-local` per `StartAtUtc`, durata e prezzo opzionali

### Frontend — Ricarica Credito
- `frontend/CineBase.Web/wwwroot/ricarica-credito.html`: ricerca utente per email, card risultati con nome/email/saldo, form ricarica con importo/cinema operativo/note, storico ricariche recenti
- `frontend/CineBase.Web/wwwroot/js/pages/ricarica-credito.js`: `GET /admin/credito/users?email=`, `POST /admin/credito/ricariche`, aggiornamento saldo in tempo reale dopo ricarica

### Frontend — Validazione Biglietti con scanner QR/barcode
- `frontend/CineBase.Web/wwwroot/validazione-biglietti.html`: selettore cinema operativo (persistito `sessionStorage`), input codice, lookup dettaglio biglietto, validazione con feedback visivo, supporto `?codice=` query string, scanner area con pulsante toggle
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`: `GET /admin/tickets/validate/{code}`, `POST /admin/tickets/validate`, scanner via `BarcodeDetector` API (`getSupportedFormats`, `getUserMedia` facingMode environment, detection loop `requestAnimationFrame`), fallback manuale, cronologia validazioni recenti (ultime 10)

### Frontend — Infrastruttura condivisa
- `frontend/CineBase.Web/wwwroot/js/api.js`: 17 nuovi metodi API (Sale: `getSale`, `getSala`, `createSala`, `updateSala`, `deleteSala`, `getSalaPosti`, `saveSalaPosti`; Shows: `getShows`, `getShow`, `createShow`, `updateShow`, `deleteShow`; Credito Admin: `getUserByEmail`, `getRicariche`, `ricaricaCredito`; Validazione: `lookupTicket`, `validateTicket`); aggiornata `isAdminAreaPath` con `sale.html`, `ricarica-credito.html`, `validazione-biglietti.html`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: aggiunte `/sale.html`, `/ricarica-credito.html`, `/validazione-biglietti.html` con `{ roles: ['poweruser', 'admin'], authRequired: true }`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunte le 3 nuove pagine a `adminShellPaths`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: aggiunte a `ADMIN_PATHS`, `PAGE_TITLES` e sidebar con nuova sezione dedicata (icone `fa-chair`, `fa-coins`, `fa-qrcode`), separatore visivo tra sezione classica e operativa

### Frontend — Dashboard aggiornata
- `frontend/CineBase.Web/wwwroot/dashboard.html`: aggiunte card quick link a Sale/Ricarica Credito/Validazione Biglietti; migrata sezione "Proiezioni in Programma" a "Show in Programma" usando `/shows`; bottone "Aggiungi Show" crea show invece di proiezione

### Verifiche
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**
- Nessuna modifica backend (tutti gli endpoint già esposti dalle fasi precedenti)

## Completato in sessione 2026-04-25 (Iterazione 4 — Fase 13: Test finali, cleanup legacy, hardening e documentazione)

### Verifica Suite Test
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**
- ~197 integration test (14 file) + ~34 unit test (4 file) — copertura completa su tutti i domini Iterazione 4

### Verifica RBAC
- 8 test dedicati in `RbacIntegrationTests.cs` + test aggiuntivi in `ShowIntegrationTests`, `SalaIntegrationTests`, `ProiezioneCompatIntegrationTests`, `PrenotazioneIntegrationTests`
- Tutte le policy (`AdminOnly`, `PowerUserOrAdmin`, `Authenticated`) verificate con tutti i ruoli

### Verifica Idempotenza
- 3 livelli: applicativo (HoldToken + IdempotencyKey in `CheckoutService.CreateOrdineAsync`), gateway Stripe (`IdempotencyKey` su PaymentIntent/CheckoutSession), stato ordine (Paid detection in PagamentoService)
- 4 test dedicati: CH10, CH18, PG5, CH8F

### Verifica Webhook Stripe
- Firma HMAC verificata via `EventUtility.ConstructEvent` in `StripeGateway.ParseWebhookEvent`
- `STRIPE_WEBHOOK_SECRET` obbligatorio all'avvio

### Fix Sicurezza
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: corretto open redirect — `?redirect=` ora validato per accettare solo path relativi (`/` senza `//`)

### Decisione Cleanup Legacy
- **Proiezione/Prenotazione NON rimosse dal backend** — `PrenotazioneService` ancora dipende da tabelle legacy; 22+ test file referenziano le entità; mantenute come compat layer read-only
- **Frontend pulito**: sezione "Prenotazioni (legacy)" rimossa da `profilo.html`, metodi API deprecati rimossi da `api.js`, modale duplicato rimosso da `dashboard.html`
- **Debito tecnico residuo documentato** nel PianoDiLavoro

## Completato in sessione 2026-04-25 (Iterazione 4 — Fase 13.1: Cleanup frontend legacy e rimozione codice deprecato)

### Frontend — Cleanup API methods
- `frontend/CineBase.Web/wwwroot/js/api.js`: rimossi `createProiezione`, `updateProiezione`, `deleteProiezione`, `getPrenotazioni`, `createPrenotazione`, `deletePrenotazione` — mantenuti solo `getProiezioni` e `getProiezione` in read-only

### Frontend — Profilo pulito
- `frontend/CineBase.Web/wwwroot/profilo.html`: rimossa sezione "Prenotazioni (legacy)"
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: rimosse `loadPrenotazioniLegacy()` e `deletePrenotazione()`, rimossa chiamata dal `DOMContentLoaded`

### Frontend — Dashboard semplificata
- `frontend/CineBase.Web/wwwroot/dashboard.html`: rimosso modale duplicato "Aggiungi Proiezione" e funzioni inline associate; pulsante ora è un link diretto a `/proiezioni.html`

### Verifiche
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**
- Nessuna modifica backend (tutti i servizi ed endpoint mantenuti)

## Completato in sessione 2026-04-25 (Iterazione 4 — Fase 12.1: Hotfix e UX enhancement validazione)

### Fix — Parsing errori API
- `frontend/CineBase.Web/wwwroot/js/api.js`: `apiFetch` ora gestisce risposte di errore JSON come stringhe pure (es. `"Il biglietto appartiene a un cinema diverso..."` restituite da `Results.Conflict()` in ASP.NET Core Minimal API) — prima cercava `errorJson.message` su una stringa ottenendo `undefined` e mostrando "Errore di rete"

### Fix — Form ricarica credito
- `frontend/CineBase.Web/wwwroot/ricarica-credito.html`: aggiunti `name="importo"` e `name="note"` mancanti sugli input — `form.importo` in JS risolve per `name`, non per `id`; il form era muto e la ricarica non veniva inviata

### Enhancement — Modalità Auto Click validazione biglietti
- `frontend/CineBase.Web/wwwroot/validazione-biglietti.html`: toggle Normale / Auto Click con persistenza `localStorage` (`cb_validation_mode`), banner informativo, cambio label/stile pulsante (Verifica→Valida, gold→emerald)
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`: `autoValidate()` — salta il flusso lookup+valida ed esegue direttamente `POST /admin/tickets/validate`; attivazione via Enter, scanner barcode o `?codice=`; guardia anti-doppio submit; riepilogo immediato; persistenza cinema via `localStorage` (cross-tab)

### Verifiche
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**

## Pianificato in sessione 2026-04-19 (Iterazione 4 — Fase 11.1: migrazione da Stripe Elements a Stripe Checkout hosted)

### Ambito pianificato
- migrazione del flusso pagamento carta da embedded `Stripe Elements` a pagina hosted `Stripe Checkout`
- mantenimento del backend come source of truth per importi, stato ordine, stato posti e finalizzazione economica
- pagamento solo credito senza invocare Stripe quando il saldo è sufficiente
- pagamento misto con quota credito riservata e quota carta residua su Stripe Checkout

### Vincoli pianificati
- il redirect browser di ritorno da Stripe non varrà come prova di pagamento riuscito; la conferma principale arriverà da webhook verificato e riconciliazione backend
- i posti dovranno restare bloccati durante il checkout hosted tramite lock d'ordine con scadenza backend, senza dipendere dal keep-alive frontend
- cancel, expire e webhook duplicati dovranno essere gestiti in modo idempotente con rilascio posti e restore credito riservato

### Documentazione pianificata
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: aggiunta `FASE 11.1` con attività, vincoli implementativi e criteri di accettazione prescrittivi
- `docs/tutorials/TUTORIAL_STRIPE_ELEMENTS_VS_CHECKOUT_CINEBASE.md`: nuovo tutorial comparativo tra flusso attuale `Stripe Elements` e flusso target `Stripe Checkout` con snippet completi frontend/backend

## Completato in sessione 2026-04-19 (Iterazione 4 — Fase 11 refinement: checkout reale, Stripe runtime config e fix prezzi)

### Backend — Checkout, pagamento e configurazione runtime
- `backend/FilmAPI/Program.cs`: bootstrap `.env` corretto per caricare in modo affidabile `backend/.env` e aggiunto endpoint `GET /config/frontend` per esporre al frontend la publishable key Stripe runtime
- `backend/FilmAPI/Services/PagamentoService.cs` + `backend/FilmAPI/Services/IPagamentoService.cs`: aggiunta cancellazione ordine `Pending` con rilascio posti e consolidata la finalizzazione del pagamento nel flusso reale post-Stripe
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: aggiunto `POST /checkout/orders/{orderId}/cancel` per annullare un ordine pendente e liberare i posti

### Backend — Prezzi coerenti lato server
- `backend/FilmAPI/Services/TicketPriceNormalizer.cs`: nuovo helper centralizzato per normalizzare prezzi show/ticket espressi in formato valido anche quando i seed arrivano in centesimi
- `backend/FilmAPI/Data/DataSeeder.cs` + `backend/scripts/FilmApiSeeder/Program.cs`: parsing robusto di `DEFAULT_TICKET_PRICE` e correzione del seed prezzi, evitando workaround lato frontend
- `backend/FilmAPI/Services/ShowService.cs`, `SeatHoldService.cs`, `CheckoutService.cs`, `BigliettoService.cs`: allineati a usare prezzi backend coerenti come source of truth

### Frontend — Acquisto, pagamento ed esperienza seat-map
- `frontend/CineBase.Web/wwwroot/acquista.html` + `wwwroot/js/pages/acquista.js`: nuova pagina acquisto con seat-map a blocchi, countdown, keep-alive, polling, sidebar sticky e controlli zoom desktop `+`/`-`/`Reset` con supporto `Ctrl + wheel` o pinch-trackpad
- `frontend/CineBase.Web/wwwroot/pagamento.html` + `wwwroot/js/pages/pagamento.js`: Stripe Elements embedded, pagamento solo credito, solo carta o misto, recupero publishable key solo da `/config/frontend`, finalizzazione backend dopo `stripe.confirmCardPayment(...)` e annullamento ordine pendente dal bottone di ritorno
- `frontend/CineBase.Web/wwwroot/esito-acquisto.html` + `wwwroot/js/pages/esito-acquisto.js`: esito finale ordine con riepilogo ticket
- `frontend/CineBase.Web/wwwroot/profilo.html` + `wwwroot/js/pages/profilo.js`: area personale aggiornata a ordini, biglietti, credito e cinema preferito
- `frontend/CineBase.Web/wwwroot/js/api.js`, `route-guard.js`, `template-loader.js`, `css/styles.css`: supporto alle nuove pagine e al nuovo layout checkout
- `frontend/CineBase.Web/.env.example`: rimosso per evitare duplicazione della configurazione Stripe lato frontend

### Test e verifiche
- `tests/backend/Integration/ShowIntegrationTests.cs`: aggiunto test di normalizzazione prezzo show (`SH8B`)
- `tests/backend/Integration/PagamentoCreditoIntegrationTests.cs`: aggiunto test annullamento ordine pendente con rilascio posti (`PG7`)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **218/218 PASS**
- Build frontend `CineBase.Web`: **OK**

## Completato in sessione 2026-04-19 (Iterazione 4 — Fase 10: Frontend `scheda-film.html` + `my-cinemas.html`)

### Frontend — Nuove pagine pubbliche
- `wwwroot/scheda-film.html`: pagina dettaglio film con hero, metadati, descrizione, cast, rail date orizzontale e gruppi show per tipologia sala
- `wwwroot/js/pages/scheda-film.js`: caricamento scheda via `GET /films/{id}/scheda?cinemaId=`, gestione cinema selezionato, date locali e bottoni orario auth-aware con redirect a login o acquisto
- `wwwroot/my-cinemas.html`: pagina cinema-centric con vista elenco cinema e vista dettaglio `?IdCinema=`
- `wwwroot/js/pages/my-cinemas.js`: caricamento cinema da `GET /my-cinemas`, dettaglio giornaliero da `GET /my-cinemas/{cinemaId}/schedule?date=`, rail date e rendering programmazione per film e tipologia sala
- `wwwroot/js/date-rail.js`: componente riusabile per rail date orizzontale condiviso tra scheda film e my-cinemas

### Frontend — Routing e integrazioni
- `wwwroot/js/api.js`: aggiunti metodi `getFilmScheda`, `getMyCinemas`, `getCinemaSchedule`
- `wwwroot/js/route-guard.js`: aggiunte `/scheda-film.html` e `/my-cinemas.html` come pagine pubbliche
- `wwwroot/js/template-loader.js`: aggiunte le nuove pagine ai landing paths
- `wwwroot/css/styles.css`: aggiunti stili per rail date, badge tipologia sala, bottoni orario e schedule cards

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **216/216 PASS**
- Build frontend `CineBase.Web`: **OK**

## Completato in sessione 2026-04-19 (Iterazione 4 — Fase 9 refinement: programmazione, paginazione e tutorial)

### Backend — Programmazione pubblica
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`: introdotto `ProgrammazioneFilmPagedResultDTO` per il payload paginato del listing film
- `backend/FilmAPI/Endpoints/ProgrammazioneEndpoints.cs`: `GET /programmazione/films` esteso con `page` e `pageSize`
- `backend/FilmAPI/Services/IProgrammazioneService.cs` + `backend/FilmAPI/Services/ProgrammazioneService.cs`: listing film reso realmente paginato e logica `In uscita` corretta per escludere film con show già attivi oggi o già disponibili nel cinema selezionato

### Frontend — Programmazione UX/performance
- `wwwroot/programmazione.html` + `wwwroot/js/pages/programmazione.js`: tabs rifinite con caroselli orizzontali per `In evidenza` e `In uscita`, caricamento incrementale, `Carica altri film` per `Tutti i film`, contatore elementi e frecce contestuali
- geolocalizzazione resa non bloccante rispetto al caricamento iniziale dei film
- caricamento film allineato alla paginazione backend con page size differenziata per grid e caroselli

### Test e documentazione
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: aggiunti test per paginazione `GET /programmazione/films` e per la logica corretta della tab `In uscita`
- `docs/tutorials/TUTORIAL_INDEX_PROGRAMMAZIONE_FRONTEND_CINEBASE.md`: nuovo tutorial dettagliato in italiano su `index.html`, `home.js`, `programmazione.html`, geolocalizzazione, cinema preferito, caroselli, card film, filtri e paginazione

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **216/216 PASS**

## Completato in sessione 2026-04-18 (Iterazione 4 — Fase 9: Frontend programmazione.html v2 + modale scelta cinema)

### Frontend — Programmazione v2 (film-centric)
- `wwwroot/programmazione.html`: completamente riprogettata con:
  - header cinema selezionato (nome, citta, indirizzo) con bottone "Cambia cinema"
  - tabs "In evidenza", "In uscita", "Tutti i film" con stato attivo
  - search input per titolo con debounce 300ms
  - filtro categoria dropdown
  - griglia card film responsive (1-4 colonne)
  - stati empty: nessun cinema selezionato, nessun film trovato, caricamento
  - modale selezione cinema con search, lista cinema con tipologie e distanza
- `wwwroot/js/pages/programmazione.js`: riscritto completamente con:
  - `CinemaManager` per persistenza cinema preferito:
    - anonimo: `localStorage` chiave `cb_selected_cinema`
    - autenticato: `GET/PUT /profilo/cinema-preferito`
    - sincronizzazione bidirezionale al caricamento pagina
  - caricamento film da `GET /programmazione/films` con tab/search/categoria/cinemaId
  - rendering card film con copertina, titolo, durata, categorie, indicatore disponibilita
  - navigazione a `scheda-film.html?id=X&cinema=Y` al click su card
  - geolocalizzazione browser per ordinamento cinema per distanza
  - evento custom `cinema:changed` per sincronizzazione componenti
- `wwwroot/components/navbar-landing.html`: aggiunto indicatore cinema selezionato (desktop badge + mobile section)
- `wwwroot/js/api.js`: aggiunti metodi `getProgrammazioneFilms`, `getProgrammazioneCinemas`, `getCinemaPreferito`, `setCinemaPreferito`
- `wwwroot/css/styles.css`: aggiunti stili per tabs, line-clamp, modal scrollbar

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **213/213 PASS**
- Build frontend `CineBase.Web`: **OK**

## Completato in sessione 2026-04-18 (Iterazione 4 — Fase 9.1: Progetto `FilmApiSeeder` e seed realistico database)

### Backend — Seeder standalone condiviso con `FilmAPI`
- `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: creato progetto console dedicato al popolamento database, referenziato a `FilmAPI`
- `backend/scripts/FilmApiSeeder/Program.cs`: implementato orchestratore di seed con supporto opzioni CLI, reset sicuri (`--reset-shows`, `--reset-all`, `--force`) e lettura config da `backend/.env`
- `backend/scripts/FilmApiSeeder/TmdbClient.cs`: integrazione con API TMDB per ricerca film, dettagli, crediti, registi e URL copertine
- `backend/scripts/FilmApiSeeder/SeedCatalog.cs`: catalogo seed per film target, categorie, cinema italiani e tipologie sala
- `backend/scripts/FilmApiSeeder/README.md`: documentazione operativa del progetto, configurazione, comandi e finalita

### Configurazione e struttura repository
- `backend/.env.example`: consolidato come file environment condiviso tra backend API e seeder
- `backend/FilmAPI/Program.cs`: aggiornato per caricare `backend/.env`
- progetto `FilmApiSeeder` spostato in `backend/scripts/FilmApiSeeder` per allineamento con il backend e aggiunto alla solution Visual Studio

### Dati seedati e verifiche operative
- esecuzione reale del seeder completata con successo: **64 film**, **20 cinema**, **83 sale**
- verificate copertine TMDB reali su tutti i film seedati
- verificate piantine `SalaPosti` persistite con coordinate, settori e posti wheelchair
- verificata generazione programmazione show e reset della sola programmazione con `--reset-shows --force`
- verificata esposizione dei dati via endpoint backend usati da home e programmazione pubblica

### Verifiche
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force`: **OK**
- `dotnet build backend/FilmAPI/FilmAPI.csproj /p:UseAppHost=false`: **OK**
- query manuali su database e smoke test HTTP su frontend/backend: **OK**

## Completato in sessione 2026-04-18 (Iterazione 4 — Fase 8: Backend ticketing digitale, PDF/email e validazione biglietti)

### Backend — Ticketing digitale
- `backend/FilmAPI/Services/IBigliettoService.cs` + `backend/FilmAPI/Services/BigliettoService.cs`: emissione ticket per ordine pagato, codici `CB-...` univoci, read model ordine/ticket per PDF, email e validazione
- `backend/FilmAPI/Services/IPdfService.cs` + `backend/FilmAPI/Services/PdfService.cs`: PDF multipagina con un biglietto per pagina, QR code, barcode grafico e formattazione importi `it-IT`
- `backend/FilmAPI/Services/IEmailService.cs` + `backend/FilmAPI/Services/EmailService.cs`: invio SMTP provider-agnostic con corpo HTML/text e PDF allegato, usando `SMTP_*`
- `backend/FilmAPI/Services/IValidazioneBigliettoService.cs` + `backend/FilmAPI/Services/ValidazioneBigliettoService.cs`: lookup ticket, validazione auditata, blocco doppia validazione e mismatch cinema operativo

### Backend — Endpoint e integrazione ordine
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: nuovo `GET /checkout/orders/{orderId}/pdf`
- `backend/FilmAPI/Endpoints/ValidazioneBigliettiEndpoints.cs`: `GET /admin/tickets/validate/{code}` e `POST /admin/tickets/validate`
- `backend/FilmAPI/Services/PagamentoService.cs`: emissione ticket e tentativo invio email come attività post-pagamento senza rollback dell'ordine pagato
- `backend/FilmAPI/DTO/BigliettoDTO.cs` e `backend/FilmAPI/DTO/CheckoutDTO.cs`: estesi con dati validazione, PDF ed esito invio email
- `backend/FilmAPI/Program.cs`: registrati nuovi service, endpoint ticket validation e licenza `QuestPDF` community
- `backend/FilmAPI/FilmAPI.csproj`: aggiunti `MailKit`, `QRCoder`, `QuestPDF`, `ZXing.Net`

### Test
- `tests/backend/Integration/TicketIntegrationTests.cs`: emissione ticket, invio email fake con PDF allegato, download PDF con contenuti richiesti e ownership check
- `tests/backend/Integration/ValidazioneTicketIntegrationTests.cs`: lookup ticket, doppia validazione bloccata, validazione con cinema errato bloccata
- `tests/backend/Integration/CustomWebApplicationFactory.cs` + `tests/backend/FilmAPI.Tests.csproj`: fake `IEmailService` e verifica contenuti PDF tramite `PdfPig`

### Verifiche
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **213/213 PASS**
- smoke test SMTP reale con configurazione locale `SMTP_*` e invio ticket finto: **OK**

## Completato in sessione 2026-04-18 (Documentazione Fase 8 — ticketing digitale, email SMTP Google e Twilio SendGrid)

### Documentazione — Nuovi tutorial
- `docs/tutorials/TUTORIAL_FASE8_STRATEGIA_TICKETING_EMAIL_PDF_VALIDAZIONE.md`: strategia tecnica e didattica della Fase 8, con flussi, servizi coinvolti e diagrammi Mermaid
- `docs/tutorials/TUTORIAL_EMAIL_MAILKIT_BIGLIETTI_PDF_QRCODE.md`: tutorial didattico su `MailKit`, email HTML con allegati, `QuestPDF`, `QRCoder` e ciclo completo del biglietto digitale
- `docs/tutorials/TUTORIAL_SMTP_GOOGLE_TWILIO_SENDGRID_SETUP_E_TROUBLESHOOTING.md`: guida operativa passo passo per configurazione SMTP Google e `Twilio SendGrid`, collaudo e troubleshooting

### Documentazione — File aggiornati
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: Fase 8 estesa con riferimenti operativi, strategia approvata Google SMTP baseline + compatibilità `Twilio SendGrid`, e sezione environment aggiornata
- `backend/.env.example`: aggiunti esempi commentati e parametri guida per Google SMTP e `Twilio SendGrid` SMTP relay

### Configurazione e strategia
- baseline operativa approvata per la Fase 8: server SMTP di Google
- requisito architetturale esplicitato: servizio email non accoppiato rigidamente a Google e pronto a funzionare anche con `Twilio SendGrid`
- documentazione aggiornata con riferimenti ufficiali Google, Microsoft e Twilio verificati manualmente durante la sessione

### Verifiche
- controllo manuale di coerenza tra tutorial, piano di lavoro e `backend/.env.example`: **OK**
- nessun test automatico eseguito, perché le modifiche della sessione sono documentali e di configurazione esempio

## Completato in sessione 2026-04-18 (Iterazione 4 — Fase 7: Backend pagamento, credito piattaforma e finalizzazione checkout)

### Backend — Pagamento e credito
- `Services/PagamentoService.cs`: finalizzazione ordine con pagamento carta, credito o misto, ricalcolo totale lato backend e idempotenza
- `Services/StripeGateway.cs`: astrazione su `Stripe.net` per creazione/verifica `PaymentIntent`
- `Services/CreditoService.cs`: saldo utente, ricariche admin e audit tramite `MovimentoCredito`

### Backend — Endpoint
- `Endpoints/PagamentoEndpoints.cs`: `POST /checkout/orders/{orderId}/pay` e `POST /payments/stripe/webhook`
- `Endpoints/CreditoEndpoints.cs`: `GET /credito/me`, `GET/POST /admin/credito/...`
- `Endpoints/CheckoutEndpoints.cs`: liste ordini e ticket per profilo utente

### Test
- `tests/backend/Integration/PagamentoCreditoIntegrationTests.cs`: carta, credito, misto, saldo insufficiente, webhook replay-safe, ricarica credito admin

### Verifiche
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **207/207 PASS**
- Pagamento carta reale in test mode verificato con `tok_visa`
- Webhook reale verificato con `Stripe CLI`

## Completato in sessione 2026-04-16 (Iterazione 4 — Fase 1: Modello dati v2 e compat layer)

### Backend — Nuovi enum (5 file)
- `Model/TipoSala.cs`: enum con DueD=0, TreD=1, ISENSE=2, XL=3
- `Model/ShowPostoState.cs`: enum con Hold=0, Sold=1
- `Model/OrdineState.cs`: enum con Pending=0, Paid=1, Failed=2, Cancelled=3, Expired=4
- `Model/BigliettoState.cs`: enum con Issued=0, Validated=1, Cancelled=2
- `Model/MovimentoCreditoTipo.cs`: enum con TopUp=0, DebitOrder=1, Refund=2, Adjustment=3

### Backend — Nuove entità (7 file)
- `Model/Sala.cs`: sala cinema con CinemaId, NumeroProgressivo, TipoSala, Nome, Supplemento, IsAttiva + navigazioni Posti, Shows
- `Model/SalaPosto.cs`: posto con SalaId, Settore, Fila, Numero, PosX, PosY, IsWheelchair, IsAttivo
- `Model/Show.cs`: spettacolo con CinemaId, SalaId, FilmId, StartAtUtc, DurataMinutiSnapshot, PrezzoBase, SupplementoSala + navigazioni
- `Model/ShowPostoStato.cs`: stato posto-show con ShowId, SalaPostoId, UserId, Stato, HoldToken, ScadeAtUtc, OrdineId, UpdatedAtUtc
- `Model/Ordine.cs`: ordine con CodiceOrdine, UserId, ShowId, CinemaId, SalaId, FilmId, HoldToken, NumeroBiglietti, TotaleLordo, ImportoCredito, ImportoCarta, StripePaymentIntentId, IdempotencyKey, Stato, CreatedAtUtc, PaidAtUtc, TicketEmailSentAtUtc, TicketEmailLastError + navigazione Biglietti
- `Model/Biglietto.cs`: biglietto con OrdineId, ShowId, SalaPostoId, UserId, CodiceBiglietto, BarcodeValue, PrezzoBase, Supplemento, PrezzoTotale, Stato, ValidatoAtUtc, ValidatoDaUserId, ValidatoCinemaId
- `Model/MovimentoCredito.cs`: movimento credito con UserId, Tipo, Importo, SaldoPre, SaldoPost, OperatoreUserId, CinemaId, OrdineId, CreatedAtUtc, Note

### Backend — Entità estese
- `Film.cs`: aggiunto DescrizioneLunga, CastText, DataRilascio (DateOnly?), navigazione ICollection<Show> Shows
- `Cinema.cs`: aggiunto Latitudine, Longitudine, Telefono, CodiceLocale, navigazione ICollection<Sala> Sale
- `User.cs`: aggiunto CinemaPreferitoId (FK nullable), CreditoResiduo, navigazioni ICollection<Ordine> Ordini, ICollection<Biglietto> Biglietti

### Backend — FilmDbContext aggiornato
- Aggiunti DbSet: Sale, SalaPosti, Shows, ShowPostiStato, Ordini, Biglietti, MovimentiCredito
- Configurati indici unici:
  - Sala: (CinemaId, NumeroProgressivo)
  - SalaPosto: (SalaId, Settore, Fila, Numero)
  - Show: (CinemaId, SalaId, StartAtUtc)
  - ShowPostoStato: (ShowId, SalaPostoId), HoldToken, ScadeAtUtc
  - Ordine: CodiceOrdine, IdempotencyKey
  - Biglietto: (ShowId, SalaPostoId), CodiceBiglietto
- Configurati delete behavior secondo matrice del piano
- `Proiezione` e `Prenotazione` mantenute (non rimosse)

### Backend — Configurazione aggiornata
- `.env.example`: aggiunti placeholder per Stripe (STRIPE_API_KEY, STRIPE_WEBHOOK_SECRET), SMTP (SMTP_HOST, SMTP_PORT, SMTP_USER, SMTP_PASSWORD, SMTP_FROM_EMAIL, SMTP_FROM_NAME), ticketing (DEFAULT_TICKET_PRICE, HOLD_TTL_MINUTES, MAX_SEATS_PER_ORDER), URL applicativo (FRONTEND_BASE_URL, TICKET_VALIDATION_BASE_URL)

### Verifiche
- Build backend `FilmAPI`: **OK**
- Build test `FilmAPI.Tests`: **OK**
- Proiezione e Prenotazione legacy: **ancora presenti** (non rimosse)

## Completato in sessione 2026-04-17 (Refactor backend: separazione interfacce/classi nei Services)

### Backend — Refactor struttura Services
- Applicata best practice "one type per file" a tutti i service che avevano interfaccia e classe nello stesso file
- Creati 8 nuovi file interfaccia:
  - `Services/IFilmService.cs`
  - `Services/ICategoriaService.cs`
  - `Services/ICinemaService.cs`
  - `Services/IMediaService.cs`
  - `Services/IProgrammazioneService.cs`
  - `Services/IProiezioneService.cs`
  - `Services/IRegistaService.cs`
  - `Services/ISalaService.cs`
- Rimossi dalle classi le definizioni interfaccia inline:
  - `Services/FilmService.cs`
  - `Services/CategoriaService.cs`
  - `Services/CinemaService.cs`
  - `Services/MediaService.cs`
  - `Services/ProgrammazioneService.cs`
  - `Services/ProiezioneService.cs`
  - `Services/RegistaService.cs`
  - `Services/SalaService.cs`
- Eccezioni valide mantenute (nessuna interfaccia custom):
  - `Services/RefreshTokenCleanupService.cs` (estende `BackgroundService`)
- File gia conformi (nessuna modifica necessaria):
  - `AuthService.cs` / `IAuthService.cs`
  - `PrenotazioneService.cs` / `IPrenotazioneService.cs`
  - `ProfiloService.cs` / `IProfiloService.cs`
  - `UserAdminService.cs` / `IUserAdminService.cs`

### Verifiche
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **143/143 PASS** (nessuna regressione)

## Completato in sessione 2026-04-17 (Iterazione 4 — Fase 4: Backend sale e piantina posti)

### Backend — DTO sala e piantina
- `backend/FilmAPI/DTO/SalaDTO.cs`: nuovi DTO per gestione sale e piantina:
  - `SalaDTO`: sala con lista posti
  - `SalaCreateDTO`: creazione sala con validazione numero progressivo
  - `SalaUpdateDTO`: aggiornamento sala (tipo, nome, supplemento, attiva)
  - `SalaPostoDTO`: singolo posto con settore, fila, numero, coordinate
  - `SalaLayoutSaveDTO`: lista posti per salvataggio piantina completa

### Backend — Nuovo service Sala
- `backend/FilmAPI/Services/SalaService.cs`:
  - `GetByCinemaAsync`: lista sale di un cinema ordinate per numero
  - `GetByIdAsync`: dettaglio sala con posti
  - `CreateAsync`: crea sala con validazione unicità numero progressivo nel cinema
  - `UpdateAsync`: aggiorna proprieta sala
  - `DeleteAsync`: elimina sala con blocco se esistono show futuri o biglietti emessi
  - `GetPostiAsync`: leggi piantina posti
  - `SavePostiAsync`: salva piantina completa (replace-all)

### Backend — Endpoint sale
- `backend/FilmAPI/Endpoints/SaleEndpoints.cs`:
  - `GET /cinemas/{cinemaId}/sale` [AllowAnonymous]
  - `POST /cinemas/{cinemaId}/sale` [PowerUserOrAdmin]
  - `GET /sale/{salaId}` [AllowAnonymous]
  - `PUT /sale/{salaId}` [PowerUserOrAdmin]
  - `DELETE /sale/{salaId}` [PowerUserOrAdmin]
  - `GET /sale/{salaId}/posti` [AllowAnonymous]
  - `PUT /sale/{salaId}/posti` [PowerUserOrAdmin]

### Backend — Program.cs aggiornato
- Registrato `ISalaService` / `SalaService` in DI
- Mappati `SaleEndpoints`

### Test — Integrazione sale (20 nuovi test)
- `tests/backend/Integration/SalaIntegrationTests.cs`:
  - `S1`: lista sale vuota
  - `S2`: lista sale per cinema
  - `S3`: dettaglio sala per ID
  - `S4`: sala non trovata
  - `S5`: crea sala con successo
  - `S6`: conflitto numero sala duplicato
  - `S7`: cinema non trovato
  - `S8`: forbidden per utente senza ruolo
  - `S9`: update sala
  - `S10`: update sala non trovata
  - `S11`: delete sala con successo
  - `S12`: delete sala non trovata
  - `S13`: delete bloccata da show futuri
  - `S14`: posti vuoti
  - `S15`: posti sala non trovata
  - `S16`: salva piantina
  - `S17`: salva piantina replace existing
  - `S18`: salva piantina sala non trovata
  - `S19`: forbidden save posti
  - `S20`: delete bloccata da biglietti emessi

### Verifiche
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **143/143 PASS** (123 esistenti + 20 nuovi)

## Completato in sessione 2026-04-17 (Iterazione 4 — Fase 5: Backend show e bridge legacy proiezioni)

### Backend — DTO show
- `backend/FilmAPI/DTO/ShowDTO.cs`: nuovi DTO per gestione show:
  - `ShowDTO`: show con campi derivati FilmTitolo, CinemaNome, SalaNome, SalaTipo
  - `ShowPagedResultDTO`: risultato paginato con metadati
  - `ShowCreateDTO`: creazione show con DurataMinutiSnapshot e PrezzoBase opzionali
  - `ShowUpdateDTO`: aggiornamento parziale show

### Backend — Nuovo service Show
- `backend/FilmAPI/Services/IShowService.cs` + `Services/ShowService.cs`:
  - `GetAllAsync`: lista completa show ordinati per StartAtUtc
  - `GetPagedAsync`: paginazione con filtri cinemaId, filmId, date
  - `GetByIdAsync`: dettaglio show con join film/cinema/sala
  - `CreateAsync`: crea show con validazione completa (esistenza entita, coerenza sala-cinema, anti-overlap temporale, fallback durata/prezzo)
  - `UpdateAsync`: aggiorna show con validazione anti-overlap (exclude show corrente)
  - `DeleteAsync`: elimina show con blocco se esistono biglietti emessi
  - `GetByCinemaAsync`, `GetByFilmAsync`, `GetByDateAsync`: query specializzate

### Validazione anti-overlap
- Controlla che `[NuovoStart, NuovoEnd)` non intersechi nessuna finestra `[Start, Start+Durata)` esistente della stessa sala
- Permette show consecutivi senza overlap (boundary esatto consentito)
- Permette show contemporanei in sale diverse
- Applicata sia in create che in update

### Backend — Endpoint show
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`:
  - `GET /shows` [AllowAnonymous] — lista completa o paginata con filtri
  - `GET /shows/{id}` [AllowAnonymous] — dettaglio
  - `POST /shows` [PowerUserOrAdmin] — crea
  - `PUT /shows/{id}` [PowerUserOrAdmin] — aggiorna
  - `DELETE /shows/{id}` [PowerUserOrAdmin] — elimina

### Backend — Bridge legacy proiezioni
- `backend/FilmAPI/Services/ProiezioneService.cs`: riscritto per usare internamente `IShowService`:
  - read: projection da Shows verso ProiezioneDTO
  - write: bridge temporaneo verso ShowService con assegnazione sala default
  - update: gestisce cambio cinema con assegnazione nuova sala default
- `backend/FilmAPI/DTO/ProiezioneDTO.cs`: `ProiezioneUpdateDTO` reso nullable per partial updates

### Test — Integrazione show (28 nuovi test) + compat legacy (10 test)
- `tests/backend/Integration/ShowIntegrationTests.cs`: 28 test CRUD, overlap, RBAC, filtri
- `tests/backend/Integration/ProiezioneCompatIntegrationTests.cs`: 10 test compatibilita bridge
- Test esistenti adattati: `ProiezioneServiceTests.cs`, `ApiIntegrationTests.cs`

### Verifiche
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **181/181 PASS** (143 esistenti + 38 nuovi)

## Completato in sessione 2026-04-17 (Iterazione 4 — Fase 6: Backend seat map, hold posti e ordine pendente)

### Backend — DTO checkout e seat selection
- `backend/FilmAPI/DTO/CheckoutDTO.cs`: nuovi DTO per checkout:
  - `SeatStatus`: enum con `Available`, `HeldByOther`, `HeldByMe`, `Sold`
  - `SeatMapDTO`: piantina posti con summary show/sala, `ScadeAtUtc` hold corrente, lista `SeatInfoDTO`
  - `SeatInfoDTO`: singolo posto con `SalaPostoId`, `Settore`, `Fila`, `Numero`, `IsWheelchair`, `Stato`
  - `SeatHoldRequestDTO`: richiesta hold con `ShowId` e `SalaPostoIds`
  - `SeatHoldResponseDTO`: risposta hold con `HoldToken`, `ScadeAtUtc`, `SalaPostoIds`, `Conflitti`
  - `CreateOrdineRequestDTO`: richiesta ordine con `HoldToken` e `IdempotencyKey` opzionale
  - `OrdineSummaryDTO`: riepilogo ordine con film/cinema/sala, importi, stato

### Backend — Servizio hold posti
- `backend/FilmAPI/Services/ISeatHoldService.cs` + `Services/SeatHoldService.cs`:
  - `GetSeatMapAsync`: seat map con stati aggiornati + lazy cleanup hold scaduti
  - `CreateHoldAsync`: crea hold in transazione atomica con validazione completa:
    - cleanup hold scaduti per lo show
    - validazione appartenenza posti alla sala dello show
    - controllo conflitti (posti venduti o holdati da altri)
    - generazione `HoldToken` univoco
    - TTL configurabile via `HOLD_TTL_MINUTES` (default 10 min)
  - `RefreshHoldAsync`: estende TTL hold corrente (keep-alive)
  - `ReleaseHoldAsync`: rilascia esplicitamente hold
  - `CleanupExpiredHoldsAsync`: cleanup globale hold scaduti
  - validazione limite massimo 10 posti per ordine

### Backend — Servizio checkout
- `backend/FilmAPI/Services/ICheckoutService.cs` + `Services/CheckoutService.cs`:
  - `CreateOrdineAsync`: crea ordine `Pending` da hold valido con:
    - verifica ownership hold e validita temporale
    - idempotenza su stesso `HoldToken` (ritorna ordine esistente)
    - idempotenza su `IdempotencyKey` client-generated
    - calcolo totale lato backend (`PrezzoBase + SupplementoSala` × numero posti)
    - linking `OrdineId` su record `ShowPostoStato`
  - `GetOrdiniByUserAsync`: lista ordini utente con ownership check
  - `GetOrdineByIdAsync`: dettaglio ordine con ownership check

### Backend — Endpoint checkout
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: 7 endpoint (tutti `Authenticated`):
  - `GET /checkout/shows/{showId}/seat-map` — piantina posti con stati
  - `POST /checkout/holds` — crea hold posti (409 Conflict se posti non disponibili)
  - `POST /checkout/holds/{holdToken}/refresh` — estendi TTL hold
  - `DELETE /checkout/holds/{holdToken}` — rilascia hold
  - `POST /checkout/orders` — crea ordine pendente da hold valido
  - `GET /checkout/orders` — lista ordini utente
  - `GET /checkout/orders/{orderId}` — dettaglio ordine

### Backend — Background cleanup
- `backend/FilmAPI/Services/ExpiredHoldCleanupService.cs`: hosted service per cleanup periodico:
  - intervallo configurabile con `HOLD_CLEANUP_INTERVAL_MINUTES` (default 5 min)
  - rimozione record `ShowPostoStato` con `Stato=Hold` e `ScadeAtUtc` scaduto

### Backend — Program.cs aggiornato
- Registrati `ISeatHoldService`/`SeatHoldService`, `ICheckoutService`/`CheckoutService`
- Registrato hosted service `ExpiredHoldCleanupService`
- Mappati `CheckoutEndpoints`

### Test — Integrazione checkout (20 nuovi test)
- `tests/backend/Integration/CheckoutIntegrationTests.cs`:
  - `CH1`: seat map con posti disponibili
  - `CH2`: seat map show non trovato → NotFound
  - `CH3`: crea hold con successo
  - `CH4`: hold supera max 10 posti → BadRequest
  - `CH5`: hold stesso posto da altro utente → Conflict
  - `CH6`: stesso utente puo estendere hold esistente
  - `CH7`: refresh hold estende scadenza
  - `CH8`: release hold rende posti disponibili
  - `CH9`: crea ordine da hold valido → Pending
  - `CH10`: idempotenza su stesso holdToken
  - `CH11`: lista ordini utente
  - `CH12`: dettaglio ordine con ownership
  - `CH13`: dettaglio ordine altro utente → NotFound
  - `CH14`: seat map mostra HeldByMe dopo hold
  - `CH15`: seat map mostra HeldByOther dopo hold altrui
  - `CH16`: concorrenza hold stesso posto → solo 1 vince
  - `CH17`: concorrenza hold posti sovrapposti → gestione conflitto
  - `CH18`: idempotenza con IdempotencyKey
  - `CH19`: ordine con holdToken vuoto → BadRequest
  - `CH20`: ordine con holdToken inesistente → Conflict

### Verifiche
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **201/201 PASS** (181 esistenti + 20 nuovi)

## Completato in sessione 2026-04-16 (Iterazione 4 — Fase 3: Backend catalogo pubblico, scheda film e cinema preferito)

### Backend — DTO film estesi
- `DTO/FilmDTO.cs`: aggiunto `DescrizioneLunga`, `CastText`, `DataRilascio` a `FilmDTO`, `FilmCreateDTO`, `FilmUpdateDTO`
- `DTO/ProgrammazioneDTO.cs`: nuovi DTO per il catalogo pubblico:
  - `ProgrammazioneFilmDTO`: film con `InEvidenza`, `InUscita`, `ShowCountNext7Days`, `DisponibileNelCinemaSelezionato`
  - `FilmSchedaDTO`: scheda film completa con `CastList`, `ShowCalendar` raggruppato per `Data -> TipoSala -> shows`
  - `CinemaCardDTO`: card cinema con `TipologieSalePresenti`, `DistanzaKm`
  - `CinemaScheduleDayDTO`: programmazione giornaliera cinema con film raggruppati per tipologia sala
  - `CinemaSintesiDTO`, `CinemaPreferitoDTO`: DTO sintetici per cinema e cinema preferito

### Backend — Nuovo service Programmazione
- `Services/IProgrammazioneService.cs` + `Services/ProgrammazioneService.cs`:
  - `GetFilmsAsync`: listing film con tab (`evidenza`/`uscita`/`tutti`), search, filtro categoria, cinemaId
  - `GetCinemasAsync`: elenco cinema con ordinamento per distanza (Haversine) o fallback nome
  - `GetFilmSchedaAsync`: scheda film con show calendar raggruppato
  - `GetMyCinemasAsync`: elenco cinema per pagina cinema-centric
  - `GetCinemaScheduleAsync`: programmazione giornaliera di un cinema
  - `GetCinemaPreferitoAsync` / `SetCinemaPreferitoAsync`: gestione cinema preferito utente

### Backend — Endpoint pubblici nuovi
- `Endpoints/ProgrammazioneEndpoints.cs`:
  - `GET /programmazione/films?tab=&search=&categoriaId=&cinemaId=` [AllowAnonymous]
  - `GET /programmazione/cinemas?lat=&lng=` [AllowAnonymous]
  - `GET /films/{id}/scheda?cinemaId=` [AllowAnonymous]
  - `GET /my-cinemas` [AllowAnonymous]
  - `GET /my-cinemas/{cinemaId}/schedule?date=` [AllowAnonymous]

### Backend — Endpoint cinema preferito
- `Endpoints/ProfiloEndpoints.cs` esteso:
  - `GET /profilo/cinema-preferito` [RequireAuthorization("Authenticated")]
  - `PUT /profilo/cinema-preferito` (clear) [RequireAuthorization("Authenticated")]
  - `PUT /profilo/cinema-preferito/{cinemaId}` (set) [RequireAuthorization("Authenticated")]
- `Services/ProfiloService.cs` esteso con `GetCinemaPreferitoAsync` e `SetCinemaPreferitoAsync`

### Backend — FilmService aggiornato
- `Services/FilmService.cs`: tutti i metodi di proiezione ora includono `DescrizioneLunga`, `CastText`, `DataRilascio`

### Test — Integrazione catalogo pubblico (20 nuovi test)
- `Integration/ProgrammazioneIntegrationTests.cs`:
  - `PG1`: lista vuota
  - `PG2`: tab evidenza con film con show
  - `PG3`: tab uscita con film in arrivo
  - `PG4`: tab tutti i film rilevanti
  - `PG5`: search per titolo
  - `PG6`: filtro per categoria
  - `PG7`: cinema senza coordinate ordinati per nome
  - `PG8`: cinema con coordinate ordinati per distanza
  - `PG9`: scheda film con show calendar
  - `PG10`: scheda film filtrata per cinema
  - `PG11`: scheda film non trovato
  - `PG12`: my-cinemas con tipologie sale
  - `PG13`: cinema schedule per data
  - `PG14`: cinema schedule cinema non trovato
  - `PG15`: cinema preferito non impostato
  - `PG16`: imposta cinema preferito
  - `PG17`: cancella cinema preferito
  - `PG18`: cinema preferito cinema non trovato
  - `PG19`: disponibilità film nel cinema selezionato
  - `PG20`: ordinamento per numero show in evidenza

### Verifiche
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **123/123 PASS** (103 esistenti + 20 nuovi)

## Completato in sessione 2026-04-16 (Iterazione 4 — Fase 2: Migration, seed e data migration legacy)

### Backend — Migration schema + data migration legacy
- Creata migration `AddMultisalaTicketing`:
  - `Migrations/20260416171534_AddMultisalaTicketing.cs`
  - `Migrations/20260416171534_AddMultisalaTicketing.Designer.cs`
- Applicata migration su DB con creazione completa del nuovo schema multisala/ticketing
- Data migration legacy inclusa nella migration principale:
  - inizializzazione `CreditoResiduo = 0` quando `NULL`
  - creazione `Sala 1` default per cinema esistenti senza sale
  - migrazione `Proiezione -> Show` con composizione `StartAtUtc` da `Data + Ora`
  - gestione conflitti per sovrapposizione temporale con creazione automatica di `Sala auto-migrata N`
  - nessuna conversione automatica `Prenotazione -> Biglietto`
  - uso di `DEFAULT_TICKET_PRICE` (fallback a `8.50`) per `PrezzoBase`

### Backend — Seed dev aggiornato
- `Data/DataSeeder.cs` esteso con `SeedDevDataAsync()` attivo solo in ambiente Development
- Aggiunto seed demo coerente col nuovo dominio:
  - cinema (Roma/Milano/Napoli) con coordinate e codice locale
  - registi e film d'esempio (metadati estesi)
  - sale multi-tipologia (`2D`, `3D`, `ISENSE`, `XL`)
  - show distribuiti sui prossimi giorni
- Seed admin aggiornato con `CreditoResiduo = 0`

### Verifiche
- `dotnet ef database drop --project backend/FilmAPI/FilmAPI.csproj --force`: **OK**
- `dotnet ef database update --project backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet ef migrations list --project backend/FilmAPI/FilmAPI.csproj`: tutte applicate fino a `AddMultisalaTicketing`
- Build backend `FilmAPI`: **OK**
- Test backend: **103/103 PASS**

## Completato in sessione 2026-04-13 (Iterazione 4 — Hardening refresh token lifecycle)

### Backend — Refresh token device-aware + cleanup
- `RefreshTokens` estesa con colonna `DeviceId` (migration applicata: `20260413200358_AddRefreshTokenDeviceId`)
- Nuovi indici: `UserId` (mantenuto) + `(UserId, DeviceId)` per query/rotazione efficiente
- `AuthService` aggiornato:
  - login/register/refresh/logout ora lavorano con `deviceId`
  - validazione refresh token vincolata al device (`token.DeviceId == request.DeviceId`)
  - limite attivi per coppia `UserId+DeviceId`: revoca token attivi precedenti sullo stesso device
- Nuovo hosted service `RefreshTokenCleanupService`:
  - rimozione periodica token revocati o scaduti
  - intervallo configurabile con `REFRESH_TOKEN_CLEANUP_INTERVAL_MINUTES` (default 30)

### Frontend — Device identity + refresh proattivo
- `wwwroot/js/auth.js`:
  - introdotta chiave `cb_device_id` in localStorage
  - generazione `deviceId` con UUID e fallback legacy `web-default`
  - invio `deviceId` in `/auth/login`, `/auth/register`, `/auth/refresh`, `/auth/logout`
- `wwwroot/js/route-guard.js`:
  - refresh proattivo prima del redirect login quando l'access token e scaduto
  - mantenuto fallback sicuro a redirect se refresh non disponibile o non valido

### Documentazione aggiornata
- `docs/tutorials/FRONTEND_ARCHITECTURE.md`: aggiunta sezione dedicata all'aggiornamento auth lifecycle (deviceId, refresh reattivo/proattivo, impatti)
- `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`: aggiunta appendice implementativa Aprile 2026 con flussi aggiornati e diagrammi mermaid

### Verifiche
- Build backend `FilmAPI`: **OK**
- Migrazione DB `AddRefreshTokenDeviceId`: **OK** (corretta gestione indice FK MySQL)
- Test backend: **103/103 PASS**

## Completato in sessione 2026-04-13 (Iterazione 4 — Refactor navigazione admin + cleanup landing)

### Frontend — Shell admin unificata
- Introdotto layout admin condiviso con sidebar unica + topbar secondaria tramite `wwwroot/js/admin-shell.js`
- Shell applicata a tutte le pagine admin: `dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`, `categorie.html`
- Sidebar unificata con voci coerenti e sezione utility in basso (`Cambia tema`, `Settings`)
- Topbar admin razionalizzata: mantenuto menu profilo/logout, rimosso toggle tema duplicato
- Rimosso componente legacy `wwwroot/components/navbar-admin.html` (non piu usato)

### Frontend — Routing/layout support
- `wwwroot/js/template-loader.js`: escluso caricamento navbar/footer legacy sulle pagine che usano admin shell

### Frontend — Landing cleanup e coerenza menu
- `wwwroot/index.html`: rimossi CTA ridondanti in hero (Area Admin e Programmazione)
- `wwwroot/components/footer-landing.html`: rimosso riferimento `API Docs | Swagger`
- `wwwroot/components/navbar-landing.html`:
  - rimossi link ridondanti `Film` e `Sale` (desktop + mobile)
  - menu mobile riorganizzato in sezioni (`Navigazione`, `Account`, `Preferenze`)
  - CTA mobile allineate a desktop (`btn-outline-brand` / `btn-gold`) con proporzioni uniformi
  - colori mobile allineati al desktop/tablet (`glass-panel`, palette e gerarchie coerenti)

### Frontend — Hero visual tuning
- `wwwroot/css/styles.css` e `wwwroot/js/pages/home.js`: ridotto overlay hero e aumentata visibilita immagine di sfondo

### Verifiche
- Build frontend `CineBase.Web`: **OK**
- Verifica manuale UI: coerenza navigazione admin/landing desktop-mobile: **OK**

## Completato in sessione 2026-04-12 (Iterazione 3 — Fase 10 estesa: UX listing admin + paginazione backend)

### Frontend — Home/featured e responsive refinement
- `wwwroot/index.html`: hero landing resa piu robusta su mobile (spazio verticale e overflow), grid featured ottimizzata
- `wwwroot/js/pages/home.js`: sezione featured rifinita con rotazione hero automatica/manuale, fix proporzioni hero/compact card, fix leggibilita overlay su tema chiaro e tuning tipografico

### Frontend — Coerenza status e tabelle admin
- `wwwroot/dashboard.html`: stato proiezione aggiornato con `chip-status` (pill arrotondata coerente a disponibilita in proiezioni)
- `wwwroot/proiezioni.html` + `wwwroot/js/pages/proiezioni.js`:
  - stato proiezione calcolato correttamente (`Passata` vs `In programma`)
  - colonne film/cinema con nome/titolo + ID, con ID de-enfatizzato
  - aggiunta ricerca testuale e paginazione

### Frontend — Ricerca + paginazione sulle pagine admin
- `wwwroot/registi.html` + `wwwroot/js/pages/registi.js`: paginazione completa con controlli first/prev/next/last
- `wwwroot/cinemas.html` + `wwwroot/js/pages/cinemas.js`: aggiunte barra ricerca + paginazione
- `wwwroot/proiezioni.html` + `wwwroot/js/pages/proiezioni.js`: aggiunte barra ricerca + paginazione
- `wwwroot/js/api.js`: supporto query params `page/pageSize/search` per `getRegisti/getCinemas/getProiezioni`

### Backend — Paginazione server-side
- `Endpoints/RegistiEndpoints.cs`, `Endpoints/CinemasEndpoints.cs`, `Endpoints/ProiezioniEndpoints.cs`:
  - supporto query `page/pageSize/search`
  - fallback legacy preservato (senza query params risposta array)
- `Services/RegistaService.cs`, `Services/CinemaService.cs`, `Services/ProiezioneService.cs`:
  - nuovi metodi `GetPagedAsync(...)` con filtri search e metadati paginazione
- DTO paginati introdotti:
  - `RegistaPagedResultDTO`, `CinemaPagedResultDTO`, `ProiezionePagedResultDTO`

### Test backend — Copertura nuove funzionalita
- `tests/backend/Integration/ApiIntegrationTests.cs`: aggiunti test paginazione/search e compatibilita legacy
  - `R10-R11`, `C6-C7`, `P9-P10`
- Suite completa: **103/103 PASS** (`dotnet test tests/backend/FilmAPI.Tests.csproj`)

### Frontend — Accessibilita form
- `wwwroot/profilo.html`: fix label email (`for="profilo-email"`) per eliminare warning linter HTML su campo form senza label associata

## Completato in sessione 2026-04-12 (Iterazione 3 — Fase 10: Area Personale utente - profilo + prenotazioni)

### Frontend — Nuova pagina profilo
- `wwwroot/profilo.html`: pagina area personale con sezione dati personali (nome, cognome, telefono aggiornabili) e sezione prenotazioni (lista, cancellazione, creazione)
- `wwwroot/js/pages/profilo.js`: logica completa - update profilo via `PUT /profilo`, lista/cancellazione prenotazioni via API, creazione prenotazione da `?prenota=<proiezioneId>` e da form manuale con selettore proiezioni, feedback UI (toast, indicatore salvataggio)

### Frontend — Sezione prenotazione
- Sezione dedicata visibile quando l'utente proviene da `programmazione.html` con `?prenota=<id>` o cliccando "Nuova"
- Da `?prenota=`: carica automaticamente dettagli proiezione (film, cinema, data/ora) e mostra form con numero posti e note
- Da "Nuova": mostra dropdown proiezioni future con lazy loading, form posti/note
- Dopo creazione: refresh lista, toast successo, pulizia URL

### Frontend — Integrazioni
- `wwwroot/js/route-guard.js`: aggiunto `/profilo.html` con `authRequired: true`, ruoli `['user', 'poweruser', 'admin']`
- `wwwroot/js/template-loader.js`: aggiunto `/profilo.html` ai landing paths (usa navbar/footer landing)
- `wwwroot/components/navbar-landing.html`: link "Prenotazioni" ora punta a `/profilo.html#prenotazioni` (desktop + mobile)
- `wwwroot/js/pages/programmazione.js`: bottone "Accedi per prenotare" per anonimi ora redirecta a `/login.html?redirect=/profilo.html?prenota=<id>` per flusso diretto login->prenotazione

### Verifiche
- Test backend: **97/97 PASS** (nessuna modifica backend)
- API e2e: register->login->profilo->update->crea prenotazione->lista->cancella prenotazione **tutto OK**
- Route guard: `/profilo.html` blocca accesso anonimo (redirect login con redirect URL)
- Accesso non autorizzato a `/profilo` senza token: **401 Unauthorized**

## Completato in sessione 2026-04-12 (Iterazione 3 — Fase 9: Programmazione pubblica + gestione categorie admin)

### Frontend — Nuova pagina programmazione
- `wwwroot/programmazione.html`: pagina pubblica accessibile ad anonimi con lista proiezioni
- `wwwroot/js/pages/programmazione.js`: filtri citta/data/categoria/orario, bottone prenota auth-aware
- Route guard: `/programmazione.html` accessibile a tutti (anonimo, user, poweruser, admin)

### Frontend — Nuova pagina categorie admin
- `wwwroot/categorie.html`: pagina CRUD categorie per poweruser/admin
- `wwwroot/js/pages/categorie.js`: create, update, delete categorie con validazione
- Route guard: `/categorie.html` accessibile solo a poweruser/admin

### Frontend — Aggiornamento films.html con categorie
- Tabella: aggiunta colonna "Categorie" con badge
- Form: aggiunto gruppo checkbox per selezione multipla categorie
- Filtro: sostituito filtro hardcoded "genere" con select dinamico categorie

### Frontend — Aggiornamento home.js con badge categorie
- Card film: badge categorie multipli invece di genere singolo
- Bottone "Prenota" auth-aware (redirect a login se anonimo)

### Frontend — Aggiornamenti minori
- `navbar-landing.html`: link "Programmazione" ora punta a `/programmazione.html`
- `index.html`: hero button "Programmazione" punta a `/programmazione.html`
- `api.js`: aggiunto `/categorie.html` ai path admin per enforcement accesso

### Verifiche
- Test backend: **97/97 PASS** (nessuna modifica backend)
- Route guard: permessi corretti per `/programmazione.html` (pubblico) e `/categorie.html` (power/admin)

### Frontend — Refinement landing/index
- `wwwroot/index.html`: sezione film riprogettata come "In Evidenza Questa Settimana" (no filtri operativi)
- `wwwroot/js/pages/home.js`: featured hero + mini-grid, selezione per rilevanza programmazione settimanale e fallback nuove uscite
- `wwwroot/index.html`: hero copy aggiornato per posizionare CineBase come piattaforma completa per la gestione delle sale cinematografiche
- `wwwroot/components/footer-landing.html`: sezione Navigazione resa role-aware come navbar (link dinamici per anonimo/user/admin)
- `wwwroot/js/template-loader.js`: `/programmazione.html` classificata come pagina landing per caricare navbar/footer corretti
- Separazione responsabilita UI confermata:
  - `index.html` = discovery/marketing
  - `programmazione.html` = ricerca/filtro operativo

## Completato in sessione 2026-04-07 (Iterazione 3 — Fase 8.2 Fix loop redirect login)

### Frontend — Route guard self-contained (no dipendenza da Auth nel head)
- `wwwroot/js/route-guard.js`: rimosso ogni riferimento a `window.Auth` (non ancora caricato quando lo script gira nell'`<head>`)
  - lettura token direttamente da `localStorage` (`cb_access_token`)
  - parsing JWT interno con `parseJwt()` invece di delegare ad `Auth.parseJwt()`
  - controllo validita token e ruolo completamente autonomo
- Risultato: nessun loop redirect quando utente con token valido accede direttamente a pagina admin

## Completato in sessione 2026-04-07 (Iterazione 3 — Fase 8.1 Fix Route Guard)

### Frontend — Route guard sincrono nell'head (no flash pagina non autorizzata)
- `wwwroot/js/route-guard.js`: riscritto come IIFE con esecuzione immediata (no `DOMContentLoaded`)
  - parsing JWT diretto da localStorage (senza dipendenza da `Auth` inizializzato) per controllo ruolo prima del render
  - uso di `window.location.replace()` invece di `window.location.href` per evitare che il browser torni alla pagina bloccata col pulsante "indietro"
  - script spostato nell'`<head>` di tutte le pagine, prima di qualsiasi contenuto HTML
- Risultato: se non hai permesso, il browser viene reindirizzato PRIMA che il corpo della pagina venga renderizzato

### Frontend — Navbar role-aware (Film/Sale nascosti a chi non ha permessi)
- `wwwroot/components/navbar-landing.html`: link "Film" e "Sale" nascosti di default (`class="hidden"`), mostrati solo a `PowerUser`/`Admin`
  - desktop: `#nav-films-link`, `#nav-cinemas-link`
  - mobile: `#mobile-nav-films-link`, `#mobile-nav-cinemas-link`
- `updateAuthUI()` gestisce visibilita completa: anonimo vede solo Programmazione + Login/Registrati; User vede solo Programmazione + Profilo/Prenotazioni; PowerUser/Admin vedono anche Film, Sale, Area Admin

### Verifiche
- Nessun flash di pagina non autorizzata: redirect avviene nel `<head>` prima del body parsing
- Pulsante "indietro" del browser non torna alla pagina bloccata (`location.replace`)
- Navbar landing mostra solo voci permesse in base a stato auth e ruolo
- Test backend: **97/97 PASS** (nessuna modifica backend)

## Completato in sessione 2026-04-07 (Iterazione 3 — Fase 8)

### Frontend — Route Guard e navigazione per ruolo
- `wwwroot/js/route-guard.js`: creato con mappa pagina->ruoli ammessi (`PAGE_PERMISSIONS`)
  - redirect non autenticati su pagine admin -> `login.html?redirect=<pagina>`
  - redirect utenti loggati su `login.html`/`registrazione.html` -> `index.html` (o redirect originale)
  - redirect ruolo insufficiente (`User` su pagine admin) -> `index.html?forbidden=true`
- `wwwroot/components/navbar-landing.html`: aggiunto bottone "Area Admin" nascosto di default, visibile solo a `PowerUser`/`Admin` (desktop + mobile)
- `wwwroot/components/navbar-admin.html`: aggiunto link "Categorie" nella navbar, menu dropdown utente con profilo/logout reale (no mock), avatar con iniziali utente
- Tutte le pagine (`index.html`, `login.html`, `registrazione.html`, `dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`): incluso `route-guard.js`

### Verifiche
- URL diretto a pagina non consentita -> redirect corretto (verifica logica route-guard)
- utente `User` non vede bottone "Area Admin" nella navbar (classe `hidden` gestita da `updateAuthUI`)
- Test backend: **97/97 PASS** (nessuna modifica backend)

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 7.1 Manutenzione Frontend)

### Frontend — Qualita HTML e accessibilita
- Risolti warning linter su pagine admin e auth (`dashboard.html`, `films.html`, `index.html`, `login.html`, `registi.html`, `registrazione.html`, `cinemas.html`, `proiezioni.html`)
- Aggiunti attributi di accessibilita per controlli icon-only (`title`, `aria-label`) e nomi accessibili su `select`
- Collegati `label`/campi con `for` + `id` dove mancanti
- Rimossi inline style segnalati dal linter (sostituiti con classi utility)

### Frontend — Riduzione duplicazione configurazione Tailwind
- Creata configurazione condivisa `wwwroot/js/tailwind-config.js`
- Sostituiti i blocchi inline `tailwind.config` nelle pagine HTML con include unico `<script src="/js/tailwind-config.js"></script>`

### Frontend — Home page fix dati regista
- `wwwroot/js/pages/home.js`: corretto rendering regista nelle card film usando i campi backend `registaNome`/`registaCognome`
- Aggiunto fallback compatibile anche con payload annidato (`film.regista.nome`/`film.regista.cognome`)
- Normalizzazione robusta risposta film (`array`, `items`, `$values`) in caricamento home

### Verifiche
- Linter frontend: nessun errore residuo sui file HTML coinvolti
- Fix home verificato a livello codice con allineamento al DTO backend (`FilmDTO.RegistaNome`, `FilmDTO.RegistaCognome`)

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 7)

### Frontend — Auth reale e lifecycle token
- `wwwroot/js/auth.js`: gestione token in localStorage (`cb_access_token`, `cb_refresh_token`, `cb_user`), login/register/logout/refresh, parsing JWT e ruolo
- `wwwroot/js/api.js`: Bearer automatico, retry su 401 con refresh token, fallback sessione scaduta con clear auth + redirect login
- `wwwroot/login.html` + `wwwroot/js/pages/login.js`: pagina login con `?redirect=` e `?expired=true`, validazioni e messaggi utente non tecnici
- `wwwroot/registrazione.html` + `wwwroot/js/pages/registrazione.js`: registrazione con validazioni client-side e password strength

### Frontend — Navbar/layout e UX
- `wwwroot/components/navbar-landing.html`: navbar auth-aware (login/registrati vs dropdown utente con profilo/prenotazioni/logout)
- Link `Programmazione` aggiornato a `/index.html#programmazione` (desktop + mobile)
- `wwwroot/js/template-loader.js`: scelta automatica layout landing/admin in base alla pagina (inclusi login/registrazione)
- `wwwroot/js/navbar.js`: rimossa logica mock auth (`sessionStorage`), inizializzazione pulita e compatibile con `updateAuthUI`

### Frontend — Coerenza accesso pagine admin (hardening)
- In `wwwroot/js/api.js` introdotto controllo accesso area admin lato frontend:
  - non autenticato -> redirect `login.html?redirect=<pagina>`
  - ruolo insufficiente (`User`) -> redirect `index.html?forbidden=true`
- `wwwroot/js/pages/home.js`: toast su redirect `forbidden` con cleanup querystring

### Frontend — Fix grafici auth/navbar
- `wwwroot/css/styles.css`: rimosse icone native browser duplicate sui campi password
- `wwwroot/login.html`: placeholder password reso esplicito (`Inserisci la password`)
- `wwwroot/components/navbar-landing.html` + `wwwroot/css/styles.css`: stile logout uniforme con voci menu (base rossa, hover coerente light/dark)

### Verifiche
- Test backend: **97/97 PASS**
- Smoke test frontend: `index.html`, `login.html`, `registrazione.html` -> **200 OK**
- Flussi manuali confermati: login, registrazione, logout; gestione token; redirect accesso non autorizzato con feedback utente

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 6)

### Test — Auth (A1-A8)
- `A1_Register_ReturnsAuthResponse_WithValidData`: register crea utente con token
- `A2_Register_ReturnsConflict_WhenEmailAlreadyExists`: email duplicata -> 409
- `A3_Login_ReturnsAuthResponse_WithValidCredentials`: login con credenziali valide
- `A4_Login_ReturnsUnauthorized_WithInvalidCredentials`: password errata -> 401
- `A5_Refresh_ReturnsNewTokens_AndRevokesOldRefreshToken`: refresh con rotazione
- `A6_Refresh_ReturnsUnauthorized_WithInvalidToken`: token invalido -> 401
- `A7_Logout_RevokesRefreshToken`: logout revoca token
- `A8_Me_ReturnsUserInfo_WhenAuthenticated`: /me ritorna dati utente

### Test — RBAC (RB1-RB8)
- `RB1_Anonymous_OnProtectedEndpoint_ReturnsUnauthorized`: anonimo -> 401
- `RB2_User_OnAdminOnlyEndpoint_ReturnsForbidden`: User su admin -> 403
- `RB3_User_OnPowerUserOrAdminEndpoint_ReturnsForbidden`: User su power/admin -> 403
- `RB4_PowerUser_OnAdminOnlyEndpoint_ReturnsForbidden`: PowerUser su admin -> 403
- `RB5_PowerUser_OnPowerUserOrAdminEndpoint_ReturnsSuccess`: PowerUser CRUD -> OK
- `RB6_Admin_OnAdminOnlyEndpoint_ReturnsSuccess`: Admin su admin -> OK
- `RB7_Admin_OnPowerUserOrAdminEndpoint_ReturnsSuccess`: Admin su power/admin -> OK
- `RB8_Anonymous_OnPublicGetEndpoint_ReturnsSuccess`: GET pubblici -> OK

### Test — Categorie (CAT1-CAT5)
- `CAT1_GetCategorie_ReturnsAllCategories`: lista categorie
- `CAT2_CreateCategoria_ReturnsCreated_WithValidData`: crea -> 201
- `CAT3_CreateCategoria_ReturnsConflict_WhenDuplicateName`: duplicato -> 409
- `CAT4_UpdateCategoria_UpdatesName_WhenExists`: update nome
- `CAT5_DeleteCategoria_DeletesEntity_WhenExists`: delete -> 204

### Test — Prenotazioni (PR1-PR5)
- `PR1_CreatePrenotazione_ReturnsCreated_WithValidData`: crea prenotazione
- `PR2_User_SeesOnlyOwnPrenotazioni`: isolamento prenotazioni per utente
- `PR3_User_CannotDeleteAnotherUsersPrenotazione`: ownership delete
- `PR4_Admin_SeesAllPrenotazioni`: admin vede tutte
- `PR5_DeletePrenotazione_ReturnsNotFound_WhenNonExistent`: delete inesistente -> 404

### CustomWebApplicationFactory
- Aggiunto supporto user ID configurabile via header `X-Test-UserId`
- Aggiunti header `X-Test-Email` e `X-Test-Nome` per identita multiple
- Nuovo metodo `CreateAuthenticatedClient(role, userId, email, nome)`
- `TestAuthHandler` legge userId/email/nome dagli header invece di hardcoded

### Verifiche
- Test totali: **97/97 PASS** (da 71 a 97, +26 nuovi)
- Copertura minima raggiunta: auth, RBAC, categorie, prenotazioni
- Nessun test esistente rotto

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 5)

### Backend — DTO Profilo/Prenotazioni/Admin
- `DTO/ProfiloPrenotazioniAdminDTO.cs`: ProfiloUpdateDTO, PrenotazioneCreateDTO, PrenotazioneDTO, UserAdminDTO, UpdateRuoloDTO

### Backend — Servizi Profilo
- `Services/IProfiloService.cs` + `Services/ProfiloService.cs`:
  - `GetProfiloAsync`: recupera profilo utente per ID
  - `UpdateProfiloAsync`: aggiorna Nome, Cognome, Telefono

### Backend — Servizi Prenotazioni
- `Services/IPrenotazioneService.cs` + `Services/PrenotazioneService.cs`:
  - `GetPrenotazioniAsync`: recupera prenotazioni proprie dell'utente (filter by userId)
  - `GetAllPrenotazioniAsync`: recupera tutte le prenotazioni (per admin)
  - `CreatePrenotazioneAsync`: crea prenotazione con validazione proiezione esistente
  - `DeletePrenotazioneAsync`: elimina prenotazione con ownership check
  - `PrenotazioneDTO` include campi derivati: TitoloFilm, NomeCinema, DataProiezione, OraProiezione

### Backend — Servizi Admin Utenti
- `Services/IUserAdminService.cs` + `Services/UserAdminService.cs`:
  - `GetAllUsersAsync`: recupera tutti gli utenti
  - `UpdateUserRoleAsync`: aggiorna ruolo con vincolo "ultimo admin"
  - Vincolo sicurezza: se l'utente e admin e si tenta di degradarlo a non-admin, verifica che ci sia almeno un altro admin

### Backend — Endpoint Profilo
- `Endpoints/ProfiloEndpoints.cs`:
  - `GET /profilo` -> 200 OK / 401
  - `PUT /profilo` -> 200 OK / 401
  - Policy: Authenticated

### Backend — Endpoint Prenotazioni
- `Endpoints/PrenotazioniEndpoints.cs`:
  - `GET /prenotazioni` -> 200 OK (User: proprie, Admin: tutte)
  - `POST /prenotazioni` -> 201 Created / 400 / 401
  - `DELETE /prenotazioni/{id}` -> 204 / 404 (solo proprie per User, tutte per Admin)
  - Policy: Authenticated

### Backend — Endpoint Admin Utenti
- `Endpoints/AdminUtentiEndpoints.cs`:
  - `GET /admin/utenti` -> 200 OK (lista tutti gli utenti)
  - `PUT /admin/utenti/{id}/ruolo` -> 200 OK / 400 (vincolo ultimo admin) / 404
  - Policy: AdminOnly

### Verifiche
- User vede/modifica solo dati propri: **OK** (2 utenti distinti testati)
- User gestisce solo prenotazioni proprie: **OK** (`GET` isolato, `DELETE` altrui -> `404`)
- Admin vede tutte le prenotazioni e gestisce ruoli: **OK**
- Vincolo ultimo admin: **OK** (`PUT /admin/utenti/1/ruolo` -> `400`)
- Test backend: **71/71 PASS**

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 4)

### Backend — DTO Auth (5 file)
- `DTO/LoginRequestDTO.cs`: Email, Password (required)
- `DTO/RegisterRequestDTO.cs`: Email, Password, Nome, Cognome, Telefono (required)
- `DTO/AuthResponseDTO.cs`: AccessToken, RefreshToken, ExpiresAt, User (UserInfoDTO)
- `DTO/UserInfoDTO.cs`: Id, Email, Nome, Cognome, Telefono, Ruolo, DataRegistrazione
- `DTO/RefreshTokenRequestDTO.cs`: RefreshToken (required)

### Backend — Servizi Auth
- `Services/IAuthService.cs` + `Services/AuthService.cs`:
  - `RegisterAsync`: BCrypt hash, ruolo default User, genera coppia token
  - `LoginAsync`: verifica credenziali con BCrypt, genera coppia token
  - `RefreshAsync`: validazione refresh token, rotazione (revoca vecchio + nuovo)
  - `LogoutAsync`: revoca refresh token
  - `GetUserByIdAsync`: recupero info utente da ID
  - Helper `GenerateAccessToken` (JWT HS256, claims: sub/email/role/nome)
  - Helper `GenerateRefreshToken` (stringa opaca Base64, expiry 7 giorni)

### Backend — Endpoint Auth
- `Endpoints/AuthEndpoints.cs`: 5 endpoint
  - `POST /auth/register` -> 200 OK / 409 Conflict (email duplicata)
  - `POST /auth/login` -> 200 OK / 401 Unauthorized (credenziali errate)
  - `POST /auth/refresh` -> 200 OK / 401 Unauthorized (token invalido/scaduto)
  - `POST /auth/logout` -> 200 OK / 404 Not Found
  - `GET /auth/me` -> 200 OK / 401 Unauthorized (parsing JWT manuale)

### Verifiche manuali
- Register crea utente con ruolo User: **OK**
- Login ritorna coppia access + refresh token: **OK**
- Refresh rinnova token e revoca il precedente: **OK**
- Credenziali errate -> 401: **OK**
- Vecchio refresh token dopo refresh -> 401: **OK**

### Bug fix critico
- `AuthService.cs`: aggiunto `SaveChangesAsync()` mancante dopo `GenerateRefreshToken()` in `RegisterAsync` e `LoginAsync`. Senza questa chiamata il refresh token veniva restituito al client ma non persistito nel DB, rendendo impossibile il refresh.

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 2)

### Backend — DTO Categorie
- `DTO/CategoriaDTO.cs`: CategoriaDTO, CategoriaCreateDTO, CategoriaUpdateDTO

### Backend — Servizi Categorie
- `Services/ICategoriaService.cs` + `CategoriaService.cs`: CRUD completo
- Validazione duplicati su nome (solleva `InvalidOperationException` -> 409 Conflict)
- Normalizzazione nome con trim

### Backend — Aggiornamento FilmService
- `FilmDTO`: aggiunta `List<CategoriaDTO> Categorie`
- `FilmCreateDTO`/`FilmUpdateDTO`: aggiunta `List<int>? CategorieIds`
- GetAll/GetPaged/GetById: includono `FilmCategorie -> Categoria`
- Create/Update: sync record ponte `FilmCategoria` (aggiunta/rimozione selettiva)
- Refactoring con metodi helper `MapToDTO`, `MapToDTOAsync`, `SyncFilmCategorieAsync`

### Backend — Endpoint Categorie
- `Endpoints/CategorieEndpoints.cs`: 5 endpoint
  - `GET /categorie` -> 200 OK (lista)
  - `GET /categorie/{id}` -> 200 OK / 404
  - `POST /categorie` -> 201 Created / 400 / 409
  - `PUT /categorie/{id}` -> 200 OK / 400 / 404 / 409
  - `DELETE /categorie/{id}` -> 204 NoContent / 404

### Verifiche
- Test backend: **71/71 PASS** (nessuna regressione)
- CRUD categorie funzionante con validazione duplicati
- Film con categorie multiple in create/update

## Completato in sessione 2026-04-06 (Iterazione 3 — Fase 1)

### Backend — Nuovi modelli (6 file)
- `Model/UserRole.cs`: enum con User=0, PowerUser=1, Admin=2
- `Model/User.cs`: entita utente con Email (unique), PasswordHash, Nome, Cognome, Telefono, Ruolo, DataRegistrazione
- `Model/RefreshToken.cs`: token opaco con UserId, ExpiresAt, CreatedAt, RevokedAt, computed `IsActive`
- `Model/Prenotazione.cs`: prenotazione con UserId, ProiezioneId, NumeroPosti, Note, DataPrenotazione
- `Model/Categoria.cs`: categoria con Nome (unique, max 100)
- `Model/FilmCategoria.cs`: tabella ponte con PK composita (FilmId, CategoriaId)

### Backend — Data e Seed
- `Data/FilmDbContext.cs`: aggiunti DbSet Users, RefreshTokens, Prenotazioni, Categorie, FilmCategorie
- Relazioni configurate: User 1-N RefreshToken (Cascade), User 1-N Prenotazione (Cascade), Proiezione 1-N Prenotazione (Restrict), Film-Categoria many-to-many (Cascade)
- Indici unici: Categoria.Nome, User.Email, RefreshToken.Token
- `Data/DataSeeder.cs`: seed automatico admin da env + 12 categorie (Drammatico, Commedia, Avventura, Fantasy, Horror, Azione, Fantascienza, Thriller, Animazione, Documentario, Romantico, Storico)
- Migration `AddCategorieAndAuth` creata e applicata

### Backend — Configurazione
- `Program.cs`: aggiunta configurazione JWT (HS256) con `AddAuthentication().AddJwtBearer()` — middleware NON ancora attivi (preparazione per Fase 4)
- `.env` / `.env.example`: aggiunte variabili JWT_SECRET, JWT_ISSUER, JWT_AUDIENCE, JWT_ACCESS_TOKEN_EXPIRY_MINUTES, JWT_REFRESH_TOKEN_EXPIRY_DAYS, ADMIN_SEED_EMAIL, ADMIN_SEED_PASSWORD
- Package installati: `Microsoft.AspNetCore.Authentication.JwtBearer` 9.0.11, `BCrypt.Net-Next` 4.1.0

### Verifiche
- Test backend: **71/71 PASS** (nessuna regressione)
- Migration applicata correttamente
- Seed admin e 12 categorie verificato su DB

### Design System
- Estratti design tokens dal progetto Stitch "Modern CineBase Style" (ID: `3151130682396165519`)
- Creato `DesignSystem.md` con documentazione completa di Cinema Graphite
- Token: colori (gold/indigo/cyan), surface hierarchy, tipografia Inter, roundness, ombre

### Frontend — CSS (`styles.css`)
- Riscritto completamente con CSS custom properties per 30+ token brand
- Tema LIGHT in `:root`, tema DARK in `.dark`
- Classi create: `glass-panel`, `sidebar-glass`, `ambient-shadow`, `card-elevated`, `ghost-input` (con dark mode), `btn-gold`/`btn-gold-lg`/`btn-gold-sm`/`btn-outline-brand`/`btn-outline-brand-light`/`btn-ghost`, `chip-active`/`chip-past`, `row-hover`, `btn-page`, `label-caps`, `hero-overlay`, `modal-backdrop`, `theme-toggle-btn`, `sidebar-theme-toggle`
- Fix select dropdown: `appearance: none !important` per evitare frecce duplicate in dark mode
- Fix overlay hero: da near-white a dark per leggibilità testo in light mode

### Frontend — Nuovo file `theme.js`
- Gestione tema light/dark con localStorage + system preference (`prefers-color-scheme`)
- Default: system preference
- Espone `window.CineBaseTheme` con metodi `init()`, `toggle()`, `set()`, `get()`
- Toggle icon: luna/sole con transizione

### Frontend — Pagine HTML modificate (16 file)
- `index.html`: hero overlay dark, testo bianco, `btn-outline-brand-light` per Programmazione, `btn-gold-lg` per Area Admin
- `dashboard.html`: sidebar flottante mobile con hamburger, `overflow-x-auto` per tabelle, bottoni Salva fixati, toggle tema nella sidebar
- `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`: card-elevated, label-caps, ghost-input, btn-gold, row-hover, pagination btn-page, modali senza bg-white
- `navbar-landing.html`, `navbar-admin.html`: glass-panel, theme toggle, btn-gold-lg/sm
- `footer-landing.html`, `footer-admin.html`: brand surface colors
- `js/navbar.js`: active links con text-brand-gold
- `js/pages/home.js`, `films.js`, `registi.js`, `cinemas.js`, `proiezioni.js`: template classes con brand tokens

### Frontend — Fix mobile responsive
- Dashboard sidebar: `fixed` su mobile con backdrop, `translate-x` toggle, contenuto full-width
- Dashboard header: hamburger button, titolo responsive, bottone "+ Proiezione" con testo abbreviato su mobile
- Tutte le tabelle: `overflow-x-auto` per scroll orizzontale su mobile
- Dashboard proiezioni: tabella aggiornata con colonne ID, Film, Cinema, Data, Ora, Status (allineata a proiezioni.html)

### Verifiche
- Grep `bg-white` residui: **0 occorrenze** nei file frontend
- Grep `bg-brand-dark*`, `text-brand-orange` residui: **0 occorrenze**
- Test backend: **71/71 PASS** (invariato, nessuna modifica funzionale)
- File NON modificati: `api.js`, `template-loader.js`, `form-handlers.js`

## Completato in sessione 2026-03-29 (Iterazione 2.1)

### Backend (FilmAPI)
- Creato endpoint `POST /media/covers` per upload copertine (multipart/form-data)
- Implementato `MediaService` con validazioni:
  - MIME consentiti: `image/jpeg`, `image/png`, `image/webp`
  - Estensioni consentite: `.jpg`, `.jpeg`, `.png`, `.webp`
  - Dimensione massima: 5 MB
  - Nome file sicuro con GUID
- Salvataggio file in `wwwroot/media/covers/`
- Configurato static file serving (`app.UseStaticFiles()`)
- Aggiunta validazione `filmatoPath` come URL assoluto http/https in `FilmService`
- Creati DTO: `MediaUploadResultDTO`, `MediaDTO`
- Aggiornato `CustomWebApplicationFactory` per supportare WebRoot nei test

### Frontend (CineBase.Web)
- Aggiornato `films.html`: campo input file per copertina + campo Trailer URL
- Aggiornato `films.js`: gestione upload copertina prima del submit film, spinner durante upload
- Aggiunto metodo `uploadCover(file)` in `api.js` per multipart upload
- Corretto rendering immagini copertina: path `/media/*` risolti verso backend (`http://localhost:5000`)
- Aggiornato `home.js` per compatibilità con path copertine caricati

### Test
- 71 test passati (5 nuovi test integration):
  - `M1_UploadCover_ReturnsOk_WithValidImage`
  - `M2_UploadCover_ReturnsBadRequest_WhenNoFile`
  - `M3_UploadCover_ReturnsBadRequest_WhenUnsupportedMimeType`
  - `F9_PostFilms_ReturnsBadRequest_WhenFilmatoPathIsInvalidUrl`
  - `F10_PostFilms_AcceptsValidFilmatoUrl`
- Aggiornati test esistenti per rimuovere `filmatoPath` con URL non validi

## Completato in sessione 2026-03-18 (commit 2eb4fe4)
- Aggiunto modal proiezione alla dashboard
- Risolti errori CRUD nelle pagine admin

## Verifiche eseguite
- Test backend (`tests/backend/FilmAPI.Tests.csproj`): **71/71 PASS**
- Verifica manuale frontend:
  - Upload copertina film funzionante
  - Visualizzazione copertine su `films.html` e `index.html`
  - Validazione URL trailer
  - Edit film senza nuova copertina (preserva valore esistente)
  - Tema chiaro e scuro funzionanti su tutte le pagine
  - Responsive mobile su dashboard

## Completato in sessione 2026-04-12 (Iterazione 3 — Fase 11: Verifica finale, hardening e documentazione)

### Test backend
- Suite completa: **103/103 PASS** (`dotnet test tests/backend/FilmAPI.Tests.csproj`)
- Nessuna regressione rispetto a Fase 10

### Verifica RBAC backend
- Endpoint pubblici (GET films/cinemas/proiezioni/categorie): `AllowAnonymous` confermato
- Endpoint auth (register/login/refresh): `AllowAnonymous` confermato
- Endpoint auth (logout/me): `RequireAuthorization("Authenticated")` confermato
- Endpoint CRUD registi/films/proiezioni/categorie: `RequireAuthorization("PowerUserOrAdmin")` confermato
- Endpoint CRUD cinemas: GET pubblico, CUD `RequireAuthorization("AdminOnly")` confermato
- Endpoint media upload: `RequireAuthorization("PowerUserOrAdmin")` confermato
- Endpoint profilo/prenotazioni: `RequireAuthorization("Authenticated")` con ownership check confermato
- Endpoint admin utenti: `RequireAuthorization("AdminOnly")` confermato

### Verifica RBAC frontend (route-guard.js)
- `index.html`, `programmazione.html`: accessibili a tutti (anonimo/user/poweruser/admin)
- `login.html`, `registrazione.html`: solo anonimi, redirect a `index.html` se gia loggati
- `dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`, `categorie.html`: solo poweruser/admin
- `profilo.html`: user/poweruser/admin, redirect login se anonimi
- Redirect ruolo insufficiente: `index.html?forbidden=true`
- Redirect non autenticati: `login.html?redirect=<pagina_corrente>`

### Criteri di accettazione iterazione 3
1. Anonimo accede a index/programmazione ma non prenota: **OK**
2. Registrazione/login producono token JWT validi: **OK**
3. Refresh token rinnova access token senza nuovo login: **OK**
4. User gestisce profilo e prenotazioni proprie: **OK**
5. User non accede a pagine admin e non vede bottone area admin: **OK**
6. PowerUser fa CRUD su Film/Proiezioni/Registi/Categorie e solo Read su Cinema: **OK**
7. Admin fa tutto e gestisce ruoli utenti: **OK**
8. Categorie associate ai film, visualizzate e filtrabili: **OK**
9. API rispondono con 401/403 coerenti: **OK**
10. Redirect frontend coerenti per tutti i casi non autorizzati: **OK**
11. Suite backend totalmente verde (103/103): **OK**

## Prossimi passi suggeriti
- Implementare cancellazione file copertina orfani (opzionale)
- Aggiungere preview immagine prima dell'upload
- Valutare CDN per file media in produzione
- Verifica manuale completa di tutte le pagine in entrambi i temi
