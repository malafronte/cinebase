# Changelog Progetto

## 2026-06-03 — Riscrittura rate limiter autenticazione + test automatici

### Changed - Rate limiter: partition composita IP+email, SlidingWindow, IP reale, 429 custom

- **Rate limiter completamente riscritto** in `backend/FilmAPI/Program.cs`. Il nuovo sistema risolve due problemi critici del precedente:
  - **Problema proxy/NAT:** il vecchio `FixedWindowLimiter` partizionava solo per `RemoteIpAddress`. Più utenti dietro lo stesso IP (proxy aziendale, NAT, carrier-grade NAT) condividevano il contatore.
  - **Problema reverse proxy:** `RemoteIpAddress` vedeva solo l'IP del proxy, non del client reale.
- **Nuova architettura:**
  - **IP reale:** `X-Forwarded-For` (primo IP) con fallback `RemoteIpAddress`.
  - **Partition composita:** `{IP}|{SHA256(email)}` — email diverse = contatori indipendenti. Middleware asincrono prima di `UseRateLimiter()` estrae email dal body JSON e la salva in `HttpContext.Items`.
  - **Login:** `SlidingWindowLimiter` (10 tent/60s, 4 segmenti, rigenerazione graduale).
  - **Forgot-password:** `FixedWindowLimiter` (3 tent/300s), stessa partition composita.
  - **Fallback anonimo:** limite ridotto (5 login, 1 forgot) se email non presente.
  - **Risposta 429:** JSON + header `Retry-After` da `MetadataName.RetryAfter`.
  - **Configurazione:** variabili lette da `builder.Configuration` (non più `Environment.GetEnvironmentVariable` diretto) per permettere override per-test senza mutare stato globale.
- **File modificati:**
  - `backend/FilmAPI/Program.cs`: `builder.Configuration` per rate limit settings, middleware email extraction, policy `LoginRateLimit`/`ForgotPasswordRateLimit`, `RejectionStatusCode=429` + `OnRejected`.
  - `tests/backend/Integration/CustomWebApplicationFactory.cs`: rimosse env var globali rate limit, aggiunta `ConfigureAppConfiguration` con `AddInMemoryCollection` (10000/1), classe resa non-`sealed`.
  - `tests/backend/FilmAPI.Tests.csproj`: +`Microsoft.Extensions.Configuration`.
- **File creati:**
  - `tests/backend/Integration/RateLimiterIntegrationTests.cs`: `TightRateLimitWebApplicationFactory` (derivata, limiti 6/60 e 3/60) + 7 test (RL1-RL7).

### Added - 7 test automatici per il rate limiter

| # | Test |
|---|---|
| RL1 | Login rate limit scatta dopo N tentativi con stessa email |
| RL2 | Email diversa → contatore separato (partition composita) |
| RL3 | Risposta 429 ha body JSON e header `Retry-After` |
| RL4 | Forgot-password rate limit scatta dopo 3 tentativi |
| RL5 | Forgot-password: email diversa → contatore separato |
| RL6 | `X-Forwarded-For` diverso → contatore separato |
| RL7 | Body JSON senza campo `email` → fallback anonimo (limite ridotto) |

- **Suite completa: 639/639 PASS** (632 esistenti + 7 nuovi).
- **Isolamento test:** factory derivata con configurazione in-memory invece di `Environment.SetEnvironmentVariable` globale, eliminando interferenze con altri test in esecuzione parallela.

---

## 2026-06-03 — Chiusura Iterazione 6

### Completed - Iterazione 6 chiusa: containerizzazione, deploy ACA, lifecycle, verifica finale

- Tutte le 14 fasi completate: dalla containerizzazione locale (FASI 1-7.1) al deploy su Azure Container Apps (FASI 8-13), passando per hardening UTC (FASE 12.7), lifecycle film/show (FASI 12.8-12.9) e validazione finale su ACA (FASE 13).
- **Locale:** stack `docker compose` con MariaDB + backend + frontend + seeder + mailpit, devcontainer VS Code, smoke browser containerizzato, 632 test backend PASS.
- **Cloud:** resource group `rg-cinebase-aca` (italynorth), ACR `crcinebaseaca`, container app `mariadb` (interna), `filmapi` (pubblica), `cinebase-web` (pubblica), job `filmapi-seeder`, domini `www.cinebase.it` + `api.cinebase.it` con TLS, SMTP Aruba, Google/Microsoft OAuth, Stripe test mode.
- **Ultime verifiche ACA** (2026-06-03): test manuali su tutti i flussi (programmazione, login, checkout, OAuth, email, Stripe, disclaimer, lifecycle film/show, persistenza) — tutto funzionante.
- **Documenti aggiornati:** `PianoDiLavoro.md` (FASE 13 completata), `status.md`, `changelog.md`.

### Fixed - Ultimi bugfix pre-chiusura iterazione (commit recenti)

- **Commit `0b68740` — UX: poster desktop raddoppiati + Fix: warning geolocation.** Nella pagina `/cinema/:id`, poster film su desktop portati da `7rem x 10.5rem` a `14rem x 21rem`. Eliminato il warning Chrome `[Violation] Only request geolocation information in response to a user gesture` salvando l'ultima posizione nota in `localStorage` (`cb_geo_last_location`) e leggendola al load invece di chiamare `getCurrentPosition` automaticamente. Touch: `geolocation-preferences.js`, `programmazione.js`, `my-cinemas.js`, `scheda-film.js`, `styles.css`.
- **Commit `5efa46f` — Fix: timeout geolocation 10s→20s + UX: filtro ricerca cinema.** `getUserLocation()`: timeout portato da 10 a 20 secondi per risolvere il falso negativo su mobile con GPS freddo. Aggiunto campo `#cinema-search-input` in `/cinema` con filtro in tempo reale per nome/città/indirizzo (debounce 200ms, lato client) e feedback vuoto dedicato.
- **Commit `bb3c03b` — Fix: poster mobile card cinema.** Su mobile (`<640px`), le card diventano verticali e il poster wrapper ha dimensioni fisse con `aspect-ratio: 2/3`, evitando tagli innaturali con `object-fit: cover` e `height: auto` vs `height: 100%`.
- **Commit `0462235` — Fix: syntax error in my-cinemas.js.** Rimosso un `}` extra nella costruzione URL film che causava errore di sintassi nella funzione di rendering delle card. Causa root: merge/refactor non allineato.
- **Commit `6baabb9` — Fix: immagini tagliate e link a scheda film con ID undefined.** Corretto il selettore `film.filmId` (era `film.id`) in `my-cinemas.js` e la costruzione URL film; il poster usa `object-fit: cover` con proporzioni esplicite `aspect-ratio: 2/3`.
- **Commit `5febb37` — UX: card film con immagini grandi e link a scheda film.** Mobile: card verticali con poster centrato `width: min(16rem, 75vw)`. Desktop: layout orizzontale con immagine `7rem x 10.5rem`. Immagine e titolo ora sono `<a>` link verso `/film/:id-:slug?cinema=:cinemaId` con hover `scale(1.04)`.
- **Commit `5710411` — Fix: toggle "Continua a leggere..." duplicava primo paragrafo.** Conflitto CSS tra `.line-clamp-2` (`display: -webkit-box`) e `.hidden` (`display: none`). Risolto con regola `.line-clamp-2.hidden, .line-clamp-4.hidden { display: none !important; }` in `styles.css`.
- **Commit `f4e92ca` — Fix ACA: auto-genera tag timestamp univoco.** Quando `IMAGE_TAG=latest`, lo script `01-provision-infra.ps1` auto-genera un tag `YYYYMMDD-HHMMSS-UTC` per forzare ACA a fare re-pull dell'immagine, evitando che usi la cache e non veda le modifiche.
- **Commit `920f237` — Fix ACA: YAML senza BOM.** `40-deploy-frontend.ps1` ora usa `[System.IO.File]::WriteAllText($tempYaml, $yamlContent, [System.Text.UTF8Encoding]::new($false))` per scrivere YAML senza BOM, compatibile con PowerShell 5 (che non ha `-NoBOM`) e PowerShell 7.
- **Commit `461d954` — Fix ACA: env vars mancanti.** Aggiunte al deploy script le env var dello scheduling show (`SHOW_PRESHOW_MINUTES`, `SHOW_INTERVAL_MINUTES`, `SHOW_TURNAROUND_MINUTES`) e `PENDING_ORDER_MAX_AGE_MINUTES` che mancavano nel manifest YAML del backend e del seeder.
- **Commit `61e8aa7` — Show passati disabilitati + soglia acquisto configurabile.** `SeatHoldService.ValidateShowNotLockedAsync()` blocca acquisti se `nowUtc > startAtUtc + ShowPurchaseLockMinutes`. Frontend: bottoni passati disabilitati con stile grigio e `cursor: not-allowed`. Nuova colonna `PlatformSettings.ShowPurchaseLockMinutes` configurabile da admin settings.
- **Commit `4b68f03` — Stripe checkout con carrello itemizzato.** Ogni biglietto è un line item separato su Stripe: nome `{Film} - {Settore} F{Fila} P{Numero}`, descrizione `{Categoria} | {data}`. Pagamento misto carta/credito distribuito proporzionalmente.
- **Commit `ab2db2b` — Scheduling dinamico basato su durata film.** Rimosso `GetDailySlots` con slot fissi, sostituito con loop iterativo `durata_film + preshow + interval + turnaround`. Parametri configurabili via env var. Fix bug `TimeOnly` wrap-around a mezzanotte con `DateTime`. Planner: show non pubblici in viola.
- **Commit `366e817` — Docs: allineata documentazione seeder.** `README.md` seeder, tutorial deploy ACA senza CI/CD e tutorial debug containerizzato aggiornati con scheduling dinamico, env var show e comportamento `IsPublished`/`PublishAtUtc`.

---

## 2026-06-03

### Fixed - Toggle "Continua a leggere..." duplicava il primo paragrafo nelle card cinema

- **Problema:** nella pagina cinema (`/cinema/:id`), cliccando su "Continua a leggere..." nelle card film della programmazione, il primo paragrafo di descrizione rimaneva visibile anche dopo l'espansione, creando un'apparente duplicazione del testo.
- **Causa:** conflitto di specificità CSS. La classe `.line-clamp-2` (definita in `styles.css` con `display: -webkit-box`) sovrascriveva la classe `.hidden` di Tailwind (`display: none`) quando entrambe erano presenti sullo stesso elemento. Il JavaScript aggiungeva correttamente `hidden` al paragrafo collassato, ma il browser continuava a renderizzarlo con `-webkit-box`.
- **Soluzione:** aggiunta regola `.line-clamp-2.hidden, .line-clamp-4.hidden { display: none !important; }` in `styles.css` subito dopo `.line-clamp-2`, forzando `display: none` quando `hidden` è presente insieme a una classe line-clamp. Il fix copre anche `.line-clamp-4` per prevenire regressioni.
- **File modificato:** `frontend/CineBase.Web/wwwroot/css/styles.css`.

### Fixed - Ordinamento per distanza: timeout geolocation troppo breve su mobile

- **`getUserLocation()` timeout aumentato da 10 a 20 secondi** (`programmazione.js`, `my-cinemas.js`, `scheda-film.js`). Quando il permesso geolocation era già concesso, il timeout di 10 secondi era troppo breve su mobile (GPS freddo / rete lenta), causando il messaggio "Posizione non disponibile" anche se il dispositivo avrebbe restituito la posizione poco dopo. Al secondo click funzionava perché la posizione era ormai cached.
- Il timeout per stato `prompt` o `permissions` non supportato rimane 30 secondi.

### Added - Filtro di ricerca nella pagina lista cinema (`/cinema`)

- **Campo di ricerca:** aggiunto input `#cinema-search-input` con icona lente nella pagina `/cinema`, posizionato dopo il controllo ordinamento per distanza. Filtra l'elenco dei cinema per nome, città o indirizzo in tempo reale (debounce 200 ms, lato client).
- **Feedback vuoto:** quando il filtro non restituisce risultati, il messaggio mostrato è "Nessun cinema corrisponde alla ricerca" invece del generico "Al momento non ci sono cinema nella rete".
- **Responsive desktop:** su viewport desktop (`md:`) la barra è limitata a `max-w-md` e centrata, rimanendo piena larghezza solo su mobile.
- **File modificati:** `frontend/CineBase.Web/wwwroot/my-cinemas.html`, `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`.

### Changed - Card film nella pagina cinema: immagini più grandi e link verso scheda film

- **Layout responsive:**
  - Mobile (`<640px`): la card diventa verticale (`flex-direction: column`), l'immagine è un poster grande centrato (`width: min(16rem, 75vw)`, `aspect-ratio: 2/3`) che riempie il wrapper con `object-fit: cover` senza tagli strani, perché il wrapper ha esattamente le stesse proporzioni 2:3 del poster.
  - Desktop (`>=640px`): layout orizzontale mantenuto con immagine ingrandita a `7rem x 10.5rem` (da `4rem x 6rem`).
- **Link a scheda film:** immagine e titolo sono ora cliccabili con `<a>` che naviga verso la scheda film con il cinema pre-selezionato (`/film/:id-:slug?cinema=:cinemaId`). Riutilizza `window.Routes.getPath` e `appendQuery` come in `programmazione.js`; `scheda-film.js` legge già il parametro `cinema=` per pre-selezionare il cinema.
- **Hover:** `scale(1.04)` sull'immagine e colore oro sul titolo al passaggio del mouse.
- **File modificati:** `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`, `frontend/CineBase.Web/wwwroot/css/styles.css`.

### Changed - Poster film desktop nella pagina dettaglio cinema raddoppiati

- **Desktop (`>=640px`):** dimensioni del poster nella card programmazione portate da `7rem x 10.5rem` a `14rem x 21rem` (esattamente il doppio), mantenendo l'aspect ratio `2:3`. La visibilità e il riconoscimento dei dettagli del poster sono ora nettamente migliori su schermi grandi.
- **Mobile (`<640px`):** invariato — poster grande centrato con `width: min(16rem, 75vw)` e `aspect-ratio: 2/3`.
- **File modificato:** `frontend/CineBase.Web/wwwroot/css/styles.css`.

### Fixed - Warning geolocation "Only request geolocation information in response to a user gesture"

- **Problema:** nelle pagine `/programmazione`, `/cinema` e `/film`, Chrome/Edge mostravano in console il violation `[Violation] Only request geolocation information in response to a user gesture` perché `restoreUserLocationFromPreference` chiamava `navigator.geolocation.getCurrentPosition` automaticamente al caricamento della pagina.
- **Causa:** i browser moderni loggano questo warning quando `getCurrentPosition` viene invocato al di fuori di un handler di click/tap/touch. Anche con permesso `granted`, la chiamata al `DOMContentLoaded` genera il violation.
- **Soluzione:**
  - `geolocation-preferences.js`: aggiunti `getLastLocation()`, `setLastLocation(lat, lng)` e `clearLastLocation()` che salvano/leggono l'ultima posizione nota in `localStorage`.
  - `getUserLocation()` in `programmazione.js`, `my-cinemas.js`, `scheda-film.js`: salva la posizione ottenuta via `setLastLocation`.
  - `restoreUserLocationFromPreference()` nei 3 file: invece di chiamare `getUserLocation()` automaticamente al load, legge l'ultima posizione dal cache locale. `getCurrentPosition` viene chiamato solo in risposta al click esplicito dell'utente sul bottone "Usa la mia posizione", eliminando completamente il warning.
- **File modificati:** `frontend/CineBase.Web/wwwroot/js/geolocation-preferences.js`, `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`, `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`, `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`.
- **Nota:** il warning `[Intervention] Images loaded lazily and replaced with placeholders` è un'intervention informativa di Chrome/Edge relativa all'ottimizzazione `loading="lazy"` delle immagini, non un errore del nostro codice.

## 2026-06-02

### Changed - Blocco acquisto post orario spettacolo e visualizzazione show passati disabilitati

- **`PlatformSettings`**: nuova colonna `ShowPurchaseLockMinutes` (default 0, range 0-120) configurabile da `/admin/settings`. Determina per quanti minuti dopo l'inizio dello show l'acquisto è ancora consentito.
- **`SeatHoldService.ValidateShowNotLockedAsync()`**: rifiuta richieste di prenotazione (410 Gone) se `nowUtc > startAtUtc + ShowPurchaseLockMinutes`. Applicato in `GetSeatMapAsync` e `CreateHoldAsync`.
- **`CheckoutEndpoints`**: riconosce eccezione "non è più acquistabile" come 410 Gone.
- **`CinemaScheduleShowItemDTO`**: aggiunto `IsPast` calcolato da `GetCinemaScheduleAsync` senza filtrare gli show (restano visibili ma disabilitati).
- **Frontend `my-cinemas.js` e `scheda-film.js`**: `renderTimeButton()` disabilita i bottoni con classe `.show-time-btn--past` se `isPast === true`.
- **CSS `.show-time-btn--past`**: opacity 0.4, cursor not-allowed, nessun hover.
- **Admin settings**: nuovo input "Blocco acquisto post inizio show (minuti)" con validazione 0-120.
- **Migrazione EF**: `20260602185805_AddShowPurchaseLockMinutes`.
- **Test**: **632/632 PASS** — `TicketIntegrationTests` adattato con date future e asserzione dinamica.

### Changed - Stripe checkout: carrello itemizzato con dettaglio singoli biglietti

- **`StripeGateway.cs`**: nuova classe `StripeLineItemData` (`Name`, `Description`, `UnitAmount`, `Quantity`); `StripeCreateCheckoutSessionRequest` esteso con `List<StripeLineItemData>? LineItems` opzionale; metodo `BuildLineItems()` che invia line item multipli se la lista è popolata, altrimenti fallback al singolo aggregato.
- **`PagamentoService.cs`**: `CreateCheckoutSessionAsync` costruisce line item da `holdStates` via `BuildStripeLineItems()`, con nome `{Film} - {Settore} F{Fila} P{Numero}` e descrizione `{Categoria} | {dd/MM/yyyy HH:mm}`. In caso di pagamento misto carta/credito, l'importo carta viene distribuito proporzionalmente con correzione di arrotondamento sull'ultimo item.
- **Test:** suite backend completa **632/632 PASS** invariata (il fake gateway non dipende da `LineItems`).

### Changed - Seeder: scheduling dinamico basato sulla durata effettiva dei film

- Riscritto l'algoritmo di generazione show: rimosso `GetDailySlots` con slot hardcodati, sostituito con loop iterativo che calcola la sequenza usando `durata_film + SHOW_PRESHOW_MINUTES + SHOW_INTERVAL_MINUTES + SHOW_TURNAROUND_MINUTES`. Ogni show ha spaziatura proporzionale alla durata reale del film, non più slot fissi.
- Nuove env var configurabili: `SHOW_PRESHOW_MINUTES=15`, `SHOW_INTERVAL_MINUTES=15`, `SHOW_TURNAROUND_MINUTES=30`, propagate a `backend/.env.example`, `.env.docker.example`, `infra/azure/aca/00-variables.example.ps1` e `00-variables.ps1`.
- **Fixed:** bug `TimeOnly` wrap-around a mezzanotte causava show fantasma alle prime ore del mattino (es. 03:37, 05:25) sovrapposti agli show di fine giornata. Sostituito `TimeOnly` con `DateTime` nel loop di scheduling per confronti lineari che non wrappano.
- La durata lorda di pianificazione = `durata_film + 15min preshow + 15min interval + 30min turnaround`. La `DurataMinutiSnapshot` resta la durata TMDB reale.

### Changed - Planner: show non pubblici differenziati in viola

- `OccupiedSlotDTO` esteso con campo `IsPublished`; `GetOccupancyAsync` lo popola dal modello.
- Frontend `getExistingOccupant` espone `isPublished`; `renderPlanGrids` usa sfondo viola (`bg-violet-100 dark:bg-violet-950/50`) e icona `fa-eye-slash` per gli slot occupati da show non pubblici, distinguendoli nettamente dai pubblicati (rosso, `fa-xmark`) e dai pianificati (oro, `fa-film`).

### Fixed - Tabella admin shows: header disallineato

- Aggiunta intestazione `Pubblicazione` mancante nel `<thead>` di `shows.html` e corretto `colspan` da 8 a 9 colonne. Le 9 colonne sono ora: ID, Film, Cinema, Sala, Tipologia, Inizio, Pubblicazione, Prezzo, Azioni.

### Completed - FASI 12.7, 12.8 e 12.9 chiuse a livello codice/test

- **FASE 12.7 - UTC hardening:** introdotti `backend/FilmAPI/Services/UtcDateTime.cs` e `UtcDateTimeJsonConverter.cs`, registrata serializzazione JSON UTC esplicita in `backend/FilmAPI/Program.cs`, rimossi i `ToUniversalTime()` ambigui nei punti sensibili e riallineato il parsing frontend nei file già auditati (`settings.js`, `dashboard.js`).
- **FASE 12.8 - Hotfix lifecycle film Step A:** introdotti `ICatalogLifecycleService`, `CatalogLifecycleService` e `CatalogLifecycleHostedService`; i film `InArrivo` vengono promossi automaticamente a `InCartellone` alla `DataRilascio` senza alterare `DataRilascio`.
- **FASE 12.9 - Lifecycle completo film/show:** esteso il modello `Show` con `IsPublished` e `PublishAtUtc`, generata la migration `AddShowPublicationFields`, aggiunti `includeHidden`, `occupancy` autenticato, blocchi checkout su show non pubblici, auto-publish lifecycle e seeder Step B senza `DateOnly.MinValue`.
- **Frontend backoffice Step B:** aggiornati `frontend/CineBase.Web/wwwroot/js/api.js`, `shows.js`, `dashboard.js` e `shows.html` per `includeHidden`, badge publish e controlli publish nel modal show e nel planner batch.
- **Test e verifiche:** `dotnet build backend/FilmAPI/FilmAPI.csproj` -> `0 Warning(s), 0 Error(s)`; `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` -> `0 Warning(s), 0 Error(s)`; suite backend completa `dotnet test tests/backend/FilmAPI.Tests.csproj` -> **632/632 PASS**.

### Changed - Piano e documentazione riallineati allo stato reale

- Aggiornato `docs/project/dev_iteration/6/PianoDiLavoro.md`: `FASE 12.7`, `12.8` e `12.9` risultano ora **Completate** a livello implementativo, mentre `FASE 13` resta l'unica fase aperta per deploy e validazione su ACA.
- Aggiornato `docs/project/status.md` per distinguere esplicitamente tra chiusura locale delle tre fasi e rollout cloud ancora da eseguire.

### Added - Checklist operativa FASE 13 per ACA

- Creato `docs/project/dev_iteration/6/FASE13_ReportTestACA.md` come checklist/report operativo per il rollout di `12.7 + 12.8 + 12.9` su Azure Container Apps, con sezioni pre-deploy, deploy, smoke, validazione UTC/lifecycle, resilienza e osservabilità.
- Creato `infra/azure/aca/99-smoke.ps1` come smoke script PowerShell riutilizzabile per verifiche ACA di base post-deploy.

### Verified - Gate locale containerizzato sulle ultime modifiche

- Eseguito bootstrap pulito dello stack standard locale con:
  ```powershell
  docker compose --env-file ".env.docker.example" --env-file ".env.docker" down -v --remove-orphans
  docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
  ```
- Verificato stato servizi: `mariadb`, `mailpit`, `filmapi`, `cinebase-web` healthy e `seeder` in `Exited (0)`.
- Verificati endpoint minimi locali: backend readiness `200`, frontend health `200`, pagina `/programmazione` `200`.
- Eseguito smoke browser containerizzato con `docker-compose.e2e.yml` e runner Playwright; esito `docker-compose.smoke.spec.cjs` **1/1 PASS**.
- Al termine, lo stack locale è stato riportato alla topologia standard con `.env.docker.example` + `.env.docker`.

### Changed - Documentazione allineata a codice attuale (seeder dinamico + IsPublished)

- **`README.md` (seeder):** corretto meccanismo di esclusione graduation (`filmsWithActiveShows`, non `DateOnly.MinValue`); sostituita descrizione generazione show da slot fissi a scheduling dinamico; aggiunte env var `SHOW_PRESHOW_MINUTES`, `SHOW_INTERVAL_MINUTES`, `SHOW_TURNAROUND_MINUTES` nella tabella; aggiornata stima show `~6000+` → `~9000+`; documentato comportamento `IsPublished`/`PublishAtUtc` per film InArrivo.
- **`TutorialCicloSviluppoDeployACASenzaCICD.md` sezione 13.10:** aggiunta descrizione scheduling dinamico, env var show e comportamento `IsPublished` durante append.
- **`TutorialDebugESviluppoContainerizzatoConVSCode.md` sezione 11.9:** aggiunta tabella env var scheduling e descrizione `IsPublished`/`PublishAtUtc` in append mode.

### Verified - Append mode test locale multi-step

- Seed iniziale (28gg): 80 film (72 InCartellone + 8 InArrivo), 9 329 show.
- Simulato acquisto (ordine + biglietto).
- Append #1 (+2 settimane): 8 film graduati, 0 nuovi InArrivo (riserva offline esaurita), auto-detect 30/06 corretto, ordine/biglietto preservati.
- Append #2 (+1 settimana): 0 da graduare, warning riserva esaurita con invito TMDB, auto-detect 14/07 corretto.
- Verificata continuità show senza gap ai confini delle date; `IsPublished=0` sugli show ex-InArrivo con `PublishAtUtc` futuro corretti.

### Planned - Nuova roadmap post-FASE 12.6: hardening UTC e lifecycle film/show

- Aggiornato `docs/project/dev_iteration/6/PianoDiLavoro.md` introducendo tre nuove fasi prima della `FASE 13` finale:
  - **FASE 12.7 - Hardening contratto UTC date/time**
  - **FASE 12.8 - Hotfix lifecycle film Step A**
  - **FASE 12.9 - Lifecycle completo film/show e publish differito**
- Creato `docs/project/dev_iteration/6/HardeningContrattoUtcDateTime.md` come documento tecnico dedicato al contratto temporale server UTC / client local-display, con audit del codice reale, punti fragili, mini-patch raccomandata e valutazione esplicita sul rapporto con Step A e Step B.
- Creato `docs/project/dev_iteration/6/StudioFattibilitaLifecycleFilmInArrivoEShowPianificati.md` con verifica rigorosa del modello attuale `InArrivo` / `InCartellone` / `FuoriCartellone`, conferma del bug logico e impatti backend/admin/power user.
- Creato `docs/project/dev_iteration/6/PianoOperativoImplementazioneLifecycleFilmEShowPianificati.md` con piano implementativo dettagliato per:
  - mini-patch UTC trasversale;
  - **Step A**: promozione automatica `InArrivo -> InCartellone` alla `DataRilascio` preservando `DataRilascio`;
  - **Step B**: show nascosti, auto-publish/manual publish, visibilita' backoffice estesa, `/shows/occupancy` autenticato, rimozione dell'uso di `DateOnly.MinValue` nel seeder.
- Allineato anche `docs/project/status.md` per tracciare questa nuova pianificazione operativa.

### Fixed - Redirect apex `cinebase.it` completato con TLS valido su ACA

#### Root cause
- Il dominio apex `cinebase.it` non andava configurato con il flusso `TXT` tentato inizialmente. Su Azure Container Apps CLI, per un dominio apex il metodo corretto e' `HTTP`, mentre per i sottodomini (`www`, `api`) il metodo corretto resta `CNAME`.
- I tentativi precedenti con certificati managed in validazione `TXT` lasciavano la risorsa `managedCertificate` in stato `Pending` senza errore esplicito, causando debug lungo e fuorviante.

#### Fixed - Procedura corretta applicata in produzione
- Eliminato il certificato apex `Pending` generato dai tentativi precedenti.
- Eseguito:
  ```powershell
  az containerapp hostname bind `
    --name cinebase-redirect `
    --resource-group rg-cinebase-aca `
    --hostname cinebase.it `
    --environment cae-cinebase `
    --validation-method HTTP
  ```
- Atteso il completamento del certificato gestito fino a `Succeeded` (`mc-cae-cinebase-cinebase-it-3948`).
- Eseguito bind esplicito del certificato all'hostname:
  ```powershell
  az containerapp hostname bind `
    --name cinebase-redirect `
    --resource-group rg-cinebase-aca `
    --hostname cinebase.it `
    --environment cae-cinebase `
    --certificate mc-cae-cinebase-cinebase-it-3948
  ```
- Disabilitato `allowInsecure` su `cinebase-redirect`:
  ```powershell
  az containerapp ingress update `
    --name cinebase-redirect `
    --resource-group rg-cinebase-aca `
    --type external `
    --target-port 8080
  ```

#### Verified
- `http://cinebase.it` -> `301` verso `https://cinebase.it/`
- `https://cinebase.it` -> `301` verso `https://www.cinebase.it/`
- `https://www.cinebase.it/healthz` -> `200`
- `cinebase.it` su ACA: `bindingType = SniEnabled`, `allowInsecure = false`

#### Changed - Documentazione custom domain consolidata
- `docs/project/dev_iteration/6/TutorialCicloSviluppoDeployACASenzaCICD.md` aggiornato con:
  - distinzione netta tra dominio di secondo livello/apex e sottodomini di terzo livello;
  - comandi esatti reali per `cinebase.it`, `www.cinebase.it`, `api.cinebase.it`;
  - runbook rapidi "solo cinebase.it" e "solo www/api";
  - glossario minimo (`apex`, `SniEnabled`, `allowInsecure`, `asuid`, ecc.).
- `docs/project/dev_iteration/6/FixRedirectApexCinebaseIt.md` aggiornato con la procedura finale realmente funzionante (`HTTP` per apex) e con lo stato risolto.

### Miglioramento FilmApiSeeder: append non distruttivo e seed da data specifica

Aggiunte due nuove funzionalità al seeder:

- **`--append-schedule`**: modalità append non distruttiva per aggiungere programmazione senza cancellare dati esistenti (utenti, acquisti, film, cinema). Accetta `--start-date YYYY-MM-DD` opzionale (se non specificato, auto-detect dall'ultimo show presente + 1 giorno) e `--weeks N` (default 4) o `--days N` per la durata. In append mode `PrepareComingSoonFilmsAsync` viene saltato (nessun cambio stato film).
- **`--start-date YYYY-MM-DD`**: data di partenza personalizzata per la generazione show. Funziona con tutte le modalità (default, `--reset-shows`, `--reset-all`, `--append-schedule`). Default: data odierna.
- **`--days N` / `--weeks N`**: controllo granulare della durata della programmazione (default 28 giorni). Mutuamente esclusivi.
- **`ResolveStartDate()`**: auto-detect in append mode — `MAX(StartAtUtc)` convertito in fuso Roma + 1 giorno.
- **`ResolveSeedDays()`**: risolve `--days` (esplicito) vs `--weeks * 7` vs default `SeedDays`.
- 11 nuovi test in `FilmApiSeederIntegrationTests`: parsing flag, validazioni conflitti, resolve giorni/date, auto-detect FK-aware.

I nuovi flag sono passabili come args al job ACA senza redeploy:
```powershell
az containerapp job start --name filmapi-seeder --resource-group rg-cinebase-aca --args "--append-schedule --weeks 4"
az containerapp job start --name filmapi-seeder --resource-group rg-cinebase-aca --args "--reset-all --force --start-date 2026-07-01"
```

File modificati: `backend/scripts/FilmApiSeeder/Program.cs`, `backend/scripts/FilmApiSeeder/README.md` (riscritto integralmente: 7 modalità, tabella flag, pipeline 10 step, esempi ACA), `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`, tutorial `TutorialCicloSviluppoDeployACASenzaCICD.md` (nuove sezioni 13.9-13.11 e tabella operazioni rapide).

### Documentazione consolidata FASE 12.5 e nuovo tutorial ciclo sviluppo-deploy

#### Changed — PianoDiLavoro.md
- Aggiunta FASE 12.5 completa (Scopo, Attività, 22 file creati/modificati, Criteri accettazione, 8 test strutturati, Esito).
- Aggiornato diagramma dipendenze Mermaid con nodo FASE 12.5.
- Aggiornata tabella stato avanzamento.

#### Changed — TutorialDeploymentACAReale_PassoPasso.md
- Aggiunte sezioni 11 (FASE 12.4 PianoDiLavoro — fix regressioni e redeploy) e 12 (FASE 12.5 — fix script IaC, redeploy e verifica completa).
- Aggiornata data esecuzione a 2026-06-02, Indice, tabella stack ACA con colonna Revisione.
- Aggiunta tabella riepilogativa "Bug script IaC corretti" (4 bug con script, causa e fix).

#### Added — TutorialCicloSviluppoDeployACASenzaCICD.md
- Nuovo tutorial di 18 sezioni: ciclo completo locale → ACR → ACA senza CI/CD.
- Copre: build/test locale (con o senza Docker), build immagini Docker mirata, push ACR, deploy ACA (`update --image` vs script IaC), verifica post-deploy.
- 5 varianti per scenario: fix rapido frontend, fix rapido backend, feature full-stack, nuove env var, aggiornamento secret.
- Comandi rapidi copia-incolla, check-list pre-deploy, 8 troubleshooting, rollback rapido.

### Redeploy ACA post-refactor e fix critici agli script IaC

#### Changed — Redeploy Docker e ACA
- Immagini `filmapi:latest` e `cinebase-web:latest` ricostruite (refactor Program.cs) e pushate su `crcinebaseaca.azurecr.io`.
- ACA: `filmapi` → revision `--0000012`, `cinebase-web` → revision `--0000007`.
- Corretto manualmente CORS/URL su ACA dopo che lo script frontend li aveva sovrascritti con i FQDN anziché i domini custom.

#### Fixed — `40-deploy-frontend.ps1`: sovrascrittura domini custom e variabili
- `API_BASE_URL`/`MEDIA_BASE_URL`: ora `if (-not $VAR)` rispetta valori da `00-variables.ps1`.
- Backend CORS update: eseguito solo al primo deploy (no domini custom). Con domini già configurati, il backend non viene toccato.
- Salvataggio in `00-variables.ps1`: le 4 variabili URL salvate solo se auto-rilevate.
- **Regex save-to-variables**: corretto bug `\`\$varName` in doppio apice (produceva `\$VAR` invece del `\$VAR` regex). Sostituito con pattern costruito via concatenazione: `'(?m)^\$' + $varName + '\s*=.*$'`. Il bug causava duplicati di tutte le variabili in coda al file a ogni redeploy.

#### Fixed — `20-deploy-filmapi.ps1` + YAML: mismatch `STRIPE_SECRET` vs `STRIPE_SECRET_API_KEY`
- Script usava `$STRIPE_SECRET` ma `00-variables.ps1` definisce `$STRIPE_SECRET_API_KEY` → secret su ACA restava `placeholder`.
- Rinominato in script (`if (-not $STRIPE_SECRET_API_KEY)`) e YAML template (`${STRIPE_SECRET_API_KEY}`).
- Secret `stripe-secret` su ACA aggiornato a `sk_test_...`, filmapi riavviato. Stripe checkout ora funzionante.
- Stesso fix regex save-to-variables applicato anche qui.

#### Verified — Controllo completo configurazione ACA
- 9 secret ACA verificati contro `00-variables.ps1`: tutti matching.
- 56 env var backend + 6 frontend verificate: corrette.
- Stripe checkout, Google/MS OAuth login, invio email SMTP: tutti funzionanti.
- `00-variables.ps1`: rimossi 18 duplicati, aggiunto `JWT_SECRET`.

## 2026-06-01 (sessione serale)

### Refactor cosmetico `frontend/CineBase.Web/Program.cs`: classi e helper estratti in file separati

#### Changed — Nuovi file creati
- `frontend/CineBase.Web/Services/SecurityPolicyDefaults.cs`: `internal static class` con `EnforcedContentSecurityPolicy` (readonly, 15 direttive CSP), `PermissionsPolicy` (const) e `RemovedLegacyPagePaths` (HashSet readonly, 29 percorsi legacy).
- `frontend/CineBase.Web/Services/RuntimeConfigService.cs`: `internal static class` con `BuildRuntimeConfigScript(webRootPath, IConfiguration)` + 5 helper privati (`ReplaceOrThrow`, `NormalizeDeploymentMode`, `NormalizeBaseUrl`, `IsAbsoluteUrl`, `EscapeJsString`).
- `frontend/CineBase.Web/Services/PageMapper.cs`: `internal static class PageMapper` con extension `MapPages(this IEndpointRouteBuilder, string webRootPath, params PageRoute[])` + `readonly record struct PageRoute`.
- `frontend/CineBase.Web/Middleware/OpenGraphUrlResolverMiddleware.cs`: `internal sealed class` middleware Response-rewriting URL OG + extension `UseOpenGraphUrlResolver()` + helper privato `ResolveOpenGraphUrls`.
- `frontend/CineBase.Web/Middleware/SecurityHeadersMiddleware.cs`: `internal sealed class` middleware con 6 parametri nel costruttore (`enforcedCsp`, `permissionsPolicy`, `removedLegacyPaths`, `runtimeConfigPath`, `runtimeConfigCacheControl`, `runtimeConfigScript`) + extension `UseSecurityHeaders()` + metodi privati `ApplySecurityHeaders`, `WriteRuntimeConfigAsync`.
- `frontend/CineBase.Web/Endpoints/FilmDetailEndpoint.cs`: `internal static class` con `Map(IEndpointRouteBuilder, string webRootPath)` + `InjectFilmOpenGraphTags` + 4 helper privati (`BuildOpenGraphDescription`, `ReplaceMetaContent`, `EscapeHtmlAttribute`, `ResolveMediaUrl`).

#### Changed — `Program.cs` snellito
- `Program.cs` passato da 382 a 70 righe (solo wiring: variabili locali, `Use*` middleware, `UseStaticFiles`, `MapGet`, chiamata `FilmDetailEndpoint.Map` + `MapPages`, `app.Run()`).
- Nessun cambiamento funzionale: tutte le logiche di policy, middleware, endpoint e page mapping sono identiche.
- Le variabili `enforcedContentSecurityPolicy`, `permissionsPolicy`, `removedLegacyPagePaths` sono ora campi statici readonly di `SecurityPolicyDefaults`.
- Il metodo `BuildRuntimeConfigScript` è ora in `RuntimeConfigService` e accetta `webRootPath` + `IConfiguration` (legge internamente il template file).
- `MapPages` è ora un extension method su `IEndpointRouteBuilder`.
- I due middleware lambda sono convertiti in classi `internal sealed` con pattern `RequestDelegate _next`.
- L'endpoint `/film/{idSlug}` è un metodo statico in `FilmDetailEndpoint`.

#### Verified
- Build: **0 warning, 0 error**.
- Backend: **596/596 PASS**.
- Frontend browser-audit matrix: **30/30 routes, 100% coverage**.
- Frontend Playwright: **51/52 PASS** (51 browser-audit + 1 compose smoke fallito come atteso — richiede Docker).

## 2026-06-01 (sessione pomeridiana)

### Fix CSP Report-Only: rimosso header ridondante che causava warning in Firefox

#### Fixed - Firefox CSP warning
- **Problema:** Firefox mostrava "Content-Security-Policy: Questo sito ha un criterio Report-Only senza una direttiva report-uri né una direttiva report-to". Chrome/Edge non mostravano il warning.
- **Causa:** `Content-Security-Policy-Report-Only` impostato con la stessa identica policy di `Content-Security-Policy` ma senza `report-uri` o `report-to`: l'header era inutile (non blocca in quanto report-only, non segnala in quanto senza endpoint).
- **Fix:** Rimosso completamente `Content-Security-Policy-Report-Only` da tutti i punti di emissione:
  - `frontend/CineBase.Web/Program.cs`: rimossa variabile `reportOnlyContentSecurityPolicy` e la riga di assegnazione header
  - `frontend/CineBase.Web/edge/_headers`: rimossa direttiva `Content-Security-Policy-Report-Only`
  - `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: rimossa costante `REPORT_ONLY_CONTENT_SECURITY_POLICY` e blocco header per Cloudflare
  - `frontend/CineBase.Web/edge/vercel.json`: rimosso header report-only da configurazione Vercel

#### Changed - Test aggiornati
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: rimossa costante `ReportOnlyContentSecurityPolicy` e tutte le asserzioni che verificavano la presenza dell'header; `FE28_OgTags_FilmDetailHasDynamicTags` ora usa mock API con endpoint `/api/films/35/scheda`.

### Refactor `backend/FilmAPI/Program.cs`: classi e helper estratti in file separati

#### Changed - Nuovi file creati
- `backend/FilmAPI/Services/FrontendRuntimeConfig.cs`: `public sealed record FrontendRuntimeConfig`
- `backend/FilmAPI/Services/BackendBootstrapState.cs`: `internal sealed class BackendBootstrapState`
- `backend/FilmAPI/Services/BackendStartupOptions.cs`: `internal sealed record BackendStartupOptions` con metodo `Load(IConfiguration)`
- `backend/FilmAPI/Services/DefaultCoverSvgBuilder.cs`: `internal static class DefaultCoverSvgBuilder` con metodo `Build()`
- `backend/FilmAPI/Data/DatabaseBootstrap.cs`: `internal static class DatabaseBootstrap` con `BootstrapAsync()`, `HasConfiguredValue()`, `IsSqliteProvider()`

#### Changed - `Program.cs` snellito
- `Program.cs` passato da 516 a 336 righe (tutto il codice dopo `app.Run()` estratto nei file sopra).
- Rimosso `public partial class Program;` — non più necessario: in ASP.NET Core la classe `Program` generata dai top-level statements è pubblica di default (risolve warning ASP0027).
- Rimosso `using Microsoft.Extensions.Configuration;` non più necessario.
- Riferimenti aggiornati: `BuildDefaultCoverSvg()` → `DefaultCoverSvgBuilder.Build()`, `BootstrapDatabaseAsync()` → `DatabaseBootstrap.BootstrapAsync()`, `HasConfiguredValue()` → `DatabaseBootstrap.HasConfiguredValue()`.

#### Changed - Test
- `tests/backend/Integration/ContainerBootstrapIntegrationTests.cs`: aggiunto `using FilmAPI.Services;` per risolvere `BackendBootstrapState` dopo lo spostamento di namespace.

#### Verified
- Backend: **596/596 PASS**.
- Frontend: **52/52 PASS** (51 browser-audit + 1 compose smoke Docker).
- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --profile e2e up -d`: **OK**, smoke containerizzato passato.

## 2026-06-01

### Iterazione 6 - FASE 12.4 - Fix regressioni e deploy aggiornato su ACA

#### Fixed - `innerHTML` in `disclaimer-banner.js` (guardrail XSS FE17)
- `frontend/CineBase.Web/wwwroot/js/disclaimer-banner.js`: sostituito `icon.innerHTML = '<i class="..."></i>'` con `document.createElement('i')` + `iconEl.className`, ripristinando la guardrail anti-XSS `FE17_SourceGuards_BlockHtmlStringSinkRegression`.

#### Fixed - `landing-hero-frame` perso in `index.html` (regressione FASE 12.2)
- `frontend/CineBase.Web/wwwroot/index.html`: ripristinato il blocco `landing-hero-frame` con `#landing-hero-backdrop`, `#landing-hero-media` e `.landing-hero-vignette`, accidentalmente rimosso in FASE 12.2 (commit `1407413`) che aveva sovrascritto la versione hero-animata di `a6931f7` con quella pre-hero statica.

#### Changed - Immagini Docker ricostruite e pushate su ACR
- `crcinebaseaca.azurecr.io/filmapi:latest`: nuova immagine con fix backend (`44c7e5b`).
- `crcinebaseaca.azurecr.io/cinebase-web:latest`: nuova immagine con tutti i fix frontend cumulativi (FASE 12.1, 12.2, 12.3, 12.4).

#### Changed - ACA container apps aggiornate
- `filmapi`: revision `filmapi--0000009` attiva (`RunningAtMaxScale`).
- `cinebase-web`: revision `cinebase-web--0000003` attiva con `SHOW_DISCLAIMER=true`.

#### Changed - Infrastruttura come codice aggiornata
- `infra/azure/aca/40-cinebase-web.containerapp.yaml`: aggiunta env var `SHOW_DISCLAIMER` con placeholder `${SHOW_DISCLAIMER}`.
- `infra/azure/aca/40-deploy-frontend.ps1`: aggiunta sostituzione `${SHOW_DISCLAIMER}` nella generazione YAML.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **596/596 PASS**.
- `npm run test:browser --prefix frontend/CineBase.Web`: **52/52 PASS** (incluso docker-compose smoke).
- `https://www.cinebase.it/healthz`: **200 OK**.
- `https://www.cinebase.it/js/runtime-config.js`: `showDisclaimer: 'true'`.
- `https://api.cinebase.it/api/health/ready`: `{"status":"ok"}`.
- `http://cinebase.it/`: **301** → `https://www.cinebase.it/`.

### Iterazione 6 - FASE 12.3 - Disclaimer banner "app dimostrativa didattica"

#### Added - Disclaimer overlay modale al primo accesso
- `disclaimer-banner.js`: overlay centrato con sfondo blur, icona info, messaggio esplicito e pulsante "Ho capito". Salva in `localStorage` (`cb_disclaimer_accepted`) per non ripresentarsi.
- Caricato via `template-loader.js` su tutte le pagine landing e admin (stesso pattern del cookie banner).
- Stili CSS dedicati (`.disclaimer-backdrop`, `.disclaimer-dialog`, ecc.) con animazioni `fade-in`/`scale-in`, coerenti col tema CineBase.

#### Added - Env var `SHOW_DISCLAIMER`
- Controllata via `runtime-config.js` (`showDisclaimer: 'true'/'false'`).
- `true` su ACA, `false` in locale/dev. Rimovibile senza modifiche al codice.
- Aggiunta a `docker-compose.yml`, `.env.docker.example`, `frontend/.env`, `00-variables.example.ps1`, `00-variables.ps1`.
- ACA: `az containerapp update --set-env-vars SHOW_DISCLAIMER=true`.

#### Fixed - Regex runtime-config.js per `showDisclaimer`
- `showDisclaimer` spostato prima di `deploymentMode` nel template con trailing comma.
- Ripristinate righe `DEFAULT_DIRECT_API_BASE_URL`/`DEFAULT_DIRECT_MEDIA_BASE_URL` rimosse accidentalmente.

#### Changed - File modificati
- `frontend/CineBase.Web/wwwroot/js/disclaimer-banner.js` (**Nuovo**): script overlay modale
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: aggiunto `showDisclaimer`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunta `loadDisclaimerBanner()`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: stili disclaimer
- `frontend/CineBase.Web/Program.cs`: `BuildRuntimeConfigScript` accetta `SHOW_DISCLAIMER`
- `docker-compose.yml`, `.env.docker.example`, `frontend/.env`, `00-variables.*.ps1`: nuova env var

#### Fixed - Linter HTML
- `privacy.html`: 4 link esterni con `rel="noopener"` (Stripe, Google, Microsoft, Garante Privacy)
- `programmazione.html`: bottone `#cinema-modal-close` con `aria-label` e `title`

### Iterazione 6 - FASE 12.2 - Open Graph e Twitter Card per condivisione social

#### Added - OG image default (favicon PNG)
- Generato `wwwroot/img/og-default.png` (512×512) e `og-default-1200x630.png` dal favicon SVG via `sharp`.
- Aggiunti tag `<meta property="og:image">`, `og:image:width/height`, `<meta name="twitter:image">` con path relativo `/img/og-default.png` a tutte le 29 pagine HTML.

#### Added - Middleware response-rewriting URL OG
- `Program.cs`: middleware che bufferizza ogni risposta HTML e converte `og:image`, `og:url`, `twitter:image` da relativi ad assoluti a runtime, usando `X-Forwarded-Proto` per HTTPS su ACA.
- Dominio mai hardcodato nei file HTML: funziona sia in locale (`localhost:5001`) che in produzione (`www.cinebase.it`).

#### Added - Middleware scheda film con tag OG dinamici
- Handler `/film/{idSlug}` in `Program.cs`: estrae ID film, chiama `GET /api/films/{id}/scheda`, inietta `og:title` (titolo film), `og:description` (truncated 200 char), `og:image` (poster con `ResolveMediaUrl` per evitare doppio `/media/media/`), `og:type=video.movie`, `twitter:card=summary_large_image`.
- Fallback silenzioso a HTML statico se l'API backend non risponde.

#### Fixed - LA3: social login non auto-accetta versioni legali
- Test allineato al comportamento reale (modifica follow-up FASE 6): `Assert.Null(PrivacyPolicyVersion)` + `RequiresLegalAcceptance=true` dopo exchange.

#### Added - Test automatici
- FE25-FE29 in `FrontendHostedSmokeTests.cs` (17 test): URL OG assoluti, image tag presente, dimensioni 512×512, scheda film con tag dinamici, fallback statico.
- FE7 aggiornato per riflettere l'enrichment OG opzionale via middleware.
- Suite completa: **596/596 PASS**.

#### Verified
- Facebook Sharing Debugger "Scrape Again": anteprima con immagine OK.
- WhatsApp: immagine visibile per URL mai condivisi prima (cache indipendente).
- `og:image` su `programmazione`: `https://www.cinebase.it/img/og-default.png`.
- `og:image` su `film/35-lei`: `https://api.cinebase.it/media/posters/snapshot/152601-lei.jpg`.
- `og:type=video.movie`, `twitter:card=summary_large_image` su schede film.

### Iterazione 6 - FASE 12.1 - Fix post-deploy: mappa posti mobile, schermo centrato

#### Fixed - Mappa posti: layout multi-colonna senza wrap su mobile
- Rimossa regola CSS `@media (max-width: 900px)` che forzava i settori (Platea SX/Centro/DX, Galleria SX/Centro/DX) a colonna singola su mobile/tablet, causando la percezione errata che le parti della sala fossero a distanze diverse dallo schermo.
- Rimossa regola ridondante `seat-level-cols-2`/`seat-level-cols-3` dentro `@media (min-width: 640px)` (duplicato delle regole base).
- La mappa ora mantiene il layout multi-colonna a tutte le larghezze, con scroll orizzontale nativo (`overflow-x: auto` su `.seat-map-wrapper`).

#### Fixed - Schermo centrato rispetto alla mappa e proporzionale alla sala
- Spostata la generazione dello schermo da HTML statico a rendering JS dentro `.seat-map-layout`, così scrolla con la mappa e risulta centrato sulla larghezza totale della sala.
- Larghezza schermo portata da `min(58%, 22rem)` a `66.66%` con `min-width: 8rem`, senza tetto massimo — si adatta proporzionalmente a qualsiasi sala.
- Rimosso elemento `<div id="seat-map-screen">` statico da `acquista.html`, ora generato da `acquista.js`.

#### Changed - File modificati
- `frontend/CineBase.Web/wwwroot/css/styles.css`: rimosse regole responsive che collassavano i settori; aggiornata `.seat-map-screen` (66.66%, padding, no max-width).
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: `renderSeatMap()` ora genera lo schermo come primo figlio di `.seat-map-layout`.
- `frontend/CineBase.Web/wwwroot/acquista.html`: rimosso elemento schermo statico.

### Iterazione 6 - FASE 12 completata: Domini, email, OAuth e Stripe su ACA

#### Added - Domini personalizzati e certificati TLS
- `www.cinebase.it` → frontend `cinebase-web`, `api.cinebase.it` → backend `filmapi`.
- Certificati TLS gestiti Azure (`SniEnabled`) con validazione CNAME.
- DNS Aruba: CNAME `www`/`api`, TXT `asuid.www`/`asuid.api` per verifica dominio.
- Verificato: `GET /healthz` 200, `GET /programmazione` 200, `runtime-config.js` con `apiBaseUrl: https://api.cinebase.it/api`.

#### Added - Script configurazione FASE 12
- `infra/azure/aca/50-configure-custom-domains.ps1`: script idempotente per configurazione domini (add/bind certificati), SMTP, OAuth e Stripe. Salta prompt interattivi se i valori sono già presenti in `00-variables.ps1`.

#### Added - Integrazioni configurate
- **SMTP Aruba**: `smtps.aruba.it:465`, `noreply@cinebase.it`, `SslOnConnect`. Secret `smtp-password` su filmapi.
- **Google OAuth**: client ID/secret configurati, redirect URI `https://api.cinebase.it/auth/external/google/callback`.
- **Microsoft OAuth**: client ID/secret configurati, redirect URI `https://api.cinebase.it/auth/external/microsoft/callback`.
- **Stripe test mode**: secret key, publishable key, webhook secret (`whsec_gJgYV2...`) configurati. Webhook endpoint `https://api.cinebase.it/payments/stripe/webhook` con eventi `payment_intent.*` + `checkout.session.*`.

#### Changed - Documentazione aggiornata
- `00-variables.ps1`: popolato con tutte le credenziali reali (SMTP, OAuth, Stripe).
- `00-variables.example.ps1`: aggiornato con sezioni FASE 12 (redirect URI, SMTP Aruba, cleanup).
- `PianoDiLavoro.md`, `status.md`, `changelog.md`: FASE 12 completata.

### Iterazione 6 - Fix FASE 12: Microsoft OAuth, Stripe, cleanup ordini, redirect apex

#### Fixed - Microsoft OAuth authority duplicato
- `MICROSOFT_AUTHORITY` su ACA conteneva `https://login.microsoftonline.com/common` ma il codice in `MicrosoftExternalAuthProvider.cs` antepone già `https://login.microsoftonline.com/`, causando URL duplicato.
- Corretto env var ACA a `common`. Aggiunto `NormalizeAuthority()` per gestire entrambi i formati (URL completo o solo tenant).

#### Fixed - Stripe checkout "Invalid API Key: placeholder"
- Due secret Stripe: `stripe-secret` (placeholder dal YAML, referenziato dall'env var) e `stripe-secret-api-key` (valore reale, non referenziato). Aggiornato `stripe-secret` col valore reale + restart container.
- Aggiunto `catch (Exception)` in `CheckoutEndpoints.cs` per evitare risposte 500 senza header CORS.

#### Fixed - Cleanup ordini Pending orfani
- `ExpiredHoldCleanupService` puliva solo ordini `CheckoutInProgress`. Aggiunta pulizia ordini `Pending` senza sessione Stripe dopo `PENDING_ORDER_MAX_AGE_MINUTES` (configurabile, default 30 min).
- Nuova env var aggiunta a `docker-compose.yml`, `.env.docker.example`, `backend/.env*`, `00-variables*`, e ACA `filmapi`.

#### Added - Container redirect apex `cinebase.it`
- Container app `cinebase-redirect` (nginx:alpine) con 301 → `https://www.cinebase.it`.
- Script `51-deploy-redirect.ps1`, Dockerfile e nginx.conf in `infra/azure/aca/redirect/`.
- `allowInsecure` abilitato (TLS non provisionabile per record A Aruba bloccato).
- Documento: `FixRedirectApexCinebaseIt.md` con cronologia tentativi e procedura follow-up post-Aruba.

#### Added - Documentazione deployment
- `TutorialDeploymentACAReale_PassoPasso.md`: guida passo passo dell'intero deployment reale (FASE 8-12) con comandi esatti, tutti i problemi incontrati e le soluzioni applicate.

### Iterazione 6 - FASE 11 completata: Frontend su ACA

#### Added - Manifest e script deploy frontend
- `infra/azure/aca/40-cinebase-web.containerapp.yaml`: manifest YAML per container app `cinebase-web` con ingress esterno HTTPS, pull da ACR via admin credentials, env `API_BASE_URL`/`MEDIA_BASE_URL`/`DEPLOYMENT_MODE`, probe HTTP `/healthz`, single replica 0.5 CPU / 1.0 GiB RAM.
- `infra/azure/aca/40-deploy-frontend.ps1`: script PowerShell idempotente con `-DryRun`/`-SkipConfirmation`/`-SkipImageBuild`, rebuild/push Docker `cinebase-web`, generazione YAML, creazione/update container app, aggiornamento automatico CORS backend.

#### Added - Deploy e verifica
- **Container app `cinebase-web`** creata, provisioning `Succeeded`, stato `Running`. FQDN: `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io`.
- **Health:** `GET /healthz` -> `{"status":"ok"}` (200).
- **Pagine:** Home `/` 200, Programmazione `/programmazione` 200.
- **`runtime-config.js`:** `apiBaseUrl` e `mediaBaseUrl` puntano al backend ACA (`https://filmapi...`).
- **CORS:** `CORS_ALLOWED_ORIGINS` e `FRONTEND_PUBLIC_BASE_URL` aggiornati sul backend al FQDN del frontend, verificati con `az containerapp show`.

#### Changed - Documentazione aggiornata
- `00-variables.example.ps1`: aggiunta sezione Frontend (FASE 11) con `API_BASE_URL` e `MEDIA_BASE_URL`.
- `PianoDiLavoro.md`: FASE 11 marcata completata con esito dettagliato.
- `status.md` e `changelog.md`: questa voce.

### Iterazione 6 - FASE 10 completata: FilmAPI e seeder su ACA

#### Added - Manifest e script deploy backend e seeder
- `infra/azure/aca/20-filmapi.containerapp.yaml`: manifest YAML per container app `filmapi` con ingress esterno HTTPS, secrets (`jwt-secret` generato, `admin-seed-password` generata, `db-password` da FASE 9, placeholder per OAuth/Stripe/SMTP), env vars complete, probe HTTP, volume `media-uploads`, pull da ACR via admin credentials.
- `infra/azure/aca/30-filmapi-seeder.job.yaml`: manifest YAML per job ACA `filmapi-seeder` con trigger Manual, replica timeout 1800s, pull da ACR, env DB + seed snapshot.
- `infra/azure/aca/20-deploy-filmapi.ps1`: script PowerShell idempotente con `-DryRun`/`-SkipConfirmation`/`-SkipImageBuild`/`-SkipSeeder`, rebuild/push immagini Docker, generazione YAML, salvataggio variabili in `00-variables.ps1`, deploy container app + job.

#### Added - Deploy e verifica
- **Container app `filmapi`** creata, provisioning `Succeeded`, stato `Running`. FQDN: `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io`.
- **Health:** `GET /api/health/ready` -> `{"status":"ok"}`, `GET /api/health/live` -> 200.
- **Bootstrap auto-migrante** verificato (migrazioni EF + admin + platform settings applicati al primo avvio).
- **Seeder job `filmapi-seeder`** eseguito con `Succeeded`: 50 film, 20 cinema seedati.
- **OAuth:** provider list vuota `[]` con client ID vuoti (placeholder non esposti).
- **Storage:** volume `media-uploads` montato su `/app/wwwroot/media/covers`.

#### Changed - ACR pull via admin credentials (non Managed Identity)
- Il YAML-based deploy con user-assigned identity non è stato accettato da ACA. Utilizzate credenziali ACR admin come fallback documentato (previsto dal PianoDiLavoro). La Managed Identity `id-cinebase-aca` con ruolo `AcrPull` resta disponibile per switch futuro.

#### Changed - Creazione seeder job via CLI esplicita
- `az containerapp job create --yaml` falliva per mancanza di trigger configuration. Creato con parametri CLI espliciti (`--trigger-type Manual`, `--replica-timeout 1800`). Il file YAML `30-filmapi-seeder.job.yaml` resta come riferimento documentale.

#### Changed - Placeholder secrets per integrazioni opzionali
- Secret OAuth/Stripe/SMTP usano valore `placeholder` (richiesto da ACA, non accetta secret vuoti). Le env var pubbliche (es. `GOOGLE_OAUTH_CLIENT_ID`) sono vuote, così il backend nasconde correttamente i provider non configurati.
- `JWT_SECRET` (64 byte) e `ADMIN_SEED_PASSWORD` (20 byte) generati automaticamente e salvati in `00-variables.ps1`.

#### Changed - Documentazione aggiornata
- `GuidaDeploymentACA.md`: sezioni 4 e 5 espanse con dettagli reali (panoramica, tabella caratteristiche, comandi deploy/verify, opzioni snapshot/live, rimozione job).
- `PianoDiLavoro.md`: FASE 10 marcata completata con esito dettagliato.
- `status.md` e `changelog.md`: questa voce.
- `00-variables.example.ps1`: aggiunte sezioni FASE 10 (filmapi/seeder credentials, SMTP, seed mode).

#### Added - Manifest e script deploy MariaDB
- `infra/azure/aca/10-mariadb.containerapp.yaml`: manifest YAML per container app MariaDB con ingress TCP interno (`external: false`, porta 3306), singola replica, storage persistente Azure Files (`mariadb-data` -> `/var/lib/mysql`), env `MYSQL_DATABASE=film-api-db`/`MYSQL_USER=cinebase`, secret ACA per password, probe TCP startup/liveness/readiness, risorse 0.5 CPU / 1.0 GiB RAM, MariaDB 10.11.
- `infra/azure/aca/10-deploy-mariadb.ps1`: script PowerShell idempotente con `-DryRun`/`-SkipConfirmation`, check prerequisiti, generazione password sicure, sostituzione placeholder YAML, creazione o aggiornamento idempotente.

#### Added - Deploy e verifica
- Container app `mariadb` creata in `rg-cinebase-aca` (italynorth), stato `Running`.
- Ingress solo interno (TCP 3306), FQDN `mariadb.internal.proudbeach-dad26b48.italynorth.azurecontainerapps.io`.
- Storage Azure Files verificato: InnoDB buffer pool loaded da `/var/lib/mysql`.
- Persistenza confermata: restart revision (`mariadb--a3a43bm`) eseguito senza perdita dati.
- Log MariaDB: "mariadbd: ready for connections" su porta 3306, `MariaDB 10.11.18-MariaDB-ubu2204`.

#### Changed - Documentazione aggiornata
- `docs/project/dev_iteration/6/GuidaDeploymentACA.md`: sezione 3 espansa con panoramica, tabella caratteristiche, comandi deploy/verifica e configurazione connessione per backend/seeder.
- `docs/project/dev_iteration/6/PianoDiLavoro.md`: FASE 9 marcata completata, esito dettagliato.
- `docs/project/status.md` e `docs/project/changelog.md`: questa voce.

#### Fixed - Script deploy ora salva le password MariaDB in `00-variables.ps1`
- `infra/azure/aca/10-deploy-mariadb.ps1`: dopo il deploy, le password generate vengono salvate automaticamente nel file `00-variables.ps1` (lo crea se non esiste, aggiorna le variabili `MARIADB_ROOT_PASSWORD` e `MARIADB_USER_PASSWORD` se già presenti), così sono disponibili per FASE 10 (backend/seeder).
- `infra/azure/aca/00-variables.example.ps1`: aggiunta sezione `MARIADB CREDENZIALI (FASE 9)` con placeholder vuoti come template.
- `infra/azure/aca/00-variables.ps1`: popolato con le password reali recuperate dai secret ACA via `az containerapp secret show`.

### Iterazione 6 - FASE 8 completata: infrastruttura Azure di base

#### Added - Cartella IaC `infra/azure/aca/`
- `infra/azure/aca/README.md`: overview della struttura di deployment ACA, quickstart, architettura e risorse create.
- `infra/azure/aca/00-variables.example.ps1`: template variabili di provisioning con valori di default documentati per RG, ACR, Log Analytics, ACA Environment, Storage Account, Managed Identity e Image Tag.
- `infra/azure/aca/01-provision-infra.ps1`: script PowerShell idempotente con supporto `-DryRun`, `-SkipImageBuild`, `-SkipConfirmation`, check prerequisiti (Az CLI, Docker, login), name availability check per ACR e Storage Account, riepilogo finale.
- `docs/project/dev_iteration/6/GuidaDeploymentACA.md`: guida operativa completa FASE 8-13 con architettura, provisioning, deploy MariaDB/FilmAPI/seeder/frontend, dominio/email/OAuth/Stripe, troubleshooting e comandi rapidi.

#### Added - Provisioning Azure eseguito
- **Resource Group:** `rg-cinebase-aca` in `italynorth`.
- **ACR:** `crcinebaseaca.azurecr.io` (SKU Basic), con 3 immagini Docker pushate: `filmapi`, `cinebase-web`, `cinebase-seeder` (tag `latest`).
- **Log Analytics Workspace:** `log-cinebase-aca`.
- **ACA Environment:** `cae-cinebase`.
- **Storage Account:** `stcinebaseaca` (Standard_LRS) con file share `mariadb-data` (5 GB) e `media-uploads` (5 GB), entrambe associate all'ambiente ACA.
- **Managed Identity:** `id-cinebase-aca` (user-assigned, clientId `e1ab479c-3257-464d-92d0-7626ac19a84e`) con ruolo `AcrPull` su ACR.

#### Changed - Pulizia risorse esistenti e struttura cartelle
- Eliminato RG `DotnetDemos` (contenente ACA Environment `managedEnvironment-DotnetDemos-9da4`, container app `malafronte-api`, ACR `malafronte`, 2x Log Analytics workspace) per superare il limite di 1 ACA Environment per region nella sottoscrizione Azure per studenti.
- Cartella IaC spostata da `azure/aca/` a `infra/azure/aca/` per allinearsi alle best practice (18 path aggiornati in `PianoDiLavoro.md`).

#### Fixed - Bug script provisioning
- `01-provision-infra.ps1`: corretto bug che creava un secondo ACR con suffisso random anche quando l'ACR originale esisteva già nel RG. Il check di esistenza ora precede il name uniqueness check.

#### Changed - Documentazione aggiornata
- `docs/project/dev_iteration/6/PianoDiLavoro.md`: FASE 8 marcata completata, esito dettagliato con tutte le risorse e verifiche.
- `docs/project/status.md`: aggiunta sezione FASE 8, tabella aggiornata.
- `docs/project/changelog.md`: questa voce.

### Iterazione 6 - Follow-up serale: override locale, env completeness, fix social login e cinema preferito

#### Added - Override locale `.env.docker` con tutte le integrazioni reali
- `.env.docker`: configurato con SMTP Aruba (`noreply@cinebase.it`, `smtps.aruba.it:465`, `SslOnConnect`), Google OAuth, Microsoft OAuth, TMDB token e Stripe test keys. Gmail commentato come alternativa. Il file è pronto per `docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build`.
- `backend/.env` e `backend/.env.example`: aggiunto provider Aruba con `SMTP_SECURE_SOCKET_OPTIONS=SslOnConnect` su porta 465; in `.env` Gmail resta attivo con Aruba commentato, in `.env.example` documentati entrambi i provider reali (Gmail + Aruba) e SendGrid.
- Supporto multi-provider SMTP verificato senza modifiche al codice: `SmtpDeliverySettings.ParseSecureSocketOptions` già supportava `SslOnConnect` per Aruba, `StartTls` per Gmail e `None` per Mailpit.

#### Fixed - `docker-compose.yml`: 22 variabili d'ambiente mancanti propagate a `filmapi`
- Aggiunte a `docker-compose.yml` le variabili Stripe (`STRIPE_SECRET_API_KEY`, `STRIPE_PUBLISHABLE_API_KEY`, `STRIPE_WEBHOOK_SECRET`), Google OAuth (`GOOGLE_OAUTH_CLIENT_ID`, `GOOGLE_OAUTH_CLIENT_SECRET`, `GOOGLE_OAUTH_REDIRECT_URI`), Microsoft OAuth (`MICROSOFT_OAUTH_CLIENT_ID`, `MICROSOFT_OAUTH_CLIENT_SECRET`, `MICROSOFT_OAUTH_REDIRECT_URI`, `MICROSOFT_AUTHORITY`) e tutte le variabili applicative (`GOOGLE_REQUIRE_EMAIL_VERIFIED`, `MICROSOFT_REQUIRE_EMAIL_CLAIM`, rate limiting, TTL token, versioni legali, cleanup intervals, ecc.) che il backend leggeva ma non riceveva dal container.

#### Fixed - Social login: ripristinato obbligo accettazione privacy e termini
- `backend/FilmAPI/Services/ExternalAuthService.cs`: `FindOrCreateUserAsync` non auto-accetta più privacy e termini per i nuovi utenti creati via Google/Microsoft. `PrivacyPolicyVersion` e `TermsAcceptedVersion` restano `null`, così `ExchangeCodeAsync` restituisce `requiresLegalAcceptance = true` e il frontend mostra l'interstitial con le checkbox obbligatorie.

#### Fixed - Cinema preferito: eliminata pre-selezione fantasma da localStorage stantio
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` `loadPreferredCinema()`: quando il backend restituisce `cinemaId = null`, ora cancella `cb_selected_cinema` da localStorage invece di mantenerne il valore residuo da sessione guest.
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js` `loadCinemaPreferito()`: cancella localStorage quando l'utente non ha cinema preferito.
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js` e `scheda-film.js` `CinemaManager.syncCinemaPreferito()`: non sincronizza più automaticamente il valore guest verso il backend; invece lo cancella, evitando che un cinema selezionato da guest venga silenziosamente persistito sull'account appena registrato.

#### Verified
- `docker compose --env-file ".env.docker.example" --env-file ".env.docker" config`: **OK**, tutte le 70+ variabili propagate.
- `docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build`: **OK**, tutti i servizi healthy.
- Registrazione via Google: interstitial legale mostrato correttamente con checkbox obbligatorie.
- `/cinema` dopo nuova registrazione: nessuna pre-selezione fantasma; il pulsante "Imposta preferito" funziona al primo click su qualsiasi cinema.

### Iterazione 6 - Follow-up pomeridiano: snapshot italiano, pulizia script e sezione comandi Docker

#### Changed - Ripristino hero landing page senza effetto cinematografico
- `frontend/CineBase.Web/wwwroot/index.html`: hero section riportata allo sfondo statico Unsplash originale (commit `02cd0c8`), rimuovendo i layer `landing-hero-frame`/`backdrop`/`media`/`vignette` con blur e `animate-cinematic-pan` che rendevano l'immagine irriconoscibile.

#### Fixed - Seeder: titoli dei film ora in italiano
- `backend/scripts/FilmApiSeeder/Program.cs`: `BuildOfflineSnapshotMoviesAsync` ora usa `details.Title` (titolo italiano TMDB) invece di `target.Title` (inglese), così i titoli salvati nello snapshot corrispondono alla lingua delle trame e dei poster.
- `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`: snapshot rigenerato con `--refresh-snapshot`; tutti i 50 titoli sono ora in italiano.
- `backend/FilmAPI/wwwroot/media/posters/snapshot/`: poster rigenerati con slug derivati dai titoli italiani.

#### Changed - Catalogo seeder: 5 film sostituiti
- Rimossi: `Parasite`, `A Quiet Place`, `Poor Things`, `Knives Out`, `Coco`.
- Aggiunti: `Joker` (2019), `Forrest Gump` (1994), `Fight Club` (1999), `The Departed` (2006), `Up` (2009).

#### Changed - Pulizia duplicazione script Docker (solo Bash)
- Eliminato `scripts/docker/compose-smoke.ps1`: mantenuto solo `compose-smoke.sh` per evitare duplicazione di manutenzione.
- Aggiornati tutti i riferimenti in: `InventarioScriptTestEVerificheContainerizzate.md`, `TutorialDebugESviluppoContainerizzatoConVSCode.md`, `StudioDevContainerEWorkflowVSCode.md`, `PianoDiLavoro.md`, `status.md` e `changelog.md`.

#### Added - Nuova sezione Guida Rapida Comandi Docker e Seeder nel tutorial
- `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`:
  - **Sezione 19**: 17 sottosezioni con tutti i comandi `docker` e `docker compose` per il workflow CineBase (bootstrap, rebuild, stop, restart, ispezione container, log, health check, debug, snapshot).
  - **Sezione 19.14**: documentazione completa delle opzioni del seeder (`--reset-shows`, `--reset-all`, `--refresh-snapshot`, `--force`, `--help`) con regole di combinazione, variabili d'ambiente, esempi e descrizione di ciò che accade durante ogni operazione.

#### Verified
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot`: **OK**, 50 film con titoli italiani.
- `docker compose run --rm seeder --reset-all --force`: **OK**, 50 film, 20 cinema, 83 sale.
- `docker compose up -d --build`: **OK**, poster Joker e Forrest Gump **200 OK**.
- `curl http://localhost:5000/media/posters/snapshot/475557-joker.jpg`: **200 OK**.
- `curl http://localhost:5000/media/posters/snapshot/13-forrestgump.jpg`: **200 OK**.

### Iterazione 6 - Follow-up snapshot offline TMDB: poster locali, trailer reali e smoke baseline

#### Changed - Seeder, TMDB e fallback backend riallineati alla baseline clone-and-run
- `backend/scripts/FilmApiSeeder/Program.cs`: aggiunta l'opzione `--refresh-snapshot`, che richiede `TMDB_BEARER_TOKEN`, rigenera `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json` e riscarica i poster locali sotto `backend/FilmAPI/wwwroot/media/posters/snapshot/`, fallendo se un film target non ha poster scaricabile o trailer reale utilizzabile.
- `backend/FilmAPI/Services/TmdbClient.cs`: risoluzione trailer resa più robusta con fallback `it-IT` -> `en-US` -> neutro e selezione di video YouTube compatibili con la scheda film.
- `backend/FilmAPI/Program.cs`: il path `/media/defaults/cover-default.jpg` viene ora servito come safety net backend per record runtime senza copertina valida.

#### Changed - Snapshot committato e smoke automatici aggiornati
- `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`: snapshot offline rigenerato con 50 film, `posterFullUrl` locali sotto `/media/posters/snapshot/...` e `trailerUrl` TMDB reali.
- `backend/FilmAPI/wwwroot/media/posters/snapshot/`: aggiunti gli asset poster versionati usati dalla baseline standard.
- `tests/backend/Integration/ApiIntegrationTests.cs` e `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aspettative riallineate a fallback cover raggiungibile, poster snapshot locali e trailer `https://`.
- `tests/frontend/docker-compose.smoke.spec.cjs`: lo smoke compose verifica ora anche la scheda film reale, inclusi poster offline locali e apertura del trailer embeddabile; in piu riusa o crea un ordine pendente reale sullo stack Compose per controllare anche la home con hero animata, la pagina pagamento con Stripe disabilitato e `refund-review` consultabile senza stack trace raw.

#### Changed - Baseline locale Stripe resa rassicurante e coperta sullo stack reale
- `backend/FilmAPI/Services/StripeGateway.cs`: la risoluzione del gateway non fallisce piu al bootstrap quando le chiavi Stripe mancano; l'errore controllato viene alzato solo quando si tenta davvero un'azione Stripe.
- `backend/FilmAPI/Program.cs`: `/api/config/frontend` espone `stripeCheckoutEnabled`, derivato dalla presenza congiunta di chiave publishable e secret valide.
- `frontend/CineBase.Web/wwwroot/pagamento.html` e `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`: la baseline Compose mostra un avviso esplicito, disabilita carta/misto e usa un toast di warning al posto di una `System.InvalidOperationException` raw.
- `frontend/CineBase.Web/wwwroot/refund-review.html` e `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`: la pagina resta consultabile senza Stripe e mostra un avviso dedicato, limitando solo le decisioni che richiedono davvero il gateway.
- `frontend/CineBase.Web/wwwroot/js/pages/home.js` e `frontend/CineBase.Web/wwwroot/css/styles.css`: il movimento cinematografico della hero home nella sezione "In Evidenza" è stato ripristinato alla formulazione originale pre-containerizzazione (keyframe `scale(1.25)` costante, durata `12s`), con blur ridotto da `blur-2xl` (40px) a `blur-sm` (4px) perché l'immagine di sfondo restasse riconoscibile, opacità portata al 70% e `object-center` al posto di `object-top` per un crop visivamente bilanciato; le chip categorie sulla hero grande ora usano `bg-white/90 text-gray-900` invece di `bg-brand-surface/80 text-brand-on-surface` per garantire contrasto su sfondo scuro in tema chiaro.

#### Changed - Documentazione operativa allineata al comportamento verificato
- `backend/scripts/FilmApiSeeder/README.md`: documentati `--refresh-snapshot`, il ruolo separato di `TMDB_BEARER_TOKEN` e i percorsi generati per snapshot JSON e poster offline.
- `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`: chiarita la baseline snapshot con poster locali, trailer reali e manutenzione separata fuori da `docker compose up -d --build`.
- `docs/project/status.md`: stato iterazione 6 aggiornato con il follow-up snapshot offline e le verifiche reali rieseguite.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ApiIntegrationTests|FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **39/39 PASS**.
- `docker compose --env-file ".env.docker.example" up -d --build`: **OK**.
- `docker compose --env-file ".env.docker.example" ps --all`: `mariadb`, `mailpit`, `filmapi`, `cinebase-web` healthy; `seeder` `Exited (0)`.
- `curl.exe -I http://localhost:5000/media/posters/snapshot/157336-interstellar.jpg`: **200 OK**, `Content-Type: image/jpeg`.
- `npm --prefix frontend/CineBase.Web run test:browser -- --grep "compose smoke covers public pages, admin login and OAuth-hidden baseline"` con `CINEBASE_USE_EXTERNAL_SERVER=true` e `CINEBASE_PLAYWRIGHT_BASE_URL=http://localhost:5001`: **1/1 PASS**.
- `GET http://localhost:5000/api/config/frontend`: `stripeCheckoutEnabled=false` nella baseline standard con `STRIPE_*` vuote.
- Compose smoke reale su `http://localhost:5001/prenotazione/pagamento/{orderId}`: avviso Stripe disabilitato visibile, opzioni carta/misto disabilitate, nessuna `System.InvalidOperationException` raw in pagina.
- Compose smoke reale su `http://localhost:5001/admin/rimborsi/revisioni`: pagina consultabile con avviso Stripe disabilitato e nessuna `System.InvalidOperationException` raw in pagina.

#### Changed - Ripristino effetto cinematografico hero "In Evidenza" e fix chip categorie
- `frontend/CineBase.Web/wwwroot/js/pages/home.js`: `renderHeroCard` ripristinata alla formulazione originale del commit `02cd0c8` con keyframe `scale(1.25)` costante, `blur-sm` (4px, appena accennato), `opacity-70`, `object-center`; chip categorie con `bg-white/90 text-gray-900` per visibilità su sfondo scuro in tema chiaro.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: keyframe `cinematic-pan` ripristinato a `scale(1.25)` costante con `translate(-2%/2%)`, durata `12s`, rimosso `translate3d`.
- `frontend/CineBase.Web/wwwroot/index.html`: hero introduttiva in cima alla pagina convertita da sfondo statico a tre layer animati (`landing-hero-backdrop`, `landing-hero-media`, `landing-hero-vignette`) con effetto cinematografico, blur morbido e vignettatura radiale/gradiente.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/docker-compose.smoke.spec.cjs`: verificano ora `#landing-hero-media` e `#landing-hero-backdrop` con classe `animate-cinematic-pan`, oltre alla card "In Evidenza".

## 2026-05-30

### Iterazione 6 - FASE 7.1 completata: devcontainer condiviso, workflow VS Code container-first e Playwright browser containerizzato

#### Added - Devcontainer e workflow condivisi
- `.devcontainer/devcontainer.json`: nuovo devcontainer condiviso basato su `.NET SDK 10`, `Node 20` e `docker-outside-of-docker`, con cache persistenti, porte forwardate e `git safe.directory` configurato per il workspace montato.
- `.vscode/tasks.json`, `.vscode/launch.json`, `.vscode/extensions.json`: task e launch config condivise per bootstrap stack, debug backend/frontend dal devcontainer, smoke compose e suite browser containerizzata.
- `docs/project/dev_iteration/6/StudioDevContainerEWorkflowVSCode.md`: studio dettagliato di fattibilità, decisioni architetturali, implicazioni e limiti residui dell'adozione Dev Containers su CineBase.

#### Added - Topologia E2E browser riproducibile
- `docker-compose.e2e.yml`: nuovo override per test browser containerizzati con servizio `playwright`, URL runtime browser-visible riallineati e alias same-site `app.cinebase.test` / `api.cinebase.test` compatibili con l'auth reale dell'app.
- `tests/frontend/Dockerfile`: nuova immagine Playwright versionata `mcr.microsoft.com/playwright:v1.60.0-noble`, con `npm ci` frontend e fixture upload incluse.
- `docker-compose.debug.devcontainer-backend.yml`: override condiviso per debug backend dal devcontainer con esposizione host di MariaDB `3307` e SMTP Mailpit `1025`.

#### Changed - Smoke FASE 7 e documentazione riallineati alla nuova architettura
- `scripts/docker/compose-smoke.sh`: lo step browser usa ora il servizio `playwright` containerizzato tramite `docker-compose.e2e.yml`; rimosso il workaround WSL -> Windows PowerShell -> `playwright.cmd` dal percorso condiviso principale.
- `tests/frontend/playwright.config.cjs`: `outputDir` configurabile via `CINEBASE_PLAYWRIGHT_OUTPUT_DIR`, così il runner containerizzato può scrivere gli artefatti nel workspace.
- `tests/frontend/browser-audit.spec.cjs`: l'origine API è ora parametrizzabile via `CINEBASE_PLAYWRIGHT_API_ORIGIN`, necessaria per esecuzione verso backend browser-visible non `localhost`.
- `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`: riscritto e ampliato come guida operativa principale del workflow locale, con spiegazione passo per passo di container, file di configurazione, task VS Code, modalità di lancio, debug backend/frontend, Playwright containerizzato, smoke script ed esempi PowerShell/Bash.
- `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md`: riallineato come documento di razionale tecnico FASE 6, complementare alla nuova guida operativa principale e coerente nel tono con il resto della documentazione.
- `docs/project/dev_iteration/6/InventarioScriptTestEVerificheContainerizzate.md`: inventario aggiornato con runner Playwright containerizzato e nuovi file di supporto.
- `docs/project/dev_iteration/6/PianoDiLavoro.md` e `docs/project/status.md`: FASE 7.1 marcata completata con esito reale e limiti residui documentati.

#### Verified
- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example config`: **OK**.
- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example --profile e2e build playwright`: **OK**.
- `docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file .env.docker.example config`: **OK**.
- `bash -n scripts/docker/compose-smoke.sh`: **OK**.
- parse JSON di `.devcontainer/devcontainer.json`, `.vscode/tasks.json`, `.vscode/launch.json`, `.vscode/extensions.json`: **OK**.
- `bash scripts/docker/compose-smoke.sh`: smoke FASE 7 rieseguito con Playwright completamente containerizzato **OK**; report aggiornato con bootstrap `52.1 s`, `50 film`, `7968 show`, provider OAuth baseline `0`.
- `npx -y @devcontainers/cli up --workspace-folder .`: **OK**.
- `npx -y @devcontainers/cli exec --workspace-folder . dotnet --info`: **OK**.
- `npx -y @devcontainers/cli exec --workspace-folder . node --version`: **OK**.
- `npx -y @devcontainers/cli exec --workspace-folder . docker compose version`: **OK**.
- `npx -y @devcontainers/cli exec --workspace-folder . sh -lc "cd /workspaces/CineBase && git rev-parse --show-toplevel"`: **OK**.
- `tests/frontend/validate-browser-audit-matrix.cjs`: rilevazione dei file pagina modificati resa robusta anche nel devcontainer su workspace Windows bind-mounted, usando `git diff --numstat --ignore-cr-at-eol` per ignorare il rumore CRLF-only.
- `npx -y @devcontainers/cli exec --workspace-folder . sh -lc "cd /workspaces/CineBase && npm --prefix frontend/CineBase.Web run test:browser:matrix"`: **OK** anche dentro il devcontainer; verificato che la guardrail della matrice continua a segnalare solo modifiche reali, non differenze di line ending tra host Windows e Git Linux nel container.

### Iterazione 6 - FASE 7 completata: smoke `docker compose` clone-and-run, report reale e supporto Bash/WSL

#### Added - Deliverable FASE 7 e documentazione operativa
- `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md`: report reale dello smoke end-to-end eseguito su stack isolato con bootstrap completo, login admin, Mailpit, upload media persistente, reseed e reset finale `down -v` + `up -d`.
- `scripts/docker/compose-smoke.sh`: script Bash per orchestrare lo smoke FASE 7, raccogliere evidenze e generare il report markdown.
- `tests/frontend/docker-compose.smoke.spec.cjs`: smoke Playwright contro stack `docker compose` reale, con copertura di pagine pubbliche, login admin e baseline OAuth non configurata.
- `docs/project/dev_iteration/6/InventarioScriptTestEVerificheContainerizzate.md`: inventario degli script versionati di smoke/test containerizzati e del loro perimetro reale.
- `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`: guida operativa per sviluppo e debug host+container con VS Code, mantenendo `docker compose` come percorso standard.

#### Changed - Frontend login/registrazione e smoke browser allineati alla configurazione reale
- `frontend/CineBase.Web/wwwroot/login.html`, `frontend/CineBase.Web/wwwroot/registrazione.html`, `frontend/CineBase.Web/wwwroot/js/pages/login.js` e `frontend/CineBase.Web/wwwroot/js/pages/registrazione.js`: la sezione social ora parte nascosta e viene mostrata solo se `/api/auth/external/providers` restituisce provider realmente configurati; eliminato l'uso di inline style, coerentemente con la CSP del frontend.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: aggiunti i casi `loginNoProviders` e `registrationNoProviders`, oltre al supporto mock per `/api/auth/external/providers` e a URL frontend parametrizzati da `CINEBASE_PLAYWRIGHT_BASE_URL`.

#### Fixed - Playwright e programmazione stabilizzati durante la validazione Bash
- `tests/frontend/playwright.config.cjs`: il `baseURL` è ora configurabile via `CINEBASE_PLAYWRIGHT_BASE_URL`, il server locale viene disattivato con `CINEBASE_USE_EXTERNAL_SERVER=true` quando lo smoke punta allo stack compose, e l'`executablePath` del browser viene applicato solo se realmente disponibile, con override via `CINEBASE_PLAYWRIGHT_EXECUTABLE_PATH`.
- `scripts/docker/compose-smoke.sh`: su WSL il solo step Playwright viene delegato a Windows PowerShell/`playwright.cmd`, evitando il limite del transport pipe tra Node Linux e Edge Windows.
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: se il modal cinema viene aperto prima del completamento di `loadCinemas()`, la lista viene ora renderizzata appena i cinema sono disponibili, chiudendo una race reale emersa nello smoke end-to-end.

#### Clarified - Comando corretto per il rilancio manuale del seeder
- `docs/project/dev_iteration/6/TutorialDockerComposeCineBase_PassoPasso.md`, `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md` e `docs/project/dev_iteration/6/PianoDiLavoro.md`: il comando documentato è ora allineato al comportamento reale verificato, `docker compose run --rm seeder --reset-shows --force`.

#### Verified
- `dotnet build`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore`: **577/577 PASS**.
- `bash -n scripts/docker/compose-smoke.sh`: **OK**.
- `node -e "require('./tests/frontend/playwright.config.cjs')"`: **OK**.
- `bash scripts/docker/compose-smoke.sh`: smoke FASE 7 completato con report reale generato.
- Report finale FASE 7: bootstrap `69.5 s`, catalogo `50 film`, programmazione `7968 show`, provider OAuth baseline `0`, email di verifica catturata in Mailpit, upload copertina persistente dopo restart backend, reset finale `down -v` + `up -d` riuscito.

## 2026-05-29

### Iterazione 6 - Modalità opzionale Docker Compose senza `seeder`

#### Added - Override compose minimale per bootstrap senza catalogo snapshot/live
- `docker-compose.no-seeder.yml`: nuovo file override che rende il `seeder` non attivo di default e rende non obbligatoria la dipendenza del frontend dal completamento del job one-shot.

#### Clarified - Quando ha senso usarla
- La modalità no-seeder è pensata per debug bootstrap del backend, test auth/OAuth/email ed empty states, non per sostituire il percorso standard clone-and-run con catalogo snapshot popolato.

#### Clarified - Scenario completo supportato senza job `seeder`
- Nel tutorial FASE 6 è ora documentato anche il caso `docker-compose.no-seeder.yml` + `.env.docker` con OAuth reale, email reale e `TMDB_BEARER_TOKEN`, pensato per partire senza catalogo snapshot/live ma usare il backoffice admin per cercare e importare film da TMDB dall'interno dell'app.

#### Verified
- `docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file .env.docker.example config`: **OK**.
- `docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file .env.docker.example config --services`: stack risolto senza il servizio `seeder`.
- Smoke su stack isolato: `GET /api/health/ready` **200 OK**, `GET /healthz` **200 OK**, `GET /api/films` -> `[]` su DB pulito.

### Iterazione 6 - Documentazione di supporto: tutorial su modifiche codice FASE 6 e modalità operative `docker compose`

#### Added - Nuovo tutorial complementare al walkthrough del compose
- `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md`: nuova guida che collega direttamente le modifiche di codice della FASE 6 al comportamento operativo dello stack locale, senza duplicare la spiegazione riga per riga del `docker-compose.yml`.

#### Clarified - Differenza tra baseline Docker, override locale e file host-based
- Il nuovo tutorial esplicita il ruolo di `.env.docker.example` come baseline Docker committata, di `.env.docker` come override locale non tracciato e di `backend/.env` / `frontend/CineBase.Web/.env` come configurazioni host-based fuori dal percorso standard `docker compose`.

#### Clarified - Quando usare le varie modalità di avvio
- Documentate in modo operativo le tre modalità principali già coerenti con il compose reale: `docker compose up -d --build`, `docker compose --env-file .env.docker.example up -d --build` e `docker compose --env-file .env.docker.example --env-file .env.docker up -d --build`.
- Aggiunti anche i comandi complementari realmente usati nella FASE 6: `docker compose config`, `ps`, `ps --all`, `logs -f`, `down`, `down -v` e `docker compose run --rm seeder -- --reset-shows --force`.

#### Clarified - Baseline standard vs override locali
- Il tutorial chiarisce esplicitamente lo scenario standard verificato della FASE 6: niente OAuth, niente email reale, email instradate a `mailpit`, provider list vuota e nessuna necessità di creare `.env.docker`.
- Sono stati aggiunti anche gli scenari pratici con override locali per: solo email reale, solo OAuth, OAuth + email reale, la modalità opzionale senza `seeder`, oltre alla relazione tra `.env.docker.example`, `.env.docker`, `backend/.env.example`, `backend/.env` e al ruolo distinto di `/api/health/live` rispetto a `/api/health/ready`.

### Iterazione 6 - FASE 6 completata: bootstrap container-aware, readiness reale, `runtime-config.js` dinamico e SMTP locale

#### Changed - Backend self-bootstrapping e readiness DB-backed
- `backend/FilmAPI/Program.cs`: il caricamento di `.env` è ora best-effort e usa un file solo se esiste davvero; introdotti `BackendStartupOptions`, `BackendBootstrapState` e lo switch `APP_SKIP_STARTUP_BOOTSTRAP` per separare il bootstrap reale dall'harness di test.
- Il backend esegue ora `Database.MigrateAsync()` -> `DataSeeder.SeedAsync()` con retry limitato e loggato, usa `EnsureCreatedAsync()` solo nel caso SQLite dei test e marca il servizio `ready` solo dopo bootstrap completato.
- `backend/FilmAPI/Program.cs`: aggiunto `GET /api/health/ready` con semantica reale di readiness (`503` finché il bootstrap non è completato o il DB non è connettibile).
- `backend/FilmAPI/Data/DataSeeder.cs`: `SeedDevDataAsync()` viene saltato quando `DOTNET_RUNNING_IN_CONTAINER=true`, così lo stack compose non sporca il DB prima del job `seeder` snapshot.

#### Added - Supporto SMTP locale senza auth obbligatoria
- `backend/FilmAPI/Services/SmtpDeliverySettings.cs`: nuovo helper condiviso per `SMTP_*`, `SMTP_REQUIRE_AUTH` e `SMTP_SECURE_SOCKET_OPTIONS`, con parsing placeholder-safe e default sicuri (`RequireAuth=true`, `StartTls`).
- `backend/FilmAPI/Services/EmailService.cs` e `backend/FilmAPI/Services/AccountEmailService.cs`: supportano ora `mailpit` locale senza autenticazione SMTP e con socket options configurabili via env, mantenendo il comportamento sicuro predefinito per gli ambienti reali.

#### Changed - Provider OAuth opzionali davvero opzionali
- `backend/FilmAPI/Services/IExternalAuthProvider.cs`: nuovo flag `IsConfigured`.
- `GoogleExternalAuthProvider` e `MicrosoftExternalAuthProvider`: i placeholder tipo `<...>` sono ora trattati come non configurati.
- `ExternalAuthService`: `/api/auth/external/providers` e la risoluzione dei provider usano `IsConfigured`, quindi la baseline Docker senza credenziali OAuth espone correttamente una lista vuota.

#### Changed - Seeder e frontend riallineati all'esecuzione containerizzata
- `backend/scripts/FilmApiSeeder/Program.cs`: aggiunto retry DB con `DB_STARTUP_MAX_RETRIES` e `DB_STARTUP_RETRY_DELAY_SECONDS`; `README.md` aggiornato alle nuove env.
- `frontend/CineBase.Web/Program.cs`: `/js/runtime-config.js` viene ora generato dinamicamente da `API_BASE_URL`, `MEDIA_BASE_URL` e `DEPLOYMENT_MODE`, con `Cache-Control: public, max-age=0, must-revalidate`; aggiunto `GET /healthz`.

#### Changed - Dockerfile, compose e baseline env aggiornati al comportamento reale
- `backend/FilmAPI/Dockerfile`: `HEALTHCHECK` riallineato a `http://127.0.0.1:8080/api/health/ready`.
- `frontend/CineBase.Web/Dockerfile`: `HEALTHCHECK` riallineato a `http://127.0.0.1:8080/healthz`.
- `docker-compose.yml`: topologia operativa aggiornata a `mariadb` healthy -> `filmapi` healthy -> `seeder` completed_successfully -> `cinebase-web`; propagate anche `SMTP_REQUIRE_AUTH`, `SMTP_SECURE_SOCKET_OPTIONS`, `DB_STARTUP_MAX_RETRIES` e `DB_STARTUP_RETRY_DELAY_SECONDS`.
- `.env.docker.example` e `backend/.env.example`: aggiunte le env di retry DB e chiarite le note sulla baseline `mailpit` locale no-auth.

#### Added - Regressioni automatiche dedicate alla FASE 6
- `tests/backend/Integration/ContainerBootstrapIntegrationTests.cs`: copertura readiness backend (`200` quando pronto, `503` quando `BackendBootstrapState` non è pronto).
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: copertura `/healthz` e `runtime-config.js` dinamico in modalità `direct-backend` ed `edge-rewrite`.
- `tests/backend/Integration/ExternalAuthIntegrationTests.cs`: verificato che `/auth/external/providers` nasconda i provider non configurati.
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: smoke del retry DB del seeder tramite processo separato.
- `tests/backend/Unit/SmtpDeliverySettingsTests.cs`: copertura parsing SMTP locale no-auth e fallback authenticated `StartTls`.
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: il bootstrap di startup viene saltato di default nell'harness e i fake provider OAuth implementano `IsConfigured`.

#### Verified
- `dotnet build`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore`: **577/577 PASS**.
- `docker compose --env-file .env.docker.example config`: **OK**.
- `docker compose --env-file .env.docker.example up -d --build`: **OK**.
- `docker compose ps`: `filmapi` healthy, `cinebase-web` healthy, `mariadb` healthy, `mailpit` healthy; il `seeder` completa correttamente durante il bootstrap dello stack.
- `GET http://localhost:5000/api/health/ready`: **200 OK**.
- `GET http://localhost:5001/healthz`: **200 OK**.
- `GET http://localhost:5001/js/runtime-config.js`: JS dinamico con `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode` coerenti con il compose.
- `GET http://localhost:5000/api/auth/external/providers`: lista vuota con OAuth non configurato nella baseline Docker.
- `GET http://localhost:5000/api/films`: catalogo snapshot non vuoto.
- Registrazione utente contro lo stack compose: email di verifica catturata in `mailpit` con `SMTP_REQUIRE_AUTH=false` e `SMTP_SECURE_SOCKET_OPTIONS=None`.

#### Clarified - Perimetro residuo dopo la FASE 6
- La FASE 6 chiude il bootstrap container-aware locale, ma non sostituisce la FASE 7: il report/script dedicato di smoke `clone-and-run`, la verifica formale della persistenza upload e gli smoke browser contro compose restano i deliverable successivi.

### Iterazione 6 - FASE 5 completata: `.env.docker.example` e normalizzazione configurazione

#### Added - Baseline Docker committata e realmente eseguibile
- `.env.docker.example`: nuovo file root-level con la baseline locale di sviluppo per Docker Compose, organizzata per sezioni (`compose`, database, JWT, URL/CORS, seed, email locale, OAuth opzionale, Stripe opzionale) e con valori sicuri per il bootstrap clone-and-run senza credenziali reali di terze parti.
- Le integrazioni opzionali (`TMDB`, OAuth, Stripe) restano disabilitate di default usando valori vuoti invece di placeholder non eseguibili, così `docker compose --env-file .env.docker.example ...` resta realmente utilizzabile.

#### Changed - Compose riallineato al nuovo contratto env della FASE 5
- `docker-compose.yml`: mantenuta la baseline self-contained con `${VAR:-default}` ma chiarita la strategia di override della FASE 5: `.env.docker.example` e l'eventuale `.env.docker` vengono passati esplicitamente a Compose con `--env-file`, evitando divergenze tra variabili interpolate dal file Compose e variabili runtime dei singoli servizi.
- Le env che in FASE 4 erano ancora hardcoded nel compose (`DB_HOST`, `DB_PORT`, `DB_USE_AUTODETECT`, `SEED_SNAPSHOT_FILE`) sono state riallineate a `${VAR:-default}`, rendendo esplicito che il file baseline della FASE 5 è la sorgente di verità documentale dei valori locali standard.

#### Changed - Contratto environment backend/seeder chiarito
- `.gitignore`: `.env.docker` resta ignorato come override locale non tracciato, mentre `.env.docker.example` viene esplicitamente riammesso al tracking Git.
- `backend/.env.example`: chiarito che il file resta la baseline host-based fuori Docker, mentre lo stack compose usa `.env.docker.example`; aggiunti `SEED_SOURCE_MODE=snapshot`, note su `SEED_SNAPSHOT_FILE`/`SEED_ENV_FILE`, e indicazioni esplicite su `DB_USE_AUTODETECT=false` e baseline `mailpit` nel percorso containerizzato.

#### Clarified - Limiti residui ancora fuori perimetro FASE 5
- La FASE 5 normalizza e rende eseguibile il contratto env, ma non anticipa gli adattamenti applicativi della FASE 6: `runtime-config.js` frontend resta statico/hardcoded e il backend non usa ancora davvero `SMTP_REQUIRE_AUTH=false` / `SMTP_SECURE_SOCKET_OPTIONS=None` per il flusso email locale verso `mailpit`.

### Iterazione 6 - Documentazione di supporto: tutorial passo passo del docker compose locale

#### Added - Nuovo tutorial dedicato alla FASE 4
- `docs/project/dev_iteration/6/TutorialDockerComposeCineBase_PassoPasso.md`: nuova guida che spiega blocco per blocco il `docker-compose.yml` root-level di CineBase, includendo motivazioni su ordine reale di bootstrap `mariadb -> seeder -> filmapi -> cinebase-web`, volumi `mariadb-data` e `media-uploads`, porte pubbliche `5000/5001/8025`, servizio `mailpit`, env inline con fallback `${VAR:-default}` e limiti residui esplicitamente rinviati alla FASE 6.

#### Clarified - Obiettivo del tutorial compose
- Il nuovo documento non introduce nuove scelte architetturali rispetto alla FASE 4: serve come spiegazione didattica passo passo del compose reale già implementato, mettendo in evidenza perché oggi il `seeder` precede il backend e perché il wiring SMTP verso `mailpit` è già presente ma l'invio email completo resta ancora dipendente dalla FASE 6.

### Iterazione 6 - FASE 4 completata: docker-compose locale completo

#### Added - Orchestrazione locale root-level a 5 servizi
- `docker-compose.yml`: nuovo stack locale completo con `mariadb`, `mailpit`, `backend/scripts/FilmApiSeeder`, `backend/FilmAPI` e `frontend/CineBase.Web`, avviabile dalla root repository con `docker compose up -d --build` senza esporre MariaDB sull'host.
- Lo stack definisce i due volumi named minimi approvati in FASE 0, `mariadb-data` e `media-uploads`, così il database containerizzato e gli upload cover del backend persistono ai restart ordinari dei servizi.

#### Added - Baseline env inline già eseguibile senza `.env.docker`
- `docker-compose.yml`: include default runtime sicuri per il bootstrap locale attuale tramite substitution `${VAR:-default}`, compresi `DB_HOST=mariadb`, `DB_PORT=3306`, `DB_USE_AUTODETECT=false`, `DB_SERVER_VERSION=10.11.0-mariadb`, `FRONTEND_PUBLIC_BASE_URL=http://localhost:5001`, `CORS_ALLOWED_ORIGINS=http://localhost:5001,http://127.0.0.1:5001`, `JWT_SECRET` locale di sviluppo e `SEED_SOURCE_MODE=snapshot`.
- Questo consente di introdurre la futura `.env.docker.example` della FASE 5 come consolidamento/documentazione della stessa baseline, senza rendere il file un prerequisito obbligatorio già in FASE 4.

#### Changed - Ordine di orchestrazione adattato al codice reale pre-FASE 6
- Con il codice attuale `FilmAPI` non applica ancora `Database.MigrateAsync()` all'avvio e non espone un vero probe `/api/health/ready`; per questo il compose avvia prima `mariadb`, poi il servizio one-shot `seeder`, e solo dopo `filmapi` e `cinebase-web`.
- `filmapi` dipende quindi da `seeder` con `condition: service_completed_successfully`, mentre `cinebase-web` dipende dall'healthcheck già presente del backend (`/api/health/live`).
- Il risultato è compatibile con il requisito clone-and-run già oggi, senza anticipare gli adattamenti applicativi della FASE 6.

#### Added - Mailpit nella topologia locale di sviluppo
- `docker-compose.yml`: aggiunto `mailpit` con UI pubblicata su `http://localhost:8025`, mentre la porta SMTP resta interna al network Compose e non viene esposta sull'host.

#### Verified
- `docker compose config`: **OK**.
- `docker compose up -d --build`: **OK**.
- `docker compose ps --all`: `mariadb` healthy, `filmapi` healthy, `cinebase-web` healthy/running, `mailpit` healthy, `seeder` `Exited (0)`.
- `GET http://localhost:5000/api/health/live`: **200 OK**.
- `GET http://localhost:5001/`: **200 OK**.
- `GET http://localhost:5001/programmazione`: **200 OK**.
- `GET http://localhost:5000/api/films?pageSize=1`: catalogo non vuoto con `totalCount=50`.
- Login admin `admin@cinebase.it` / `Admin123!`: **OK**.
- `docker compose restart filmapi`: dati DB ancora presenti.
- `docker compose down -v && docker compose up -d --build`: ricreazione completa **OK**.

#### Clarified - Limiti residui ancora fuori perimetro FASE 4
- Le env SMTP nel compose sono già cablate verso `mailpit`, ma l'invio email end-to-end non è ancora realmente operativo perché il backend oggi richiede autenticazione SMTP e `SecureSocketOptions.StartTls`; il supporto SMTP locale no-auth/plaintext resta quindi esplicitamente demandato alla FASE 6.
- Allo stesso modo il frontend continua a usare il `runtime-config.js` statico/hardcoded su `localhost` e il backend continua a usare il probe `live` invece di una readiness DB-backed: entrambi i punti erano già documentati come lavoro della FASE 6.

## 2026-05-28

### Iterazione 6 - FASE 3 completata: Dockerfile FilmApiSeeder e snapshot offline

#### Added - Tutorial passo passo del Dockerfile seeder
- `docs/project/dev_iteration/6/TutorialDockerfileFilmApiSeeder_PassoPasso.md`: nuova guida che spiega blocco per blocco il Dockerfile di `backend/scripts/FilmApiSeeder`, includendo motivazioni su build root-based, `ProjectReference` verso `FilmAPI`, publish del dataset snapshot, runtime non-root, variabili di default `SEED_SOURCE_MODE=snapshot` e uso del container come job one-shot.

#### Added - Dockerfile seeder one-shot root-based
- `backend/scripts/FilmApiSeeder/Dockerfile`: nuovo Dockerfile multistage con `restore`/`publish` su `mcr.microsoft.com/dotnet/sdk:10.0` e runtime finale su `mcr.microsoft.com/dotnet/aspnet:10.0`, entrypoint `dotnet FilmApiSeeder.dll`, utente non-root (`User 1654`) e variabili di default container-safe `DB_USE_AUTODETECT=false`, `DB_SERVER_VERSION=10.11.0-mariadb`, `SEED_SOURCE_MODE=snapshot` e `SEED_SNAPSHOT_FILE=/app/data/catalog-snapshot.json`.

#### Added - Dataset snapshot baseline per bootstrap offline
- `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`: nuovo catalogo snapshot committato con 50 film baseline, sufficiente al bootstrap locale `clone-and-run` senza chiamate a TMDB.
- `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: il dataset snapshot viene ora copiato sia nell'output locale sia nel publish output, così il comportamento resta coerente tra `dotnet run`, `dotnet publish` e container runtime.

#### Changed - Seeder supporta ora modalità `snapshot` e `live`
- `backend/scripts/FilmApiSeeder/Program.cs`: rimosse la dipendenza obbligatoria da `FindRepositoryRoot()` e da `backend/.env`; il caricamento di `.env` è ora best-effort, mentre `SEED_SOURCE_MODE` controlla la sorgente dati (`snapshot` default, `live` con `TMDB_BEARER_TOKEN`).
- In modalità `snapshot`, il seeder carica il catalogo dal JSON committato e crea comunque film, registi, categorie, cinema, sale, posti e show con la stessa logica esistente di scheduling.
- In modalità `live`, il seeder continua a usare TMDB per film e registi, ma fallisce con messaggio esplicito solo se `SEED_SOURCE_MODE=live` e `TMDB_BEARER_TOKEN` manca.
- `backend/scripts/FilmApiSeeder/README.md`: documentazione riallineata alle due modalità `snapshot/live`, alle nuove variabili `SEED_SOURCE_MODE` e `SEED_SNAPSHOT_FILE`, e al fatto che `.env` non è più un prerequisito hard per il bootstrap base.

#### Added - Guardrail automatici sul nuovo comportamento snapshot
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aggiunti test che verificano il default `SEED_SOURCE_MODE=snapshot` e il caricamento del catalogo snapshot committato.

#### Verified
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **5/5 PASS**.
- `docker build -t cinebase-seeder -f backend/scripts/FilmApiSeeder/Dockerfile .`: **OK**.
- `docker image inspect cinebase-seeder`: entrypoint `dotnet FilmApiSeeder.dll`, `User="1654"`, env container-safe coerenti con il seed snapshot.
- `docker run --rm --entrypoint dotnet cinebase-seeder --list-sdks`: output vuoto, quindi nessun SDK presente nell'immagine finale.
- `docker run --rm --entrypoint sh cinebase-seeder -lc "test -f /app/data/catalog-snapshot.json && ls -1 /app/data"`: snapshot presente nell'immagine runtime.
- Smoke reale con MariaDB temporaneo: doppia esecuzione snapshot riuscita con conteggi invariati `Films=50`, `Cinemas=20`, `Shows=7968`, `ShowSeatPrices=31872`, quindi seed snapshot idempotente sullo stesso DB.
- `docker run --rm -e SEED_SOURCE_MODE=live cinebase-seeder`: fallimento esplicito con messaggio chiaro su `TMDB_BEARER_TOKEN` mancante.

#### Clarified - Limite residuo fuori perimetro FASE 3
- Il seeder containerizzato è ora realmente utilizzabile in modalità snapshot/live senza root repository e senza `.env` obbligatorio, ma il retry esplicito di connessione DB previsto dal piano resta demandato alla FASE 6 insieme agli altri adattamenti container-aware del bootstrap applicativo.

### Iterazione 6 - Documentazione di supporto: tutorial passo passo sui Dockerfile di FASE 1 e FASE 2

#### Added - Nuovi tutorial dedicati ai Dockerfile containerizzati
- `docs/project/dev_iteration/6/TutorialDockerfileFilmAPI_PassoPasso.md`: nuova guida che spiega blocco per blocco il Dockerfile di `backend/FilmAPI`, includendo motivazioni su multistage build, caching del restore, runtime non-root, `HEALTHCHECK`, `APP_UID`, root `.dockerignore` e limiti residui rinviati alla FASE 6.
- `docs/project/dev_iteration/6/TutorialDockerfileCineBaseWeb_PassoPasso.md`: nuova guida che spiega blocco per blocco il Dockerfile di `frontend/CineBase.Web`, includendo stage `assets` Node, `npm ci`, build Tailwind/vendor, integrazione degli asset nel publish .NET, cleanup del runtime finale, healthcheck HTTP e limiti residui su `runtime-config.js` e `/healthz`.

#### Clarified - Obiettivo dei due tutorial
- I due documenti non introducono nuove scelte architetturali: servono come spiegazione didattica passo passo dei Dockerfile reali implementati nelle FASI 1 e 2, per rendere più chiaro il flusso `restore -> publish -> runtime` del backend e il flusso `assets -> restore -> publish -> runtime` del frontend.

### Iterazione 6 - FASE 2 completata: Dockerfile CineBase.Web

#### Added - Dockerfile frontend multistage root-based
- `frontend/CineBase.Web/Dockerfile`: nuovo Dockerfile multistage con stage `assets` su `node:20-bookworm-slim`, `restore`/`publish` su `mcr.microsoft.com/dotnet/sdk:10.0` e runtime finale `mcr.microsoft.com/dotnet/aspnet:10.0`.
- Il build usa context dalla root repository, copia prima `CineBase.slnx`, `CineBase.Web.csproj`, `package.json` e `package-lock.json` per massimizzare il caching, poi esegue `npm ci`, `npm run build:assets` e `dotnet publish -c Release -o /app/publish -p:UseAppHost=false --no-restore`.
- Lo stage asset imposta `PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1`, così le dipendenze frontend vengono installate senza trascinare browser Playwright nella build Docker.

#### Added - Runtime frontend pulito e non-root
- L'immagine finale espone `8080`, imposta `ASPNETCORE_URLS=http://+:8080`, installa `curl` per il probe Docker e gira come utente non-root (`User 1654`).
- Dopo il publish, il Dockerfile rimuove dal runtime i file build-time non necessari (`package.json`, `package-lock.json`, `copy-static-assets.mjs`, `tailwind.config.cjs`, `tailwind.input.css`), lasciando solo l'host ASP.NET e gli asset statici serviti dall'app.

#### Verified
- `docker build -t cinebase-web -f frontend/CineBase.Web/Dockerfile .`: **OK**.
- `docker image inspect cinebase-web`: entrypoint `dotnet CineBase.Web.dll`, porta `8080/tcp`, `User="1654"`, `HEALTHCHECK` su `http://127.0.0.1:8080/`.
- Verifica immagine runtime: assenti `node_modules`, `.git`, sorgenti `.cs`, `.csproj`, manifest npm e script/config di build frontend.
- `docker run --rm --entrypoint dotnet cinebase-web --list-sdks`: output vuoto, quindi nessun SDK presente nell'immagine finale.
- Smoke runtime containerizzato su `8081`: `GET /`, `GET /programmazione`, `GET /accedi`, `GET /css/tailwind.css`, `GET /vendor/fontawesome/css/all.min.css`, `GET /vendor/inter/inter.css` e `GET /vendor/chartjs/chart.umd.js` tutti **200 OK**; header CSP presenti sulla home.

#### Clarified - Limite residuo fuori perimetro FASE 2
- Il frontend containerizzato serve già clean URLs e asset self-hosted, ma `wwwroot/js/runtime-config.js` resta ancora statico/hardcoded su `localhost` fino alla FASE 6, dove verrà generato dinamicamente da `Program.cs`; per lo stesso motivo il probe Docker usa temporaneamente `/` invece di un futuro endpoint dedicato `/healthz`.

### Iterazione 6 - FASE 1 completata: Dockerfile FilmAPI

#### Added - Dockerfile backend multistage root-based
- `backend/FilmAPI/Dockerfile`: nuovo Dockerfile multistage con stage `restore`/`publish` su `mcr.microsoft.com/dotnet/sdk:10.0` e runtime finale `mcr.microsoft.com/dotnet/aspnet:10.0`.
- Il build usa context dalla root repository, copia prima `CineBase.slnx` e `backend/FilmAPI/FilmAPI.csproj` per massimizzare il caching del restore, poi pubblica con `dotnet publish -c Release -o /app/publish -p:UseAppHost=false --no-restore`.
- Il runtime container espone `8080`, imposta `ASPNETCORE_URLS=http://+:8080`, crea `/app/wwwroot/media/covers`, assegna ownership a `APP_UID` e gira come utente non-root (`User 1654` nell'immagine finale).

#### Added - Root `.dockerignore` condiviso
- `.dockerignore`: nuovo file root-level comune ai build Docker futuri della soluzione. Esclude `.git`, `.vs`, `.vscode`, `**/bin`, `**/obj`, `**/node_modules`, `**/TestResults`, `**/test-results`, file `.env*`, oltre a `docs/` e `tests/`, così il build context resta leggero e senza materiale sensibile o non necessario.

#### Added - Endpoint liveness minimale per Docker
- `backend/FilmAPI/Program.cs`: aggiunto `GET /api/health/live` anonimo, usato esclusivamente dal `HEALTHCHECK` Docker della FASE 1. La readiness legata a DB/migrazioni resta esplicitamente demandata alla FASE 6.

#### Verified
- `docker build -t cinebase-filmapi -f backend/FilmAPI/Dockerfile .`: **OK**.
- `docker image inspect cinebase-filmapi`: entrypoint `dotnet FilmAPI.dll`, porta `8080/tcp`, `User="1654"`, `HEALTHCHECK` su `http://127.0.0.1:8080/api/health/live`.
- Verifica immagine runtime: assenti `.env`, `.git`, `node_modules`, `bin`, `obj`; `wwwroot/media/covers` presente nel publish output.
- `docker run --rm --entrypoint dotnet cinebase-filmapi --list-sdks`: output vuoto, quindi nessun SDK presente nell'immagine finale.

#### Clarified - Limite residuo fuori perimetro FASE 1
- L'avvio completo del container richiede ancora un DB raggiungibile e le env JWT obbligatorie, perché `MigrateAsync()`, retry startup e readiness DB-backed appartengono alla FASE 6. La FASE 1 chiude il packaging dell'immagine, non ancora il bootstrap container-aware dell'applicazione.

### Iterazione 6 - FASE 0 completata: analisi architetturale e chiusura decisioni

#### Added - Deliverable FASE 0
- `docs/project/dev_iteration/6/FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md`: analisi del codice reale e decisioni chiuse su bootstrap backend, seeder snapshot/live, `runtime-config.js` dinamico, email locale, persistenza e topologia ACA.

#### Confirmed - Stato reale del codice
- `backend/FilmAPI/Program.cs`: il backend avvia `DataSeeder` senza `Database.MigrateAsync()` e usa `ServerVersion.AutoDetect()` di default.
- `backend/scripts/FilmApiSeeder/Program.cs`: il seeder dipende da `FindRepositoryRoot()` + `backend/.env` e richiede `TMDB_BEARER_TOKEN`.
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: gli URL runtime sono hardcoded su `http://localhost:5000`.
- `backend/FilmAPI/Services/EmailService.cs` e `AccountEmailService.cs`: entrambe le implementazioni richiedono auth SMTP e `SecureSocketOptions.StartTls`.
- La soluzione non usa `AddDataProtection`, sessione server-side o session affinity come parte del modello auth attuale.

#### Decided - Linea architetturale della 6
- Backend container-aware: bootstrap `Database.MigrateAsync()` -> `DataSeeder.SeedAsync()` -> readiness con retry limitato e `DB_USE_AUTODETECT=false` nei container.
- Seeder con `SEED_SOURCE_MODE=snapshot` come default clone-and-run e modalità `live` TMDB opzionale, senza dipendere da repository root o file `.env` interni all'immagine.
- `runtime-config.js` generato da `frontend/CineBase.Web/Program.cs`, mentre `GET /api/config/frontend` resta separato per Stripe e versioni legali.
- Baseline locale con `mailpit`, `SMTP_REQUIRE_AUTH=false`, `SMTP_SECURE_SOCKET_OPTIONS=None` e niente account SMTP reale richiesto per il bootstrap.
- Persistenza locale su `mariadb-data` e `media-uploads`; su ACA Azure Files per DB e media, senza share `Data Protection` perché non necessaria oggi.
- Topologia ACA confermata: MariaDB interno, `filmapi` e `cinebase-web` pubblici, `filmapi-seeder` come job, pull ACR via Managed Identity.

#### Documented - Limiti e follow-up
- OAuth reale, Stripe reale e SMTP reale restano fuori dal bootstrap locale zero-config e passano da override o secret cloud.
- Emersa una divergenza secondaria sul fallback cover backend `/media/defaults/cover-default.jpg`, da riallineare nelle fasi container-aware successive.

### Iterazione 6 - Tutorial dedicato: auth multi-container, refresh cookie e antiforgery

#### Added - Nuovo tutorial dedicato dell'iterazione 6
- `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`: nuovo documento autonomo che spiega il modello auth attuale di CineBase in scenario multi-container, il ruolo reale del refresh cookie `HttpOnly`, e i motivi per cui oggi non servono `Data Protection` condivisa né `session affinity`.

#### Added - Flussi request-by-request con diagrammi Mermaid
- Il nuovo tutorial contiene diagrammi e sequenze operative per:
  - login su replica A con `Set-Cookie` verso l'host pubblico backend;
  - chiamata API protetta servita da replica B con validazione JWT sullo stesso `JWT_SECRET`;
  - refresh cookie-based servito da replica diversa con lookup hash sul DB condiviso;
  - logout con revoca server-side e fallimento del refresh successivo su qualunque replica.

#### Changed - Tutorial 5.3 snellito e riallineato
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`: rimosso l'approfondimento lungo su multi-container e antiforgery, sostituito con un rimando sintetico al nuovo tutorial dedicato dell'iterazione 6.

#### Clarified - Perché CineBase oggi non usa antiforgery globale
- Documentato nel nuovo tutorial che le API business protette usano bearer token esplicito, mentre gli endpoint davvero cookie-based (`refresh`, `logout`) sono mitigati con `SameSite=Strict`, cookie host-only con `Path=/api/auth`, `Origin/Referer` allowlist e uso limitato di `credentials: include`.

#### Fixed - Compatibilità Mermaid nell'anteprima Markdown
- `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`: blocchi Mermaid riscritti con sintassi più conservativa per l'anteprima Markdown (`\n` rimossi dai label, `Note right of` sulle note singole, testi freccia semplificati) e render verificato con Mermaid CLI su tutti e 6 i diagrammi.

## 2026-05-25

### Soluzione migrata a formato .SLNX e rinomina CineBase

#### Changed - `claude-code-test.sln` → `CineBase.slnx`
- Migrato il file soluzione dal vecchio formato `.sln` al nuovo formato XML `.slnx` di Visual Studio tramite `dotnet sln migrate`
- Il nuovo formato è XML standard, senza GUID, facilmente editabile e con meno merge conflict
- Rinominato da `claude-code-test.sln` a `CineBase.slnx` (PascalCase, coerentemente con `CineBase.Web`)
- Eliminato il vecchio `.sln` (nessuna coesistenza dei due formati)
- Dimensione: da 97 righe (formato proprietario) a 20 righe (XML pulito)

#### Changed - Aggiornamento riferimenti al vecchio nome soluzione
- `docs/project/changelog.md`: `claude-code-test.sln` → `CineBase.slnx`
- `backend/scripts/FilmApiSeeder/README.md`: riferimento aggiornato e caratteri accentati corretti
- `backend/scripts/FilmApiSeeder/Program.cs`: percorso soluzione nel `FindRepositoryRoot` aggiornato
- `docs/project/testing_iteration/1/AI_TESTING_AGENT_GUIDELINES.md`: comandi `dotnet test` aggiornati (x2)

#### Verified
- `dotnet build CineBase.slnx`: **0 Warning, 0 Error**
- `dotnet test CineBase.slnx`: **566/566 PASS, 0 FAIL, 0 SKIP**

### DashboardStatsIntegrationTests: fix test date-sensitive (DS2, DS3, DS4, DS8, DS9)

#### Fixed - Test falliti per `PaidAtUtc` nel futuro
- **Root cause**: i test DS2, DS3, DS4, DS8, DS9 usavano `thisWeekStart.AddDays(N)` o `thisWeekStart.AddHours(N)` come `PaidAtUtc` degli ordini seed. Il servizio `DashboardStatsService` usa `DateTime.UtcNow` come `endUtc` nelle query (`o.PaidAtUtc <= endUtc`). Quando il test gira il lunedì (o il primo giorno del mese per DS8), queste date cadevano nel futuro ed erano escluse dalla query.
- **Fix robusto**: sostituiti tutti gli `AddDays()` e `AddHours()` con la data di inizio periodo stesso (`thisWeekStart` per le settimane, `thisMonthStart` per i mesi), sempre `>=` inizio periodo del servizio e sempre `<= DateTime.UtcNow`.
- Test modificati: **DS2** (`thisMonday.AddHours(12)` → `thisMonday`), **DS3** (`thisWeekStart.AddHours(1)` → `thisWeekStart`), **DS4** (`thisMonday.AddHours(1)`/`lastMonday.AddHours(1)` → `thisMonday`/`lastMonday`), **DS8** (`thisMonthStart.AddDays(1..3)` → `thisMonthStart` ×3), **DS9** (`thisWeekStart.AddHours(1)` → `thisWeekStart`)

#### Verified
- `dotnet test CineBase.slnx --filter "DashboardStatsIntegrationTests"`: **10/10 PASS**
- `dotnet test CineBase.slnx`: **566/566 PASS, 0 FAIL, 0 SKIP**

### Iterazione 6 - Piano di lavoro definitivo: containerizzazione e deployment ACA

#### Planned - Iterazione 6 definitiva: 13 fasi consolidate da revisione di 3 proposte e analisi del codice reale
- `docs/project/dev_iteration/6/PianoDiLavoro.md`: piano definitivo (743 righe) con valutazione delle tre proposte, 14 fasi, 90+ test strutturati, 36 file da creare/modificare e grafo Mermaid delle dipendenze:
  - **FASE 0**: Analisi architetturale e chiusura decisioni (censimento codice reale: mancanza `MigrateAsync` prima del `DataSeeder`, seeder dipendente da repository root, `runtime-config.js` hardcoded, `EmailService` incompatibile con SMTP locale)
  - **FASE 1**: Dockerfile multistage FilmAPI con root `.dockerignore` condiviso, `DB_USE_AUTODETECT=false` nei container
  - **FASE 2**: Dockerfile multistage CineBase.Web con build npm/Tailwind nel Dockerfile
  - **FASE 3**: Dockerfile FilmApiSeeder one-shot con dataset snapshot base per bootstrap offline
  - **FASE 4**: `docker-compose.yml` con 5 servizi (mariadb, filmapi, cinebase-web, seeder, mailpit), MariaDB non esposto su host, seed snapshot di default
  - **FASE 5**: `.env.docker.example` con baseline sviluppo committata e realmente eseguibile, `.env.docker` non tracciato come override
  - **FASE 6**: Adattamento codice — bootstrap DB auto-migrante, health endpoint, `runtime-config.js` dinamico, `EmailService` con SMTP locale no-auth, seeder env-safe con snapshot mode
  - **FASE 7**: Test docker-compose e simulazione clone-and-run con smoke automatici
  - **FASE 8**: Infrastruttura Azure (RG, ACR, Managed Identity, ACA Environment, Storage, Azure Files, manifest YAML versionati)
  - **FASE 9**: MariaDB su ACA con utente applicativo dedicato e storage persistente
  - **FASE 10**: FilmAPI e seeder su ACA con bootstrap auto-migrante e job di seeding
  - **FASE 11**: Frontend su ACA con `runtime-config.js` coerente col backend cloud
  - **FASE 12**: Dominio, email, OAuth e Stripe reali su ACA
  - **FASE 13**: Test e verifica finale ACA
- **Migliorie rispetto alle proposte**: root `.dockerignore` condiviso (non per-cartella), `DB_USE_AUTODETECT=false` nei container, migrazioni prima del `DataSeeder`, compatibilità seeder senza repository root, SMTP locale senza auth via `mailpit`, seed snapshot/offline per clone-and-run, niente porta host `3306` nel compose base, ACR pull via Managed Identity, manifest ACA versionati, distinzione esplicita tra bootstrap locale zero-config e integrazioni cloud con credenziali reali
- **Delivery**: piano valutato su 3 proposte AI, consolidato con il meglio di ciascuna e corretto sui punti in cui il codice reale divergeva dalle assunzioni delle proposte

### Iterazione 5.4 - FASE 2 completata: descrizione espandibile nelle card della programmazione cinema

#### Added - Toggle "Continua a leggere" / "Mostra meno" nelle card show del dettaglio cinema
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` (`renderSchedule`): ogni card film nella programmazione cinema ha ora due paragrafi descrizione (uno collapsed con `line-clamp-2`, uno expanded nascosto) e un pulsante toggle. Dopo il render, viene rilevato l'overflow (`scrollHeight > clientHeight`) e il pulsante "Continua a leggere..." viene mostrato solo se il testo eccede le 2 righe.
- Il pattern è lo stesso già adottato in `scheda-film.js` (FASE 5.17 della 5.3) per la trama della scheda film.

#### Changed - Backend invia la descrizione completa senza troncamento
- `backend/FilmAPI/Services/ProgrammazioneService.cs`: rimosso il troncamento a 200 caratteri di `DescrizioneEstratto` (prima `Substring(0, 200) + "..."`). Ora il backend invia la `DescrizioneLunga` completa, delegando al frontend il troncamento visivo via CSS `line-clamp-2` e il toggle JS.

#### Root cause
- Il backend troncava `DescrizioneLunga` a 200 caratteri prima di inviarla come `descrizioneEstratto`, rendendo il testo sempre troppo corto per attivare il toggle "Continua a leggere" nel frontend. Il toggle funziona ma non appariva mai perché il testo non superava mai le 2 righe.

### Iterazione 5.4 - FASE 1 completata: caricamento non bloccante pagina /cinema

#### Fixed - Geolocalizzazione non blocca più il caricamento della lista cinema
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` (righe 92-101): `restoreUserLocationFromPreference()` e `loadCinemaList()` ora partono in parallelo invece che in sequenza nel listener `DOMContentLoaded`. La lista cinema viene mostrata subito dopo la risposta API, senza attendere `navigator.permissions.query()` e `navigator.geolocation.getCurrentPosition()`.
- Se la geolocalizzazione è disponibile (permesso `granted`), la lista viene ricaricata con i parametri `lat`/`lng` per mostrare le distanze. Il flusso manuale "Usa la mia posizione" / "Disattiva" resta invariato.

#### Root cause
- `navigator.permissions.query({ name: 'geolocation' })` impiega 1-3 secondi; `navigator.geolocation.getCurrentPosition()` ha un timeout di 10 secondi. Eseguite in sequenza prima di `loadCinemaList()`, bloccavano il render della pagina per 5+ secondi anche quando l'utente non aveva mai attivato l'ordinamento per distanza.

## 2026-05-24

### Iterazione 5.3 - FASE 5.19 completata: algoritmo featured films e layout index.html

#### Changed - Algoritmo selezione film in evidenza
- `home.js` `loadFeaturedFilms`: 3 chiamate API parallele (InCartellone + InArrivo + shows) invece di 2 generiche; `getShows` ora include `dateFrom: todayIso` con `pageSize: 300`
- `home.js` `buildFeaturedSelection(inCartellone, inArrivo, shows)`: nuova implementazione che separa i film per stato e compone fino a 3 InCartellone + fino a 2 InArrivo nella selezione finale, con riempimento incrociato se una categoria è vuota. Score calcolato sugli show entro 7 giorni
- `home.js` `renderHeroCard` e `renderCompactCard`: badge basati su `film.stato` invece dello score → "In Evidenza" per InCartellone, "In Arrivo" per InArrivo

#### Changed - Layout index.html e nuovi stili CSS
- `index.html`: `#featured-grid` da `grid lg:grid-cols-3` a `flex flex-col`; card compatte in `grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4`
- `styles.css`: nuove classi `.featured-hero-card` (responsive heights), `.featured-side-card` (responsive heights), `.animate-cinematic-pan` (keyframe scala 1.25), blur fill background su hero

#### Added - Hero cinematico con blur fill
- `home.js`: riempimento blur dello sfondo per la hero card (`blur-2xl opacity-40 animate-cinematic-pan`) per eliminare barre nere su immagini non 16:9

#### Verified

### Iterazione 5.3 - FASE 5.18 completata: migrazione .NET 9 → .NET 10 (Percorso A)

#### Changed - TFM `net10.0` su 4 progetti senza upgrade package
- `backend/FilmAPI/FilmAPI.csproj`, `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`, `frontend/CineBase.Web/CineBase.Web.csproj`, `tests/backend/FilmAPI.Tests.csproj`: `net9.0` → `net10.0`
- Pomelo 9.0.0 + EF Core 9.0.11 conservati: compatibili con runtime .NET 10 per forward compatibility

#### Fixed - CS0433 `Program` ambiguo
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: `WebApplicationFactory<Program>` → `WebApplicationFactory<FilmDbContext>` per risolvere l'ambiguità tra `Program` di CineBase.Web e FilmAPI

#### Fixed - Warning CS8602 con null check espliciti
- `backend/FilmAPI/Services/SeatHoldService.cs`: `show.Sala!.IsAttiva` / `show.Film!.Stato` → null check con `InvalidOperationException` descrittiva (approccio preferibile al `!`)

#### Added - Documento strategia migrazione
- `docs/project/dev_iteration/5.3/MigrazioneDotNet9To10.md`: dettaglio Percorso A, problematica CS0433, gestione warning, strategia futura per Percorso B (Pomelo 10)

#### Verified
- `dotnet build --verbosity minimal`: **0 Warning, 0 Error**
- `dotnet test tests/backend`: **566/566 PASS** su runtime `net10.0`

### Iterazione 5.3 - FASE 5.17 completata: fix UX trama espandibile, favicon, paginazione account, search icon admin

#### Added - Trama espandibile nella scheda film
- `scheda-film.html`: container descrizione con `#description-collapsed` (line-clamp-4) e `#description-expanded` (senza clamp), pulsante `#toggle-description`
- `scheda-film.js`: toggle "Continua a leggere..." / "Mostra meno" per testi >300 caratteri, usando `textContent` (nessun `innerHTML`)

#### Added - Favicon personalizzato
- `wwwroot/favicon.svg`: icona ciak stilizzata in stile brand (gold `#f5a623` su sfondo dark)
- 28 shell HTML: aggiunto `<link rel="icon" href="/favicon.svg" type="image/svg+xml">` in `<head>`

#### Confirmed - Paginazione account già presente
- `profilo.html`: `ordini-pagination` e `biglietti-pagination` con controlli Precedente/Successiva
- `profilo.js`: `PROFILE_PAGE_SIZE=5`, `renderOrdini()` e `renderBiglietti()` già paginati per data decrescente

#### Fixed - Icona lente admin
- `films.html`, `registi.html`, `cinemas.html`: `px-4` → `pl-10 pr-4` sugli input di ricerca, per evitare sovrapposizione con l'icona `fa-magnifying-glass` `absolute left-3`

#### Verified
- `dotnet test tests/backend`: **566/566 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test`: **47/47 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

### Iterazione 5.3 - FASE 5.16 completata: hardening transizione FuoriCartellone

#### Added - Blocco operativo film fuori cartellone
- `ShowService.CreateAsync/UpdateAsync/PlanShowsAsync`: bloccano operazioni su film FuoriCartellone → 400
- `SeatHoldService.GetSeatMapAsync/CreateHoldAsync`: bloccano seat map e hold → 410 Gone
- `FilmService.UpdateAsync`: quando stato → FuoriCartellone con show futuri, restituisce eccezione `SHOW_ATTIVI|{N}|...` se `ForceFuoriCartellone` non è true
- `FilmService.GetShowCountAsync`: nuovo metodo (ShowFuturi, ShowTotali, HasBiglietti)
- `IFilmService.GetShowCountAsync`: nuovo metodo interfaccia
- `FilmUpdateDTO.ForceFuoriCartellone`: nuovo campo bool
- `FilmShowCountDTO`: nuovo DTO

#### Added - Endpoint e 409
- `FilmsEndpoints.MapGet("/{id}/show-count")`: conteggio show per film, PowerUserOrAdmin
- `FilmsEndpoints.MapPut`: catch `SHOW_ATTIVI|` → 409 Conflict con `{ codice, showFuturi, showTotali, hasBiglietti }`
- `ShowsEndpoints`: catch `"film non è più in cartellone"` → 400 (when filter aggiunto)

#### Added - Frontend modale conferma
- `films.html`: modale `#fuori-cartellone-confirm-modal` con icona warning, messaggio dinamico, pulsanti Annulla/Conferma
- `films.js`: intercetta 409 → mostra modale con conteggio show; re-invio con `forceFuoriCartellone: true`; ripristino dropdown su annulla
- `api.js`: `getFilmShowCount(filmId)`

#### Added - Test
- `FilmIntegrationTests.cs`: 6 nuovi test (FI10-FI15) — 409 con show, force procede, no show immediato, create bloccato, show-count, protezione auth

#### Verified
- `dotnet test tests/backend`: **566/566 PASS, 0 FAIL, 0 SKIP** (6 nuovi)
- `npx playwright test`: **47/47 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - FASE 5.15 completata: test automatici per FASE 5.13–5.14

#### Added - RegistaIntegrationTests (RG1-RG9)
- `tests/backend/Integration/RegistaIntegrationTests.cs`: 9 test — filtro InCartellone (RG1), sort recenti (RG2), sort nome_az (RG3), sort piu_film (RG4), filmStato+sort combinati (RG5), search+filmStato combinati (RG6), film list modale (RG7), FilmCount server-side (RG8), nessun regista InCartellone (RG9)

#### Added - Playwright test registi filter/sort/modal
- `tests/frontend/browser-audit.spec.cjs`: nuovo test `admin registi supports default InCartellone filter, sort dropdown, search and film list modal` — verifica dropdown default `cartellone`, ordinamenti (nome_az/piu_film/recenti), search combinata, modale elenco film

#### Changed - Matrix estesa
- `tests/frontend/browser-audit.matrix.cjs`: `/admin/registi` 11 stati (+6), `/admin` 7 stati (+4); copertura 100% su tutte le 30 route

#### Verified
- `dotnet test tests/backend`: **560/560 PASS, 0 FAIL, 0 SKIP** (9 nuovi)
- `npx playwright test`: **47/47 PASS, 0 FAIL, 0 SKIP** (1 nuovo)
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

### Iterazione 5.3 - FASE 5.14 completata: dashboard admin — fix icone, grafici incassi e classifica film

#### Added - Backend DashboardStatsService
- `backend/FilmAPI/DTO/DashboardStatsDTO.cs`: `DashboardRevenueSummaryDTO`, `DashboardRevenueTrendPointDTO`, `DashboardTopFilmDTO`
- `backend/FilmAPI/Services/IDashboardStatsService.cs` + `DashboardStatsService.cs`: `GetRevenueSummaryAsync` (5 periodi con delta %), `GetRevenueTrendAsync` (mensile/settimanale con cumulato, mese in corso incluso), `GetTopFilmsByRevenueAsync` (top 10)
- `backend/FilmAPI/Endpoints/DashboardStatsEndpoints.cs`: `GET /admin/dashboard/revenue-summary`, `revenue-trend`, `top-films` (PowerUserOrAdmin)
- Calcoli UTC su `PaidAtUtc` con confini `[startUtc, endUtc)`

#### Fixed - Icone dashboard
- `dashboard.html`: `bg-brand-amber` → `bg-amber-600`, `bg-brand-purple` → `bg-purple-600`

#### Added - Frontend sezione incassi
- Chart.js 4.4.9 + chartjs-plugin-zoom 2.2.0 + hammerjs installati e copiati in vendor
- `dashboard.html`: 5 card incasso (corrente+precedente+delta %), canvas grafico barre+linea cumulativa con zoom/pan, selettore cinema, classifica film top 10, pulsanti export PNG/CSV, tooltip info al click, pannello help scorciatoie
- `dashboard.js`: `populateCinemaFilter`, `formatEuro`, `renderRevenueChart` (Chart.js + zoom plugin, pan Shift), `resetChartZoom`, `exportChartPng`, `exportChartCsv`, `renderTopFilms`, `loadRevenueData`/`loadRevenueSummaryAndTrend`/`loadTopFilms` (dropdown indipendenti)
- `api.js`: `getRevenueSummary`, `getRevenueTrend`, `getTopFilms`

#### Bugfix/migliorie post-commit
- Nome variabile: `canvas` → `chartWrap` (ReferenceError)
- Periodo classifica non ricarica più grafico incassi (dropdown indipendenti)
- Tooltip: da `group-hover` a click + listener JS
- Pan: da Ctrl a Shift (conflitto zoom browser)
- Label settimane: da `Wdd/MM` a range `"5-11 gen"`, cross-month: `"26 gen - 1 feb"`
- Mese in corso: ora visibile con "(in corso)"
- Pannello help scorciatoie (zoom, pan, export desktop/mobile)
- Guardrail FE16/FE17: rimosso `style=` inline e `.style.` da JS, `innerHTML =` sostituito

#### Added - Test
- `DashboardStatsIntegrationTests.cs`: 10 test (DS1-DS10) — summary zero, totali, filtro cinema, delta, trend mensile/settimanale, cumulativo, top 10, filtro periodo, anonimo
- Playwright: mock `revenue-summary`/`revenue-trend`/`top-films`, test dashboard esteso con card, chart, classifica e cambio periodo

#### Verified
- `dotnet test tests/backend`: **551/551 PASS, 0 FAIL, 0 SKIP** (10 nuovi)
- `npx playwright test`: **46/46 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - FASE 5.13 completata: riorganizzazione pagina admin registi

#### Added - Backend model e migrazione
- `backend/FilmAPI/Model/Regista.cs`: nuovo campo `CreatedAtUtc` (DateTime, default `UtcNow`)
- `backend/FilmAPI/Model/PlatformSettings.cs`: nuovo campo `RegistiRecentiGiorni` (int, default 30)
- `backend/FilmAPI/Migrations/*_AddRegistaCreatedAtUtcAndRecentiGiorni.cs`: migration schema + SQL backfill (CreatedAtUtc = -90 giorni per registi esistenti)

#### Changed - Backend service e endpoint
- `backend/FilmAPI/Services/RegistaService.cs`: `GetPagedAsync` accetta `sort` e `filmStato`; mapping `sort` a `OrderBy` (`recenti`→`CreatedAtUtc` desc, `nome_az`→`Cognome+Nome`, `piu_film`→`Films.Count` desc); `filmStato` filtra via `EXISTS` subquery; `FilmCount` calcolato in tutti i mapping DTO; `CreateAsync` imposta `CreatedAtUtc=UtcNow`; `GetFilmsByRegistaIdAsync` include `Stato` nel DTO
- `backend/FilmAPI/Endpoints/RegistiEndpoints.cs`: query params `sort` e `filmStato` su `GET /registi`
- `backend/FilmAPI/DTO/RegistaDTO.cs`: nuovo campo `FilmCount`
- `backend/FilmAPI/Data/DataSeeder.cs`: `SeedPlatformSettingsAsync` include `RegistiRecentiGiorni = 30`
- `backend/scripts/FilmApiSeeder/Program.cs`: `GetOrCreateDirectorAsync` valorizza `CreatedAtUtc = UtcNow` sui registi creati

#### Changed - Frontend
- `registi.html`: dropdown `#registi-sort` con id e `value` (`cartellone`/`recenti`/`nome_az`/`piu_film`); opzione "In cartellone" come default (selected); nuovo modale `#regista-films-modal` con tabella (Titolo, Anno, Stato)
- `registi.js`: wiring dropdown `change` → `loadRegisti`; `getCurrentSort()`; se `cartellone` invia `filmStato=InCartellone` senza `sort`; altrimenti invia `sort=value` senza `filmStato`; search combinata con sort/filtro attivi; `filmCount` da DTO (non più calcolato client-side); `showRegistaFilms` per modale elenco film con badge stato colorato; rimossa dependency da `allFilms`
- `api.js`: `getRegisti` forwarda `sort` e `filmStato`; `getRegistaFilms(id)` (nuovo, usa endpoint `/registi/{id}/films`)

#### Changed - Test mock Playwright
- `tests/frontend/browser-audit.spec.cjs`: `filterRegisti` gestisce `filmStato` (filtro film con stato specifico) e `sort` (ordinamento cognome+nome, recenti, piu_film); rotta `GET /registi` riconosce `sort`/`filmStato`; nuova rotta mock `GET /registi/{id}/films`; test registi admin aggiornato con `selectOption('#registi-sort', 'nome_az')` dopo creazione

#### Verified
- `dotnet test tests/backend`: **541/541 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test`: **46/46 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - Pianificazione FASE 5.13–5.15: registi, dashboard incassi e test

#### Pianificazione completata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: aggiunte 3 nuove fasi (5.13–5.15) con Scopo, Analisi, Attività, Criteri e File modificati:
  - **FASE 5.13** — Riorganizzazione `/admin/registi`: filtro InCartellone come default, dropdown ordinamento funzionante (con `sort` backend), nuovo campo `CreatedAtUtc` su `Regista` con migrazione, parametro `RegistiRecentiGiorni` in `PlatformSettings`, modale popup elenco film, `FilmCount` server-side.
  - **FASE 5.14** — Dashboard admin incassi: fix icone Registi/Proiezioni (`bg-brand-amber`/`bg-brand-purple` non validi), 6 card incasso (corrente+precedente con delta %), grafico Chart.js mensile/settimanale con cumulato, selettore cinema, classifica film top 10, nuovo `DashboardStatsService` backend con calcoli UTC.
  - **FASE 5.15** — Test automatici: `RegistaIntegrationTests` (RG1-RG9) + `DashboardStatsIntegrationTests` (DS1-DS10) + 2 Playwright + matrix.
- `docs/project/status.md`: tabella stato aggiornata con le 3 nuove fasi pianificate (5.13–5.15)

### Iterazione 5.3 - FASE 5.12 completata: hardening flag IsAttiva su Sala

#### Added - Blocco operativo sale disabilitate
- `backend/FilmAPI/Services/ShowService.cs`: controlli `sala.IsAttiva` in `CreateAsync` (→400), `UpdateAsync` (quando cambia SalaId →400), `PlanShowsAsync` (conflitto batch)
- `backend/FilmAPI/Services/SeatHoldService.cs`: controlli `sala.IsAttiva` in `GetSeatMapAsync` e `CreateHoldAsync` (→410 Gone)
- `backend/FilmAPI/Services/ProgrammazioneService.cs`: filtri `sala.IsAttiva` in `GetFilmSchedaAsync` e `GetCinemaScheduleAsync`
- `backend/FilmAPI/Services/SalaService.cs`: `GetShowCountAsync` (conteggio show futuri/totali/biglietti); warning log in `UpdateAsync`

#### Added - Nuovo endpoint e DTO
- `backend/FilmAPI/Endpoints/SaleEndpoints.cs`: `GET /sale/{salaId}/show-count` (AdminOrPowerUser)
- `backend/FilmAPI/DTO/SalaDTO.cs`: nuovo `SalaShowCountDTO` con `ShowFuturi`, `ShowTotali`, `HasBiglietti`
- `backend/FilmAPI/DTO/ShowDTO.cs`: nuovo campo `SalaIsAttiva`

#### Changed - Mapping HTTP errori
- `CheckoutEndpoints.cs`: "non è più attiva" → 410 Gone (seat map e hold)
- `ShowsEndpoints.cs`: "sala non è attiva" → 400 BadRequest (create/update)

#### Added - Frontend disabilitazione sale
- `frontend/CineBase.Web/wwwroot/sale.html`: modale `#disable-confirm-modal` con conteggio show e descrizione conseguenze
- `frontend/CineBase.Web/wwwroot/js/pages/sale.js`: `submitSalaForm`, `showDisableConfirmationModal`, `closeDisableConfirmModal`, badge stato
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: `createSalaNameCell` con icona warning amber su show in sale disabilitate
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getSalaShowCount(salaId)`

#### Added - Test automatici
- `tests/backend/Integration/SalaIntegrationTests.cs`: 8 nuovi test (S24-S31):
  - S24: show-count conteggio
  - S25: show-count sala inesistente → 400
  - S26: create show in sala disabilitata → 400
  - S27: seat map show in sala disabilitata → 410
  - S28: create hold show in sala disabilitata → 410
  - S29: disabilita sala con show futuri → OK
  - S30: riattiva sala → OK
  - S31: scheda film filtra show in sale disabilitate
- `tests/frontend/browser-audit.spec.cjs`: mock estesi (`salaIsAttiva`, show-count route) + nuovo test sala disable
- `tests/frontend/browser-audit.matrix.cjs`: nuovo test name + stato

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **541/541 PASS, 0 FAIL, 0 SKIP** (8 nuovi)
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs`: **46/46 PASS, 0 FAIL, 0 SKIP** (1 nuovo)

### Iterazione 5.3 - FASE 5.11 completata: test automatici per FASE 5.6–5.10

#### Added - Nuovi test backend (22 test)
- `tests/backend/Integration/FilmIntegrationTests.cs`: 9 test (FI1-FI9) — filtro stato, create/update con `Stato`, default `InArrivo`, auto-transizione `InArrivo→InCartellone`, duplicate `TmdbId` → 409
- `tests/backend/Integration/TmdbIntegrationTests.cs`: 11 test (TM1-TM7d) — search con risultati, validazione query, import con metadati, duplicate 409, RBAC (401/403/201), preview dettaglio
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: 2 nuovi test (PG23-PG24) — `tab=uscita` solo `InUscita`, `tab=tutti` esclude `FuoriCartellone`

#### Changed - Validazione TmdbId in CRUD film
- `backend/FilmAPI/Services/FilmService.cs`: `CreateAsync` ora controlla `TmdbId` duplicato con `FirstOrDefaultAsync` → throw `InvalidOperationException`
- `backend/FilmAPI/Endpoints/FilmsEndpoints.cs`: `POST /films` catch `InvalidOperationException` con `when` filter "già presente" → `Results.Conflict(409)`

#### Changed - Test factory per mock TMDB
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: aggiunta `FakeTmdbImportService` (implementa `ITmdbImportService` con dati fake per 3 film); `CanonicalApiPathPrefixHandler` include `/tmdb`; `TMDB_BEARER_TOKEN` mockato

#### Added - Playwright test estesi
- `tests/frontend/browser-audit.spec.cjs`: mock `stato`/`tmdbId` nei film; `GET /films?stato=` support; rotte TMDB mock (search, movie preview, import); 4 nuovi test browser
- `tests/frontend/browser-audit.matrix.cjs`: 6 nuovi gruppi di stati (status filter, form fields, TMDB import, regista delete blocked, film dropdown, scheda film scroll)

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **533/533 PASS, 0 FAIL, 0 SKIP** (22 nuovi, 0 regressioni)

### Iterazione 5.3 - FASE 5.10 completata: Import film da TMDB con modale ricerca autocomplete

#### Added - Backend import TMDB
- `backend/FilmAPI/Services/TmdbClient.cs`: spostato da `FilmApiSeeder` a `FilmAPI.Services` con DTO pubblici; aggiunto `SearchMoviesAsync(query)` per la ricerca admin (restituisce fino a 10 risultati); `MovieTarget` reso record pubblico
- `backend/FilmAPI/Services/TmdbImportService.cs`: servizio con `SearchAsync(query)` (cache 60s), `GetPreviewAsync(tmdbId)` (dettagli completi) e `ImportAsync(tmdbId)` (crea film con regista, categorie mappate, metadati)
- `backend/FilmAPI/Endpoints/TmdbEndpoints.cs`: `GET /api/tmdb/search?query=` (AdminOrPowerUser, min 2 caratteri), `GET /api/tmdb/movie/{tmdbId}` (preview dettaglio), `POST /api/tmdb/import/{tmdbId}` (crea film, 409 se duplicato, 400 se dati incompleti)
- Mappatura generi TMDB→categorie duplicata da `SeedCatalog` mantenendo coerenza
- Gestione regista: split nome/cognome, lookup o creazione con nazionalità da `place_of_birth`
- `TmdbAvailability`: record singleton - se `TMDB_BEARER_TOKEN` mancante, endpoint restituiscono `503`
- Sempre registrato `TmdbClient` in DI (anche con token vuoto per evitare errori DI); token mancante gestito via `TmdbAvailability` negli endpoint

#### Changed - Seeder riallineato
- `backend/scripts/FilmApiSeeder/Program.cs`: usa `TmdbClient` da `FilmAPI.Services` (già aveva `using FilmAPI.Services`)
- `backend/scripts/FilmApiSeeder/SeedCatalog.cs`: rimosso `MovieTarget` locale, usa il record pubblico da `FilmAPI.Services`
- `backend/scripts/FilmApiSeeder/TmdbClient.cs`: eliminato (spostato in FilmAPI)

#### Added - Frontend modale import TMDB
- `frontend/CineBase.Web/wwwroot/films.html`: pulsante "Importa da TMDB" accanto a "Aggiungi Film"; modale con input search, dropdown risultati (max 10, poster thumbnail + titolo + anno), area preview (poster grande, titolo, regista, trama, cast, generi, durata), pulsanti Annulla/Importa
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`: `setupTmdbImport()` con debounce 300ms su input search, render risultati DOM-safe, click risultato → preview dettaglio (fetch `GET /tmdb/movie/{id}`), import one-click con loading state e gestione errori (503/409/generico)
- `frontend/CineBase.Web/wwwroot/js/api.js`: `searchTmdb(query)`, `getTmdbMovie(tmdbId)`, `importTmdb(tmdbId)`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **511/511 PASS, 0 FAIL, 0 SKIP** (nessuna regressione, tutti i guardrail FE16/FE17/FE13 passano)

### Iterazione 5.3 - FASE 5.9 completata: dropdown film /admin/shows, dashboard e regista delete

#### Added - Dropdown film filtrano InCartellone + toggle InArrivo
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getFilms` supporta `stato` query param
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: `loadFilms()` chiama `getFilms({ pageSize: 500, stato: 'InCartellone' })` di default; checkbox `#show-coming-soon` ricarica senza filtro per includere `InArrivo`; `populateFilmFilter` rimosso da `setupFilters()` (ora gestito in `loadFilms()`)
- `frontend/CineBase.Web/wwwroot/shows.html`: aggiunto checkbox `#show-coming-soon` "Mostra anche In arrivo" sotto il dropdown `filter-film`

#### Changed - Dashboard admin con contatori per stato
- `frontend/CineBase.Web/wwwroot/dashboard.html`: rimpiazzato singolo "Film" con 3 card (`In cartellone`, `In arrivo`, `Fuori cartellone`); card "Show" → "Proiezioni Oggi" (conta show odierni non totali); grid `lg:grid-cols-3` (6 card)
- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js`: calcola contatori `InCartellone`/`InArrivo`/`FuoriCartellone` dai film; `stat-screenings` ora conta show con data odierna

#### Fixed - Regista delete con messaggio esplicito
- `backend/FilmAPI/Services/RegistaService.cs`: `DeleteAsync` ora conta i film associati prima della rimozione; se > 0, lancia `InvalidOperationException` con "Impossibile eliminare: ci sono {N} film associati..."
- `backend/FilmAPI/Endpoints/RegistiEndpoints.cs`: `DELETE /{id}` cattura `InvalidOperationException` e restituisce `400 Bad Request`
- `tests/backend/Integration/ApiIntegrationTests.cs`: `E1` aggiornato: verifica `400 BadRequest` con "2 film associati" (non più `500 InternalServerError`)

#### Added - Test automatici
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`:
  - `FE20_AdminShowsShell_HasFilmDropdownAndComingSoonToggle`: verifica presenza di `#show-film`, `#filter-film`, `#show-coming-soon` e label
  - `FE21_AdminDashboard_HasFilmStatusCounters`: verifica `#stat-in-cartellone`, `#stat-in-arrivo`, `#stat-fuori-cartellone` e "Proiezioni Oggi"

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **511/511 PASS, 0 FAIL, 0 SKIP**
- `dotnet test --filter "FrontendHostedSmokeTests"`: **37/37 PASS**

### Iterazione 5.3 - FASE 5.8 completata: frontend admin films con colonna stato, filtro e nuovi campi form

#### Added - Colonna Stato con badge colorato, filtro stato, 3 nuovi campi form
- `frontend/CineBase.Web/wwwroot/films.html`:
  - Stats grid: contatori per `InCartellone`, `InArrivo`, `FuoriCartellone` (più Totale)
  - Filtro: dropdown `#stato-filter` con opzioni "In cartellone" (default), "In arrivo", "Fuori cartellone", "Tutti"
  - Tabella: colonna "Stato" con badge colorato (verde `InCartellone`, azzurro `InArrivo`, grigio `FuoriCartellone`)
  - Form: `DescrizioneLunga` (textarea), `CastText` (textarea), `DataRilascio` (date input), dropdown `Stato`
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`:
  - `getFilteredFilms()`: filtro client-side per `stato`
  - `createStatoCell()`: rendering badge per i tre stati
  - `updateStats()`: contatori per `InArrivo`, `InCartellone`, `FuoriCartellone` + Totale
  - `openModal()`: default `Stato = InArrivo`
  - `editFilm()`: popola `Stato`, `DataRilascio`, `DescrizioneLunga`, `CastText`
  - `setupFormSubmit()`: include `stato`, `dataRilascio`, `descrizioneLunga`, `castText` in payload

#### Fixed - FE13 aggiornato con nuovi label stat
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: `FE13` verifica ora "In cartellone", "In arrivo", "Fuori cartellone" invece dei vecchi "In uscita", "Con trailer", "Categorie attive"

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **509/509 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - FASE 5.7 completata: programmazione pubblica con FilmStatus

#### Changed - Programmazione pubblica ora usa FilmStatus al posto dell'euristica sulle date
- `backend/FilmAPI/Services/ProgrammazioneService.cs`:
  - Query principale filtra `FuoriCartellone` con `.Where(f => f.Stato != FilmStatus.FuoriCartellone)`
  - Tab `uscita`: `isInUscita` ora deriva da `film.Stato == FilmStatus.InArrivo` invece dell'euristica `DataRilascio tra oggi e oggi+14gg && nessuno show`
  - Tab `evidenza`: aggiunto `&& film.Stato == FilmStatus.InCartellone` come safety net
  - Tab `tutti`: semplificato a `true` (la query principale già esclude `FuoriCartellone`)
  - Rimosse variabili `today` e `todayPlus14` non più utilizzate nella logica di filtraggio
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: seed PG3 (`SeedUpcomingFilmsAsync`) ora imposta esplicitamente `Stato = FilmStatus.InArrivo`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **509/509 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - FASE 5.6 completata: modello FilmStatus, migrazione, DTO e servizio backend

#### Added - Enum FilmStatus e colonna TmdbId
- `backend/FilmAPI/Model/FilmStatus.cs`: nuovo enum `InArrivo = 0, InCartellone = 1, FuoriCartellone = 2`
- `backend/FilmAPI/Model/Film.cs`: aggiunti `Stato` (default `InCartellone` per retrocompatibilità) e `TmdbId` (int?, indice univoco con filtro `NOT NULL`)
- `backend/FilmAPI/Data/FilmDbContext.cs`: indice univoco su `TmdbId`
- `backend/FilmAPI/Migrations/20260523182615_AddFilmStatusAndTmdbId.cs`: migration schema + SQL backfill (film con `DataRilascio` futura senza show → `InArrivo`; resto → `InCartellone`)

#### Changed - DTO e servizio film con filtro per stato
- `backend/FilmAPI/DTO/FilmDTO.cs`: `FilmDTO` espone `Stato` (string) e `TmdbId` (int?); `FilmCreateDTO`/`FilmUpdateDTO` accettano `Stato` e `TmdbId` opzionali
- `backend/FilmAPI/Services/IFilmService.cs`: `GetAllAsync` e `GetPagedAsync` accettano `FilmStatus? stato` opzionale
- `backend/FilmAPI/Services/FilmService.cs`: filtro `WHERE Stato == stato`; `CreateAsync` imposta default `InArrivo`; `UpdateAsync` modifica `Stato` e `TmdbId`; tutti i mapping DTO includono `Stato` e `TmdbId`
- `backend/FilmAPI/Endpoints/FilmsEndpoints.cs`: `GET /films` accetta `?stato=InArrivo|InCartellone|FuoriCartellone`; helper `ParseFilmStatus` ignora valori non validi

#### Changed - Auto-transizione e seeder
- `backend/FilmAPI/Services/ShowService.cs`: `CreateAsync` e `PlanShowsAsync` promuovono automaticamente il film da `InArrivo` a `InCartellone` alla creazione del primo show
- `backend/scripts/FilmApiSeeder/Program.cs`: `UpsertFilmsAsync` valorizza `film.TmdbId = details.Id` e `film.Stato = FilmStatus.InCartellone`; `PrepareComingSoonFilmsAsync` imposta `film.Stato = FilmStatus.InArrivo` per i film "in uscita" senza show

#### Fixed - Test SH24/SH25 aggiornati (regressione FASE 5.5)
- `tests/backend/Integration/ShowIntegrationTests.cs`: `SH24_GetShowsByDate_FiltersByDate` e `SH25_GetShowsByDate_NoResultsForDifferentDate` usavano `?date=` (ignorato dopo FASE 5.5) → ora usano `?dateFrom=`/`?dateTo=`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **509/509 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - Pianificazione FASE 5.6–5.12: ciclo di vita film, import TMDB e hardening sale

#### Pianificazione completata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: la precedente FASE 5.6 è stata scomposta in 7 fasi distinte (5.6–5.12), ciascuna con Scopo, Contesto, Attività numerate, Criteri di accettazione e tabella File modificati, per un totale di ~100 task pianificati:
  - **FASE 5.6** — Modello `FilmStatus` (InArrivo/InCartellone/FuoriCartellone), colonna `TmdbId`, migrazione backfill, DTO, `FilmService` con `?stato=`, auto-transizione `InArrivo→InCartellone`
  - **FASE 5.7** — Programmazione pubblica: tab `uscita` → `InArrivo`; tab `tutti` esclude `FuoriCartellone`
  - **FASE 5.8** — Frontend `/admin/films`: colonna stato con badge, filtro, 3 nuovi campi form (`DescrizioneLunga`, `CastText`, `DataRilascio`)
  - **FASE 5.9** — Dropdown `/admin/shows` filtrano `InCartellone` + toggle `InArrivo`; fix pulsante "Vai agli show"; dashboard contatori; seeder `--film-status` e `TmdbId`; messaggio esplicito eliminazione regista con film associati
  - **FASE 5.10** — Import TMDB: `TmdbClient` in FilmAPI, endpoint `GET /api/tmdb/search` e `POST /api/tmdb/import/{id}`, modale con autocomplete e preview
  - **FASE 5.11** — Test: `FilmIntegrationTests` (9 test), `TmdbIntegrationTests` (8 test), programmazione, Playwright mock estesi, matrix aggiornata
  - **FASE 5.12** — Hardening `IsAttiva` su Sala: blocco show/prenotazioni in sale disabilitate, modale conferma, badge stato, icona warning show; ~17 task + 6 test pianificati
- `docs/project/status.md`: tabella stato aggiornata con le 7 nuove fasi pianificate

#### Added - Fix pulsante "Vai agli show" su scheda film
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: il pulsante `#go-to-shows-btn` tenta `scrollIntoView` su `#shows-section` che ha `display: none` quando non ci sono show — nessun effetto. Fix: cerca la prima sezione visibile tra `#shows-section`, `#no-shows-state`, `#no-cinema-warning`, `#date-rail-container` e scrolla a quella
- `frontend/CineBase.Web/wwwroot/scheda-film.html`: aggiunto `type="button"` al pulsante

### Iterazione 5.3 - FASE 5.5 completata: fix paginazione `/admin/shows` con range date e default da oggi

#### Changed - Paginazione e filtro date a range (dateFrom/dateTo)
- `backend/FilmAPI/Services/IShowService.cs`, `ShowService.cs`: `GetPagedAsync` ora accetta `dateFrom`/`dateTo` (ciascuno opzionale) invece del singolo `date`; `>= dateFrom` e `< dateTo+1` indipendenti
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: query params `dateFrom`/`dateTo` al posto di `date` nel `GET /shows`
- `frontend/CineBase.Web/wwwroot/shows.html`: sostituito input singolo "Data" con "Data Da" + "Data A"; griglia filtri da `lg:grid-cols-4` a `lg:grid-cols-5`
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getShows` invia `dateFrom`/`dateTo` invece di `date`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: `setupFilters()` pre-popola `filter-date-from` con data odierna; `loadShows()` e `loadShowsForAuthorizedCinemas()` leggono e inviano `dateFrom`/`dateTo`
- `tests/frontend/browser-audit.spec.cjs`: `filterShows` mock aggiornato per `dateFrom`/`dateTo`

#### Fixed - Rimozione `innerHTML` da `settings.js`
- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`: rimosso uso di `innerHTML =` per lo stato di salvataggio del pulsante; ora usa `createElement('i')` + `appendChild` + `createTextNode`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **509/509 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - FASE 5.4 completata: pagina impostazioni piattaforma con parametri globali configurabili

#### Added - Modello dati e backend PlatformSettings
- `backend/FilmAPI/Model/PlatformSettings.cs`: nuova entità singleton con `DefaultBaseTicketPrice`, `DefaultBufferMinutes`, `VipSurchargePercent`, `AccessDiscountPercent`, `UpdatedAtUtc`
- `backend/FilmAPI/Data/FilmDbContext.cs`: aggiunto `DbSet<PlatformSettings>`
- `backend/FilmAPI/Services/PlatformSettingsService.cs`: `IPlatformSettingsService` con `GetAsync()` e `UpdateAsync()`
- `backend/FilmAPI/Endpoints/AdminSettingsEndpoints.cs`: `GET /api/admin/settings` (AdminOnly) e `PUT /api/admin/settings` (AdminOnly) con validazione
- `backend/FilmAPI/Data/DataSeeder.cs`: `SeedPlatformSettingsAsync` crea riga default (Id=1) al primo avvio, rispettando `DEFAULT_TICKET_PRICE` da env
- Migrazione EF `AddPlatformSettings` creata e applicata al database

#### Changed - Pricing reso configurabile dalle impostazioni
- `backend/FilmAPI/Services/ShowSeatPricingPolicy.cs`: `BuildDefaults`, `BuildDefaultForCategory`, `BuildResolvedPriceMap` ora accettano `vipPercent` e `accessPercent` come parametri configurabili (default 20%)
- `backend/FilmAPI/Services/ShowService.cs`: iniettato `IPlatformSettingsService`; `CreateAsync` e `PlanShowsAsync` usano `settings.DefaultBaseTicketPrice` invece di `10m` hardcoded; metodi privati `BuildSeatPricesToPersist` e `BuildDefaultSourceMap` propagano `vipPercent`/`accessPercent`

#### Added - Frontend pagina impostazioni
- `frontend/CineBase.Web/wwwroot/settings.html`: nuova pagina admin `/admin/settings` con form per prezzo base default, buffer planner, sovrapprezzo VIP e sconto Access
- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`: logica pagina con load/save via API, validazione client-side e toast di feedback
- `frontend/CineBase.Web/Program.cs`: registrata route `/admin/settings` → `settings.html`, aggiunto `settings.html` ai legacy path bloccati
- `frontend/CineBase.Web/wwwroot/js/routes.js`: aggiunta `ADMIN_SETTINGS` con canonical `/admin/settings`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: `ADMIN_SETTINGS` richiede ruolo `admin`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunta `ADMIN_SETTINGS` agli `adminShellRouteNames`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: l'icona ingranaggio in fondo alla sidebar ora punta a `/admin/settings` (con `data-admin-roles="admin"`); aggiunto path e PAGE_TITLES
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunti `getSettings()` e `updateSettings()`

#### Changed - Planner show usa i default da impostazioni
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: `openPlanModal` ora popola buffer, prezzo base, VIP% e Access% dai valori di `PlatformSettings` caricati all'avvio; aggiunta `loadPlanSettings()` chiamata in `DOMContentLoaded`

#### Added - Test automatici
- `tests/backend/Integration/SettingsIntegrationTests.cs`: 9 test (SET1-SET9) — GET default, PUT update, validazione input (prezzo negativo, buffer fuori range), RBAC (PowerUser→403, User→403, anonimo→401), persistenza valori dopo update
- `tests/frontend/browser-audit.spec.cjs`: aggiunto mock `state.settings` con route `GET/PUT /admin/settings`; nuovo test `admin settings page loads and saves platform configuration` — verifica render con valori default, compilazione form, salvataggio, toast successo e valori aggiornati
- `tests/frontend/browser-audit.matrix.cjs`: aggiunto `adminSettings` con stati `page-render` e `save-flow` su `/admin/settings` (importance `high`, coverage 100%)

#### Fixed - Spaziatura mobile menu tra Programmazione e Area Admin
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: `space-y-1` → `space-y-4` nel container navigazione mobile
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`: stesso fix
- `frontend/CineBase.Web/wwwroot/css/styles.css`: aggiunto `#mobile-menu .btn-outline-brand:not(.hidden), #mobile-menu .btn-gold:not(.hidden)` con `display: block; width: 100%` per forzare full-width su mobile

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~SettingsIntegrationTests"`: **9/9 PASS**
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: **passed** (`/admin/settings` 100% coverage)

### Iterazione 5.3 - FASE 5.2 completata: batch planner show multi-sala con occupancy, tooltip e cancellazione rapida

#### Added - Batch planner show multi-sala
- `frontend/CineBase.Web/wwwroot/shows.html`: nuovo modale "Pianifica Show" con selezione film, cinema, sale multiple (checkbox), range date, buffer, prezzo base, percentuali Vip/Access configurabili e griglia per-sala con slot ogni 10 minuti
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: logica completa del planner con `setupPlanModal`, `openPlanModal`, `loadPlanSale`, `renderPlanGrids`, `togglePlanSlot`, `submitPlan`; supporto per fasce orarie notturne che attraversano la mezzanotte (`buildPlanTimeSlots` con wrap-around); validazione sovrapposizione completa prima dell'inserimento; per-room pricing override (Platea/Galleria/Vip/Access)
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getShowsOccupancy` e `planBatchShows` per caricare occupancy esistente e inviare batch di pianificazione
- `backend/FilmAPI/DTO/ShowDTO.cs`: `ShowOccupancyDTO`, `OccupiedSlotDTO`, `BatchShowPlanRequestDTO`, `BatchShowEntryDTO`, `BatchShowPlanResultDTO`, `BatchShowConflictDTO`
- `backend/FilmAPI/Services/ShowService.cs`: `GetOccupancyAsync` (carica show esistenti per sala in un range di date) e `PlanShowsAsync` (batch insert con controllo sovrapposizione e ritorno created/conflicts)
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: `GET /shows/occupancy` e `POST /shows/batch`

#### Added - Tooltip film sugli slot occupati e cancellazione rapida dal planner
- `backend/FilmAPI/DTO/ShowDTO.cs`: `OccupiedSlotDTO` espone ora `FilmTitolo`
- `backend/FilmAPI/Services/ShowService.cs`: `GetOccupancyAsync` include `.Include(s => s.Film)` e popola il titolo nel DTO
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: `getExistingOccupant` trova lo show esistente che occupa una cella; gli slot occupati mostrano tooltip con titolo del film e orario (es. "Titolo Film (14:00-16:15)"); click su slot occupato apre modale di conferma in stile sito (`planner-confirm-modal`) per cancellare lo show e liberare lo slot, con refresh automatico della griglia
- `frontend/CineBase.Web/wwwroot/shows.html`: nuovo `planner-confirm-modal` con icona warning, messaggio dinamico e bottoni Annulla/Conferma in stile sito

#### Fixed - Timezone e orari nel planner e nelle CRUD
- `frontend/CineBase.Web/wwwroot/js/utils.js`: nuova `parseUtcDateTime` che appende `'Z'` alle stringhe ISO senza indicatore di timezone, forzando l'interpretazione UTC; `formatDate`, `formatTime` e `formatDateForInput` aggiornate per usare `parseUtcDateTime`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: modale edit popola il campo `datetime-local` correttamente usando `parseUtcDateTime(show.startAtUtc)` invece di `new Date()`, evitando lo shift di 2 ore in CEST
- Rimosso limite artificiale della mezzanotte nel planner (`isSlotOccupied` e `togglePlanSlot`): gli show possono ora attraversare la mezzanotte legittimamente (es. maratone cinema horror)

#### Added - Test automatici per FASE 5.1 e FASE 5.2
- `tests/backend/Integration/ShowIntegrationTests.cs`: 7 nuovi test per occupancy e batch planner:
  - `SH29_GetOccupancy_ReturnsOccupiedSlots` — verifica che `GET /shows/occupancy` restituisca slot occupati con titolo film, start e end UTC
  - `SH30_GetOccupancy_EmptyWhenNoShows` — verifica occupancy vuota quando non ci sono show nel range
  - `SH31_PlanShows_CreatesMultipleShows` — verifica batch insert multi-sala senza conflitti
  - `SH32_PlanShows_DetectsOverlapWithExisting` — verifica blocco sovrapposizione con show esistente
  - `SH33_PlanShows_DetectsInternalOverlap` — verifica blocco sovrapposizione interna nel batch
  - `SH34_PlanShows_RequiresAdminOrPowerUser` — verifica `401/403` per anonimi e utenti standard
  - `SH35_GetOccupancy_UnknownSala_ReturnsBadRequest` — verifica `400` per sala inesistente
- `tests/frontend/browser-audit.spec.cjs`: aggiunte route mock per `GET /shows/occupancy` e `POST /shows/batch` (con logica di sovrapposizione completa); 2 nuovi test Playwright:
  - `shows admin planner supports multi-sala grid, slot selection and batch submit` — apertura planner, selezione film/cinema/sala, griglia per-sala, click slot libero (gold), riepilogo, submit batch, verifica show in tabella
  - `films admin cover preview supports URL input, file preview and remove` — verifica pannello anteprima in "Aggiungi Film" (URL vuoto) e "Modifica Film" (URL popolato), preview live su input, sincronizzazione campo hidden, rimozione che svuota senza nascondere il pannello
- `tests/frontend/browser-audit.matrix.cjs`: aggiornata con `showsAdminPlanner` (stato `admin-planner-modal` su `/admin/shows`) e `filmsAdminCoverPreview` (stato `cover-preview` su `/admin/films`)

#### Fixed - Bug listener "Rimuovi copertina" in FASE 5.1
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`: il pulsante "Rimuovi copertina" funzionava solo quando l'anteprima era popolata da `updateCoverPreview(path)` (modifica film), ma non quando l'URL era digitato manualmente. Aggiunta `setupCoverRemoveButton()` che registra il listener click una sola volta all'avvio, rendendo il pulsante funzionante in entrambi i casi.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **500/500 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **39/39 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

### Iterazione 5.3 - FASE 5.3 completata: fix orari UTC su PDF, email e tutto il frontend

#### Fixed - ShowDateTimeFormatter ripristina conversione UTC → Europe/Rome
- `backend/FilmAPI/Services/ShowDateTimeFormatter.cs`: ripristinata conversione timezone per biglietti PDF ed email; il commento precedente "Show times are stored as cinema-local wall-clock" era sbagliato — il frontend converte già in UTC via `.toISOString()`. Risoluzione cross-platform: prova `Europe/Rome` (IANA/Linux), `W. Europe Standard Time` (Windows), fallback su ricerca per offset UTC+1 con DST.

#### Fixed - ~30 `new Date(campoUtc)` migrati a `parseUtcDateTime()` in 13 file JS
- Tutti i campi UTC dal backend venivano interpretati come ora locale da `new Date()`, causando uno shift di 2 ore in Italia (CEST). La funzione `parseUtcDateTime` in `utils.js` esisteva ma era usata solo in pochi file:
  - `esito-acquisto.js` — 2 occorrenze (order date, email sent date)
  - `pagamento.js` — 1 occorrenza (order date)
  - `home.js` — 3 occorrenze (featured shows filter, release date) — **BUG 3**
  - `dashboard.js` — 3 occorrenze (show date, isUpcoming, sorting)
  - `validazione-biglietti.js` — 3 occorrenze (startAtUtc ×2, validatoAtUtc)
  - `refund-review.js` — 2 occorrenze (showStartAtUtc)
  - `profilo.js` — 7 occorrenze (linkedAtUtc, lastLoginAtUtc, createdAtUtc, startAtUtc ×2, validatoAtUtc, passwordChangedAtUtc)
  - `my-cinemas.js` — `formatLocalTime()` → `parseUtcDateTime()`
  - `utenti.js` — `formatDate()` / `formatDateTime()` → `parseUtcDateTime()`
  - `programmazione.js` — `formatDateTimeLocal()` → `parseUtcDateTime()`
  - `scheda-film.js` — `formatLocalTime()` → `parseUtcDateTime()`
  - `shows.js` — 6 occorrenze (sorting, cancelledAtUtc, 4 confronti planner occupancy) — **BUG 2**

#### Fixed - Planner batch: confronto date locali vs UTC (BUG 2)
- `isSlotOccupied()`, `getExistingOccupant()`, `togglePlanSlot()`: le date occupancy dal backend venivano confrontate con slot locali usando `new Date()` (interpretazione locale), causando uno sfasamento di 2 ore nella griglia di occupazione. Ora usano `parseUtcDateTime()` per interpretare correttamente i valori UTC.

#### Fixed - Bug filtro 7 giorni su home (BUG 3)
- `home.js:63-64`: `new Date(show.startAtUtc)` interpretava come locale; ora `parseUtcDateTime()` garantisce confronto corretto con `new Date()` (ora corrente) e `next7Days`.

#### Fixed - `parseUtcDate` duplicato rimosso da `acquista.js` (ISSUE 5)
- Rimossa la funzione `parseUtcDate` locale identica a `parseUtcDateTime`; tutte le occorrenze (`scadeAtUtc`, `seatMap.startAtUtc`) migrate a `parseUtcDateTime`.

#### Fixed - Bug latente in `prepare-edge-deploy.mjs`
- `formatDateTime()` (codice morto, mai chiamata): `new Date(dateValue)` → ora usa il pattern `parseUtcDateTime` per forzare parsing UTC prima di formattare in `Europe/Rome`.

#### Fixed - Seed data test `TicketIntegrationTests.cs`
- `StartAtUtc = new DateTime(2026, 5, 12, 18, 15, 0, DateTimeKind.Utc)` (18:15 UTC = 20:15 Italy CEST); prima era `20:15` wall-clock con `Unspecified` kind. Assertion PDF invariata: `"Data e ora show: 12/05/2026 20:15"`.

#### Added - Test automatici per la fix UTC
- `tests/frontend/unit/parse-utc-datetime.test.cjs`: **10 suite di test** per `parseUtcDateTime` — parsing bare-ISO come UTC, regressione `new Date()` vs `parseUtcDateTime()`, tutti i campi UTC del backend reale
- `tests/frontend/browser-audit.spec.cjs`: nuovo test `utc date handling displays correct time across dashboard and profilo with bare UTC strings` — mocka API **senza suffisso Z** (simulazione fedele del backend) e verifica formattazione date su dashboard e profilo; helper `stripZ()` per convertire mock Z-suffixed → bare-ISO
- `tests/frontend/browser-audit.matrix.cjs`: aggiunto `utcDateHandling` con stati `utc-date-display` su `/admin` e `/account`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **500/500 PASS, 0 FAIL, 0 SKIP**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **40/40 PASS, 0 FAIL, 0 SKIP**
- `node tests/frontend/unit/parse-utc-datetime.test.cjs`: **10/10 PASS**
- `node tests/frontend/validate-browser-audit-matrix.cjs`: **passed**

---

## 2026-05-22

### Iterazione 5.3 - FASE 5 completata: test automatici, smoke multi-topologia e checklist finale

#### Added - Nuovo test backend cookie flag Secure (A15)
- `tests/backend/Integration/AuthIntegrationTests.cs`: `A15_LoginCookie_DoesNotIncludeSecureFlag_InDevelopment` verifica che il flag `Secure` sia condizionato dall'ambiente (`!isDevelopment`), coprendo l'ultimo gap sui cookie flags (HttpOnly e SameSite già testati da A13)

#### Added - Nuovo guardrail automatico handler inline HTML (FE19)
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: `FE19_SourceGuards_BlockInlineEventHandlerRegression` scansiona tutti i file `.html` e blocca la ricomparsa di attributi handler inline (`onclick=`, `onchange=`, `onload=`, `onsubmit=`, `onerror=`, `oninput=`, `onfocus=`, `onblur=`)

#### Added - Nuova suite auth lifecycle smoke (AL1-AL6)
- `tests/backend/Integration/AuthLifecycleSmokeTests.cs`: nuova classe con 6 test di integrazione che coprono il ciclo di vita auth completo in modalità cookie `HttpOnly`: refresh token rotation (AL1), logout idempotente (AL2), cookie scaduto (AL3), Origin/Referer CSRF guard (AL4), accesso non autenticato (AL5), assenza di `refreshToken` nel body JSON (AL6)

#### Added - Deliverable e checklist finale FASE 5
- `docs/project/dev_iteration/5.3/FASE5_TestAutomaticiSmokeMultiTopologiaEChecklistFinale.md`: nuovo documento di chiusura iterazione con copertura test riepilogativa, 19 guardrail automatici per produzione `direct-backend` e preview `edge-rewrite`, e consuntivo finale

#### Changed - Tracking 5.3 riallineato
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: FASE 5 marcata completata con sezione Esito e riferimento al nuovo deliverable
- `docs/project/status.md`: stato 5.3 aggiornato con FASE 5 completata e riepilogo sessione dedicata

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **493/493 PASS, 0 FAIL, 0 SKIP**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthLifecycleSmokeTests" --verbosity minimal`: **6/6 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests.A15" --verbosity minimal`: **1/1 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests.FE19" --verbosity minimal`: **1/1 PASS**

## 2026-05-21

### Iterazione 5.3 - Follow-up FASE 4: fix redirect loop pagine protette dopo restore cookie

#### Fixed - Race condition tra restore sessione e redirect eager pagine protette
- `frontend/CineBase.Web/wwwroot/js/auth.js`: aggiunto `Auth.whenReady()` che restituisce una promise risolta dopo il tentativo di restore sessione iniziale; l'evento `auth:ready` viene ora emesso solo a restore completato
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`, `profilo.js`, `pagamento.js`, `esito-acquisto.js`: aggiunto `await (Auth?.whenReady?.() || Promise.resolve())` prima del controllo `isLoggedIn()`, così il silent refresh via cookie completa prima di decidere il redirect a login

#### Added - Test Playwright per route protette con solo cookie valido
- `tests/frontend/browser-audit.spec.cjs`: aggiunta `seedCookieOnlyAuth()` per seed con solo cookie valido e `cb_user` senza access token in memoria; aggiunti 3 nuovi test

#### Verified
- `node --check` su tutti i JS modificati: **OK**
- `npm run test:browser -- browser-audit.spec.cjs` in `frontend/CineBase.Web`: **37/37 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests" --verbosity minimal`: **111/111 PASS**

### Iterazione 5.3 - FASE 4 completata: migrazione auth a memoria + cookie HttpOnly

#### Changed - Contratto auth cookie-based senza uscire dal modello API-first
- `backend/FilmAPI/DTO/AuthDTO.cs`: `AuthResponseDTO.RefreshToken` non viene più serializzato nel body JSON pubblico; `RefreshTokenRequestDTO.RefreshToken` resta opzionale solo come fallback legacy temporaneo durante la migrazione
- `backend/FilmAPI/Services/AuthCookieService.cs`: introdotto helper centralizzato per il cookie `cinebase_refresh`, con policy host-only, `HttpOnly`, `SameSite=Strict`, `Path=/api/auth` e `Secure` fuori da `Development`
- `backend/FilmAPI/Services/AuthRequestGuard.cs`: aggiunto controllo `Origin`/`Referer` allowlist sugli endpoint auth cookie-based per mitigazione CSRF leggera e coerente con la topologia `direct-backend`
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: `login`, `refresh`, `logout` ed `external/exchange` emettono/consumano il refresh token via cookie; `refresh` e `logout` applicano il nuovo guard `Origin`/`Referer`; il fallback JSON del refresh token resta solo per client legacy in transizione
- `backend/FilmAPI/Program.cs`: la policy CORS abilita ora `AllowCredentials()` per supportare il refresh cookie-based senza aprire CORS generico

#### Changed - Frontend auth riallineato a token in memoria + silent refresh
- `frontend/CineBase.Web/wwwroot/js/auth.js`: l'access token vive solo in memoria, i vecchi `cb_access_token` e `cb_refresh_token` vengono rimossi, `login`/`refresh`/`logout` usano `credentials: 'include'` e viene emesso l'evento `auth:changed`
- `frontend/CineBase.Web/wwwroot/js/api.js`: `credentials: 'include'` viene applicato automaticamente solo agli endpoint auth che dipendono dal refresh cookie; le API business restano su bearer token nel solo header `Authorization`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: il bootstrap auth non dipende più dal refresh token persistito e tenta il silent refresh quando serve per sopravvivere al reload
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js` e `frontend/CineBase.Web/wwwroot/js/navbar.js`: completamento social e UI condivisa navbar/footer sono stati riallineati al nuovo ciclo di vita auth in-memory
- `frontend/CineBase.Web/wwwroot/js/legal-config.js` e `frontend/CineBase.Web/wwwroot/cookie.html`: disclosure storage/cookie aggiornata al nuovo modello

#### Fixed - Harness e regressioni automatiche riallineati al nuovo contratto
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: corretto l'ordine degli handler così il `CookieContainer` conserva e reinvia i cookie con `Path=/api/auth` anche con prefix canonical `/api`
- `tests/backend/Integration/AuthIntegrationTests.cs`, `ExternalAuthIntegrationTests.cs`, `ApiCanonicalNamespaceIntegrationTests.cs`, `AdminUserSecurityIntegrationTests.cs`, `PasswordCredentialsIntegrationTests.cs`, `CorsConfigurationIntegrationTests.cs`: test riallineati a cookie `HttpOnly`, guard `Origin/Referer`, assenza di `refreshToken` nel body JSON e CORS con `Access-Control-Allow-Credentials: true`
- `tests/frontend/browser-audit.spec.cjs`: mock auth riallineati a `Set-Cookie`, refresh via cookie, access token solo in memoria, seed browser senza token in `localStorage` e diagnostica Playwright resa robusta ai `refresh` abortiti durante redirect anonimi

#### Verified
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js && node --check frontend/CineBase.Web/wwwroot/js/api.js && node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests" --verbosity minimal`: **111/111 PASS**
- `npm run test:browser -- browser-audit.spec.cjs` in `frontend/CineBase.Web`: **34/34 PASS**

### Iterazione 5.3 - FASE 3 completata: hardening backend auth, segreti, log e token storage

#### Fixed - Fail-fast JWT e semantica expiry coerente
- `backend/FilmAPI/Services/JwtAuthSettings.cs` e `backend/FilmAPI/Program.cs`: `JWT_SECRET` è ora obbligatorio, rifiuta placeholder/valori deboli e viene validato in avvio invece di cadere su fallback hardcoded; la validazione JWT usa inoltre `ClockSkew = TimeSpan.Zero`

#### Fixed - Logging backend più sicuro fuori da `Development`
- `backend/FilmAPI/Program.cs`: `EnableSensitiveDataLogging()` e `EnableDetailedErrors()` restano attivi solo in `Development`, così staging/prod non loggano query EF dettagliate con parametri sensibili
- `backend/FilmAPI/Services/AccountEmailService.cs` e `backend/FilmAPI/Services/AuthService.cs`: rimossi warning con email destinatario e audit impropri che usavano l'email come `ipAddress`

#### Fixed - Refresh token hashed a riposo con rollout legacy sicuro
- `backend/FilmAPI/Services/RefreshTokenProtector.cs`, `AuthService.cs` e `ExternalAuthService.cs`: login locale/social generano un refresh token raw solo per la risposta al client, ma persistono nel DB esclusivamente il digest SHA-256; refresh e logout confrontano l'hash e non il bearer raw
- `backend/FilmAPI/Data/DataSeeder.cs`: aggiunto backfill automatico dei refresh token legacy ancora persistiti in chiaro, così i DB già esistenti si riallineano senza reset manuale

#### Fixed - Logout pre-cookie di FASE 3 torna a revocare davvero lato server
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: `POST /auth/logout` non richiede più un bearer `Authorization` che il frontend attuale non inviava; il flusso JSON `refreshToken + deviceId` revoca quindi davvero il token server-side anche prima della migrazione cookie `HttpOnly`

#### Added - Regressioni automatiche FASE 3
- `tests/backend/Integration/AuthIntegrationTests.cs`: aggiunti guardrail su persistenza hashed dei refresh token, rotazione con DB non leggibile raw, logout idempotente e backfill legacy del seeder
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: aggiunti valori JWT espliciti per rendere i test compatibili con il nuovo fail-fast sui segreti obbligatori

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~AuthIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~PasswordCredentialsIntegrationTests|FullyQualifiedName~AdminUserSecurityIntegrationTests|FullyQualifiedName~AccountDeletionIntegrationTests|FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests" --verbosity minimal`: **129/129 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **483/483 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - FASE 2.3.5 completata: distinzione visiva stati mappa posti

#### Fixed - Seat map pubblica più leggibile in light/dark mode
- `frontend/CineBase.Web/wwwroot/css/styles.css`: la piantina `/prenotazione/posti/{showId}` usa ora selettori scoped `#seat-map` e `#seat-map-legend`, così gli stili pubblici non collidono più con quelli del seat editor admin che riusava classi omonime
- `frontend/CineBase.Web/wwwroot/css/styles.css`: `Disponibile`, `Riservato in attesa` e `Venduto` hanno ora palette nettamente distinte in entrambi i temi; aggiunti anche simboli grafici differenti (`hourglass` per hold, `xmark` per venduto)
- `frontend/CineBase.Web/wwwroot/css/styles.css`: il marker accessibilità `seat-wheelchair` è stato trasformato in overlay compatibile con tutti gli stati della piantina, evitando che i posti accessibili perdano il significato visivo di disponibilità, hold o vendita
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: `createSeatButtonClass(...)` combina ora classe di stato e marker `seat-wheelchair`; `getSeatStatusClass(...)` non tratta più i posti accessibili come una classe unica che maschera lo stato reale
- `frontend/CineBase.Web/wwwroot/acquista.html`: legenda aggiornata con etichetta `Riservato in attesa` e container dedicato `#seat-map-legend`

#### Added - Guardrail browser sul rendering visuale della piantina
- `tests/frontend/browser-audit.spec.cjs`: il caso `/prenotazione/posti/{showId}` verifica ora che `Disponibile`, `Riservato in attesa` e `Venduto` abbiano colori diversi e che hold/venduto espongano simboli distinti sia in tema chiaro sia in dark mode

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle, resume state and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS, 0 FAIL, 0 SKIP**

### Iterazione 5.3 - Follow-up regression suite browser, copertura PG22, reset completo seeder e flusso prenotazione posti

#### Fixed - Browser audit riallineato al comportamento reale
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/registrati` verifica ora la modale `#registration-success-modal`, l'email mostrata e il redirect a `/accedi` solo dopo click su `#success-modal-login-btn`
- `tests/frontend/browser-audit.spec.cjs`: l'helper mock `iso(...)` usa ora il giorno locale invece del giorno UTC, evitando falsi negativi date-sensitive su `scheda-film` e `my-cinemas` subito dopo mezzanotte locale

#### Changed - Copertura backend PG22 rafforzata
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: `PG22` non si limita più a verificare prezzi positivi e ordinati; ora asserta il range seedato `PrezzoMinimo=8 EUR`, `PrezzoMassimo=12 EUR`, con `PrezzoBase=10 EUR` e `SupplementoSala=0 EUR`

#### Changed - Tracking 5.3 riallineato
- `docs/project/status.md`, `docs/project/changelog.md` e `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: aggiornati per distinguere il follow-up 2026-05-21 dalla chiusura originale del 2026-05-20

#### Fixed - Seeder reset completo riallineato al pricing seat-based
- `backend/scripts/FilmApiSeeder/Program.cs`: la creazione dei `SalaPosto` valorizza ora `SeatCategory` usando `ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair(...)`, così il reset completo ricrea posti coerenti con il pricing per categoria
- `backend/scripts/FilmApiSeeder/Program.cs`: `ResetAllAsync` rimuove prima le `UserCinemaAssignments` e continua ad azzerare `CinemaPreferitoId`, evitando il vincolo FK che faceva fallire `--reset-all --force` sui DB locali con staff assegnato ai cinema seedati
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aggiunti guardrail su inferenza `SeatCategory` del layout seedato e su reset completo con `UserCinemaAssignment`
- `backend/scripts/FilmApiSeeder/README.md`: documentate le implicazioni operative del reset completo su riferimenti utente e pricing per categoria posto

#### Fixed - Prenotazione posti riallineata su ritorno, hold e resume ordine
- `backend/FilmAPI/DTO/CheckoutDTO.cs` e `backend/FilmAPI/Services/SeatHoldService.cs`: `SeatMapDTO` espone ora `HoldToken`, `OrdineAttivoId` e `OrdineAttivoStato`; `GetSeatMapAsync` normalizza gli hold attivi dell'utente sullo show e `CreateHoldAsync` rilascia anche i posti rimossi dalla nuova selezione dello stesso utente, evitando hold fantasma e stati divergenti
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: il riepilogo viene ricostruito dai posti `HeldByMe`, il ritorno su uno show con ordine `Pending` o `CheckoutInProgress` mostra `Riprendi pagamento` invece del countdown e del toast falso di timeout, i due pulsanti back sono allineati e il rilascio best-effort in uscita pagina usa `fetch(..., { method: 'DELETE', keepalive: true })` invece di `sendBeacon`
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunti `CH26`, `CH27` e `CH28` per rilascio dei posti rimossi, resume di un ordine pendente e normalizzazione di hold token legacy multipli dello stesso utente/show
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/prenotazione/posti/{showId}` copre ora anche il resume da `HeldByMe`/ordine pendente e la CTA `Riprendi pagamento`

#### Fixed - Countdown hold UTC su pagina posti
- `backend/FilmAPI/Services/SeatHoldService.cs`: `SeatMapDTO.ScadeAtUtc` viene ora normalizzato come UTC prima della serializzazione, così il client non rilegge più una scadenza valida come già passata per via del timezone locale
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: introdotto un parsing difensivo UTC di `scadeAtUtc` per le risposte `seat-map`, `createHold` e `refreshHold`, eliminando la raffica di popup `Tempo scaduto!...` che partiva subito dopo la selezione di un posto
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunto `CH29_GetSeatMap_WithHold_SerializesScadeAtUtcAsUtcTimestamp` per fissare il contratto JSON del countdown hold
- Smoke reale confermato su `http://localhost:5001/prenotazione/posti/19528`: il flusso non entra più in timeout immediato appena viene creato un hold

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ProgrammazioneIntegrationTests.PG22_GetFilmScheda_IncludesPrezzoMinimoAndPrezzoMassimoFromShowSeatPrices" --verbosity minimal`: **1/1 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CheckoutIntegrationTests" --verbosity minimal`: **29/29 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **482/482 PASS**
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **3/3 PASS**
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force`: **OK** (`64 film`, `20 cinema`, `83 sale`)
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: **OK**
- Rerun completo finale post-fix countdown UTC: `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS** (il precedente `ERR_CONNECTION_REFUSED` si è confermato transitorio del web server Playwright)
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle, resume state and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**

## 2026-05-20

### Iterazione 5.3 - FASE 2.3.4 completata: regression suite e documentazione pricing

#### Added - 14 nuovi test di regressione pricing seat-based
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: CH23 (ordine misto Platea+Vip, totale 22 EUR), CH24 (posto Access scontato), CH25 (snapshot immutability: hold prezzi non alterati dopo cambio listino)
- `tests/backend/Integration/TicketIntegrationTests.cs`: TK4 (BigliettoDetailDTO con SeatCategory Platea/Vip), TK5 (PDF prezzi differenziati 10,00/12,00 EUR)
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs`: CH8P (hosted checkout carta con pricing misto), CH8Q (split credito/carta con Platea+Vip+Access)
- `tests/backend/Integration/ValidazioneTicketIntegrationTests.cs`: VT4 (validation lookup con SeatCategory Platea), VT5 (validation lookup con SeatCategory Vip)
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: PG22 (PrezzoMinimo/PrezzoMassimo in FilmSchedaShowItemDTO da ShowSeatPrice)
- `tests/backend/Integration/SalaIntegrationTests.cs`: S21 (SeatCategory esplicito preservato), S22 (SeatCategory da persistenza), S23 (inferenza da settore senza SeatCategory esplicito)

#### Added - Guardrail FE18 sul frontend acquista
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: FE18 blocca regressioni a `unitPrice` globale, `length * price` e "Prezzo unitario" in acquista.js/html; verifica presenza di prezzoTotale/prezzoMinimo/prezzoMassimo/seatCategory

#### Added - Deliverable documentale FASE 2.3.4
- `docs/project/dev_iteration/5.3/FASE2_3_4_RegressionSuiteDocumentazionePricing.md`: documento di chiusura con copertura test riepilogativa, confine esplicito tra listino base e futuro layer sconti, guardrail architetturali (6 regole) e schema concettuale PrezzoTotalePosto → TotaleLordo → [futuro] PrezzoNetto

#### Changed - Tracking 5.3
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: FASE 2.3.4 marcata completata con sezione Esito e riferimento al nuovo deliverable
- `docs/project/status.md`: stato 5.3 aggiornato con FASE 2.3.4 completata e riepilogo sessione
- Suite test: da 460 a **476/476 PASS**

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **476/476 PASS, 0 FAIL, 0 SKIP**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **34/34 PASS**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~Checkout"`: **47/47 PASS**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **33/34 PASS** (1 failure pre-esistente su registrazione, non correlato al pricing)

### Iterazione 5.3 - FASE 2.3.3 completata: checkout, ordini, ticket e frontend prenotazione

#### Changed - Frontend acquista migrato al pricing seat-based per posto
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`:
  - `renderShowInfo()`: sostituito il vecchio `Prezzo: €X/posto` unico con il range `Prezzo: da €min a €max/posto` usando `seatMap.prezzoMinimo` e `seatMap.prezzoMassimo` forniti dal backend. Il render ora gestisce correttamente anche il caso con minimo `€0,00`; quando minimo e massimo coincidono, mostra un prezzo singolo.
  - `createSelectedSeatItem(seat)`: non accetta più un `unitPrice` esterno. Ogni posto nel riepilogo mostra il proprio `seat.prezzoTotale` reale e include `seat.seatCategory` nell'etichetta.
  - `updateSummary()`: il totale ordine è ora calcolato come `reduce((sum, seat) => sum + seat.prezzoTotale, 0)` invece di `selected.length * unitPrice`.
- `frontend/CineBase.Web/wwwroot/acquista.html`: rimossa la riga "Prezzo unitario" dal riepilogo, perché fuorviante in presenza di listino differenziato per categoria posto.

#### Fixed - Follow-up review sul range pubblico prezzi
- `backend/FilmAPI/Services/SeatHoldService.cs`: `GetSeatMapAsync` calcola ora `PrezzoMinimo` e `PrezzoMassimo` dai `posti` reali presenti nella sala (`SeatInfoDTO.PrezzoTotale`), non dal listino completo dello show. Questo evita range pubblici fuorvianti quando alcune categorie esistono nel listino ma non nella piantina dello show.
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: aggiunti test mirati sul `seat-map` per bloccare sia il caso “solo categorie presenti in sala” sia il caso con minimo `€0,00`.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/prenotazione/posti/{showId}` verifica ora anche il range `show-prezzo`, i prezzi per posto nel riepilogo e il totale con selezione mista `Platea/Access/Vip`.

#### Notes - Backend già allineato dalla FASE 2.3.1 per il pricing snapshot
- `SeatHoldService.CreateHoldAsync` già valorizzava gli snapshot `SeatCategorySnapshot`, `PrezzoBaseSnapshot`, `SupplementoSalaSnapshot`, `PrezzoTotaleSnapshot`.
- `CheckoutService`, `PagamentoService` e `BigliettoService` già usavano i prezzi snapshot per totali, pagamenti e ticket.

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **460/460 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CheckoutIntegrationTests.CH1_GetSeatMap_ReturnsSeatMapWithAvailableSeats|FullyQualifiedName~CheckoutIntegrationTests.CH21_GetSeatMap_PriceRange_UsesOnlySeatCategoriesPresentInSala|FullyQualifiedName~CheckoutIntegrationTests.CH22_GetSeatMap_PriceRange_IncludesZeroPricedSeatsPresentInSala" --verbosity minimal`: **3/3 PASS**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "acquista renders seat selection, hold lifecycle and order creation"` in `frontend/CineBase.Web`: **1/1 PASS**.

### Iterazione 5.3 - FASE 2.3.2 review follow-up: chiuse regressioni CRUD show e rerun seeder

#### Fixed - Payload `SeatPrices` parziali e update `Prezzo Base`
- `backend/FilmAPI/Services/ShowService.cs`: `BuildSeatPricesToPersist(...)` non richiede più che il client invii sempre tutte e quattro le categorie quando vuole solo qualche override; le categorie mancanti vengono completate con i default server-side. In update, quando cambia `Prezzo Base`, i prezzi ancora allineati ai default vengono rigenerati, mentre gli override davvero custom vengono preservati.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: la modale `/admin/shows` traccia ora lo stato iniziale del listino in edit e distingue tra nessuna modifica, override espliciti e reset ai default per categoria. Il caso comune “cambio solo `Prezzo Base`” non congela più `Platea/Galleria/Access` ai vecchi valori.

#### Fixed - Rerun seeder riallinea il listino degli show toccati
- `backend/scripts/FilmApiSeeder/Program.cs`: il rerun non si limita più agli show privi di listino. Per ogni show toccato da `UpsertShowsAsync`, il seeder rigenera ora `ShowSeatPrice` a partire dal `PrezzoBase` aggiornato via `ShowSeatPricingPolicy.BuildDefaults(...)`, evitando incoerenze interne tra base price e listino categoria.

#### Added - Regressioni automatiche mirate
- `tests/backend/Integration/ShowIntegrationTests.cs`: coperti i casi create con `SeatPrices` parziali, update con refresh dei prezzi default-derived e update con `seatPrices: null` che mantiene il listino esistente.
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: coperto il caso di rerun seeder che deve riallineare `ShowSeatPrice` quando cambia il `PrezzoBase` degli show toccati.
- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: aggiunto smoke browser su `/admin/shows` per bloccare la regressione “cambia `Prezzo Base`, mantieni override custom, rigenera i default-derived”.
- `tests/backend/FilmAPI.Tests.csproj`: aggiunto riferimento a `FilmApiSeeder.csproj` per mantenere compilabile il nuovo perimetro di test.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ShowIntegrationTests|FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **34/34 PASS, 0 FAIL, 0 SKIP**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs --grep "shows admin edit keeps custom seat prices and refreshes default-derived ones when base price changes"` in `frontend/CineBase.Web`: **1/1 PASS**.

### Iterazione 5.3 - FASE 2.3.2 completata: CRUD show admin e rigenerazione programmazione

#### Added - InternalsVisibleTo per il seeder
- `backend/FilmAPI/FilmAPI.csproj`: aggiunto `InternalsVisibleTo` per `FilmApiSeeder`, permettendo al seeder di usare la policy centralizzata `ShowSeatPricingPolicy`.

#### Changed - Seeder genera ShowSeatPrice automaticamente
- `backend/scripts/FilmApiSeeder/Program.cs`: `UpsertShowsAsync` ora, dopo aver salvato gli show, crea automaticamente `ShowSeatPrice` per ogni show privo di listino usando `ShowSeatPricingPolicy.BuildDefaults(show.Id, show.PrezzoBase)`. La stessa regola usata dalla CRUD admin viene quindi applicata anche alla rigenerazione programmazione.

#### Changed - UI admin `/shows` con listino per categoria posto
- `frontend/CineBase.Web/wwwroot/shows.html`: aggiunta sezione "Listino Prezzi per Categoria Posto" nella modale show con quattro input (Platea, Galleria, Vip, Access) con placeholder descrittivi.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: helper `clearSeatPriceFields()`, `populateSeatPriceFields()`, `collectSeatPrices()`, `formatPriceRange()`. La modale precompila i default, in edit carica i prezzi esistenti, create/update inviano `seatPrices[]` (vuoto = default server-side), colonna Prezzo mostra range `da X a Y` o prezzo singolo.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **456/456 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~Show"`: **81/81 PASS**.

### Iterazione 5.3 - FASE 2.3.1 completata: modello dati e migrazione listino show

#### Added - Modello dati pricing seat-based
- `backend/FilmAPI/Model/SeatCategory.cs`: nuovo enum `Platea=0`, `Galleria=1`, `Vip=2`, `Access=3`.
- `backend/FilmAPI/Model/ShowSeatPrice.cs`: nuova entità listino per show/categoria con indice univoco `(ShowId, SeatCategory)` e cascade delete.
- `backend/FilmAPI/Services/ShowSeatPricingPolicy.cs`: policy centralizzata per default (Platea=base, Galleria=base, Vip=+20%, Access=-20%) e inferenza categoria da `Settore`/`IsWheelchair`.

#### Changed - Estensioni entità esistenti
- `backend/FilmAPI/Model/SalaPosto.cs`: aggiunto `SeatCategory` con default `Platea`, separato da `Settore` (layout) e `IsWheelchair` (accessibilità).
- `backend/FilmAPI/Model/Show.cs`: aggiunta collection `SeatPrices`.
- `backend/FilmAPI/Model/ShowPostoStato.cs`: aggiunti campi snapshot nullable (`SeatCategorySnapshot`, `PrezzoBaseSnapshot`, `SupplementoSalaSnapshot`, `PrezzoTotaleSnapshot`) per congelare il prezzo durante il flusso di acquisto.
- `backend/FilmAPI/Model/Biglietto.cs`: aggiunto `SeatCategory` come snapshot storico.
- `backend/FilmAPI/Data/FilmDbContext.cs`: aggiunto `DbSet<ShowSeatPrice>` e configurazione EF.

#### Changed - Servizi riallineati al nuovo pricing
- `backend/FilmAPI/Services/SalaService.cs`: lettura/scrittura `SeatCategory` con fallback automatico da `Settore`/`IsWheelchair`.
- `backend/FilmAPI/Services/ShowService.cs`: creazione automatica `ShowSeatPrice` su create/update; `MapToDTO` include `SeatPrices`, `PrezzoMinimo`, `PrezzoMassimo`.
- `backend/FilmAPI/Services/SeatHoldService.cs`: `GetSeatMapAsync` legge pricing da `ShowSeatPrice`; `CreateHoldAsync` snapshotizza prezzi su hold.
- `backend/FilmAPI/Services/CheckoutService.cs`: totale ordine da somma `PrezzoTotaleSnapshot`; DTO includono `SeatCategory`.
- `backend/FilmAPI/Services/PagamentoService.cs`: `CalculateTotalFromHoldStates` usa prezzi snapshot; checkout status include `SeatCategory`.
- `backend/FilmAPI/Services/BigliettoService.cs`: emissione ticket da prezzi snapshot e `SalaPosto.SeatCategory`; PDF e validation lookup includono `SeatCategory`.

#### Changed - DTO estesi
- `backend/FilmAPI/DTO/ShowDTO.cs`: aggiunti `ShowSeatPriceDTO`, `SeatPrices`, `PrezzoMinimo`, `PrezzoMassimo`.
- `backend/FilmAPI/DTO/CheckoutDTO.cs`: `SeatInfoDTO` espone `SeatCategory`, `PrezzoBase`, `SupplementoSala`, `PrezzoTotale`; `SeatMapDTO` espone `PrezzoMinimo`, `PrezzoMassimo`.
- `backend/FilmAPI/DTO/SalaDTO.cs`: `SalaPostoDTO` espone `SeatCategory`.
- `backend/FilmAPI/DTO/BigliettoDTO.cs`: `OrdineTicketSummaryDTO`, `BigliettoSummaryDTO`, `BigliettoDetailDTO`, `TicketValidationLookupDTO`, `TicketPdfModel` espongono `SeatCategory`.
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`: `FilmSchedaShowItemDTO` espone `PrezzoMinimo`, `PrezzoMassimo`.

#### Changed - Migration e seed
- `backend/FilmAPI/Migrations/20260520174125_AddSeatCategoryAndShowSeatPrices.cs`: aggiunta migration schema per `SeatCategory`, `ShowSeatPrice` e snapshot hold.
- `backend/FilmAPI/Migrations/20260520175510_BackfillSeatCategoryAndShowSeatPrices.cs`: aggiunta migration dati per backfill `SalaPosti.SeatCategory`, inizializzazione `ShowSeatPrices` legacy e riallineamento `Biglietti.SeatCategory`.
- `backend/FilmAPI/Data/DataSeeder.cs`: rimosso il backfill pricing 2.3.1 dal seeder; il seed dev continua a generare `ShowSeatPrice` per gli show creati in ambiente `Development`.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **456/456 PASS, 0 FAIL, 0 SKIP**.

### Iterazione 5.3 - FASE 2.3.0 completata: chiusura modello pricing seat-based

#### Added - Deliverable documentali della fase
- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`: proposta tecnica dettagliata del modello dati `SeatCategory + ShowSeatPrice`, con schema suggerito, mapping di backfill dai marker attuali delle piantine, DTO proposti per admin e checkout, e strategia di snapshot prezzo sul hold per congelare il totale durante il flusso di acquisto.
- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`: versione più vicina all'implementazione, ancorata a `FilmDbContext`, DTO attuali, servizi ticketing reali, migration EF consigliate, rollout per tranche e punti di compatibilità temporanea da mantenere.
- `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md`: checklist tecnica operativa fase per fase, dalla chiusura del modello alle migration, fino a CRUD admin, checkout, discovery pubblica, smoke e rollback mentale.
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md`: review critica preventiva con i rischi principali della proposta e relative mitigazioni raccomandate prima di iniziare a toccare il codice.

#### Changed - Piano e tracking 5.3
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: `FASE 2.3.0` marcata completata, con riferimenti per fase ai documenti tecnici pricing e una sezione `Esito` che chiude formalmente categorie, default, mapping e guardrail del modello seat-based.
- `docs/project/status.md`: stato 5.3 aggiornato per riflettere la chiusura documentale della `FASE 2.3.0`, lasciando `FASE 2.3.1 -> 2.3.4` come roadmap implementativa ancora aperta.

#### Notes - Decisioni chiuse della fase
- La proposta separa `Settore` come informazione di layout, `IsWheelchair` come informazione di accessibilità e `SeatCategory` come informazione di pricing.
- I default documentati sono `Platea = base`, `Galleria = base`, `Vip = +20%`, `Access = -20%`, ma i valori vengono persistiti come prezzi assoluti e restano configurabili per singolo show.
- Il mapping iniziale chiuso per i marker esistenti è: `IsWheelchair => Access`, `ACCESS* => Access`, `VIP* => Vip`, `GALLERIA* => Galleria`, fallback `Platea`.
- Il listino base per posto viene mantenuto separato dal futuro layer di campagne globali, coupon e punti fedeltà, così le scontistiche non dovranno mutare il listino show come sorgente di verità.

#### Verified
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

### Iterazione 5.3 - FASE 2.2 completata: fix UX auth post-verifica email

#### Fixed - Registrazione e login pubblici più chiari e visibili
- `frontend/CineBase.Web/wwwroot/registrazione.html` e `js/pages/registrazione.js`: il successo registrazione usa ora una modale dedicata invece di un alert inline in cima al form, così l'utente vede subito che l'account è stato creato ma resta in attesa di conferma email.
- `frontend/CineBase.Web/wwwroot/login.html` e `js/pages/login.js`: gli alert auth sono stati riallineati a notice ad alto contrasto e la CTA `Reinvia link` mostra ora un feedback esplicito di stato (`Invio...`, poi `Link inviato`) con cooldown breve dopo la risposta positiva.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: aggiunte classi condivise per notice/modale auth e corretto il conflitto tra `display:flex` e `hidden`, che faceva comparire su `/registrati` un badge errore vuoto già all'apertura pagina.

#### Changed - Tracking documentale 5.3
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: introdotta la `FASE 2.2 - Fix UX auth post-verifica email` per pianificare e consuntivare il follow-up frontend nato durante la chiusura parziale della `FASE 3`.
- `docs/project/status.md`: stato 5.3 aggiornato con la nuova fase completata e con il riepilogo sessione dedicato alla UX auth pubblica.

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.

### Iterazione 5.3 - FASE 3 avviata: attivazione account locale via verifica email

#### Added - Flusso di attivazione account locale
- `backend/FilmAPI/Services/AuthService.cs`, `DTO/AuthDTO.cs` e `Endpoints/AuthEndpoints.cs`: la registrazione locale restituisce ora `RegisterResponseDTO` senza token, genera un token monouso `EmailVerification`, invia la mail di attivazione e aggiunge gli endpoint `POST /auth/email-verification/confirm` e `POST /auth/email-verification/resend`.
- `backend/FilmAPI/Services/AccountEmailService.cs`, `IAccountEmailService.cs` e `Model/AccountActionTokenPurpose.cs`: aggiunto il nuovo purpose `EmailVerification` e il relativo invio email riusando l'infrastruttura token/account già presente.
- `frontend/CineBase.Web/wwwroot/conferma-email.html` e `js/pages/conferma-email.js`: nuova pagina pubblica `/account/verifica-email` per consumare il link di attivazione ricevuto via email.

#### Changed - Login locale, UX pubblica e rollout legacy
- `backend/FilmAPI/Services/AuthService.cs`: `LoginAsync(...)` consente l'accesso locale solo dopo password valida e `EmailVerifiedAtUtc` valorizzata; `ResetPasswordAsync(...)`, `SetPassword` e `AdminInvite` marcano l'email come verificata quando l'utente imposta la password.
- `backend/FilmAPI/Services/ExternalAuthService.cs`: il linking social può marcare verificato un account locale esistente quando il provider esterno attesta `EmailVerified=true`.
- `backend/FilmAPI/Data/DataSeeder.cs`: introdotto backfill degli account locali legacy creati prima del cutoff `LOCAL_EMAIL_VERIFICATION_ENFORCED_SINCE_UTC` (default `2026-05-19T00:00:00Z`) per evitare blocchi di login sugli utenti già presenti.
- `frontend/CineBase.Web/wwwroot/login.html`, `js/pages/login.js`, `registrazione.html`, `js/pages/registrazione.js`, `js/auth.js`, `js/routes.js`, `js/seo.js`, `js/route-guard.js`, `js/template-loader.js` e `frontend/CineBase.Web/Program.cs`: la registrazione non effettua più auto-login, il login mostra un alert dedicato con CTA `Reinvia link` e la nuova route pubblica di conferma è integrata nella shell hosted.

#### Changed - Documentazione 5.3 riallineata
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: `FASE 3` passa a `In corso` con stato parziale esplicito sul nuovo flusso di attivazione locale.
- `docs/project/status.md`: tracking aggiornato con sessione 2026-05-20 e riepilogo del rollout backend/frontend/documentazione.
- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md` e `TutorialHardeningAutenticazioneApiFirst.md`: riferimenti auth attuali riallineati alla nuova registrazione con verifica email.

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "AuthIntegrationTests|PasswordCredentialsIntegrationTests|LegalAcceptanceIntegrationTests|ApiCanonicalNamespaceIntegrationTests|ExternalAuthIntegrationTests|AdminUserSecurityIntegrationTests|AccountTokenIntegrationTests|AccountDeletionIntegrationTests"`: **164/164 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.

## 2026-05-19

### Iterazione 5.3 - FASE 2.1 completata: bugfix applicativi post-hardening frontend

#### Fixed - Dashboard admin e CRUD backoffice
- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` e `frontend/CineBase.Web/wwwroot/dashboard.html`: la dashboard `/admin` mostra ora i prossimi show futuri, ordinati e paginati a 5 elementi, e non espone più le sezioni placeholder vuote `Registi in Evidenza` e `Analisi Cinema`.
- `frontend/CineBase.Web/wwwroot/js/pages/cinemas.js` e `frontend/CineBase.Web/wwwroot/js/pages/categorie.js`: corretti i pulsanti `Aggiungi`, `Modifica` ed `Elimina`, sostituendo la delega click fragile con binding diretti e rendendo le modali di cancellazione coerenti in caso di errore backend.
- `frontend/CineBase.Web/wwwroot/js/pages/registi.js`, `films.js`, `sale.js` e `shows.js`: applicato lo stesso hardening minimo ai binding delle CRUD admin per uniformare il comportamento delle pagine omogenee del backoffice.

#### Fixed - Hosted checkout Stripe non più bloccato indefinitamente
- `backend/FilmAPI/Services/CheckoutService.cs`: lettura ordine singolo e lista ordini auto-convergono ora gli hosted checkout già scaduti verso `Expired`, rilasciando hold posti e credito riservato quando necessario.
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: il ritorno Stripe con `cancelled=true` annulla subito l'ordine se ancora annullabile, il polling degli stati `CheckoutInProgress` usa `checkout-status` e i messaggi `Cancelled` / `Expired` chiariscono esplicitamente che i posti riservati sono stati rilasciati.

#### Added - Copertura di regressione checkout hosted
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs`: aggiunti test dedicati all'auto-scadenza degli hosted checkout stale e al rilascio del credito riservato nel caso mixed.

#### Changed - Tracking documentale 5.3
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: introdotta la `FASE 2.1 - Bugfix applicativi post-hardening frontend` con scopo, attività, criteri di accettazione ed esito.
- `docs/project/status.md`: stato 5.3 riallineato con la nuova fase completata e con il riepilogo sessione dedicato ai bugfix admin/checkout.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests"`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests|C3_GetCinemasById_ReturnsEntity_WhenExists|C4_PutCinemas_UpdatesEntity_WhenExists|C5_DeleteCinemas_DeletesEntity_WhenExists"`: **36/36 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests|R5_PutRegisti_UpdatesEntity_WhenExists|R7_DeleteRegisti_DeletesEntity_WhenExists|F6_PutFilms_UpdatesEntity_WhenExists|F8_DeleteFilms_DeletesEntity_WhenExists"`: **37/37 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FrontendHostedSmokeTests|R5_PutRegisti_UpdatesEntity_WhenExists|R7_DeleteRegisti_DeletesEntity_WhenExists|F8_DeleteFilms_DeletesEntity_WhenExists|S9_UpdateSala_UpdatesFields|S11_DeleteSala_DeletesEntity|SH17_UpdateShow_UpdatesFields|SH20_DeleteShow_DeletesEntity"`: **40/40 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "CheckoutHostedIntegrationTests|FrontendHostedSmokeTests"`: **48/48 PASS**.

### Iterazione 5.3 - Verifica finale FASE 2 frontend e copertura browser formalizzata

#### Added - Matrice misurabile pagina/stati/test
- `tests/frontend/browser-audit.matrix.cjs`: nuova matrice strutturata `pagina -> stati -> test`, con target espliciti per importanza (`critical=90%`, `high=80%`, `standard=70%`).
- `tests/frontend/validate-browser-audit-matrix.cjs`: nuovo validatore automatico della matrice, che controlla soglie minime, riferimenti a test Playwright realmente esistenti e copertura del perimetro frontend modificato rispetto a `HEAD`.
- `tests/frontend/README.md`: aggiunte regole di manutenzione e policy operativa per mantenere allineati matrice e suite browser.

#### Changed - Comandi e reporting frontend
- `frontend/CineBase.Web/package.json`: aggiunti gli script `test:browser:matrix` e `test:browser:full` per validare la matrice e poi eseguire la suite Playwright completa nello stesso flusso.

#### Changed - Bug prodotto emersi dal final sweep browser
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: chiusi due bug runtime reali emersi con l’audit esteso; ripristinati gli helper DOM mancanti e corretto il render del dettaglio cinema che usava una stringa al posto di un contenitore DOM per i gruppi show.

#### Verified
- `npm run build:assets` in `frontend/CineBase.Web`: **OK**.
- grep `<script(?![^>]*src=)` su `frontend/CineBase.Web/wwwroot/*.html`: nessun match.
- grep `style="` su `frontend/CineBase.Web/wwwroot/*.html`: nessun match.
- grep `cdn.tailwindcss.com|fonts.googleapis.com|fonts.gstatic.com|fontawesome.com|use.fontawesome` su `frontend/CineBase.Web/wwwroot/*.html`: nessun match.
- grep `.style.|createElement('style')|setAttribute('style')|unsafe-inline` su `frontend/CineBase.Web`: nessun match applicativo residuo.
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: **OK** (`48/48` file pagina modificati rispetto a `HEAD` rappresentati in matrice).
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **33/33 PASS**.

## 2026-05-18

### Iterazione 5.3 - Validazione browser-based dell'hardening frontend completata

#### Added - Browser audit reale in repo
- `frontend/CineBase.Web/package.json`, `frontend/CineBase.Web/package-lock.json`, `tests/frontend/playwright.config.cjs` e `tests/frontend/browser-audit.spec.cjs`: introdotta e poi estesa una suite Playwright in repo per audit browser-based reale delle superfici ad alto rischio e delle pagine modificate rispetto a `HEAD`, coprendo ora anche `home`, `programmazione`, `scheda-film`, `my-cinemas`, `acquista`, `pagamento`, `dashboard`, `films`, `cinemas`, `categorie`, `registi`, `sale`, `refund-review`, `ricarica-credito`, login/registrazione/reset/forgot/social callback, pagine legali e conferma cancellazione account.
- `.gitignore`: aggiunte le esclusioni per gli artefatti Playwright (`playwright-report/`, `blob-report/`) insieme agli output runtime già ignorati.

#### Changed - Fix prodotto emerso dal browser audit
- `frontend/CineBase.Web/wwwroot/css/styles.css`: aggiunti override mirati per `.btn-gold.hidden`, `.btn-gold-lg.hidden`, `.btn-gold-sm.hidden`, `.btn-outline-brand.hidden`, `.btn-outline-brand-light.hidden`, `.btn-ghost.hidden` e `.theme-toggle-btn.hidden`, così che `hidden` torni a vincere anche sulle classi custom con `display:inline-flex|flex`.
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: ripristinati gli helper DOM mancanti (`createIcon`, `setButtonContent`, badge cinema/tipo sala) e corretto il render del dettaglio cinema che usava impropriamente una stringa come contenitore per i blocchi show.

#### Added - Guardrail sorgente contro regressioni sink HTML-string
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE17_SourceGuards_BlockHtmlStringSinkRegression`, che blocca la ricomparsa di `innerHTML`, `insertAdjacentHTML`, `outerHTML`, `createContextualFragment`, `document.write` e `return div.innerHTML` nelle sorgenti frontend.

#### Changed - Harness Playwright riallineato al comportamento reale dell'app
- `tests/frontend/browser-audit.spec.cjs`: ripulite le assunzioni non affidabili su `<option>` non visibili, navbar desktop in viewport mobile e rumore diagnostico da richieste negative/DELETE intercettate, lasciando come failure significativi solo i bug realmente riproducibili nel browser.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check tests/frontend/browser-audit.spec.cjs`: **OK**.
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **33/33 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **33/33 PASS**.

### Iterazione 5.3 - FASE 2 completata: security headers, CSP e localizzazione asset UI

#### Changed - Hosted/edge security headers e CSP
- `frontend/CineBase.Web/Program.cs`: CSP enforced/report-only riallineate alla policy self-hosted reale del frontend, ora anche senza `unsafe-inline` lato `style-src`, mantenendo `Cache-Control` prudente su `/js/runtime-config.js`.
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`, `frontend/CineBase.Web/edge/_headers` e `frontend/CineBase.Web/edge/vercel.json`: stessa policy emessa anche sugli output Vercel/Cloudflare, con rimozione delle allowlist CDN UI e tightening `style-src 'self'; style-src-attr 'none'`.

#### Added - Toolchain locale asset UI
- `frontend/CineBase.Web/package.json`, `frontend/CineBase.Web/tailwind.config.cjs`, `frontend/CineBase.Web/tailwind.input.css` e `frontend/CineBase.Web/copy-static-assets.mjs`: introdotta una pipeline minima per compilare Tailwind 3 in `wwwroot/css/tailwind.css` e copiare asset self-hosted di Inter e Font Awesome sotto `wwwroot/vendor/`.

#### Changed - Riduzione ulteriori blocker CSP nel frontend
- `frontend/CineBase.Web/wwwroot/dashboard.html`, `films.html`, `cinemas.html`, `categorie.html`, `registi.html`, `privacy.html`, `cookie.html`, `termini-condizioni.html`: rimossi gli script inline residui e spostata la logica in JS esterno sotto `wwwroot/js/`.
- `frontend/CineBase.Web/wwwroot/index.html`, `programmazione.html`, `my-cinemas.html`, `scheda-film.html` e `wwwroot/js/seo.js`: rimossi i blocchi JSON-LD inline dalle shell statiche, con structured data iniziale ora generata dal runtime SEO.
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`, `wwwroot/js/theme.js`, `sale.html`, `shows.html`, `ricarica-credito.html`: eliminati i residui `style=` nelle shell HTML per ridurre il rumore verso una CSP più forte.
- `frontend/CineBase.Web/wwwroot/*.html`: sostituiti i riferimenti a `cdn.tailwindcss.com`, Google Fonts e Font Awesome CDN con asset locali sotto `wwwroot/css` e `wwwroot/vendor/`; rimosso anche il riferimento rotto a `/css/theme-colors.css` da `conferma-cancellazione.html`.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`, `js/pages/programmazione.js`, `js/pages/scheda-film.js`, `js/pages/acquista.js`, `js/pages/registrazione.js`, `js/pages/reimposta-password.js`, `js/pages/shows.js`, `js/utils.js` e `wwwroot/css/styles.css`: rimossi gli ultimi stili runtime inline (`<style>` dinamico, `element.style.*`, toggle `display`) sostituiti con CSS/classi statiche e attributi dati.

#### Added - Copertura smoke su header e policy edge
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto controllo esplicito dei security headers sull'host ASP.NET, rafforzate le verifiche sugli artefatti Vercel/Cloudflare generati/committed e introdotto il guardrail `FE16_SourceGuards_BlockInlineStyleAndUnsafeInlineRegression` contro reintroduzioni di `style=`, `<style>`, `.style` e `unsafe-inline`, portando la suite dedicata a **32/32 PASS**.

#### Notes - Residui espliciti
- I CDN UI non sono più dipendenze runtime dell'applicazione frontend.
- Il residuo principale della fase non è più tecnico ma di mantenimento: il guardrail automatico su stili inline e `unsafe-inline` è stato aggiunto alla suite hosted, quindi il follow-up futuro è soprattutto mantenerlo verde durante i cambi successivi.

#### Verified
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
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **32/32 PASS**.

## 2026-05-17

### Iterazione 5.3 - FASE 1 completata: riduzione superficie XSS e rimozione pattern DOM pericolosi

#### Added - Deliverable operativo della fase
- `docs/project/dev_iteration/5.3/FASE1_RiduzioneSuperficieXssERimozionePatternDomPericolosi.md`: nuovo documento di chiusura della fase con scopo, modifiche applicate, verifiche eseguite e limiti residui esplicitati.

#### Changed - Hardening frontend e tracking 5.3
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`, `components/navbar-landing.html`, `components/footer-landing.html` e `js/navbar.js`: rimossi script inline e dipendenze da handler `on*` nei componenti caricati dinamicamente.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js` e `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`: gli ultimi render errore che interpolavano `error.message` via `innerHTML` usano ora helper DOM-safe con `textContent`.
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md` e `docs/project/status.md`: `FASE 1` marcata completata con riferimento esplicito al nuovo deliverable.

#### Notes - Perimetro chiuso e residui espliciti
- La chiusura della fase vale per i criteri 5.3 su sink XSS critici, messaggi errore HTML e rimozione degli handler inline dei flussi principali.
- Restano fuori dalla FASE 1 i temi di security headers/CSP, hardening backend auth, storage token e gli smoke browser manuali/E2E completi, che appartengono alle fasi successive o a verifiche più ampie di iterazione.

#### Verified
- grep `onclick=|onchange=` su `frontend/CineBase.Web/wwwroot`: nessun match.
- grep `\.onclick\s*=|onclick\s*=|insertAdjacentHTML\(` su `frontend/CineBase.Web/wwwroot/js`: nessun match.
- grep `innerHTML\s*=.*(error\.message|err\.message)` su `frontend/CineBase.Web/wwwroot/js`: nessun match.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **30/30 PASS**.

### Iterazione 5.3 - Tutorial scenario ASP.NET Core/reverse proxy e guida decisionale topologie

#### Added - Nuovi documenti di supporto 5.3
- `docs/project/dev_iteration/5.3/TutorialFrontendAspNetCoreReverseProxyEContainer_ConcettiEFlussi.md`: tutorial dedicato allo scenario con frontend ASP.NET Core, reverse proxy e servizi containerizzati, focalizzato sui flussi reali di pagina, login, API e `/media` e sulla distinzione tra `direct-backend` e same-origin via reverse proxy.
- `docs/project/dev_iteration/5.3/GuidaDecisionaleTopologieDeployEAuth.md`: guida decisionale sintetica per scegliere la topologia corretta in base allo scenario concreto e distinguere cosa appartiene alla 5.3 da ciò che verrà affrontato in iterazione 6.

#### Changed - Tracking 5.3 esteso e percorso didattico futuro esplicitato
- `docs/project/status.md`: aggiunti i due nuovi documenti 5.3 e una nota esplicita che il percorso `docker compose` locale -> `Azure Container Apps (ACA)` appartiene alla futura iterazione 6.

#### Notes - Chiarimenti resi espliciti
- I nuovi documenti fissano che usare container non decide da solo la topologia: lo stesso stack può essere esposto come `direct-backend` oppure come same-origin via reverse proxy, a seconda dell'architettura pubblica vista dal browser.
- Viene reso esplicito che la 5.3 deve chiarire topologie, flussi e vincoli auth, mentre la containerizzazione locale e il deploy reale su Azure saranno trattati come esecuzione operativa nella futura iterazione 6.

#### Verified
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

### Iterazione 5.3 - Tutorial introduttivo su produzione vs preview nei deploy frontend edge

#### Added - Nuovo tutorial 5.3 per lettori non esperti
- `docs/project/dev_iteration/5.3/TutorialDeployFrontendVercelCloudflare_ProduzioneVsPreview.md`: tutorial introduttivo che spiega da zero che cosa siano produzione, preview, build output, edge, rewrite, `runtime-config.js`, `direct-backend`, `edge-rewrite` e `noindex` nel contesto dei deploy frontend su Vercel/Cloudflare.

#### Changed - Tracking 5.3 esteso con riferimento didattico dedicato
- `docs/project/status.md`: aggiunto il nuovo tutorial tra i riferimenti 5.3 e inserito un riepilogo sessione dedicato alla distinzione concettuale e tecnica tra produzione e preview.

#### Notes - Chiarimenti resi espliciti
- Il tutorial fissa in modo semplice ma accurato che, nel caso CineBase, la produzione è il sito ufficiale pubblicato con topologia `direct-backend`, mentre la preview è una copia di verifica non canonica che, per i flussi auth-sensitive, usa `edge-rewrite`.
- Viene chiarito anche che su Vercel/Cloudflare si deploya un output statico generato, non il frontend ASP.NET Core come application server di prodotto, e che la rete edge distribuisce file e regole senza custodire lo stato della sessione utente.
- Il tutorial include ora anche un esempio completo dal push di una branch alla preview, poi al merge e al deploy di produzione, oltre a un confronto con URL fittizie complete e giri `browser -> edge -> backend` riga per riga.

#### Verified
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

### Iterazione 5.3 - Approfondimento flussi auth, API, media e topologie deploy

#### Added - Nuovo documento esplicativo 5.3
- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md`: spiegazione dettagliata dei flussi di login locale e social, bootstrap auth, chiamate `/api/*`, richieste `/media/*`, differenze tra frontend ASP.NET Core e deploy Vercel/Cloudflare, e implicazioni reali di `HTTPS`, `same-origin` e `same-site`.

#### Changed - Tracking 5.3 esteso con riferimento operativo
- `docs/project/status.md`: aggiunto il nuovo approfondimento tra i riferimenti 5.3 e inserito un riepilogo sessione dedicato ai flussi architetturali target.

#### Notes - Chiarimenti fissati dal documento
- In 5.3 il frontend, sia ASP.NET Core sia edge/static, resta il punto di consegna della UI, mentre l'autenticazione reale continua a vivere nel backend; cambia soprattutto la collocazione dei token e il ruolo di `credentials: 'include'` sugli endpoint auth cookie-based.
- La produzione `direct-backend` resta compatibile con `SameSite=Strict` se frontend e backend sono same-site in HTTPS; le preview su domini provider eterogenei richiedono `edge-rewrite` per evitare topologie cookie/CORS più deboli.
- Il documento chiarisce anche che il social login in preview richiede comunque URL pubbliche stabili lato provider e backend, quindi `edge-rewrite` non risolve da solo il tema delle redirect URI dinamiche.

#### Verified
- Nessuna nuova build o suite test eseguita: aggiornamento solo documentale.

### Iterazione 5.3 - FASE 0 completata: chiusura requisiti e threat model auth

#### Added - Deliverable di chiusura della fase
- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`: nuovo documento che fissa il perimetro operativo della 5.3, la topologia approvata per produzione e preview auth-sensitive, la compatibilità di `SameSite=Strict` e la matrice sintetica delle minacce da trattare.

#### Changed - Piano e tracking 5.3 riallineati
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: `FASE 0` marcata completata con riferimento esplicito al nuovo deliverable e alle decisioni chiuse su `direct-backend`, `edge-rewrite` e HTTPS locale per le fasi cookie-based.
- `docs/project/status.md`: stato 5.3 aggiornato con `FASE 0` completata e riepilogo sessione dedicato a topologie, cookie auth e threat model.

#### Notes - Decisioni chiuse dalla fase
- Produzione confermata nel perimetro 5.2 come `direct-backend` same-site in HTTPS; preview che devono verificare i flussi auth confermati su `edge-rewrite` per evitare configurazioni cross-site più deboli solo per comodità di test.
- `SameSite=Strict` è approvato come target default del refresh cookie, con cookie host-only e `Path` ristretto al perimetro auth.
- I profili locali HTTP attuali restano validi per il lavoro preparatorio, ma la chiusura delle fasi cookie-based richiederà HTTPS locale reale.

#### Verified
- Nessuna nuova build o suite test eseguita: FASE 0 solo documentale.

### Iterazione 5.3 - Audit sicurezza autenticazione e piano di hardening API-first

#### Added - Nuova baseline documentale della 5.3
- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`: audit di sicurezza sull'autenticazione web con review dei rischi attuali, valutazione dello schema production-grade del tutorial auth e strategia di hardening compatibile con l'architettura 5.2.
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`: nuovo piano di lavoro della 5.3 con fasi dedicate a riduzione XSS, security headers/CSP, hardening backend auth, migrazione a `access token` in memoria + `refresh token` `HttpOnly` e test finali.
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`: tutorial dettagliato con spiegazione del percorso di hardening, diagrammi Mermaid dei flussi target, glossario essenziale e link interni ai termini chiave.

#### Changed - Tracking progetto riallineato alla 5.3
- `docs/project/status.md`: aggiunta la pianificazione successiva 5.3, con stato delle fasi proposte e riepilogo della sessione documentale dedicata ad audit, tutorial e piano di hardening.

#### Notes - Direzione proposta
- La review conclude che il modello attuale con `access token` e `refresh token` in `localStorage` non può più essere considerato sufficientemente hardenizzato nello stato attuale del codice, soprattutto per la combinazione tra token leggibili da JavaScript e superficie XSS concreta.
- La direzione raccomandata per la 5.3 resta coerente con la 5.2: niente ritorno a proxy applicativo, BFF o sessione server-side come target di prodotto; target preferito `access token` in memoria + `refresh token` in cookie `HttpOnly`.

#### Verified
- Nessuna nuova build o suite test eseguita: fase solo documentale.

### Iterazione 5.2 - FASE 10 completata: consuntivo finale e standard API-first formalizzato

#### Added - Fonte unica di chiusura iterazione
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`: nuovo documento conclusivo della 5.2 con decisione finale sul modello API-first, classificazione tra comportamento canonico/opzionale/rimosso e chiusura esplicita degli 8 criteri di accettazione.

#### Changed - Piano, stato e briefing 5.2 chiusi formalmente
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: FASE 10 marcata completata, riferimenti autorevoli estesi al nuovo consuntivo finale e standard 5.2 reso non ambiguo per i task successivi.

#### Verified
- Nessuna nuova build o suite test eseguita: fase solo documentale.
- Consuntivo finale basato sulle verifiche verdi della FASE 9: **447/447 PASS**.

### Iterazione 5.2 - FASE 9 completata: smoke multi-topologia e guardrail architetturali

#### Added - Copertura automatica finale di iterazione
- `docs/project/dev_iteration/5.2/FASE9_TestAutomaticiESmokeMultiTopologia.md`: nuovo documento di dettaglio della FASE 9 con scopo, guardrail introdotti e verifiche usate per chiudere la fase.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunti `FE13_PrepareEdgeDeploy_CoversRemainingProviderTopologyMatrix` e `FE14_SourceGuards_BlockLegacyProxyAndRootAliasRegression` per completare la matrice Vercel/Cloudflare + `direct-backend`/`edge-rewrite` e automatizzare i grep strutturali su proxy legacy e alias root.

#### Changed - Piano e briefing 5.2 riallineati
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: marcata completata la `FASE 9`, aggiunto il nuovo deliverable operativo e aggiornato il conteggio finale della suite a `447/447 PASS`.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ApiCanonicalNamespaceIntegrationTests|FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **43/43 PASS**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **447/447 PASS**.

### Iterazione 5.2 - FASE 8.1 completata: fix backoffice catalogo film prima della FASE 9

#### Changed - Workspace admin film e KPI coerenti
- `frontend/CineBase.Web/wwwroot/films.html`: rimosso il bottone `Export` senza comportamento reale e sostituite le card placeholder con KPI coerenti col dominio (`In uscita`, `Con trailer`, `Categorie attive`).
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`: la pagina carica il catalogo completo, applica ricerca/filtro/paginazione sul dataset reale e alimenta i KPI con dati veri; il conteggio `In uscita` usa `API.getProgrammazioneFilms({ tab: 'uscita' })` per restare allineato alla semantica backend già formalizzata.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md` e `docs/project/status.md`: introdotta e marcata completata la `FASE 8.1` come delta esplicito prima dell'avvio della FASE 9.

#### Added - Guardrail dedicato
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: aggiunto `FE12_AdminFilmsShell_RemovesDeadExport_And_UsesRealStatLabels` per bloccare la regressione del CTA morto e delle label fake nella shell `/admin/films`.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **445/445 PASS**.

### Iterazione 5.2 - FASE 8 completata: SEO/static parity senza dipendenze hosted-only

#### Added - Deliverable operativo e smoke end-to-end
- `docs/project/dev_iteration/5.2/FASE8_SeoStaticParitySenzaHostedOnly.md`: nuovo documento di dettaglio della FASE 8 con strategia implementata, artefatti prodotti e verifiche usate per chiudere la fase.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: nuovo smoke end-to-end che avvia un backend mockato, esegue `prepare-edge-deploy.mjs` in produzione e preview e verifica `robots.txt`, `sitemap.xml`, rewrite prerender, canonical assolute e `noindex` preview.

#### Changed - Generator edge, canonical runtime e note deploy
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: ora richiede `--frontend-origin`, genera `robots.txt` e `sitemap.xml` di produzione, prerenderizza `/film/{idSlug}` e `/cinema/{idSlug}` in `/_prerender/`, scrive rewrite specifiche verso i file generati e forza `noindex` anche negli HTML preview.
- `frontend/CineBase.Web/wwwroot/js/seo.js`: usa `meta name="x-cinebase-site-origin"` per canonical/URL assolute e rispetta `meta name="x-cinebase-force-robots"`, evitando drift SEO post-idratazione in produzione e preview.
- `frontend/CineBase.Web/wwwroot/js/routes.js`: aggiunto `Routes.toSlug(...)` per allineare routing runtime e prerender build-time.
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`, `scheda-film.js` e `my-cinemas.js`: i link, le canonical e il JSON-LD dei detail usano ora URL slugged coerenti con `/film/{id}-{slug}` e `/cinema/{id}-{slug}`.
- `frontend/CineBase.Web/edge/routes-manifest.json` e `frontend/CineBase.Web/edge/README.md`: documentano `/_prerender/`, gli artefatti SEO di produzione e il completamento reale della FASE 8.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 8 e il nuovo deliverable operativo.

#### Verified
- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **444/444 PASS**.

### Iterazione 5.2 - FASE 7 completata: recipe deploy reali per Vercel/Cloudflare

#### Added - Deliverable operativo e generator deploy
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`: nuovo documento di dettaglio della FASE 7 con scopo, topologie supportate, preview `noindex` e verifiche usate per chiudere la fase.
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: generator che copia `wwwroot`, riscrive `js/runtime-config.js` per la topologia scelta e produce gli artefatti Vercel/Cloudflare realmente deployabili.
- `frontend/CineBase.Web/edge/_headers`: esempio committed Cloudflare Pages per cache prudente di `js/runtime-config.js`.

#### Changed - Artefatti edge, stato e documentazione
- `frontend/CineBase.Web/edge/_redirects` e `frontend/CineBase.Web/edge/vercel.json`: riallineati agli esempi committed di produzione `direct-backend`, senza rewrite `/api` e `/media` come default implicito.
- `frontend/CineBase.Web/edge/routes-manifest.json` e `frontend/CineBase.Web/edge/README.md`: estesi per distinguere esempi committed, generator, topologie `direct-backend`/`edge-rewrite`, preview `noindex` tecnico e separazione tra runtime frontend e infrastruttura edge.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: smoke edge/docs estesi per verificare la presenza del generator, l'assenza di rewrite `/api` e `/media` negli esempi committed `direct-backend` e la policy preview `noindex` nel materiale edge; il resolver del repo root supporta ora `CINEBASE_REPO_ROOT`, rendendo valida anche l'esecuzione con `--artifacts-path`.
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`: aggiunto runbook passo passo per Vercel e Cloudflare Pages con build command, environment variables e checklist finale di verifica.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 7 e il nuovo runbook operativo.

#### Verified
- `node --check frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology direct-backend --environment production --backend-origin https://api.cinebase.example --output-dir <temp>`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider vercel --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --output-dir <temp>`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology direct-backend --environment production --backend-origin https://api.cinebase.example --output-dir <temp>`: **OK**.
- `node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider cloudflare --topology edge-rewrite --environment preview --backend-origin https://api-preview.cinebase.example --output-dir <temp>`: **OK**.
- `$env:CINEBASE_REPO_ROOT = <workspace>; dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal --artifacts-path <temp> -p:UseAppHost=false`: **443/443 PASS**.

### Scheda film trailer TMDB e seeder palinsesto esteso

#### Added
- `frontend/CineBase.Web/wwwroot/scheda-film.html`: sezione trailer con player lazy-loaded e chiusura esplicita del video.
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: verifiche aggiuntive su `FilmSchedaDTO.FilmatoPath` e sulla semantica aggiornata della tab `In uscita` quando un film ha già show futuri.

#### Changed
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs` e `backend/FilmAPI/Services/ProgrammazioneService.cs`: `FilmSchedaDTO` espone ora `FilmatoPath`; `In uscita` identifica film con `DataRilascio` entro 14 giorni e senza alcuno show schedulato.
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: rendering trailer click-to-load per YouTube/Vimeo, fallback ad apertura esterna per altri provider validi, hardening del cambio cinema per evitare doppio reload e risposte stale.
- `backend/scripts/FilmApiSeeder/TmdbClient.cs` e `backend/scripts/FilmApiSeeder/Program.cs`: recupero trailer TMDB (`videos`), salvataggio URL trailer esterno, estensione del seed show a 28 giorni e introduzione di una quota deterministica di film `in uscita` senza show.
- `backend/scripts/FilmApiSeeder/README.md`, `docs/project/dev_iteration/4/PianoDiLavoro.md`, `docs/project/dev_iteration/5/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/tutorials/TUTORIAL_INDEX_PROGRAMMAZIONE_FRONTEND_CINEBASE.md`: documentazione riallineata alla nuova semantica `In uscita`, al trailer embed click-to-load, al palinsesto seedato su 4 settimane e alla nuova `FASE 6.1`.

#### Docs
- `docs/project/dev_iteration/5.2/FASE6_1_AllineamentiApplicativiESeed.md`: nuovo documento di dettaglio per la `FASE 6.1`, introdotto per registrare le variazioni applicative e seed emerse dopo la chiusura della `FASE 6` originaria.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **443/443 PASS**.

## 2026-05-16

### Iterazione 5.2 - FASE 6 completata: runtime frontend allineato al modello API-first

#### Added - Deliverable operativo della fase
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`: documenta il riallineamento di `runtime-config.js`, la rimozione dei fallback same-origin impliciti e la distinzione esplicita tra `direct-backend` ed `edge-rewrite`.

#### Changed - Runtime frontend, artefatti edge e smoke test
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: il default condiviso usa ora `apiBaseUrl = 'http://localhost:5000/api'`, `mediaBaseUrl = 'http://localhost:5000/media'` e `deploymentMode = 'direct-backend'`; i fallback relativi `/api` e `/media` restano solo per `edge-rewrite` esplicito.
- `frontend/CineBase.Web/wwwroot/js/api.js`, `frontend/CineBase.Web/wwwroot/js/auth.js` e `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: rimossi i fallback impliciti a `'/api'`; le URL backend arrivano solo dal contratto runtime condiviso.
- `frontend/CineBase.Web/edge/README.md` e `frontend/CineBase.Web/edge/routes-manifest.json`: chiarita la differenza tra il default shared `direct-backend` e l'override opzionale `edge-rewrite` per topologie same-origin.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: gli smoke verificano ora il nuovo default runtime e l'assenza del vecchio `same-origin-proxy` negli artefatti frontend/edge.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`, `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`, `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 6.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **442/442 PASS**.

### Iterazione 5.2 - FASE 5 completata: CORS first-class e contratto backend separato

#### Added - Deliverable operativo della fase
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`: documenta la separazione tra `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS`, il nuovo helper condiviso backend e la copertura test dedicata su CORS/preflight.
- `tests/backend/Integration/CorsConfigurationIntegrationTests.cs`: nuova suite di integrazione per origini allowed/disallowed, preflight `OPTIONS`, header `Authorization`/`Content-Type`, upload media e fetch autenticati.

#### Changed - Backend, configurazione e note edge
- `backend/FilmAPI/Services/FrontendEnvironment.cs`: introdotto helper centralizzato per leggere `FRONTEND_PUBLIC_BASE_URL`, comporre URL frontend pubbliche e normalizzare `CORS_ALLOWED_ORIGINS`.
- `backend/FilmAPI/Program.cs`: la policy CORS `AllowCineBaseFrontend` dipende ora solo da `CORS_ALLOWED_ORIGINS`, senza riusare la variabile pubblica del frontend per decidere le origini browser consentite.
- `backend/FilmAPI/Services/AuthService.cs`, `AccountDeletionService.cs`, `ExternalAuthService.cs`, `UserAdminService.cs`, `PagamentoService.cs`, `BigliettoService.cs` e `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: i link frontend, redirect utente, callback social, ritorni checkout hosted e URL di validazione ticket usano ora `FRONTEND_PUBLIC_BASE_URL` come fonte esplicita.
- `backend/.env` e `backend/.env.example`: sostituiti `FRONTEND_BASE_URL` e `FRONTEND_ALLOWED_ORIGINS` con `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS`.
- `frontend/CineBase.Web/edge/README.md`: aggiornate le note deploy per distinguere i casi direct-to-backend da quelli preview edge same-origin con rewrite opzionale.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 5.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~AccountDeletionIntegrationTests|FullyQualifiedName~AccountTokenIntegrationTests|FullyQualifiedName~CheckoutHostedIntegrationTests|FullyQualifiedName~BigliettoServiceTests" --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **442/442 PASS**.

### Iterazione 5.2 - FASE 4 completata: `frontend/CineBase.Web` ridotto a host minimale

#### Added - Deliverable operativo della fase
- `docs/project/dev_iteration/5.2/FASE4_HostMinimaleFrontendHosted.md`: documenta il refactor di `Program.cs`, l'uscita delle responsabilità proxy/SEO dal frontend hosted e il nuovo perimetro del dev host.

#### Changed - Host frontend, smoke test e note operative
- `frontend/CineBase.Web/Program.cs`: riscritto come host minimale per sviluppo e smoke test; ora serve solo asset statici e route canoniche frontend, senza proxy `/api` o `/media`, `robots.txt`, `sitemap.xml`, header SEO runtime o detail server-assisted.
- `frontend/CineBase.Web/appsettings.Development.json`: rimossa la configurazione `CineBase.BackendBaseUrl`, non più necessaria dopo l'uscita del proxy applicativo dal frontend hosted.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: gli smoke hosted verificano ora l'assenza delle superfici backend/SEO rimosse, la consegna dei template canonici statici e la disponibilità degli asset locali del dev host.
- `frontend/CineBase.Web/edge/README.md` e `frontend/CineBase.Web/edge/routes-manifest.json`: note riallineate al fatto che il frontend hosted non è più una front door applicativa o SEO runtime del prodotto.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 4.

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **437/437 PASS**.

### Iterazione 5.2 - FASE 3 completata: frontend canonical-only senza compat layer page-route

#### Added - Deliverable operativo della fase
- `docs/project/dev_iteration/5.2/FASE3_FrontendCanonicalOnly.md`: documenta la rimozione del compat layer frontend, la nuova politica `404` per le vecchie page route `.html` e il riallineamento degli smoke test hosted.

#### Changed - Routing frontend, host locale e smoke test
- `frontend/CineBase.Web/wwwroot/js/routes.js`: rimossi `LEGACY_TO_NAME`, `NAME_TO_LEGACY`, `toCanonicalUrl(...)` e la risoluzione delle route dinamiche incomplete; il runtime riconosce solo path canonici.
- `frontend/CineBase.Web/wwwroot/js/auth.js` e `frontend/CineBase.Web/wwwroot/js/route-guard.js`: i redirect interni rifiutano ora target `.html`, evitando la reintroduzione implicita del compat layer nei flussi login/social e guard.
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js`, `esito-acquisto.js`: rimosso il parsing dei vecchi query param route-based (`id`, `IdCinema`, `showId`, `orderId`).
- `frontend/CineBase.Web/Program.cs`: rimosso il redirect automatico delle vecchie page route `.html`; le vecchie entry page ora rispondono `404` e i fallback senza identificativo `/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito` non sono più serviti.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: gli smoke hosted verificano ora `404` per superfici legacy rimosse e `200` solo sulle route canoniche ancora supportate.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 3.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **438/438 PASS**.
- Grep strutturali su `frontend/CineBase.Web/wwwroot/js`: nessun riferimento residuo a page route `.html`, `LEGACY_TO_NAME`, `NAME_TO_LEGACY`, `toCanonicalUrl(...)` o parsing query route-based legacy.

#### Notes
- `docs/project/status.md` e `docs/project/dev_iteration/5.2/PianoDiLavoro.md` ora riflettono esplicitamente il completamento della FASE 3 nel flusso 5.2 e la presenza del branch di lavoro `dev_iteration_5_2`.

### Iterazione 5.2 - FASE 2 completata: backend canonical-only sotto `/api` e `/media`

#### Added - Deliverable operativo della fase
- `docs/project/dev_iteration/5.2/FASE2_BackendCanonicalOnly.md`: documenta la rimozione degli alias root legacy backend, la distinzione tra `/api/*`, `/api/media/covers` e `/media/*`, e le sole callback tecniche mantenute a root con motivazione esplicita.

#### Changed - Backend e suite test
- `backend/FilmAPI/Program.cs`: rimossi gli alias root legacy delle API e `GET /config/frontend` a root; mantenuti solo `POST /payments/stripe/webhook` e le callback OIDC root deliberate.
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: estratte le callback Google/Microsoft in mapping dedicati, così le route browser-consumate restano canoniche sotto `/api/auth/external/*` mentre le callback provider restano raggiungibili a root.
- `backend/FilmAPI/Services/ExternalAuthService.cs`: gli authorization URL esposti al frontend puntano ora ai path canonici `/api/auth/external/google/start` e `/api/auth/external/microsoft/start`.
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: il `sendBeacon` di rilascio hold usa ora la risoluzione canonica dell'API runtime invece di un path hardcoded same-origin.
- `frontend/CineBase.Web/wwwroot/js/pages/home.js`, `scheda-film.js`, `programmazione.js`, `my-cinemas.js`, `films.js`: rimossi i fallback che reintroducevano `/media` same-origin fuori da `runtime-config.js`.
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: introdotto un adapter di test che riallinea a `/api` i vecchi path root della suite storica, lasciando esclusi webhook Stripe e callback OIDC root legittime.
- `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`: aggiunti test espliciti su upload media canonico e assenza dei root alias legacy.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`, `docs/project/dev_iteration/5.2/README_AGENT_5.2.md` e `docs/project/status.md`: aggiornati con il completamento della FASE 2.

#### Verified
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **434/434 PASS**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/home.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/films.js`: **OK**.

### Iterazione 5.2 - FASE 1 completata: formalizza contratto runtime e topologie supportate

#### Added - Nuovo riferimento operativo della fase
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`: fissa il contratto runtime target (`apiBaseUrl`, `mediaBaseUrl`, `deploymentMode`), separa concettualmente `FRONTEND_PUBLIC_BASE_URL` da `CORS_ALLOWED_ORIGINS` e documenta esempi per sviluppo locale API-first, produzione static-first + backend diretto e preview edge con rewrite opzionale.

#### Changed - Decisione architetturale e documenti guida
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`: estesa con la decisione esplicita sul contratto runtime target e sulle topologie supportate della 5.2.
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`: FASE 1 marcata completata e collegata al nuovo deliverable documentale.
- `docs/project/dev_iteration/5.2/README_AGENT_5.2.md`: aggiornato l'elenco dei documenti da leggere sempre, includendo baseline FASE 0 e contratto runtime FASE 1.
- `docs/project/status.md`: aggiornata la sezione `Stato Iterazione 5.2` con il completamento della FASE 1.

#### Verified
- Nessuna nuova build o suite test eseguita in questa voce: fase puramente documentale e architetturale.

### Iterazione 5.2 - FASE 0 completata: baseline tecnica e inventario residui

#### Added - Baseline 5.2 esplicita
- `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`: nuova baseline operativa della 5.2 con build/test verdi, matrice dei residui hosted/legacy/proxy, classificazione dei file da pulire e isolamento dei template HTML da preservare per il prerender build-time.

#### Changed - Stato piano e tracking progetto
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`: FASE 0 marcata completata e collegata al nuovo deliverable documentale.
- `docs/project/status.md`: aggiunta la sezione `Stato Iterazione 5.2` con completamento FASE 0 e riferimento alla baseline condivisa.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **432/432 PASS**.
- `node --check frontend/CineBase.Web/wwwroot/js/runtime-config.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.

### Iterazione 5.2 — Pianificazione API-first, SEO edge-compatible e tutorial di confronto architetturale

#### Added — Nuovi documenti di piano e approfondimento
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`: nuovo piano operativo per superare il modello hosted/compat della 5.1 e convergere a frontend static-first, browser -> backend diretto, backend canonical-only e deploy edge come opzione reale.
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`: formalizza la direzione 5.2 come target API-first e fissa la strategia SEO canonica compatibile con Vercel/Cloudflare.
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`: dettaglia la strategia build-time per detail pubblici, `robots.txt`, `sitemap.xml` e artefatti SEO non più dipendenti dal frontend hosted.
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`: chiarisce come gestire preview deploy `noindex` su Vercel/Cloudflare, con `robots.txt`, meta/header robots e distinzione netta tra preview e produzione.
- `docs/tutorials/TUTORIAL_CONFRONTO_ARCHITETTURA_CINEBASE_API_FIRST_VS_SPA_REACT.md`: tutorial comparativo tra CineBase 5.1 hosted/proxy, CineBase 5.2 API-first e una SPA React classica.

#### Changed — Riallineamento documentale tra 5.1 e 5.2
- `docs/project/status.md`: aggiunta la pianificazione successiva 5.2 con riferimenti ai nuovi documenti, al tutorial architetturale e alla nuova direzione di progetto API-first.
- `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md`: la conclusione pro same-origin/proxy viene chiarita come raccomandazione valida nel solo contesto hosted-first della 5.1 e viene marcata come superata dal target 5.2.
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: aggiunto il link al Q&A di approfondimento 5.1.

#### Notes — Direzione fissata per la 5.2
- Modello canonico: browser -> backend diretto, con same-origin proxy o rewrite edge relegati a opzione infrastrutturale e non più a target di prodotto.
- Compat layer legacy: da rimuovere completamente, senza obbligo di retrocompatibilità con il pre-5.1 perché il progetto non è ancora stato deployato pubblicamente.
- SEO di produzione: da spostare su pipeline e prerender build-time, con preview deploy `noindex` e deploy edge/static trattati come scenari di primo livello.

#### Verified
- Nessuna nuova build o suite test eseguita in questa voce: aggiornamento documentale e di pianificazione.

### Iterazione 5.1 — Follow-up ticket validation URL: supporto robusto a base URL assoluta o relativa

#### Fixed — Generazione link/QR di validazione ticket
- `backend/FilmAPI/Services/BigliettoService.cs`: la generazione di `ValidationUrl` distingue ora correttamente tra `TICKET_VALIDATION_BASE_URL` assoluta, relativa o assente; il caso standard con path relativo viene composto con `FRONTEND_BASE_URL`, evitando QR/PDF con URL monca senza host.
- `tests/backend/Unit/BigliettoServiceTests.cs`: aggiunti test dedicati per i casi `assoluto`, `relativo`, `fallback` e normalizzazione del path.
- `backend/FilmAPI/FilmAPI.csproj`: aggiunto `InternalsVisibleTo` verso `FilmAPI.Tests` per coprire il nuovo helper senza esporlo pubblicamente.

#### Changed — Configurazione documentata
- `backend/.env` e `backend/.env.example`: chiarito che `TICKET_VALIDATION_BASE_URL` è un override opzionale; nel caso standard va mantenuto relativo (`/admin/biglietti/validazione`) e viene composto con `FRONTEND_BASE_URL`.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~BigliettoServiceTests|FullyQualifiedName~TicketIntegrationTests|FullyQualifiedName~ValidazioneTicketIntegrationTests" --verbosity minimal`: **11/11 PASS**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: non pulito per file lock su `FilmAPI.exe` già in esecuzione, ma le DLL aggiornate sono state compilate tramite il test project e i test mirati sono passati.

### Iterazione 5.1 — FASE 10 completata: decisione di cutover hosted, phase-out compat layer e rollback

#### Changed — Documentazione finale e note deploy
- `docs/project/status.md`: FASE 10 marcata completata, con decisione finale di cutover hosted, riepilogo del phase-out del compat layer e rollback minimo esplicitato.
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: FASE 10 marcata completata; aggiunto `§19.5` con esito implementazione, strategia finale hosted vs edge, durata prevista del compat layer, piano di phase-out e chiusura formale degli 8 criteri di iterazione.
- `frontend/CineBase.Web/edge/README.md`: note deploy estese con decisione operativa FASE 10, comportamento atteso dei redirect legacy in hosted vs edge, strategia futura per `robots.txt` / `sitemap.xml` e rollback rapido.

#### Notes — Decisione finale di cutover
- Il cutover approvato a fine iterazione 5.1 è quello hosted su ASP.NET Core; il target edge/static resta predisposto ma non ancora approvato come cutover pubblico orientato alla parità SEO.
- Il compat layer resta intenzionalmente attivo per la prima finestra di stabilizzazione post-cutover; gli alias API root sono il primo candidato alla rimozione, mentre i redirect 301 delle `.html` restano l'ultimo layer da rivalutare.
- I limiti dual-mode restano chiusi con questa decisione: `query -> path` accettato, SEO detail hosted-only come follow-up, `robots.txt`/`sitemap.xml` come gap pre-cutover edge.

#### Verified
- Nessuna nuova build o suite test eseguita in questa voce: aggiornamento solo documentale, basato sulle verifiche verdi della FASE 9 (`427/427 PASS`, smoke hosted e browser Edge headless).

### Iterazione 5.1 — FASE 9 completata: smoke hosted, parità `/api` e classificazione dei gap dual-mode

#### Added — Nuova copertura test e smoke
- `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`: 6 test mirati per validare la parità del namespace `/api` su auth, external exchange, catalogo pubblico, checkout, profilo, admin utenti e coerenza degli header `Location` sotto il namespace canonico.
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`: 23 smoke test hosted per route canoniche, redirect legacy `.html`, promozione query -> path in ASP.NET Core, `robots.txt`, `sitemap.xml`, header SEO, detail server-assisted e classificazione documentata dei limiti edge.
- `frontend/CineBase.Web/FrontendAssemblyMarker.cs`: marker minimale per permettere alla suite test di hostare `CineBase.Web` con `WebApplicationFactory`.

#### Fixed — Bug emersi durante la FASE 9
- `backend/FilmAPI/Endpoints/EndpointRouteLocation.cs` e gli endpoint POST interessati (`Registi`, `Films`, `Cinemas`, `Categorie`, `Sale`, `Shows`, `Checkout`, `AdminUtenti`): quando l'endpoint viene chiamato tramite `/api/*`, l'header `Location` della `201 Created` resta ora nel namespace canonico e non rientra più sugli alias legacy root.
- `frontend/CineBase.Web/Program.cs`: il JSON-LD dei detail hosted preserva ora correttamente `@context` e `@type` (`Movie`, `MovieTheater`), così la structured data dichiarata nelle FASI 6-7 e verificata in FASE 9 risulta davvero presente nel primo HTML.
- `frontend/CineBase.Web/wwwroot/css/styles.css`: rimossi riferimenti `.html` non runtime dai commenti, per evitare falsi positivi nel grep strutturale finale della fase.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **427/427 PASS**.
- `node --check` sui file JS critici della fase: **OK**.
- Grep strutturali: nessun host locale hardcoded residuo; nessun redirect hardcoded `window.location` verso `.html`; residui `.html` solo nei compat layer documentati (`routes.js`, `template-loader.js`).
- Smoke browser reale via Microsoft Edge headless: **OK** su route pubbliche, route protette, deep link utente e superfici admin principali.

#### Dual-mode classification
- `query -> path` legacy detail: **accettato per il cutover**.
- SEO server-assisted dei detail in pure static mode: **follow-up esplicito**.
- `robots.txt` e `sitemap.xml` hosted-only: **da chiudere prima di un cutover edge reale**.

### Iterazione 5.1 — FASE 8 chiusa come fallback non necessario

#### Changed — Riallineamento stato piano
- `docs/project/status.md`: FASE 8 marcata `Non necessaria` invece di `Da fare`, perché il suo scopo era un piano B documentale da usare solo in caso di blocco sull'introduzione di `/api`.
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: FASE 8 marcata `Non necessaria` e chiarita come fallback non attivato.

#### Notes
- Il fallback conservativo (`API` in root + UI sotto `/app/*` e `/backoffice/*`) era già documentato nel piano (`§3.4` e `§17`), quindi non mancava un'implementazione tecnica: mancava solo il riallineamento dello stato.
- Poiché `/api` è stato introdotto con successo in FASE 2 e poi consolidato dalle fasi successive, non ha senso mantenere FASE 8 come lavoro ancora aperto.

### Iterazione 5.1 — FASE 7 completata: predisposizione deploy dual-mode hosted + edge

#### Added — Runtime config e artefatti edge
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`: nuova configurazione runtime condivisa per `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode`, con default same-origin ma override possibili per deploy separato frontend/backend.
- `frontend/CineBase.Web/edge/_redirects`: template Cloudflare/Netlify-style con proxy `/api/*` + `/media/*`, redirect legacy `.html` e rewrite delle route canoniche verso gli HTML fisici.
- `frontend/CineBase.Web/edge/vercel.json`: template Vercel con `redirects`, `rewrites` e header prudente su `js/runtime-config.js`.
- `frontend/CineBase.Web/edge/routes-manifest.json` ed `edge/README.md`: descrizione strutturata di route canoniche, compat layer legacy, proxy richiesti, limiti SEO residui e note operative di cutover edge.

#### Changed — Runtime hosted e separazione origine frontend/backend
- `frontend/CineBase.Web/Program.cs`: il proxy same-origin del frontend hosted copre ora anche `/media/*`, oltre a `/api/*`, così immagini e asset backend restano raggiungibili anche quando il browser parla solo con il frontend ASP.NET Core.
- Tutte le pagine HTML del frontend caricano `runtime-config.js`; `api.js`, `auth.js` e gli helper cover image delle superfici pubbliche/admin usano la config runtime invece di assumere implicitamente che API e media vivano sempre sullo stesso origin hardcoded.
- `backend/FilmAPI/Program.cs`: la policy CORS `AllowCineBaseFrontend` deriva ora da `FRONTEND_BASE_URL` e può essere estesa via `FRONTEND_ALLOWED_ORIGINS`, rendendo praticabile il deploy su origin frontend separato senza toccare il codice a ogni ambiente.
- `backend/.env.example`: aggiunta la variabile `FRONTEND_ALLOWED_ORIGINS` per documentare il caso multi-origin o preview deploy.

#### Notes — Limiti residui esplicitati
- La promozione server-side dei query param legacy verso path canonici (`?id`, `?IdCinema`, `?showId`, `?orderId`) resta più ricca in hosted mode ASP.NET Core; nei template edge la query viene preservata sul path canonico base, senza re-encoding automatico nel pathname.
- L'enrichment SEO server-assisted di `/film/{id}` e `/cinema/{id}` resta una capacità del frontend hosted: il pure static export mantiene la funzionalità delle pagine ma non ancora la stessa ricchezza dell'HTML iniziale senza un successivo step di prerender/generazione.
- `robots.txt` e `sitemap.xml` restano per ora generati dal frontend hosted; l'eventuale parità completa su static hosting è documentata come follow-up esplicito, non implicita.

#### Verified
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
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.
- Grep su `frontend/CineBase.Web/wwwroot`: nessun `http://localhost:5000` o `http://localhost:5001` residuo nel runtime pubblico.

#### Changed — Chiusura documentale dei limiti residui
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: FASE 9 aggiornata per imporre la verifica e la classificazione esplicita dei tre limiti residui dual-mode (`query -> path` legacy, SEO detail hosted-only, `robots`/`sitemap` hosted-only).
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: FASE 10 aggiornata per trasformare quei limiti in una decisione di cutover esplicita, distinguendo tra gap accettati, gap da chiudere prima di un deploy edge reale e follow-up più costosi.
- Priorità raccomandata documentata: prima chiudere `robots.txt`/`sitemap.xml` se si passa davvero a edge; la promozione completa query -> path resta migliorativa; la parity SEO dei detail in pure static export richiede invece una fase dedicata di prerender o rendering edge.

### Iterazione 5.1 — Aggiornamento post-FASE 6: copy home e refresh palinsesto locale

#### Changed — Copy pubblico
- `frontend/CineBase.Web/wwwroot/index.html`: nella card "Scelta rapida" la formulazione `superficie pubblica` è stata sostituita con `pagina del sito`, per mantenere il tono più naturale e meno tecnico.

#### Fixed — Tooling rigenerazione show
- `backend/scripts/FilmApiSeeder/Program.cs`: `--reset-shows` ora elimina anche `ManualRefundReviews`, `OrdineRefunds` e `ShowCancellations` prima di rimuovere ticketing e show, allineandosi allo schema introdotto dopo la FASE 7.5.
- Verificato che il palinsesto locale fosse scaduto (`0` show futuri, ultima data `2026-05-15`) e rigenerato con il seeder per ripristinare superfici pubbliche con programmazione reale disponibile.

#### Verified
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force`: **OK**.
- Verifica DB reale via `mysqlsh`: `1992` show futuri schedulati tra `2026-05-16` e `2026-05-22`, su `20` cinema e `64` film.

### Iterazione 5.1 — FASE 6 completata: SEO reale sulle superfici pubbliche ad alto valore

#### Added — Structured data e contenuto iniziale più utile
- `frontend/CineBase.Web/wwwroot/index.html`: introdotti contenuti introduttivi orientati all'utente finale e structured data `WebSite`, così la home non dipende più solo dal grid caricato lato client per risultare significativa ai crawler.
- `frontend/CineBase.Web/wwwroot/programmazione.html`: aggiunti `h1`, intro semantica e linking interno utile; la pagina resta dinamica, ma la risposta iniziale contiene ora testo reale e contesto SEO.
- `frontend/CineBase.Web/wwwroot/js/seo.js`: esteso per gestire anche `application/ld+json`, unificando metadata head e structured data nello stesso helper condiviso.

#### Changed — Detail film/cinema con supporto server-assisted
- `frontend/CineBase.Web/Program.cs`: le route `/film/{id}` e `/cinema/{id}` fanno ora un enrichment minimo server-assisted della risposta HTML iniziale, recuperando dal backend i dati necessari per `title`, `description`, `canonical`, metadata social e JSON-LD coerenti con la risorsa richiesta.
- `frontend/CineBase.Web/wwwroot/scheda-film.html` e `my-cinemas.html`: predisposti hook per preface HTML SEO e structured data, così la pagina detail espone contenuto utile già nella risposta iniziale e viene poi rifinita dall'idratazione client.
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` e `my-cinemas.js`: canonical detail preservata sul pathname reale e structured data aggiornata a runtime con schema `Movie`, `MovieTheater` e `ItemList` quando i dati completi sono disponibili lato browser.

#### Notes — Decisione sul perimetro client-driven
- Home e programmazione restano intenzionalmente client-driven per il contenuto operativo variabile, ma con HTML iniziale molto meno povero.
- Scheda film e dettaglio cinema ricevono invece il supporto server-assisted perché sono le superfici pubbliche più condivisibili, deterministiche e ad alto valore SEO.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.
- Smoke HTTP su istanze temporanee backend/frontend: detail film e cinema espongono HTML iniziale con titolo/nome reali e header `Link rel="canonical"` coerenti.

## 2026-05-15

### Iterazione 5.1 — FASE 5 completata: hardening SEO tecnico di base

#### Added — SEO helper e superfici tecniche
- `frontend/CineBase.Web/wwwroot/js/seo.js`: nuovo helper condiviso che allinea `title`, `description`, `canonical`, `robots`, Open Graph e Twitter card alle route canoniche consolidate.
- `frontend/CineBase.Web/Program.cs`: aggiunti `GET /robots.txt` e `GET /sitemap.xml` per esporre artefatti SEO coerenti con il routing MPA canonico.

#### Changed — Metadata e indicizzazione
- `frontend/CineBase.Web/wwwroot/index.html`, `programmazione.html`, `scheda-film.html`, `my-cinemas.html`, `privacy.html`, `cookie.html`, `termini-condizioni.html`: aggiunti metadata SEO minimi per le superfici pubbliche indicizzabili.
- Pagine auth, account, checkout e backoffice: aggiunti `meta description`, `canonical` e `robots="noindex,nofollow"` coerenti con la tassonomia `utility/admin noindex pages`.
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` e `my-cinemas.js`: title, description, canonical e metadata social vengono raffinati quando i detail reali sono caricati lato client.

#### Fixed — Fallback e enforcement server-side
- `frontend/CineBase.Web/Program.cs`: ogni route pagina espone ora header `Link rel="canonical"`; le superfici non indicizzabili espongono anche `X-Robots-Tag: noindex, nofollow`.
- `frontend/CineBase.Web/Program.cs`: il fallback tecnico `/film` senza identificativo viene marcato `noindex` per evitare collisioni SEO con i detail reali `/film/{id}`.
- `sitemap.xml`: pubblica sempre l'insieme statico indicizzabile e prova ad arricchirsi con detail film/cinema quando il backend canonico è disponibile, senza andare in errore se il backend non è raggiungibile.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/seo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.
- Smoke HTTP su istanza temporanea frontend: `robots.txt` **200**, `sitemap.xml` **200**, `X-Robots-Tag` su `/film` e `Link rel="canonical"` su `/film` e `/programmazione` verificati.

### Iterazione 5.1 — FASE 4.1 completata: cleanup mirato e consolidamento routing

#### Fixed — Loader admin e residui orfani
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: `/admin` e tutte le route admin legacy/canoniche vengono ora trattate come `admin shell`, evitando il fetch di `navbar-admin.html` e `footer-admin.html`.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: il caricamento di `cookie-banner.js` resta coerente anche sulle superfici admin, indipendentemente dall'ordine di bootstrap tra loader e admin shell.
- `frontend/CineBase.Web/wwwroot/components/footer-admin.html`: rimosso come file orfano.

#### Changed — Cleanup frontend a basso rischio
- `frontend/CineBase.Web/wwwroot/js/routes.js`: rimossi gli export pubblici non consumati `buildUrl`, `LEGACY_PATHS`, `CANONICAL` e `LEGACY_TO_NAME`; il compat layer interno resta attivo dove serve.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: rimossi gli eventi custom `routeguard:*` senza listener nel repository.
- `frontend/CineBase.Web/wwwroot/js/api.js`: rimosso `API.getAccountSecurity()` perché il consumer reale usa `Auth.getAccountSecurity()`.
- `frontend/CineBase.Web/Program.cs`: refactor minimo dei mapping pagina tramite `MapPages(...)`, senza variazioni funzionali dei path canonici o dei redirect legacy.

#### Notes
- Fonte unica dettagliata dell'audit e dello stato finale della fase: `docs/project/dev_iteration/5.1/FASE4_1_AuditFrontend.md`.
- Compat layer mantenuto intenzionalmente: redirect legacy `.html`, mapping legacy in `routes.js`, parsing legacy nei page script e fallback server-side senza ID ancora classificati come reti di sicurezza.
- I fallback server-side `/film` e `/prenotazione/*` senza identificativo non sono stati irrigiditi in questa voce per evitare regressioni fuori perimetro.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/routes.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/template-loader.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **0w/0e**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.

### Iterazione 5.1 — FASE 4.1: audit statico frontend completato

#### Changed — Classificazione residui frontend
- Audit completato su `frontend/CineBase.Web/Program.cs`, `routes.js`, `route-guard.js`, `template-loader.js`, `admin-shell.js`, `api.js`, `auth.js`, componenti HTML e page script.
- `Program.cs`: nessun metodo morto rilevato; confermati invece compat layer attivi e struttura migliorabile per duplicazioni con il routing JS.
- Compat layer classificati come ancora attivi: redirect legacy `.html`, mapping `LEGACY_TO_NAME`, parsing query legacy nei page script che supportano ancora il cutover e il rollback.

#### Found — Candidati cleanup e fragilità
- `frontend/CineBase.Web/wwwroot/components/footer-admin.html`: componente di fatto irraggiungibile nel bootstrap corrente.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: reference fantasma a `navbar-admin.html`, file non presente in `wwwroot/components`.
- `frontend/CineBase.Web/wwwroot/js/routes.js`: export pubblici non consumati (`buildUrl`, `LEGACY_PATHS`, esposizione diretta di `CANONICAL`/`LEGACY_TO_NAME`).
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: eventi `routeguard:*` emessi senza listener noti nel repository.
- `frontend/CineBase.Web/Program.cs`: fallback `/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito` senza identificativo classificati come reti di sicurezza da rivalutare, non come flussi canonici target.

#### Notes
- Fonte unica dettagliata dell'audit: `docs/project/dev_iteration/5.1/FASE4_1_AuditFrontend.md`.
- Nessun cleanup o refactor applicato in questa voce: la fase documenta l'audit e separa chiaramente i residui legacy ancora necessari dai candidati morti o ridondanti.
- Le fasi successive restano allineate al principio di non rimuovere il compat layer senza decisione esplicita e verifica dedicata.

#### Verified
- Nessun test automatico eseguito: audit statico/documentale.

### Iterazione 5.1 — FASE 4.1 pianificata: audit frontend post-migrazione e consolidamento routing

#### Added — Documentazione di piano e stato
- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`: aggiunta `FASE 4.1` dedicata ad audit frontend post-migrazione, classificazione del codice (`attivo`, `compat layer temporaneo`, `probabilmente morto`, `morto verificato`), consolidamento di `frontend/CineBase.Web/Program.cs` e impatto sulle fasi successive.
- `docs/project/status.md`: aggiornata la tabella di avanzamento Iterazione 5.1 con `FASE 4.1` in corso e aggiunto riepilogo sintetico del suo perimetro.

#### Notes
- La `FASE 4.1` nasce per separare il consolidamento post-migrazione dal lavoro SEO della `FASE 5`, evitando cleanup fuori piano o rimozioni premature del compat layer.
- Il compat layer legacy resta transitorio ma ancora attivo finché l'audit non distingue chiaramente ciò che è necessario da ciò che è davvero morto o ridondante.
- Le fasi successive (`FASE 5`, `FASE 7`, `FASE 9`, `FASE 10`) vengono riallineate per dipendere dal routing consolidato e dall'inventario prodotto dalla `FASE 4.1`.

#### Verified
- Nessun test automatico eseguito: aggiornamento documentale/pianificazione.

## 2026-05-14

### Iterazione 5.1 — Fix post-FASE 4: proxy dev `/api` e social login con acceptance legale

#### Fixed — Runtime frontend development
- `frontend/CineBase.Web/Program.cs`: aggiunto proxy same-origin per `/api/{**path}` verso il backend configurato, con inoltro di metodo, query string, body e header non hop-by-hop.
- `frontend/CineBase.Web/Program.cs`: aggiunto `GET /favicon.ico` con risposta `204 No Content` per eliminare il rumore 404 durante gli smoke browser locali.
- `frontend/CineBase.Web/appsettings.Development.json`: introdotta la chiave `CineBase.BackendBaseUrl` con default locale `http://localhost:5000`, più override via `CINEBASE_BACKEND_BASE_URL`.

#### Fixed — Social login / legal acceptance
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`: i token e il profilo utente vengono salvati prima di chiamare `POST /api/auth/me/legal-acceptance`, evitando il fallimento anonimo del flusso dopo exchange social riuscito.
- In caso di errore durante l'acceptance legale, la sessione viene ripulita con `Auth.clearAuth()` per evitare stato auth parziale o incoerente nel browser.
- Il redirect finale usa la route canonica home (`/`) come fallback, non il legacy `/index.html`.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **0w/0e**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **0w/0e**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **0w/0e**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.

### Iterazione 5.1 — FASE 4: Migrazione helper shared, navigazione e flussi critici

#### Added — Helper canonici frontend
- `routes.js`: aggiunti `appendQuery`, `buildUrl` e `toCanonicalUrl` per comporre URL canoniche, preservare query/hash e normalizzare redirect interni legacy verso clean routes.

#### Changed — Auth, guard e shell
- `route-guard.js`: permessi migrati da path `.html` a route names canonici; i legacy path restano supportati solo tramite `Routes.resolveName()`.
- `auth.js`: `sanitizeRedirectPath()` usa la validazione Routes e normalizza redirect post-login/social verso URL pulite.
- `AuthEndpoints.cs`, `ExternalAuthService.cs`, `AuthService.cs`, `UserAdminService.cs`, `AccountDeletionService.cs`, `BigliettoService.cs`, `PagamentoService.cs`: URL frontend generati dal backend allineati alle route canoniche per OIDC, reset/setup password, inviti admin, conferma cancellazione, validazione biglietti e ritorni Stripe.
- `api.js`, `template-loader.js`, `admin-shell.js`, `navbar.js`: detection admin, layout, sidebar, active state e fallback di logout allineati a `/admin/*`, `/account` e `/`.

#### Changed — Navigazione e flussi critici
- `navbar-landing.html`, `footer-landing.html` e link HTML statici aggiornati alle route canoniche.
- Programmazione, scheda film e cinema usano `/film/{id}`, `/cinema`, `/cinema/{id}` e `/prenotazione/posti/{showId}`.
- Checkout e profilo usano `/prenotazione/pagamento/{orderId}`, `/prenotazione/esito/{orderId}` e `/account`.
- Admin shows e rimborsi usano `/admin/rimborsi/revisioni?showCancellationId=...`.
- Test backend aggiornati per aspettarsi URL canoniche nelle email e nei redirect auth.

#### Verified
- `node --check` sui JS modificati: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **0w/0e**.
- Grep strutturali: **OK**; nessun host locale hardcoded, nessun `window.location` diretto a `.html`, residui `.html` solo in `routes.js` (compat legacy) e `template-loader.js` (componenti statici).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **0w/0e**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **0w/0e**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**.

#### Notes
- I file `.html` fisici restano in `wwwroot` come dettaglio implementativo e compat layer; FASE 4 rimuove la dipendenza semantica dai link/redirect critici, non i file fisici.

### Iterazione 5.1 — FASE 3: Clean routes frontend ASP.NET Core e redirect legacy `.html`

#### Changed — Serving frontend canonico
- `frontend/CineBase.Web/Program.cs`: rimosso il redirect `/ -> /index.html`; introdotti mapping espliciti per le route canoniche pulite (`/`, `/programmazione`, `/film/{idSlug}`, `/cinema`, `/cinema/{idSlug}`, `/accedi`, `/account`, `/prenotazione/*`, `/admin/*`, pagine legali e utility).
- I file `.html` restano in `wwwroot` come dettaglio implementativo, serviti tramite route canoniche.
- `/api/*` non viene intercettato dal frontend; gli asset statici continuano a passare da `UseStaticFiles()`.

#### Added — Redirect legacy pagine
- Redirect 301 da tutte le pagine `.html` alle URL canoniche.
- Query string preservate; i parametri dinamici principali vengono promossi nel path canonico: `id` -> `/film/{id}`, `IdCinema` -> `/cinema/{id}`, `showId` -> `/prenotazione/posti/{showId}`, `orderId` -> `/prenotazione/pagamento/{orderId}` e `/prenotazione/esito/{orderId}`.

#### Changed — Compatibilità runtime canonica
- `routes.js`: `Routes.getPath()` restituisce ora path canonici; aggiunto riconoscimento delle route dinamiche pulite e parsing parametri base.
- `route-guard.js`: permessi risolti anche da route canoniche, inclusi path dinamici e area admin.
- `template-loader.js`: landing/admin shell riconosciute anche tramite route names canonici.
- `api.js`: admin area detection e fallback forbidden allineati alle route canoniche.
- `navbar.js`: active state compatibile con equivalenza legacy/canonica.
- `scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js`, `esito-acquisto.js`: lettura dei parametri da path canonico oltre che da query legacy.

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **0w/0e**
- `node --check` su `routes.js`, `route-guard.js`, `template-loader.js`, `api.js`, `navbar.js`, `scheda-film.js`, `my-cinemas.js`, `acquista.js`, `pagamento.js`, `esito-acquisto.js`: **OK**
- Smoke HTTP frontend: **OK** su route canoniche, redirect legacy `.html`, asset statici e `/api/*` non intercettato
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **0w/0e**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **0w/0e**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS**

#### Notes
- I link hardcoded `.html` ancora presenti in componenti e page script restano compatibili grazie ai redirect legacy; la loro rimozione sistematica è prevista nella FASE 4.

### Iterazione 5.1 — FASE 1: URL strategy canonica e route manifest centralizzato

#### Added — `routes.js`
- `frontend/CineBase.Web/wwwroot/js/routes.js`: modulo centralizzato con 31 route canoniche (pubbliche, auth, account, admin), mapping legacy `.html` → nome canonico, mapping nome → legacy path, helper `getPath(name, params)`, `getCanonical(name, params)`, `resolveName(pathname)`, `isValidInternalPath(path)`, `LEGACY_PATHS` set.

#### Changed — Adozione Routes in helper condivisi
- `route-guard.js`: `getDefaultLandingPath` usa `Routes.getPath()` con fallback; `login redirect` e `forbidden redirect` usano Routes.
- `auth.js`: `getDefaultLandingPath()` e `redirectToLogin()` usano `Routes.getPath()` con fallback.
- `admin-shell.js`: `ADMIN_PATHS` e `PAGE_TITLES` costruiti dinamicamente da Routes; sidebar link, user menu e logout usano `Routes.getPath()` con fallback.
- `navbar.js`: active state check usa Routes per risolvere `/` ↔ home path.

#### Changed — HTML aggiornati
- 27 file HTML: aggiunto `<script src="/js/routes.js">` prima di `route-guard.js` (`conferma-cancellazione.html` escluso perché non carica route-guard).

#### Verified
- `node --check` routes.js, route-guard.js, auth.js, admin-shell.js, navbar.js: **OK**
- `dotnet build backend`: **0w/0e**
- `dotnet build frontend`: **0w/0e**
- `dotnet build tests`: **0w/0e**
- `dotnet test`: **398/398 PASS**

#### Notes
- Durante la FASE 1, `Routes.getPath()` restituisce ancora i path legacy (`.html`) perché il serving frontend non è ancora migrato. Il comportamento cambierà in FASE 3.
- Tutti i file toccati mantengono fallback safe se `Routes` non è disponibile.

### Iterazione 5.1 — FASE 2: Namespace API `/api` e compat layer transitorio

#### Changed — Backend: `/api` namespace canonico
- Tutti i 16 file endpoint (`*Endpoints.cs`): firma `Map*Endpoints(this WebApplication app)` → `Map*Endpoints(this IEndpointRouteBuilder endpoints)`, inclusi metodi privati in `ProgrammazioneEndpoints.cs`, `AuthEndpoints.cs`.
- `Program.cs`: introdotto `var api = app.MapGroup("/api")`; tutti gli endpoint registrati sotto `/api` **e** in root come legacy alias.
- `/config/frontend` spostato sotto `/api/config/frontend` (canonico) e mantenuto anche a root (legacy).
- Stripe webhook (`/payments/stripe/webhook`) mantenuto solo a root — callback esterno, non API frontend.
- OIDC callback Google/Microsoft (`/auth/external/google/callback`, `/auth/external/microsoft/callback`) preservati ai path originali registrati nei provider console.

#### Changed — Frontend: `/api` prefix e rimozione host hardcoded
- `api.js`: `API_BASE_URL` da `'http://localhost:5000'` a `'/api'`; `apiFetch` usa `${API_BASE_URL}${endpoint}`; `uploadCover` e `getOrdinePdf` usano `${API_BASE_URL}/...`.
- `auth.js`: tutti i 10 fetch diretti usano `${API_BASE_URL}/auth/...` → risolti a `/api/auth/...`.
- `scheda-film.js`, `programmazione.js`, `my-cinemas.js`, `home.js`, `films.js`: `getCoverImage` senza host (path relativi `/media/...`).
- `acquista.js`: `navigator.sendBeacon` a `/api/checkout/holds/...`.

#### Verified
- `dotnet build backend`: **0w/0e**
- `dotnet build frontend`: **0w/0e**
- `dotnet build tests`: **0w/0e**
- `dotnet test`: **398/398 PASS**
- `node --check` su `api.js`, `auth.js`, `routes.js`, `scheda-film.js`, `programmazione.js`, `my-cinemas.js`, `home.js`, `acquista.js`, `films.js`: **OK**
- `rg localhost:5000` su `frontend/wwwroot` (JS/HTML): **nessun riscontro**

#### Notes
- Il compat layer legacy (alias root) è documentato come **temporaneo** — sarà rimosso dopo FASE 3 e FASE 4 quando il frontend sarà completamente migrato.
- `API_BASE_URL` relativo a `/api` funziona in deployment same-origin; per dev cross-origin (port 5001 → 5000) serve un proxy o CORS, gestito nella FASE 7.
- I webhook Stripe e le callback OIDC social restano ai path esterni originali per compatibilita con le registrazioni console provider.

### Iterazione 5.1 — FASE 0: Preflight, baseline e inventario rotte

#### Added — Documentazione
- `docs/project/dev_iteration/5.1/FASE0_Inventario.md`: inventario completo di 28 pagine HTML, ~90 route API, ~130 riferimenti `.html` in 34 file, 46 `window.location` redirect in 19 file JS, 16 query params, 3 hash section; matrice collisioni tra URL canoniche proposte e API esistenti; evidenziate 3 collisioni critiche (`/admin/*`, `/programmazione`, `/film` vs `/films`).

#### Verified — Baseline
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **0w/0e**
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **0w/0e**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **0w/0e**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **398/398 PASS**
- `node --check` su api.js, auth.js, route-guard.js, template-loader.js, admin-shell.js, navbar.js: **OK**

#### Changed — Documentazione progetto
- `docs/project/status.md`: aggiunta sezione Stato Iterazione 5.1 con tabella FASI 0-10.
- `docs/project/changelog.md`: questa voce.

#### Notes
- La strategia `/api` namespace è architetturalmente obbligatoria: senza, le collisioni tra `/admin/*` API e `/admin/*` UI rendono impraticabile la mappa URL proposta.
- La baseline a 398 test PASS è il punto di riferimento per tutte le fasi successive.

---

## 2026-05-11

### Iterazione 5 — Allineamento `.env` con `.env.example`
- `backend/.env`: aggiunte 10 variabili assenti (rate limiting x4, versionamento legale x4, cleanup intervals x2) — ora 73 righe, coerente con tutte le variabili lette da `Program.cs` e dai service.
- `dotnet test tests\backend\FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP** (29 s).

### Iterazione 5 — FASE 10: Documentazione finale e consuntivo

#### Changed — `.env.example`
- Aggiunte 8 variabili mancanti: `LOGIN_RATE_LIMIT_PERMITS`, `LOGIN_RATE_LIMIT_WINDOW_SECONDS`, `FORGOT_PASSWORD_RATE_LIMIT_PERMITS`, `FORGOT_PASSWORD_RATE_LIMIT_WINDOW_SECONDS`, `REFRESH_TOKEN_CLEANUP_INTERVAL_MINUTES`, `HOLD_CLEANUP_INTERVAL_MINUTES` con sezioni commentate.
- Totale: 52 variabili documentate, coerenti con `Program.cs` e tutti i service.

#### Changed — Documentazione progetto
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: FASE 10 marcata completata; aggiunto §13 Consuntivo Finale con metriche quantitative, copertura funzionale, verifica 18 vincoli sicurezza e limitazioni residue.
- `docs/project/status.md`: FASE 10 marcata completata; aggiunto riepilogo documentazione e consuntivo iterazione con tabella metriche iniziali/finali.
- Verificati 4 tutorial chiave: social login (814 righe), GDPR completo (575 righe), quick reference GDPR (115 righe), gestione rimborsi (526 righe) — tutti coerenti con lo stato reale del codice.

#### Notes
- Iterazione 5 completata al 100% (FASE 0-10). 398/398 test PASS. 47 criteri di accettazione soddisfatti. 18 vincoli di sicurezza verificati.

### Iterazione 5 — FASE 9: Smoke test runtime e verifica manuale sicurezza

#### Verified — Build e test
- `dotnet build backend\FilmAPI\FilmAPI.csproj`: **0 warning, 0 errori**.
- `dotnet build frontend\CineBase.Web\CineBase.Web.csproj`: **0 warning, 0 errori**.
- `dotnet build tests\backend\FilmAPI.Tests.csproj`: **0 warning, 0 errori**.
- `dotnet test tests\backend\FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP** (29 s).
- `node --check` su tutti i file `.js` in `frontend/wwwroot/js/`: **OK, nessun errore**.

#### Verified — Security grep (14 aree)
- **Redirect sanitization**: `sanitizeRedirectPath` in `auth.js`, `login.js`, `social-login-complete.js` + `RedirectUrlValidator` backend — solo path relativi interni.
- **Token SHA-256**: `AccountTokenService` e `ExternalAuthService` usano `SHA256.HashData` — nessun token in chiaro.
- **Anti-enumeration forgot-password**: `AuthService.ForgotPasswordAsync` risposta generica + rate limiting `ForgotPasswordRateLimit` (3 req/5min).
- **AuthVersion + revoca sessioni**: incremento e revoca refresh token su cambio/reset password (`AuthService`), cambio ruolo e assegnazioni cinema (`UserAdminService`).
- **Blocco social per ruoli elevati**: `ExternalAuthService` verifica `existingUser.Ruolo != UserRole.User` (linee 221, 265).
- **Account state guards**: `IsDisabled` e `AnonymizedAtUtc` controllati in `AuthService`, `AccountDeletionService`, `ExternalAuthService`, `UserAdminService`.
- **Authorization policies**: `AdminOnly`, `PowerUserOrAdmin`, `CinemaStaffOrPowerUserOrAdmin`, `GlobalBackoffice` su tutti gli endpoint pertinenti.
- **Rate limiting**: `LoginRateLimit` (10/min), `ForgotPasswordRateLimit` (3/5min) configurati e applicati.
- **Show cancellation blocks**: `SeatHoldService`, `CheckoutService`, `PagamentoService`, `ValidazioneBigliettoService`, `ShowService`, `ProgrammazioneService` bloccano/filtrano `ShowState.Cancelled`.
- **CustomerEmail Stripe**: `PagamentoService` valorizza `CustomerEmail` per precompilazione form Stripe.
- **Route guard hardening**: `route-guard-pending`, `auth:ready`, `RouteGuard.whenReady()`, bootstrap differito in `admin-shell.js`, `template-loader.js`, `api.js`.
- **Legal pages routing**: `privacy.html`, `cookie.html`, `termini-condizioni.html`, `conferma-cancellazione.html` registrate in `route-guard.js` e `template-loader.js`.
- **Legal links**: footer, login, registrazione, pagamento, social-login-complete linkano le pagine legali.
- **Configuration coherence**: `.env.example` (44 variabili) coerente con `Program.cs`.

#### Notes
- Verifica statica completa: 20 aree di sicurezza verificate tramite build, test, `node --check` e grep mirati. Tutte coerenti con i vincoli di sicurezza del `PianoDiLavoro.md` §1.3.
- **Verifica browser reale completata**: login Google/Microsoft, Stripe test mode, SMTP — tutti i flussi Admin, PowerUser, CinemaStaff, User e anonimo funzionanti su UX account (FASE 6.1), GDPR (FASE 7.1), CinemaStaff (FASE 7.2), route guard (FASE 7.3), compliance web (FASE 7.4) e annullamento/rimborsi (FASE 7.5).

### Fix — UX annullamento show e visibilità errori modale

#### Fixed — Modale annullamento show
- `frontend/CineBase.Web/wwwroot/js/utils.js`: i toast vengono ora portati sopra ai modali con `z-index` esplicito e `aria-live`, evitando che avvisi e errori restino nascosti dietro al popup di annullamento.
- `frontend/CineBase.Web/wwwroot/shows.html`: aggiunto messaggio inline nel modale di annullamento show per mostrare errori di validazione e API direttamente nel contesto dell'azione.
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: gli errori su motivo mancante, checkbox di conferma rimborso non selezionata, casi a revisione manuale e fallimenti backend vengono mostrati sia inline sia come toast; il riepilogo finale include anche email inviate e email non inviate.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/utils.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter ShowCancellation`: **35/35 PASS, 0 FAIL, 0 SKIP**.
- Verifica DB reale con `mysqlsh`: show `8960` annullato, ordine `ORD-20260511155700-eb69cdf8`, refund `re_3TVwDBKia25E7J9L190ZC9Dq` con `StripeRefundStatus = succeeded`, biglietti cancellati ed email tracciata senza errore.

### Fix — Orario show su biglietti e-mail/PDF

#### Fixed — Stampa orario locale spettacolo
- Verificato via `mysqlsh` l'ordine reale `ORD-20260511155700-eb69cdf8`: lo show `8960` era correttamente salvato a `2026-05-12 20:15:00`; il problema non era un aggancio ordine-show errato.
- `backend/FilmAPI/Services/ShowDateTimeFormatter.cs`: aggiunto formatter condiviso per stampare l'orario spettacolo come valore locale del cinema, senza conversione timezone.
- `backend/FilmAPI/Services/EmailService.cs`: la conferma acquisto e le email di annullamento show non convertono più `StartAtUtc` da UTC a Europe/Rome prima della stampa.
- `backend/FilmAPI/Services/PdfService.cs`: il PDF biglietti non converte più `StartAtUtc` da UTC a Europe/Rome, evitando lo slittamento `20:15` → `22:15` in periodo ora legale.

#### Changed — Test biglietti
- `tests/backend/Integration/TicketIntegrationTests.cs`: lo scenario PDF usa uno show salvato a `12/05/2026 20:15` e verifica esplicitamente che il testo generato contenga `Data e ora show: 12/05/2026 20:15`.

#### Verified
- `mysqlsh --sql --uri "root:root@localhost:3306" --schema "film-api-db"`: ordine `ORD-20260511155700-eb69cdf8` verificato su DB reale con show `Lei`, `CineBase Bergamo Orio - Sala 3`, `StartAtUtc = 2026-05-12 20:15:00`.
- `dotnet test "tests\\backend\\FilmAPI.Tests.csproj" --filter "FullyQualifiedName~TicketIntegrationTests"`: **6/6 PASS, 0 FAIL, 0 SKIP**.

### Iterazione 5 — Geolocalizzazione: preferenza temporanea e allineamento GDPR

#### Added — Preferenza geolocalizzazione
- `frontend/CineBase.Web/wwwroot/js/geolocation-preferences.js`: nuovo helper condiviso per salvare in `localStorage` solo la scadenza `cb_geo_sort_enabled_until`, con TTL di 7 giorni.
- `programmazione.html`, `scheda-film.html` e `my-cinemas.html`: incluso il nuovo helper prima degli script pagina.
- UI geolocalizzazione aggiornata con stato "Ordinamento per distanza attivo" e azione "Disattiva".

#### Changed — Ordinamento cinema per distanza
- `programmazione.js` e `scheda-film.js`: al rientro pagina viene riutilizzato l'ordinamento per distanza solo se la preferenza non è scaduta e il permesso browser è già `granted`; se il permesso è `prompt` o `denied`, resta il link manuale "Usa la mia posizione".
- `my-cinemas.js`: applicata la stessa preferenza temporanea anche all'elenco cinema, senza salvare coordinate nel browser.
- `frontend/CineBase.Web/wwwroot/js/api.js`: `getMyCinemas()` accetta `lat`/`lng` opzionali.
- `backend/FilmAPI/Endpoints/ProgrammazioneEndpoints.cs`, `IProgrammazioneService.cs`, `ProgrammazioneService.cs`: `/my-cinemas` accetta `lat`/`lng` opzionali e riusa la logica di ordinamento per distanza di `/programmazione/cinemas`.

#### Changed — Informative legali
- `frontend/CineBase.Web/wwwroot/privacy.html`: chiarito che le coordinate restano solo in memoria e che viene ricordata per 7 giorni solo la preferenza di ordinamento per distanza.
- `frontend/CineBase.Web/wwwroot/cookie.html`: documentata la chiave `cb_geo_sort_enabled_until`, la durata di 7 giorni e l'assenza di persistenza delle coordinate.
- `frontend/CineBase.Web/wwwroot/js/legal-config.js`: aggiunta `cb_geo_sort_enabled_until` all'inventario `localStorage` e aggiornata la descrizione dell'integrazione geolocalizzazione.

#### Fixed — Primo consenso geolocalizzazione
- `programmazione.js`, `scheda-film.js` e `my-cinemas.js`: timeout geolocalizzazione più ampio quando il permesso è ancora `prompt`, evitando il falso errore deterministico al primo consenso del browser.

#### Verified
- `node --check` su `geolocation-preferences.js`, `programmazione.js`, `scheda-film.js`, `my-cinemas.js`, `api.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 errori; warning MSB3026 perché `FilmAPI.exe` era bloccato dal processo runtime locale).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter FullyQualifiedName~ProgrammazioneIntegrationTests --verbosity minimal`: **23/23 PASS, 0 FAIL, 0 SKIP**.

### Iterazione 5 — FASE 8: Test automatici estesi auth/security

#### Added — Nuovi test (28 nuovi metodi)

**CinemaStaffAuthorizationIntegrationTests** (10 nuovi test):
- `CS3` riscritto: verifica effettiva che il social login Google rifiuta account `CinemaStaff` con redirect contenente `error=`.
- `CS3B`: verifica social login Microsoft rifiuta `CinemaStaff`.
- `CS12`: `/staff/me/cinemas` restituisce `401` per anonimo.
- `CS13`: Admin aggiorna assegnazioni cinema (PUT con multiple assegnazioni).
- `CS14`: Cambio assegnazioni incrementa `AuthVersion` dell'utente target.
- `CS15`: Staff crea show nel cinema autorizzato con `CanManageShows`.
- `CS16`: Staff non può creare show in cinema non autorizzato (`403`).
- `CS17`: Staff non può accedere a `POST /films` (`403` catalogo globale).
- `CS18`: Staff non può accedere a `POST /cinemas` (`403` CRUD cinema).
- `CS19`: Staff può accedere a `GET /auth/me` (profilo).
- `CS20`: PowerUser mantiene accesso globale a film e show.

**ExternalAuthIntegrationTests** (3 nuovi test):
- `EX21`: Google con email non verificata (`EmailVerified = false`) — verifica comportamento corrente.
- `EX22`: Microsoft con provider rejection simulato (identificatore stabile mancante) — errore restituito al frontend.
- `EX23`: Microsoft con issuer/tenant mismatch simulato via `ThrowOnExchange`.

**AdminUserSecurityIntegrationTests** (3 nuovi test):
- `AU31`: `GET /admin/utenti/roles` espone ruoli assegnabili con metadati corretti (`Value`, `RequiresCinemaAssignments`, `CanInvite`, `CanAssignExisting`).
- `AU32`: Non-admin (PowerUser, User, anonimo) non possono accedere a `/admin/utenti/roles`.
- `AU33`: Invito `CinemaStaff` su email social-only esistente restituisce errore (`Conflict`/`BadRequest`).

**AccountDeletionIntegrationTests** (3 nuovi test):
- `AD22`: Admin export utente via `POST /admin/utenti/{id}/export` restituisce JSON completo.
- `AD23`: Anonimizzazione utente `CinemaStaff` revoca automaticamente le assegnazioni attive.
- `AD24`: Rimozione `ExternalLogins` dopo anonimizzazione consente la ri-registrazione social con la stessa email.

**ShowCancellationIntegrationTests** (3 nuovi test):
- `RetryFailedRefunds_DoesNotDuplicateRefunds`: refund ritentato non duplica `StripeRefundId` né movimenti credito.
- `Cancel_SendEmail_TracksEmailSent`: email show cancellation inviata se richiesta, tracciata nel `ShowCancellationResultDTO`.
- `RetryFailedEmails_RetriesEmailSending`: retry email dopo fallimento iniziale — email inviata con successo al secondo tentativo.

**LegalAcceptanceIntegrationTests** (nuovo file, 6 test):
- `LA1`: Registrazione senza accettazione legale viene rifiutata.
- `LA2`: Registrazione con accettazione legale salva versioni e timestamp su `User`.
- `LA3`: Social login nuovo account salva automaticamente le versioni legali correnti.
- `LA4`: Utente autenticato può accettare documenti legali via `POST /auth/me/legal-acceptance`.
- `LA5`: Endpoint legal-acceptance richiede autenticazione (`401` per anonimo).
- `LA6`: `/config/frontend` espone versioni legali e flag DPO nel nodo `legal`.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **398/398 PASS, 0 FAIL, 0 SKIP** (28 nuovi).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK** (0 warning, 0 errori).
- `node --check` su tutti i file JS critici: **OK**.
- grep mirati (`route-guard-pending`, `auth:ready`, legal links, `CustomerEmail`, badge ruolo, `getCurrentPosition`): **tutti coerenti**.

## 2026-05-10

### Iterazione 5 — Review post-FASE 7.5, hardening e testing aggiuntivo

#### Fixed — Review findings e hardening
- `backend/FilmAPI/Services/PagamentoService.cs`: il webhook Stripe tardivo su show già annullato non emette più ticket e prova il rimborso coerente; i casi non chiudibili automaticamente vengono instradati verso revisione manuale.
- `backend/FilmAPI/Services/ShowCancellationService.cs`: irrigidita la gestione di `PaymentIntent` mancante, recovery da Checkout Session, blocchi del flusso automatico su show iniziati/passati o ticket validati, ricerca `search` sulle manual review e cleanup dei warning nullable.
- `backend/FilmAPI/Endpoints/ShowCancellationEndpoints.cs` e `backend/FilmAPI/Services/IShowCancellationService.cs`: `GET /show-cancellations/manual-reviews` supporta filtro `search` lato endpoint/interfaccia.
- `backend/FilmAPI/Services/ShowService.cs`, `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`, `backend/FilmAPI/DTO/ShowDTO.cs` e `backend/FilmAPI/Services/IShowService.cs`: esposti metadata di cancellazione solo alle richieste backoffice, evitando leak di conteggi operativi sul listing pubblico degli show.
- `frontend/CineBase.Web/wwwroot/shows.html` e `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: aggiunto dettaglio annullamento per show già cancellati, CTA `Processa pending`, `Retry refund`, `Retry email` e link diretto al workspace `refund-review.html`; dopo un cancel con review manuali la UI propone l'apertura del workspace dedicato.
- `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`: supporto al filtro `showCancellationId` via query string e invio email opzionale in fase di risoluzione manuale.
- `backend/FilmAPI/Services/AccountDeletionService.cs`: resa deterministica la richiesta cancellazione account eliminando la race dell'invio email fire-and-forget nei test.

#### Added — Test e verifiche aggiuntive
- `tests/backend/Integration/ShowCancellationIntegrationTests.cs`: copertura aggiuntiva per ricerca manual review (`order code`, email, titolo film) e visibilità dei metadata cancellation solo per Admin/PowerUser.
- `tests/backend/Integration/AccountDeletionIntegrationTests.cs`: assert aggiornate per eliminare warning nullable/analyzer senza ridurre la copertura.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter FullyQualifiedName~ShowCancellationIntegrationTests --verbosity minimal`: **32/32 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter FullyQualifiedName~AccountDeletionIntegrationTests --verbosity minimal`: **22/22 PASS, 0 FAIL, 0 SKIP**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **370/370 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj -t:Rebuild --verbosity minimal`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `node --check` su `shows.js`, `refund-review.js`, `api.js`, `admin-shell.js`: **OK**.

### Iterazione 5 — FASE 7.5: Annullamento show, rimborsi e notifiche utenti

#### Added — Backend model & migration
- `Model/ShowState.cs`: enum `Scheduled = 0`, `Cancelled = 1`.
- `Model/Show.cs`: esteso con `State`, `CancelledAtUtc`, `CancelledByUserId`, `CancellationReason`, `CancellationPublicMessage`.
- `Model/ShowCancellation.cs`: entità con motivo, messaggio pubblico, note interne, RefundMode, EmailRequested, FK su Show e User.
- `Model/OrdineRefund.cs`: entità con RefundStatus, Metodo, importi carta/credito, StripeRefundId, FailureMessage, retry count, email tracking.
- `Model/RefundStatus.cs`: enum `Pending = 0`, `Processing = 1`, `Completed = 2`, `Failed = 3`, `Partial = 4`.
- `Model/ManualRefundReview.cs`: entità per workspace manuale con ReasonCode, Status, Resolution, FK su ShowCancellation, Ordine, User e reviewed-by.
- `Model/Biglietto.cs`: esteso con `CancelledAtUtc`, `CancelledByUserId`, `CancellationReason`, `OrdineRefundId`.
- `Data/FilmDbContext.cs`: 3 nuovi DbSet + configurazioni EF con unique index e FK Restrict/SetNull.
- `Migrations/20260510184044_AddShowCancellationAndRefunds.cs`: migration creata e applicata al DB reale.

#### Added — DTOs
- `DTO/ShowCancellationDTO.cs`: 12 nuovi DTO (`ShowCancellationPreviewDTO`, `ShowCancellationRequestDTO`, `ShowCancellationResultDTO`, `ShowCancellationDetailDTO`, `OrdineRefundDTO`, `ManualRefundReviewListDTO`, `ManualRefundReviewItemDTO`, `ResolveManualRefundReviewDTO`, `ManualRefundReviewResultDTO`, `ShowCancellationEmailDTO`).
- `DTO/ShowDTO.cs`: esteso con `State`, `CancelledAtUtc`, `CancellationReason`, `CancellationPublicMessage`.

#### Added — Stripe gateway
- `Services/StripeGateway.cs`: nuovi DTO `StripeCreateRefundRequest`, `StripeRefundSnapshot`; campo `CustomerEmail` su `StripeCreateCheckoutSessionRequest`.
- `IStripePaymentGateway`: aggiunti `CreateRefundAsync`, `GetRefundAsync`, `ExpireCheckoutSessionAsync`.
- `CreateCheckoutSessionAsync`: valorizza `CustomerEmail` da richiesta quando presente per precompilare il form Stripe hosted.
- `CreateRefundAsync`: crea refund Stripe su PaymentIntent con metadata `showCancellationId`, idempotency key.
- `ExpireCheckoutSessionAsync`: fa scadere sessione Checkout hosted via `SessionService.ExpireAsync`.

#### Added — CreditoService
- `ICreditoService`: aggiunto `RefundPaidOrderCreditAsync` idempotente con note `SHOW_CANCEL_REFUND:{cancellationId}:{orderId}`, verifica doppio rimborso, aggiornamento saldo.

#### Added — EmailService
- `IEmailService`: aggiunto `SendShowCancellationAsync(ShowCancellationEmailDTO)`.
- `EmailService`: implementazione con template HTML/text, saluto con nome, dettagli show, elenco biglietti, stato rimborso, messaggio pubblico.

#### Added — ShowCancellationService
- `Services/IShowCancellationService.cs` + `Services/ShowCancellationService.cs` (~930 righe):
  - `PreviewCancellationAsync`: conteggio ordini/biglietti, importi carta/credito, warning, blocchi per ticket validati/show iniziati.
  - `CancelShowAsync`: transazione DB → Show.State=Cancelled, ShowCancellation, OrdineRefund, cancellazione ordini pending/checkout, scadenza sessioni Stripe, rimborsi idempotenti.
  - `ProcessRefundsAsync`: refund Stripe per quota carta + movimento credito per quota credito.
  - `RetryFailedRefundsAsync` / `RetryFailedEmailsAsync`: retry idempotente.
  - `GetManualReviewsAsync` / `ResolveManualReviewAsync`: workspace manuale con decisioni `RefundFullSameMethod`, `NoRefund`, `Defer`.
- `Program.cs`: registrato `IShowCancellationService` in DI.

#### Added — Endpoints (8 nuovi)
- `GET /shows/{id}/cancellation-preview` [GlobalBackoffice]: anteprima impatto annullamento.
- `POST /shows/{id}/cancel` [GlobalBackoffice]: esegue annullamento show.
- `GET /show-cancellations/{id}` [GlobalBackoffice]: dettaglio cancellazione e refund.
- `POST /show-cancellations/{id}/refunds/process` [GlobalBackoffice]: processa refund pending.
- `POST /show-cancellations/{id}/refunds/retry` [GlobalBackoffice]: ritenta refund falliti.
- `POST /show-cancellations/{id}/emails/retry` [GlobalBackoffice]: ritenta email fallite.
- `GET /show-cancellations/manual-reviews` [GlobalBackoffice]: lista casi in revisione manuale.
- `POST /show-cancellations/manual-reviews/{id}/resolve` [GlobalBackoffice]: risolve caso manuale.

#### Changed — Blocchi sicurezza show annullati
- `SeatHoldService.CreateHoldAsync`: rifiuta `Show.State == Cancelled`.
- `CheckoutService.CreateOrdineAsync`: rifiuta `Show.State == Cancelled`.
- `PagamentoService.CreateCheckoutSessionAsync`: rifiuta `Show.State == Cancelled` + prefill `CustomerEmail`.
- `PagamentoService.FinalizePaidOrderAsync`: se show annullato, blocca emissione biglietti, rilascia hold e credito riservato.
- `ValidazioneBigliettoService.ValidateAsync`: rifiuta `Show.State == Cancelled` oltre a `BigliettoState.Cancelled`.
- `ShowService.DeleteAsync`: rifiuta `Show.State == Cancelled` con messaggio operativo; messaggio migliorato per biglietti esistenti.
- `ShowService.MapToDTO`: include i nuovi campi State, CancelledAtUtc, CancellationReason.

#### Added — Frontend shows.html / shows.js
- Badge "Annullato" (rosso) accanto al titolo show nella tabella, riga in opacità ridotta.
- Bottone Annulla (icona 🚫) visibile solo per Admin/PowerUser su show non annullati.
- Bottone Elimina disabilitato per show annullati (tooltip "Show annullato, usa Annulla").
- Modale annullamento in due step: anteprima impatto (conteggi, importi, warning) → motivo + opzioni (rimborsa subito, invia email).
- Funzione `escapeAttr` per escaping JavaScript-safe dei titoli film con apostrofi negli onclick handler.

#### Added — Frontend refund-review.html / refund-review.js
- Nuova pagina workspace manuale per Admin/PowerUser.
- KPI cards (in attesa, in revisione, rimborsati, non rimborsati, webhook tardivi, refund falliti).
- Barra filtri: ricerca testo, select motivo, select stato.
- Tabella casi con colonne: show, utente, ordine, ticket, importi, motivo, stato.
- Drawer/modale dettaglio con: dati show/ordine, timeline eventi, importi, Stripe PI/Refund ID.
- Decision panel: Rimborsa / Non rimborsare / Rinvia, con motivazione obbligatoria e conferma.
- Badge colorati per ReasonCode e Status.

#### Added — Badge ruolo navbar e admin shell
- `navbar-landing.html`: badge "Admin" (rosso), "Power" (giallo), "Staff" (verde) accanto al nome utente desktop e mobile.
- `admin-shell.js`: badge ruolo nell'header admin accanto a `admin-user-name`.
- Nessun badge per utenti `User`.

#### Changed — Routing e sidebar
- `route-guard.js`: aggiunto `refund-review.html` con ruoli `['poweruser', 'admin']`.
- `admin-shell.js`: aggiunto `refund-review.html` a `ADMIN_PATHS` e `PAGE_TITLES`; link sidebar "Rimborsi" con `data-admin-roles="poweruser,admin"`.
- `template-loader.js`: aggiunto `refund-review.html` a `adminShellPaths`.
- `api.js`: 8 nuovi metodi (`getCancellationPreview`, `cancelShow`, `getCancellation`, `processRefunds`, `retryFailedRefunds`, `retryFailedEmails`, `getManualReviews`, `resolveManualReview`); fix `getManualReviews` per filtrare parametri undefined.

#### Added — Tests
- `tests/backend/Integration/ShowCancellationIntegrationTests.cs`: 17 test
  - Cancel Admin/PowerUser senza biglietti, 403 CinemaStaff/User, 409 già cancellato/secondo cancel, 401 anonimo, 404 show inesistente.
  - Cancel con ordini pending (cancella ordini e rilascia hold), con ordini paid carta (crea refund Stripe), con ordini paid credito (crea movimento credito), con ordini paid misto.
  - Preview 403 per User, dettaglio cancellation, lista manual reviews, 403 manual reviews per User, 404 cancellation inesistente.
- `CustomWebApplicationFactory.cs`: `FakeStripePaymentGateway` esteso con `CreateRefundAsync`, `GetRefundAsync`, `ExpireCheckoutSessionAsync`, `_refunds` dictionary, `GetCheckoutSessions()`; `FakeEmailService` esteso con `SendShowCancellationAsync`.

#### Fixed — Bug in corso d'opera
- `shows.js`: variabile `currentUserRole` → `currentRole` (typo).
- `shows.js`: `escapeHtml` → `escapeAttr` negli onclick per gestire apostrofi nei titoli film.
- `shows.html`: rimosso `closeCancelModal()` inline duplicato che impediva reset `cancelShowId`.
- `api.js`: `getManualReviews` filtra valori `undefined`/`null`/`''` prima di costruire `URLSearchParams`.
- `refund-review.html`: sostituito `theme.css` inesistente con `styles.css`; rimosso meccanismo route-guard custom errato; aggiunti `tailwind-config.js`, `theme.js`, `form-handlers.js`, `navbar.js`, footer, toast container.
- `admin-shell.js`: aggiunto link sidebar "Rimborsi" mancante.
- `StripeGateway.cs`: fix `RefundCreateOptions.ReasonEnum` → stringa `"requested_by_customer"`.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **355/355 PASS, 0 FAIL, 0 SKIP** (338 originali + 17 nuovi).
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `node --check` su tutti i file JS modificati: **OK**.
- `dotnet ef database update`: migration `AddShowCancellationAndRefunds` applicata al DB reale.

---

### Iterazione 5 — Pianificazione FASE 7.5: annullamento show, rimborsi e notifiche utenti

#### Added — Piano Iterazione 5
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: inserita `FASE 7.5` tra `FASE 7.4` e `FASE 8` con analisi dettagliata dello stato attuale, use case, modello dati, endpoint, servizi, Stripe refund, credito piattaforma, notifiche email, sicurezza, test e criteri di accettazione.
- Pianificati `ShowState`, `ShowCancellation`, `OrdineRefund`, `ManualRefundReview`, refund idempotenti, retry, audit e blocco di acquisto/validazione su show annullati.
- Pianificata la precompilazione dell'email utente in Stripe Checkout tramite `CustomerEmail`, perché il codice attuale crea la Checkout Session senza passare l'email.
- Pianificato badge ruolo accanto al nome utente in navbar landing/mobile e admin shell per `Admin`, `PowerUser` e `CinemaStaff`.
- Pianificato un workspace manuale per i casi che non devono essere decisi automaticamente: ticket già validati, show iniziati/passati, webhook Stripe tardivi e refund automatici falliti.
- Pianificata una policy email esplicita: prima comunicazione all'annullamento con stato rimborso corrente, eventuale seconda comunicazione solo quando lo stato cambia davvero oppure quando il caso era in review manuale.
- Pianificata anche la UX dettagliata del workspace manuale: pagina `refund-review.html`, KPI iniziali, filtri sticky, tabella/carte responsive, drawer di dettaglio, decision panel, conferme esplicite e linking da `shows.html`.

#### Changed — Stato e fasi future
- `docs/project/status.md`: aggiunta `FASE 7.5` come pianificata nella tabella Iterazione 5.
- `docs/project/status.md`: aggiunta sezione sintetica di pianificazione della `FASE 7.5`.
- `FASE 8`, `FASE 9` e `FASE 10` riallineate per includere anche annullamento show, rimborsi, Stripe test mode, email utenti e badge ruolo.

#### Notes
- La modifica è documentale: non implementa ancora codice, migration, endpoint, refund Stripe o UI.
- La pianificazione esclude `CinemaStaff` dal flusso di annullamento/rimborso anche se lo staff può gestire show scoped, perché il rimborso è un'operazione economica globale.
- I rimborsi devono usare lo stesso metodo dell'acquisto: quota carta via Stripe, quota credito via credito piattaforma, quote separate per pagamenti misti.
- I casi non coperti dall'automazione sicura non vengono forzati: finiscono in revisione manuale per ordine, con decisione esplicita di `Admin`/`PowerUser` e audit obbligatorio.

#### Verified
- Nessun test automatico eseguito: aggiornamento esclusivamente documentale.

---

### Iterazione 5 — FASE 7.4: GDPR web compliance: informative legali, cookie/tecnologie e trasparenza frontend

#### Added — Frontend legal pages
- `frontend/CineBase.Web/wwwroot/privacy.html`: informativa privacy GDPR completa con placeholder centralizzati (titolare, DPO, responsabili, diritti interessato, basi giuridiche, retention).
- `frontend/CineBase.Web/wwwroot/cookie.html`: cookie policy con tabella `localStorage`, risorse esterne passive, istruzioni cancellazione dati locali, nota geolocalizzazione.
- `frontend/CineBase.Web/wwwroot/termini-condizioni.html`: termini e condizioni d'uso, condizioni di vendita biglietti, credito, limitazioni.

#### Added — Frontend legal infrastructure
- `frontend/CineBase.Web/wwwroot/js/legal-config.js`: configurazione centralizzata placeholder legali (titolare, ufficio privacy, DPO, responsabili esterni, chiavi localStorage, risorse terze, integrazioni user-triggered).
- `frontend/CineBase.Web/wwwroot/js/cookie-banner.js`: banner informativo leggero (no CMP) con testo su tecnologie tecniche/funzionali, link a cookie policy e privacy policy, persistenza `cb_cookie_notice_dismissed`.

#### Changed — Frontend legal acceptance UX
- `registrazione.html` + `registrazione.js`: checkbox obbligatorie "Accetto Privacy" e "Accetto Termini" prima del submit; invio `acceptedPrivacyPolicy`/`acceptedTerms` al backend.
- `social-login-complete.html` + `social-login-complete.js`: dopo l'exchange code, verifica `requiresLegalAcceptance` dalla response; se `true`, mostra interstitial di accettazione; se `false`, reindirizza direttamente. Su accettazione chiama `POST /auth/me/legal-acceptance`.
- `pagamento.html` + `pagamento.js`: checkbox "Accetto condizioni di vendita e privacy" prima del pagamento.
- `login.html`: aggiunti link a privacy, cookie policy e termini in fondo alla card.

#### Changed — Geolocalizzazione opt-in
- `programmazione.js`, `scheda-film.js`, `my-cinemas.js`: rimosse chiamate automatiche a `getUserLocation()`; aggiunto pulsante "Usa la mia posizione" con link a privacy; fallback senza posizione sempre funzionante.

#### Changed — Footer e routing
- `components/footer-landing.html`: sostituiti link `#` con `privacy.html`, `cookie.html`, `termini-condizioni.html`.
- `route-guard.js`: aggiunte `privacy.html`, `cookie.html`, `termini-condizioni.html` come pagine pubbliche.
- `template-loader.js`: aggiunte le tre pagine legali ai `landingPaths`; caricamento automatico di `cookie-banner.js` su tutte le pagine landing/admin.

#### Added — Backend legal acceptance
- `Model/User.cs`: 4 nuovi campi `PrivacyPolicyVersion`, `PrivacyPolicyAcceptedAtUtc`, `TermsAcceptedVersion`, `TermsAcceptedAtUtc`.
- `DTO/AuthDTO.cs`: `RegisterRequestDTO` esteso con `AcceptedPrivacyPolicy`, `AcceptedTerms`; `AuthResponseDTO` con `RequiresLegalAcceptance`.
- `Services/AuthService.cs`: `RegisterAsync` salva versioni e rifiuta senza accettazione; nuovo metodo `AcceptLegalDocumentsAsync`.
- `Services/ExternalAuthService.cs`: `FindOrCreateUserAsync` salva versioni per nuovi account social; `ExchangeCodeAsync` restituisce `RequiresLegalAcceptance` in base al confronto versioni.
- `Endpoints/AuthEndpoints.cs`: nuovo endpoint `POST /auth/me/legal-acceptance` [Authenticated].
- `Program.cs`: `/config/frontend` esteso con `privacyPolicyVersion`, `termsConditionsVersion`, `cookiePolicyVersion`, `dpoEnabled`; `FrontendRuntimeConfig` esteso.
- `Migrations/20260510162833_AddLegalAcceptanceFields.cs`: migration per le 4 nuove colonne su `Users`.

#### Changed — Configuration
- `backend/.env.example`: aggiunte variabili `PRIVACY_POLICY_VERSION`, `TERMS_CONDITIONS_VERSION`, `COOKIE_POLICY_VERSION`, `LEGAL_DPO_ENABLED`.

#### Changed — Tests
- `AuthIntegrationTests.cs`: 6 `RegisterRequestDTO` aggiornati con `AcceptedPrivacyPolicy = true, AcceptedTerms = true`.
- `ExternalAuthIntegrationTests.cs`: 1 `RegisterRequestDTO` aggiornato.

#### Notes
- Il modello adottato è intermedio: informative complete, notice leggero e geolocalizzazione opt-in, senza CMP completo e senza rimozione immediata di Google Fonts, CDN o Unsplash. Il self-hosting resta hardening futuro consigliato.
- La prova di accettazione segue lo stato dell'arte GDPR: `who` (userId), `when` (timestamp), `what` (versioni), senza IP né User-Agent nell'audit (minimizzazione dati).
- L'interstitial social login appare solo se le versioni accettate dall'utente non corrispondono a quelle correnti.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **338/338 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori, warning MSB3026 da file lock non bloccante).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `node --check` su tutti i file JS modificati: **OK**.
- `dotnet ef database update`: migration `AddLegalAcceptanceFields` applicata al DB reale.
- Smoke test reale Microsoft: login OK con `RequiresLegalAcceptance`.

---

### Iterazione 5 — Riallineamento documentale di piano, stato e changelog

#### Changed — Piano Iterazione 5
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: la sezione `Aggiornamenti post-FASE 7.2 - Smoke runtime CinemaStaff`, prima collocata subito dopo la tabella iniziale, è stata spostata sotto la `FASE 7.2` come sottosezione dedicata, in una posizione semanticamente coerente.
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: le `FASE 8`, `FASE 9` e `FASE 10` sono state ampliate per riflettere in modo esplicito i fix e i miglioramenti introdotti nelle `FASE 6.1`, `7.1`, `7.2`, `7.3` e il perimetro pianificato della `FASE 7.4`.

#### Changed — Stato progetto
- `docs/project/status.md`: le righe `FASE 8`, `FASE 9` e `FASE 10` della tabella Iterazione 5 sono state riallineate al nuovo contenuto del piano.
- `docs/project/status.md`: il riferimento a `docs/project/dev_iteration/5/PianoDiLavoro.md` ora documenta anche il riposizionamento degli aggiornamenti post-`FASE 7.2` e l'estensione delle `FASE 8-10`.

#### Notes
- La modifica è solo strutturale/documentale: non cambia lo stato di completamento delle fasi già concluse.
- L'obiettivo del riallineamento è evitare che note post-smoke o attività future risultino fuori contesto rispetto alla fase di appartenenza.

#### Verified
- Nessun test automatico eseguito: aggiornamento esclusivamente documentale.

---

### Iterazione 5 — Preparazione FASE 7.4: tutorial e riferimenti GDPR

#### Added — Tutorial GDPR
- [Tutorial completo GDPR CineBase](../tutorials/TUTORIAL_GDPR_COMPLIANCE_CINEBASE.md): documento didattico completo su figure GDPR, principi, perimetro tecnico di CineBase, stato implementativo e gap residui della `FASE 7.4`.
- [Quick reference GDPR CineBase](../tutorials/TUTORIAL_GDPR_COMPLIANCE_CINEBASE_QUICK_REFERENCE.md): sintesi operativa con checklist minima per pagine legali, tecnologie assimilate ai cookie, geolocalizzazione opt-in, risorse esterne e acceptance versionata.

#### Changed — Documentazione di progetto
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: inserita `FASE 7.4` tra `FASE 7.3` e `FASE 8`; chiarito il modello intermedio approvato: no CMP completo, no self-hosting immediato obbligatorio, sì a informative complete, notice leggero e geolocalizzazione opt-in.
- `docs/project/status.md`: aggiunta `FASE 7.4` nella tabella Iterazione 5 e aggiunti i link ai tutorial GDPR.

#### Notes
- Le risorse esterne passive attuali (`Google Fonts`, `cdnjs`, `Tailwind CDN`, `Unsplash`) restano temporaneamente ammesse in `FASE 7.4` se dichiarate correttamente nelle informative pubbliche.
- La geolocalizzazione non deve più essere considerata automatica: il modello documentato richiede opt-in esplicito.

#### Verified
- Nessun test automatico eseguito: aggiornamento esclusivamente documentale.

---

### Iterazione 5 — FASE 7.2.x: Fix runtime e UX CinemaStaff post-smoke

#### Fixed — Admin utenti e inviti CinemaStaff
- Applicata migration `AddCinemaStaffAssignments` al database reale locale.
- `UserAdminService.GetUsersPagedAsync`: rimosse proiezioni EF non traducibili (`string.Join`/filtered include nella query SQL); composizione dei nomi cinema staff fatta in memoria.
- `frontend/CineBase.Web/wwwroot/js/api.js`: parsing errori backend esteso a `{ error }`, oltre a `{ message }` e `{ title }`.
- Invito `CinemaStaff` con email già esistente social-only: il backend restituisce un messaggio operativo per inviare prima il link setup password, poi assegnare cinema e cambiare ruolo.

#### Changed — Modale invito e ruoli dinamici
- `GET /admin/utenti/roles`: nuovo endpoint AdminOnly per esporre i ruoli assegnabili dal backend con metadati `RequiresCinemaAssignments`, `CanInvite`, `CanAssignExisting`.
- `utenti.html` / `js/pages/utenti.js`: rimosse liste ruolo hardcoded dal modale invito; i ruoli arrivano dall'API.
- Modale invito `CinemaStaff` rifatto: prima selezione compatta di uno o più cinema da API con ricerca/dropdown e chip rimovibili, poi scelta ruolo e capability solo sui cinema selezionati.
- Modale cambio ruolo aggiornato per usare lo stesso endpoint ruoli.

#### Fixed — Login, route guard e navigazione CinemaStaff
- `route-guard.js`: aggiunto `cinemastaff` alle pagine pubbliche compatibili e mantenute le pagine operative autorizzate (`dashboard`, `shows`, `ricarica-credito`, `validazione-biglietti`).
- `auth.js` e `login.js`: redirect predefinito per `CinemaStaff`, `PowerUser` e `Admin` verso `dashboard.html` dopo login.
- `api.js`: `enforceAdminAreaAccess()` usa le stesse policy pagina esposte da `RouteGuard`, evitando blocchi client non coerenti con i permessi staff.
- Corretto loop su `index.html?forbidden=true` dopo primo login locale di un `CinemaStaff`.
- `components/navbar-landing.html` e `components/footer-landing.html`: pulsante/link `Area Admin` visibile anche a `CinemaStaff`; footer limita i link globali in base al ruolo.

#### Changed — Cinema autorizzati nelle pagine operative
- `shows.html` / `js/pages/shows.js`: per `CinemaStaff`, dropdown e filtro cinema vengono caricati da `GET /staff/me/cinemas` e filtrati su `CanManageShows`.
- `validazione-biglietti.html` / `js/pages/validazione-biglietti.js`: per `CinemaStaff`, dropdown cinema caricato da `GET /staff/me/cinemas` e filtrato su `CanValidateTickets`.
- `validazione-biglietti.js` + `api.js`: la lookup biglietto passa `cinemaId` a `GET /admin/tickets/validate/{code}` per rispettare lo scope backend dello staff.

#### Fixed — Filtro sala workspace show
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`: il filtro sala ora invia `params.salaId` invece di ignorare il valore selezionato.
- `frontend/CineBase.Web/wwwroot/js/api.js`: `API.getShows()` serializza `salaId` nella query string.
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: `GET /shows` accetta `salaId`.
- `backend/FilmAPI/Services/IShowService.cs` e `ShowService.cs`: `GetPagedAsync` filtra anche per `SalaId`.

#### Verified
- `node --check` sui file JS modificati: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**; warning MSB3026 possibile se il server backend è già in esecuzione e blocca `FilmAPI.exe`.
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **338/338 PASS, 0 FAIL, 0 SKIP**.

---

### Iterazione 5 — FASE 7.2: CinemaStaff scoped per cinema e permessi operativi

#### Added — Backend model & migration
- `Model/UserRole.cs`: aggiunto `CinemaStaff = 3` senza rinumerare `User=0`, `PowerUser=1`, `Admin=2`
- `Model/UserCinemaAssignment.cs`: entità con `UserId`, `CinemaId`, `CanValidateTickets`, `CanTopUpCredit`, `CanManageShows`, `IsActive`, `CreatedAtUtc`, audit byUser
- `Migrations/..._AddCinemaStaffAssignments.cs`: tabella `UserCinemaAssignments` con unique (UserId, CinemaId) e indici
- `Model/User.cs`: navigation `CinemaAssignments`

#### Added — CinemaAccessService
- `Services/ICinemaAccessService.cs` + `Services/CinemaAccessService.cs`: autorizzazione scoped per cinema — `GetOperationalCinemasAsync`, `CanValidateTicketsAsync`, `CanTopUpCreditAsync`, `CanManageShowsAsync`, metodi `Ensure*`
- PowerUser/Admin restituiscono sempre autorizzato su tutti i cinema; CinemaStaff consulta `UserCinemaAssignment` attive

#### Added — DTOs
- `DTO/CinemaStaffDTO.cs`: `CinemaStaffAssignmentDTO`, `CinemaStaffAssignmentUpsertDTO`, `CinemaStaffAssignmentsUpdateDTO`, `OperationalCinemaDTO`, `StaffOperationalCinemasResponseDTO`
- `DTO/UserDataExportDTO.cs`: aggiunto `CinemaStaffAssignments`

#### Changed — Auth & authorization policies
- `Program.cs`: aggiunte policy `CinemaStaffOrPowerUserOrAdmin` e `GlobalBackoffice`; registrato `ICinemaAccessService` in DI
- `ExternalAuthService.cs`: la logica `existingUser.Ruolo != UserRole.User` blocca già `CinemaStaff` dal social login (nessuna modifica necessaria)

#### Added — Endpoints
- `GET /staff/me/cinemas` [CinemaStaffOrPowerUserOrAdmin]: elenco cinema operativi e capability
- `GET /admin/utenti/{id}/cinema-assignments` [AdminOnly]: lista assegnazioni staff
- `PUT /admin/utenti/{id}/cinema-assignments` [AdminOnly]: aggiorna assegnazioni, incrementa AuthVersion, revoca sessioni, audit

#### Changed — Scoped endpoints
- `ValidazioneBigliettiEndpoints`: policy `CinemaStaffOrPowerUserOrAdmin`; `cinemaId` obbligatorio per staff; verifica ticket-cinema coerente con autorizzazione
- `CreditoEndpoints`: policy `CinemaStaffOrPowerUserOrAdmin`; `CinemaId` obbligatorio per staff; storico filtrato sui cinema autorizzati; search utenti richiede email per staff
- `ShowsEndpoints`: policy `CinemaStaffOrPowerUserOrAdmin` su POST/PUT/DELETE; verifica cinema su ogni operazione

#### Changed — UserAdminService
- `CreateInviteAsync`: supporto `Ruolo = CinemaStaff` con almeno una assegnazione attiva
- `UpdateUserRoleAsync`: transizioni da/verso CinemaStaff con controllo assegnazioni; downgrade revoca assegnazioni
- `GetUsersPagedAsync`: include `StaffAssignmentsCount`, `StaffAssignedCinemaNames`
- `GetUserSecurityAsync`: include `StaffAssignments`
- Nuovi metodi: `GetUserCinemaAssignmentsAsync`, `UpdateUserCinemaAssignmentsAsync`

#### Changed — DTOs
- `CreateAdminUserInviteDTO`: ruolo ammette `CinemaStaff`; aggiunta lista opzionale `Assignments`
- `UpdateRuoloDTO`: regex ammette `CinemaStaff`
- `AdminUserListItemDTO`: `StaffAssignmentsCount`, `StaffAssignedCinemaNames`
- `AdminUserSecurityDTO`: `StaffAssignments`

#### Changed — Integration
- `CreditoService.ICreditoService`: nuovo metodo `GetTopUpsFilteredAsync` per storico filtrato staff
- `AccountDeletionService.AnonymizeUserInternalAsync`: revoca assegnazioni staff attive
- `AccountDeletionService.ExportUserDataAsync`: include `CinemaStaffAssignments`

#### Added — Frontend
- `js/route-guard.js`: ruolo `cinemastaff` normalizzato; PAGE_PERMISSIONS per dashboard/shows/ricarica/validazione/profilo
- `js/api.js`: ruolo `cinemastaff` normalizzato; metodi `getOperationalCinemas`, `getUserCinemaAssignments`, `updateUserCinemaAssignments`
- `js/admin-shell.js`: sidebar con `data-admin-roles`; Film/Registi/Cinema/Categorie/Sale visibili solo PowerUser/Admin
- `utenti.html`: filtro ruolo include CinemaStaff; modale assegnazioni cinema con capability checkbox
- `js/pages/utenti.js`: badge CinemaStaff, label Staff, azione `apriAssegnazioni`, modale update assegnazioni

#### Added — Tests
- `tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs`: 11 test (enum, modello, inviti, assegnazioni, RBAC, endpoint staff)

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **338/338 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori).
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).

---

### Iterazione 5 — FASE 7.1: GDPR: cancellazione account, portabilità dati e anonimizzazione

#### Added — Backend models & migration
- `Model/User.cs`: nuovo campo `AnonymizedAtUtc` (DateTime?) per marcare account anonimizzati
- `Model/AccountActionTokenPurpose.cs`: nuovo valore `DeleteAccount = 3`
- `Migrations/20260510101610_AddAccountDeletionFields.cs`: migration per `AnonymizedAtUtc`

#### Added — Account Deletion Service
- `Services/IAccountDeletionService.cs` + `Services/AccountDeletionService.cs`: export dati personali JSON, richiesta cancellazione con doppia conferma email, anonimizzazione (ShowPostoStato DELETE, FK SET NULL, ExternalLogins DELETE, RefreshToken revoca, PII → placeholder), admin delete con protezione ultimo admin, toggle IsDisabled
- `DTO/UserDataExportDTO.cs`: `UserDataExportDTO` con profilo, sicurezza, ordini, biglietti, credito, external logins
- `Services/IAccountEmailService.cs` + `Services/AccountEmailService.cs`: aggiunto `SendAccountDeletionConfirmationAsync`

#### Added — Endpoints
- `POST /auth/me/export` [Authenticated]: esporta tutti i dati personali in JSON
- `POST /auth/me/delete/request` [Authenticated]: richiede cancellazione (invia email conferma)
- `POST /auth/me/delete/confirm` [Anonymous]: conferma cancellazione con token
- `DELETE /admin/utenti/{id}` [AdminOnly]: admin cancella/anomizza utente
- `POST /admin/utenti/{id}/export` [AdminOnly]: admin esporta dati utente
- `POST /admin/utenti/{id}/disable` [AdminOnly]: disabilita account
- `POST /admin/utenti/{id}/enable` [AdminOnly]: riabilita account

#### Added — Frontend
- `conferma-cancellazione.html` + `js/pages/conferma-cancellazione.js`: pagina pubblica conferma cancellazione via token
- `profilo.js`: sezione "Privacy e dati" con export e cancellazione con modale "Scrivi CANCELLA"
- `utenti.js`: colonna Stato (Attivo/Disabilitato/Anonimizzato), azioni admin GDPR (Esporta, Disabilita/Riabilita, Cancella)
- `utenti.html`: aggiunta colonna Stato, colspan 9
- `api.js`: 7 nuovi metodi (`exportMyData`, `requestAccountDeletion`, `confirmAccountDeletion`, `adminDeleteUser`, `adminExportUserData`, `adminDisableUser`, `adminEnableUser`)
- `route-guard.js` / `template-loader.js`: aggiunta `conferma-cancellazione.html`

#### Changed — Hardening
- `AuthService.cs`: `LoginAsync` e `ForgotPasswordAsync` bloccano account con `AnonymizedAtUtc != null`
- `ExternalAuthService.cs`: `FindOrCreateUserAsync` controlla `IsDisabled`, `AnonymizedAtUtc` e `Ruolo` anche sul percorso `existingLogin`
- `UserAdminService.cs`: `UpdateUserRoleAsync` bloccato per account anonimizzati
- `Program.cs`: registrato `IAccountDeletionService` in DI

#### Fixed — Bug in corso d'opera
- `showConfirm` da `.textContent` a `.innerHTML` per supportare HTML nei modali
- Azioni GDPR riscritte da pattern callback a pattern `.then()` (il 4° parametro veniva ignorato)
- `AnonymizeUserInternalAsync` ora elimina fisicamente (`RemoveRange`) gli `UserExternalLogin` invece di revocarli (unique constraint su ri-registrazione social)
- `colspan` errore caricamento corretto da 8 a 9

#### Added — Tests
- `tests/backend/Integration/AccountDeletionIntegrationTests.cs`: 22 test (export, richiesta/conferma cancellazione, admin delete, toggle disable, RBAC, audit, preservazione ordini, revoca token, external login)
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: `FakeAccountEmailService` esteso con `SendAccountDeletionConfirmationAsync`

#### Changed — Configuration
- `backend/.env.example`: aggiunto `ACCOUNT_DELETION_TOKEN_TTL_MINUTES=60`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **327/327 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet ef database update`: migration applicata al DB reale.
- Smoke test reale: cancellazione account → ri-registrazione via Microsoft con mail corretta OK.

---

### Iterazione 5 — FASE 7.3: Hardening frontend pagine protette e UX route guard

#### Changed — Route guard e bootstrap frontend
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: introdotti stato globale `route-guard-pending`, attesa `auth:ready`, `RouteGuard.whenReady()` e hide immediato delle pagine protette fino alla risoluzione dell'autorizzazione; redirect del guard uniformati con `window.location.replace(...)`.
- `frontend/CineBase.Web/wwwroot/js/auth.js`: emesso evento `auth:ready` per sincronizzare il guard con l'inizializzazione di `window.Auth` e permettere il proactive refresh senza flash della UI.
- `frontend/CineBase.Web/wwwroot/js/api.js`: `apiFetch` ora aspetta l'esito del route guard prima di avviare richieste verso API protette.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: caricamento di navbar/footer rinviato finché il guard non autorizza la pagina.
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: la shell admin non viene più montata prima della conferma di autorizzazione.

#### Changed — Documentazione
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: aggiunta e poi riallineata `FASE 7.3` come fase di hardening UX/frontend coerente con il modello accettato di template statico servito da `wwwroot`.

#### Notes — Modello accettato
- Il template statico delle pagine protette rimane scaricabile e questo è considerato accettabile.
- Il requisito di sicurezza si applica al rendering visibile, ai contenuti dinamici e all'enforcement backend/API, non al blocco del file HTML statico.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/route-guard.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/auth.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/api.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/template-loader.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- Verifica manuale utente sulle pagine protette: esito positivo dichiarato in sessione.

---

### Iterazione 5 — FASE 7: Frontend admin gestione utenti elevati

#### Added — Frontend admin page
- `frontend/CineBase.Web/wwwroot/utenti.html`: pagina admin di gestione utenti con tabella paginata/filtrata, modale invito PowerUser/Admin, modale cambio ruolo, modale dettaglio sicurezza, modale conferma personalizzato.
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js`: logica completa per listing utenti (`API.getUtenti`), creazione inviti (`API.createAdminInvite`), cambio ruolo (`API.updateRuolo`), invio setup password (`API.sendPasswordSetup`), dettaglio sicurezza (`API.getUserSecurity`).

#### Added — UI features
- Badge ruolo theme-aware: Admin (`brand-error`), PowerUser (`brand-gold-dark`), User (`brand-cyan`).
- Badge provider: Google (`brand-error`), Microsoft (`fa-microsoft` blu).
- Badge credenziali: attive (`brand-emerald`), solo social (`brand-gold-dark`).
- Badge stato disabilitato (`brand-outline`).
- Filtro per ruolo e ricerca per email/nome con paginazione completa.
- Modale conferma custom (`showConfirm`) invece di `confirm()` nativo per l'invio link setup password.
- Tutti i colori usano variabili brand CSS theme-aware (light/dark automatico).

#### Changed — Infrastructure
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: aggiunto link sidebar "Utenti" (`data-admin-roles="admin"`) visibile solo ad Admin; `applyRoleVisibility()` per filtri ruolo sui link sidebar.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: aggiunto `utenti.html` con ruoli `['admin']`.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunto `utenti.html` a `adminShellPaths`.
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunto `utenti.html` a `isAdminAreaPath`.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **305/305 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).

---

### Iterazione 5 — FASE 6.1: Fix e miglioramenti profilo, cinema preferito e UX account

#### Fixed — Recupero password anti-enumerazione
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: risposta `forgot-password` mantenuta neutra per non distinguere email esistenti e non esistenti.
- `frontend/CineBase.Web/wwwroot/recupera-password.html` e `frontend/CineBase.Web/wwwroot/js/auth.js`: testi UX aggiornati con messaggio generico non enumerativo.
- `tests/backend/Integration/PasswordCredentialsIntegrationTests.cs`: test aggiornati per verificare la risposta neutra.

#### Fixed — Cinema preferito
- `frontend/CineBase.Web/wwwroot/my-cinemas.html`: aggiunto pulsante "Imposta preferito" nella vista dettaglio cinema.
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: aggiunta persistenza reale del cinema preferito via `API.setCinemaPreferito(cinemaId)`, badge "Preferito", sincronizzazione `cb_selected_cinema` e gestione login-required.
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: sincronizza `cb_selected_cinema` quando carica il cinema preferito dal profilo.

#### Changed — Profilo dashboard e accordion
- `frontend/CineBase.Web/wwwroot/profilo.html`: pagina profilo riorganizzata in stile dashboard con menu laterale e pannelli accordion chiusi di default.
- Sezioni separate: Dati personali, Accesso e password, Preferenze e credito, I miei ordini, I miei biglietti.
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: aggiunta logica accordion con un solo pannello aperto alla volta, menu attivo, supporto deep-link via hash e apertura automatica di `#tickets-section`.

#### Added — Ordini, biglietti e navigazione
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: aggiunta paginazione client-side per ordini e biglietti con conteggi e controlli precedente/successiva.
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`: la voce "Biglietti" ora punta a `/profilo.html#tickets-section`.
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: anche il menu utente della shell admin punta alla sezione biglietti del profilo.

#### Verified
- `node --check frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`: **OK**.
- `node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **305/305 PASS, 0 FAIL, 0 SKIP**.

---

## 2026-05-10

### Iterazione 5 — FASE 6: Frontend login, recupero password e sicurezza profilo

#### Added — Frontend auth pages
- `frontend/CineBase.Web/wwwroot/recupera-password.html` + `js/pages/recupera-password.js`: pagina pubblica per richiesta recupero password con messaggio generico non enumerativo.
- `frontend/CineBase.Web/wwwroot/reimposta-password.html` + `js/pages/reimposta-password.js`: pagina reset/setup password con token da query string, validazione password, conferma password e stati token invalido/successo.
- `frontend/CineBase.Web/wwwroot/social-login-complete.html` + `js/pages/social-login-complete.js`: pagina completamento social login che scambia exchange code one-time, salva token applicativi e utente, poi reindirizza solo verso path interni.

#### Changed — Frontend login/registrazione/profilo
- `frontend/CineBase.Web/wwwroot/login.html`: aggiunti link "Ho dimenticato la password", bottoni "Continua con Google" e "Continua con Microsoft", area errori social.
- `frontend/CineBase.Web/wwwroot/js/pages/login.js`: redirect sempre sanificati, gestione `?error=` da callback social, avvio social login con redirect interno.
- `frontend/CineBase.Web/wwwroot/registrazione.html`: aggiunti bottoni social Google/Microsoft e nota su account Google verificati e Microsoft personali/work-school.
- `frontend/CineBase.Web/wwwroot/js/pages/registrazione.js`: avvio social login da registrazione senza creare ruoli privilegiati.
- `frontend/CineBase.Web/wwwroot/profilo.html`: aggiunta sezione "Sicurezza Account".
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: mostra credenziali locali, provider collegati, ultimo cambio password; aggiunge cambio password per utenti locali e invio link setup password per social-only.

#### Changed — Frontend shared auth/API/routing
- `frontend/CineBase.Web/wwwroot/js/auth.js`: aggiunti `sanitizeRedirectPath`, `startExternalLogin`, `forgotPassword`, `resetPassword`, `changePassword`, `requestSetPassword`, `getAccountSecurity`; `redirectAfterLogin` ora rifiuta redirect esterni/protocol-relative.
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunti `getExternalProviders`, `exchangeExternalCode`, `getAccountSecurity`; predisposti metodi admin utenti v2 (`getUtenti` paginato/filtrato, inviti, setup password, security detail).
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: aggiunte `recupera-password.html`, `reimposta-password.html`, `social-login-complete.html` come pagine pubbliche compatibili con la matrice permessi.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunte le nuove pagine auth ai layout landing.

#### Fixed — Social OIDC runtime reale
- `backend/FilmAPI/Services/MicrosoftExternalAuthProvider.cs`: corretto parsing token response con `JsonNamingPolicy.SnakeCaseLower` per leggere `id_token`; lettura claim `tid`, `oid/sub`, `email/preferred_username`, `name` dal payload JWT raw dopo validazione; `MapInboundClaims = false`; supporto reale per account personali Microsoft e account work/school/scuola.
- `backend/FilmAPI/Services/GoogleExternalAuthProvider.cs`: corretto parsing `id_token` snake_case; lettura claim dal payload JWT raw; validazione nonce indipendente dal claim mapping.
- `backend/FilmAPI/Services/ExternalAuthService.cs`: callback social ora passa a `social-login-complete.html` anche il redirect interno salvato nello state.

#### Security
- Risolti gli open redirect annotati in FASE 0: `auth.js:220`, `login.js:25`, `login.js:89-90` ora usano `Auth.sanitizeRedirectPath`.
- Aggiunti `prompt=select_account` e `max_age=0` per Google, `prompt=login` e `max_age=0` per Microsoft, evitando rientri silenziosi dopo logout CineBase quando esiste ancora una sessione SSO provider.
- Il completamento social salva solo token applicativi CineBase; provider access token/refresh token non vengono persistiti.

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal`: **305/305 PASS, 0 FAIL, 0 SKIP**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori).
- Verifica manuale reale: login e registrazione funzionanti con Google e Microsoft; Microsoft testato con account personale e account scuola/work-school.

---

## 2026-05-10

### Iterazione 5 — FASE 5: Backend admin utenti: creazione, invito, elevazione e hardening ruoli

#### Added — DTOs
- `backend/FilmAPI/DTO/UserAdminDTO.cs`: `AdminUserListItemDTO` (con `IsDisabled`, `LocalCredentialsEnabled`, `AuthVersion`, `LastLoginAtUtc`, `LastLoginProvider`, `ExternalProviders`), `AdminUserPagedResultDTO`, `CreateAdminUserInviteDTO`, `AdminUserSecurityDTO`

#### Added — Endpoints
- `GET /admin/utenti?page=&pageSize=&search=&role=` [AdminOnly]: listing paginato e filtrabile
- `POST /admin/utenti/inviti` [AdminOnly]: crea invito PowerUser/Admin con email (utente creato disabilitato, senza password locale; completamento via reset-password con token `AdminInvite`)
- `POST /admin/utenti/{id}/password-setup` [AdminOnly]: invia link impostazione password a utente esistente
- `GET /admin/utenti/{id}/security` [AdminOnly]: dettaglio sicurezza utente e provider collegati

#### Changed — Endpoints
- `PUT /admin/utenti/{id}/ruolo` [AdminOnly, hardenizzato]: ora incrementa `AuthVersion`, revoca refresh token, blocca promozione social-only, blocca promozione account disabilitati, previene downgrade ultimo admin, scrive audit `RoleChanged`, ritorna `AdminUserListItemDTO`

#### Changed — AuthService
- `ResetPasswordAsync`: aggiunto supporto token `AdminInvite`; completa invito impostando password, abilitando credenziali locali e sbloccando account (`IsDisabled = false`); audit `AdminUserCreated`

#### Changed — UserAdminService
- Iniettati `IAccountTokenService`, `IAccountEmailService`, `IUserSecurityAuditService`
- `GetUsersPagedAsync`: listing paginato con ricerca email/nome/cognome e filtro ruolo
- `CreateInviteAsync`: crea utente con ruolo target, `PasswordHash = null`, `IsDisabled = true`, invia email con token `AdminInvite`
- `SendPasswordSetupAsync`: invia link `SetPassword` a utente esistente
- `UpdateUserRoleAsync`: validazioni forti (social-only bloccato, disabilitato bloccato, ultimo admin protetto, `AuthVersion++`, revoca token, audit)

#### Added — Tests
- `tests/backend/Integration/AdminUserSecurityIntegrationTests.cs`: 30 test (paginazione, filtri, inviti PowerUser/Admin, RBAC, email duplicata, completamento invito, promozione locale, blocco social-only, blocco disabilitato, ultimo admin, downgrade, revoca token, `AuthVersion`, security detail, setup password)

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **305/305 PASS, 0 FAIL, 0 SKIP**

---

## 2026-05-10

### Iterazione 5 — FASE 4: Backend social login Google/Microsoft per utenti `User`

#### Added — External Auth DTOs
- `backend/FilmAPI/DTO/ExternalAuthDTO.cs`: `ExternalProviderDTO`, `ExternalExchangeRequestDTO`

#### Added — External Auth Providers
- `backend/FilmAPI/Services/IExternalAuthProvider.cs`: interfaccia provider + `ExternalUserInfo` record
- `backend/FilmAPI/Services/GoogleExternalAuthProvider.cs`: Google OIDC con validazione `iss`, `aud`, firma, `exp`, `nonce`, `email_verified == true`; nessun vincolo dominio email; PKCE S256
- `backend/FilmAPI/Services/MicrosoftExternalAuthProvider.cs`: Microsoft OIDC multi-tenant (authority `common`); validazione `tid`/`oid`/`sub`, issuer/tenant coherence; supporto account personali e work/school; PKCE S256

#### Added — External Auth Service
- `backend/FilmAPI/Services/IExternalAuthService.cs`: interfaccia orchestratore + `ExternalCallbackResult` record
- `backend/FilmAPI/Services/ExternalAuthService.cs`: orchestrazione completa start (state+PKCE+nonce) → callback (exchange code→provider→validate→create/link user→exchange code) → exchange (consume code→generate JWT+refresh token applicativo); generazione token applicativi indipendente; audit per `ExternalLoginSucceeded`, `ExternalLoginRejectedElevatedRole`, `ExternalLoginRejectedDomain`, `ExternalLoginLinked`

#### Added — Auth Endpoints
- `GET /auth/external/providers` [Anonymous]: lista provider configurati con stato
- `GET /auth/external/google/start?redirect=` [Anonymous]: avvia flusso Google con state, nonce, PKCE
- `GET /auth/external/google/callback` [Anonymous]: callback Google, valida ID token, crea/collega utente `User`
- `GET /auth/external/microsoft/start?redirect=` [Anonymous]: avvia flusso Microsoft con state, nonce, PKCE
- `GET /auth/external/microsoft/callback` [Anonymous]: callback Microsoft, valida ID token, crea/collega utente `User`
- `POST /auth/external/exchange` [Anonymous]: scambia exchange code one-time con `AuthResponseDTO`

#### Added — Package
- `Microsoft.IdentityModel.Protocols.OpenIdConnect` v8.18.0 per validazione OIDC metadata e JWKS

#### Changed — Program.cs
- Registrati `IExternalAuthService`, `GoogleExternalAuthProvider`, `MicrosoftExternalAuthProvider` in DI
- Aggiunti `AddHttpClient<GoogleExternalAuthProvider>()` e `AddHttpClient<MicrosoftExternalAuthProvider>()` per typed clients

#### Changed — CustomWebApplicationFactory
- Aggiunto `FakeExternalAuthProvider` con supporto per `UserInfoToReturn`, `ThrowOnExchange`, `ThrowMessage`
- Rimosse registrazioni reali `IExternalAuthProvider`, `GoogleExternalAuthProvider`, `MicrosoftExternalAuthProvider`
- Registrati fake provider come singleton per test isolati senza HTTP reale

#### Added — Tests
- `tests/backend/Integration/ExternalAuthIntegrationTests.cs`: 20 test (EX1-EX20)
  - Provider list, Google/Microsoft auto-create/return/login/reject (vari domini: `gmail.com`, `outlook.com`, `issgreppi.it`, `company.com`)
  - Linking utente locale esistente, rifiuto ruoli elevati (`Admin`, `PowerUser`)
  - State single-use/invalido, exchange code riusato/invalido, redirect validation
  - Provider rejection con error message, provider multipli linkabili, stesso provider due volte

#### Changed — Documentation
- `docs/tutorials/TUTORIAL_SOCIAL_LOGIN_GOOGLE_MICROSOFT.md`: aggiunta quick reference card; sezioni Google (4.1-4.6) e Microsoft (5.1-5.11) riscritte con guide passo-passo dettagliate per creazione credenziali
- `docs/project/status.md`: aggiunta FASE 4 completata, riepilogo dettagliato
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: FASE 4 marcata completata, checklist spuntata
- `docs/project/changelog.md`: questa sezione

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **275/275 PASS, 0 FAIL, 0 SKIP**
- Smoke test reale Google e Microsoft: callback endpoint restituiscono risultato atteso

---

## 2026-05-09

### Iterazione 5 — FASE 3: Backend cambio password e recupero password

#### Added — Auth Endpoints
- `POST /auth/forgot-password` [Anonymous]: risposta sempre generica, invia email con token hashato single-use
- `POST /auth/reset-password` [Anonymous]: reimposta password via token (PasswordReset o SetPassword), aggiorna BCrypt, incrementa AuthVersion, revoca refresh token
- `POST /auth/change-password` [Authenticated]: verifica password attuale, valida nuova password (min 8, maiuscola, minuscola, numero), blocco uguale, revoca sessioni
- `POST /auth/set-password/request` [Authenticated]: invia link setup password per social-only
- `GET /auth/security/me` [Authenticated]: stato sicurezza account, provider collegati, credenziali locali

#### Added — Rate Limiting
- Fixed window: login 10/min, forgot-password 3/5min, configurabili via env vars `LOGIN_RATE_LIMIT_*`, `FORGOT_PASSWORD_RATE_LIMIT_*`

#### Changed — AuthService
- Aggiunta iniezione `IAccountTokenService`, `IAccountEmailService`, `IUserSecurityAuditService`
- Token creato in modo sincrono (solo invio email resta fire-and-forget)
- `ValidateNewPassword`: regex per maiuscola, minuscola, numero, minimo 8 caratteri

#### Added — Tests
- `tests/backend/Integration/PasswordCredentialsIntegrationTests.cs`: 28 test (cambio password, forgot/reset, revoca sessioni, AuthVersion, social-only, autorizzazione, validazione password)

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **255/255 PASS, 0 FAIL, 0 SKIP**

---

### Iterazione 5 — FASE 2: Infrastruttura email account e token temporanei

#### Added — Services
- `backend/FilmAPI/Services/IAccountTokenService.cs` + `AccountTokenService.cs`: creazione, validazione, consume e revoca token temporanei con SHA-256 hashing e URL-safe encoding
- `backend/FilmAPI/Services/IAccountEmailService.cs` + `AccountEmailService.cs`: invio email SMTP per reset password, setup password, inviti admin e notifica cambio password con template HTML MailKit
- `backend/FilmAPI/Services/IUserSecurityAuditService.cs` + `UserSecurityAuditService.cs`: audit leggero su `UserSecurityAuditLog`
- `backend/FilmAPI/Services/RedirectUrlValidator.cs`: validatore backend path relativi interni (anti open-redirect)

#### Added — DTO
- `backend/FilmAPI/DTO/AccountSecurityDTO.cs`: `TokenCreationContext`, `ForgotPasswordRequestDTO`, `ResetPasswordRequestDTO`, `ChangePasswordRequestDTO`, `SetPasswordRequestDTO`, `AccountSecurityDTO`, `ExternalLoginInfoDTO`

#### Added — Tests
- `tests/backend/Integration/AccountTokenIntegrationTests.cs`: 29 test (15 token lifecycle, 6 email fake, 5 redirect validator, 3 audit)

#### Changed — Program.cs
- Registrati `IAccountTokenService`, `IAccountEmailService`, `IUserSecurityAuditService` in DI

#### Changed — CustomWebApplicationFactory
- Aggiunto `FakeAccountEmailService` + `AccountEmailRecord` per test isolati senza SMTP reale

#### Changed — Environment
- `backend/.env.example`: aggiunte variabili account security TTL e placeholder OIDC Google/Microsoft

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **227/227 PASS, 0 FAIL, 0 SKIP**

---

### Iterazione 5 — FASE 0: Preflight auth e mappa superfici di sicurezza

#### Added — Documentazione
- `docs/project/dev_iteration/5/PianoDiLavoro.md`: FASE 0 completata con checklist spuntata, baseline test 198/198 PASS, 3 open redirect annotati
- `docs/project/status.md`: aggiunta sezione Stato Iterazione 5 con riepilogo FASE 0
- `docs/project/changelog.md`: questa sezione

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **198/198 PASS, 0 FAIL, 0 SKIP**
- Inventario backend auth: `AuthService`, JWT simmetrico, RBAC 3 policy, `UserAdminService`, `PasswordHash` NOT NULL, nessun `AuthVersion`
- Inventario frontend auth: 22 pagine in `PAGE_PERMISSIONS`, token lifecycle completo, `route-guard.js` con validazione redirect corretta
- Inventario email/SMTP: `IEmailService` solo per ticket, `SMTP_*` già configurati, nessun servizio email account

#### Security — Open redirect residui annotati
- `auth.js:220` (HIGH): `redirectAfterLogin()` usa `window.location.href = redirect` senza validazione path
- `login.js:25` (HIGH): redirect utente già autenticato senza validazione
- `login.js:89-90` (HIGH): redirect post-login senza validazione
- `route-guard.js:122` già corretto con validazione `redirect.indexOf('/') === 0 && redirect.indexOf('//') !== 0`

---

### Iterazione 5 — FASE 1: Modello dati credenziali, provider esterni e audit

#### Added — Model
- `backend/FilmAPI/Model/ExternalLoginProvider.cs`: enum `Google = 0`, `Microsoft = 1`
- `backend/FilmAPI/Model/AccountActionTokenPurpose.cs`: enum `PasswordReset = 0`, `SetPassword = 1`, `AdminInvite = 2`
- `backend/FilmAPI/Model/UserExternalLogin.cs`: entità login esterno con unique (Provider, ProviderUserId) e FK cascade
- `backend/FilmAPI/Model/AccountActionToken.cs`: entità token temporaneo con hash univoco, scadenza, one-time use
- `backend/FilmAPI/Model/ExternalAuthState.cs`: entità stato OAuth con state hash, PKCE code verifier, nonce
- `backend/FilmAPI/Model/ExternalAuthExchangeCode.cs`: entità exchange code temporaneo provider→app
- `backend/FilmAPI/Model/UserSecurityAuditLog.cs`: entità audit sicurezza con indici UserId/ActorUserId/EventType

#### Changed — User.cs
- `PasswordHash`: reso nullable (`string?`) per account social-only
- Aggiunti `NormalizedEmail` (unique), `LocalCredentialsEnabled` (default true), `EmailVerifiedAtUtc`, `PasswordChangedAtUtc`, `MustChangePassword`, `AuthVersion` (default 0), `LastLoginAtUtc`, `LastLoginProvider`, `IsDisabled` (default false)
- Aggiunte navigation: `ExternalLogins`, `AccountActionTokens`, `SecurityAuditLogs`

#### Changed — FilmDbContext
- Aggiunti `DbSet`: `UserExternalLogins`, `AccountActionTokens`, `ExternalAuthStates`, `ExternalAuthExchangeCodes`, `UserSecurityAuditLogs`
- Indice unique su `NormalizedEmail`
- Configurate tutte le FK con delete behavior appropriato

#### Changed — AuthService
- `LoginAsync`: verifica `IsDisabled`, `LocalCredentialsEnabled`, `PasswordHash` null prima del BCrypt verify
- `RegisterAsync`: valorizza `NormalizedEmail = email.ToUpperInvariant()`
- `GenerateAccessToken`: aggiunto claim `auth_version`

#### Changed — DataSeeder
- Admin seed valorizzato con `NormalizedEmail`, `LocalCredentialsEnabled = true`, `AuthVersion = 0`

#### Added — Database
- Migration `20260509071409_AddAccountSecurityAndExternalLogins` con backfill SQL
- Migration applicata al database reale `film-api-db`

#### Changed — Tests
- 15 costruttori `new User` in 7 file test aggiornati con `NormalizedEmail`

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **198/198 PASS**
- `dotnet ef database update`: migration applicata con successo
- Login admin e utente normale verificati manualmente: **OK**

---

## 2026-05-05

### Iterazione 4.1 - Rimozione definitiva legacy Proiezione/Prenotazione

#### Removed — Backend runtime
- Rimossi definitivamente endpoint e mapping `/proiezioni` e `/prenotazioni` da `Program.cs`.
- Eliminati endpoint, service, interface, DTO e model legacy `Proiezione`/`Prenotazione`.
- Rimossi `DbSet<Proiezione>`, `DbSet<Prenotazione>`, configurazioni EF e navigation property legacy da `FilmDbContext`, `Cinema`, `Film` e `User`.
- Separati i DTO ancora validi in `DTO/ProfiloDTO.cs` e `DTO/UserAdminDTO.cs`; rimosso `ProfiloPrenotazioniAdminDTO.cs`.

#### Changed — Frontend
- `frontend/CineBase.Web/wwwroot/js/api.js`: rimossi `getProiezioni` e `getProiezione`.
- `frontend/CineBase.Web/wwwroot/js/pages/home.js`: film in evidenza calcolati da `/shows`, non più da `/proiezioni`.
- Workspace admin rinominato da `proiezioni.html`/`js/pages/proiezioni.js` a `shows.html`/`js/pages/shows.js`.
- Aggiornati dashboard, admin shell, route guard e template loader al nuovo path `shows.html`.
- Rimossi link/copy residui verso prenotazioni/proiezioni legacy; profilo e menu usano Biglietti/Show.

#### Changed — Seeder
- `backend/scripts/FilmApiSeeder/Program.cs`: rimossi reset su `dbContext.Proiezioni` e `dbContext.Prenotazioni`; il reset programmazione usa solo il nuovo dominio show/ordini/biglietti/stati posto/credito.

#### Added — Database
- Aggiunta e applicata migration `DropLegacyProiezionePrenotazioneTables`.
- La migration droppa `Prenotazioni` prima di `Proiezioni`; `FilmDbContextModelSnapshot.cs` non contiene più entità o tabelle legacy.

#### Changed — Tests
- Rimossi test legacy/skipped: `ProiezioneServiceTests`, `ProiezioneCompatIntegrationTests`, `PrenotazioneIntegrationTests`.
- Pulito `ApiIntegrationTests` da blocchi P1-P10, E2/E3 e helper `CreateProiezioneAsync`.
- Aggiunta copertura `ShowIntegrationTests.SH16B_CreateShow_UnauthorizedForAnonymous`.

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**.
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**.
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**.
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**.
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **198 PASS, 0 FAIL, 0 SKIP**.
- Smoke runtime: pagine `index.html`, `programmazione.html`, `shows.html`, `profilo.html`, `acquista.html?showId=1`, `validazione-biglietti.html` **200**; API `/shows` **200**, `/proiezioni` **404**, `/prenotazioni` **404**.
- Verifica manuale browser: pagine admin e pagine utente normale controllate manualmente, esito **OK**.
- Verifica DB con `mysqlsh`: connessione a `film-api-db` riuscita; `SHOW TABLES LIKE 'Proiezioni'` e `SHOW TABLES LIKE 'Prenotazioni'` non restituiscono righe.
- Ricerche finali senza match legacy in runtime backend, frontend runtime, seeder, test e snapshot EF; riferimenti nelle migration storiche e nella documentazione restano accettabili.

---

## 2026-04-25

### Iterazione 4 - Fase 13.2: Cleanup backend compat layer e rimozione endpoint legacy

#### Removed — Backend
- `backend/FilmAPI/Endpoints/ProiezioniEndpoints.cs`: rimossi endpoint `POST /proiezioni`, `PUT /proiezioni/{id}`, `DELETE /proiezioni/{id}` — rimangono attivi solo `GET /proiezioni` e `GET /proiezioni/{id}` come read-only compat layer
- `backend/FilmAPI/Program.cs`: commentata `app.MapPrenotazioniEndpoints()` — endpoint `/prenotazioni` non più esposto pubblicamente

#### Kept — Backend (debito tecnico DB)
- `backend/FilmAPI/Model/Proiezione.cs` e `Model/Prenotazione.cs`: mantenuti nello schema DB — richiederebbero migration per essere rimossi
- `backend/FilmAPI/Services/ProiezioneService.cs`: mantenuto come bridge read-only verso `ShowService`
- `backend/FilmAPI/Services/PrenotazioneService.cs`: mantenuto per backward compat
- `backend/FilmAPI/Program.cs`: DI registration di `IPrenotazioneService` mantenuta con commento deprecation

#### Updated — Tests
- `tests/backend/Integration/PrenotazioneIntegrationTests.cs`: 5 test (PR1-PR5) marcati `[Fact(Skip)]` — endpoint unmapped
- `tests/backend/Integration/ProiezioneCompatIntegrationTests.cs`: 6 test (PC4-PC9) marcati skipped — write endpoint rimossi; PC1-PC3 e PC10 (read) rimangono attivi
- `tests/backend/Integration/ApiIntegrationTests.cs`: 12 test (P1-P10, E2, E3) marcati skipped — dipendono da endpoint Proiezioni write

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **208 PASS, 0 FAIL, 23 SKIP** (su 231 totali)
- 23 test skipped con documentazione esplicita della ragione di deprecazione
- Nessuna eliminazione di codice di test — i test restano come documentazione storica

---

### Iterazione 4 - Fase 13.1: Cleanup frontend legacy e rimozione codice deprecato

#### Removed
- `frontend/CineBase.Web/wwwroot/js/api.js`: rimossi metodi API deprecati `createProiezione`, `updateProiezione`, `deleteProiezione`, `getPrenotazioni`, `createPrenotazione`, `deletePrenotazione` — il frontend non li usava più dopo la migrazione al dominio Show/Ordine
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`: rimossa funzione `loadPrenotazioniLegacy()` e `deletePrenotazione()` — la sezione era già deprecata visivamente (opacity-60) e il flusso prenotazioni legacy era rotto per i nuovi show creati sul dominio `Shows`
- `frontend/CineBase.Web/wwwroot/profilo.html`: rimossa sezione "Prenotazioni (legacy)" con container `#prenotazioni-list`
- `frontend/CineBase.Web/wwwroot/dashboard.html`: rimosso modale duplicato "Aggiungi Proiezione" con form e funzioni `openProiezioneModal`/`closeProiezioneModal`/`saveProiezione`/`populateSelect` inline — lo "Aggiungi Show" ora è un link diretto a `/proiezioni.html`

#### Kept (debito tecnico documentato)
- `backend/FilmAPI/Model/Proiezione.cs` e `Model/Prenotazione.cs`: mantenuti come compat layer read-only
- `backend/FilmAPI/Services/ProiezioneService.cs`: mantenuto come bridge verso `ShowService` per read compatibility
- `backend/FilmAPI/Services/PrenotazioneService.cs`: mantenuto per backward compatibility
- `backend/FilmAPI/Endpoints/ProiezioniEndpoints.cs` e `PrenotazioniEndpoints.cs`: mantenuti registrati in Program.cs
- `frontend/CineBase.Web/wwwroot/js/api.js`: mantenuti `getProiezioni` e `getProiezione` in sola lettura

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**
- Nessuna modifica backend (tutti i servizi ed endpoint mantenuti)

---

### Iterazione 4 - Fase 13: Test finali, cleanup legacy, hardening e documentazione

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS** — suite stabile su tutti i domini (auth, CRUD, checkout, pagamento, Stripe, ticketing, validazione, RBAC, programmazione, sale, show, concorrenza)
- **Copertura test**: ~197 integration test (14 file) + ~34 unit test (4 file); coperti tutti i domini Iterazione 4 inclusi checkout hosted Stripe, credito riservato, pagamento misto, ticket PDF/email, validazione biglietti, anti-overlap show, seat map concorrenza
- **RBAC**: verificato tramite 8 test dedicati (`RbacIntegrationTests`) + test aggiuntivi in `ShowIntegrationTests`, `SalaIntegrationTests`, `ProiezioneCompatIntegrationTests`, `PrenotazioneIntegrationTests`; tutte le policy `AdminOnly`, `PowerUserOrAdmin`, `Authenticated` verificate con tutti i ruoli
- **Idempotenza**: verificata a 3 livelli — applicativo (HoldToken + IdempotencyKey in `CheckoutService.CreateOrdineAsync`), gateway Stripe (`IdempotencyKey` su `PaymentIntent`/`CheckoutSession`), stato ordine (`Paid` detection in `PagamentoService`); 4 test dedicati (CH10, CH18, PG5, CH8F)
- **Webhook Stripe**: firma HMAC verificata via `EventUtility.ConstructEvent` in `StripeGateway.ParseWebhookEvent` con test dedicato in `CustomWebApplicationFactory.FakeStripePaymentGateway`; `STRIPE_WEBHOOK_SECRET` obbligatorio

#### Fixed — Sicurezza
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: corretto **open redirect** nella gestione del parametro `?redirect=` su `login.html` — il valore veniva passato direttamente a `window.location.replace()` senza validazione, permettendo redirect a URL esterni arbitrari. Ora accetta solo path relativi che iniziano con `/` ed escludono `//` (protocol-relative URL)

#### Decisione — Cleanup Legacy
- **Proiezione** e **Prenotazione**: **NON rimosse** — `PrenotazioneService` ancora dipende dalle tabelle legacy `Proiezioni`/`Prenotazioni`, `profilo.html` mostra sezione "Prenotazioni (legacy)" visivamente deprecata, `ProiezioneService` funge da bridge verso `ShowService`. Le entità restano come **debito tecnico documentato** con raccomandazione di rimozione nella prossima iterazione
- **Debito tecnico residuo documentato**:
  1. `PrenotazioneService` legge tabella `Proiezioni` ma i nuovi show vanno nella tabella `Shows` — flusso prenotazioni già rotto per nuovi show
  2. `profilo.html` — sezione "Prenotazioni (legacy)" da rimuovere quando gli endpoint `/prenotazioni` saranno dismessi
  3. `dashboard.html` — ID/label HTML usano prefisso `proiezione-*` ma chiamano già endpoint Show
  4. 22+ test file referenziano Proiezione/Prenotazione — richiederebbero refactoring coordinato

#### Documentation
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: FASE 13 marcata Completata, checklist spuntata
- `docs/project/changelog.md`: questa sezione
- `docs/project/status.md`: aggiornato con completamento Iterazione 4 e debito tecnico residuo

---

### Iterazione 4 - Fase 12.1: Hotfix e UX enhancement validazione biglietti

#### Fixed
- `frontend/CineBase.Web/wwwroot/ricarica-credito.html`: aggiunti `name="importo"` e `name="note"` mancanti sugli input del form — `form.importo` e `form.note` in JavaScript risolvono per attributo `name`, non `id`; il form era rotto e la ricarica non veniva mai inviata al backend
- `frontend/CineBase.Web/wwwroot/js/api.js`: `apiFetch` ora gestisce risposte di errore JSON come stringhe pure (es. `"Il biglietto appartiene a un cinema diverso..."` restituite da `Results.Conflict()` in ASP.NET Core Minimal API) — prima cercava `errorJson.message` su una stringa ottenendo `undefined` e mostrando "Errore di rete"

#### Added
- `frontend/CineBase.Web/wwwroot/validazione-biglietti.html`: aggiunto toggle modalità **Normale** / **Auto Click** con persistenza in `localStorage` (`cb_validation_mode`), banner informativo quando attiva, cambio label pulsante (Verifica→Valida, gold→emerald), descrizione contestuale
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`: nuova funzione `autoValidate()` che salta il flusso a due passi (lookup→valida) ed esegue direttamente `POST /admin/tickets/validate`; attivabile da Enter sull'input, scanner barcode (Enter-terminated), o `?codice=` query string; guardia anti-doppio submit; feedback immediato con riepilogo validazione

#### Changed
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`: persistenza cinema operativo migrata da `sessionStorage` a `localStorage` per supportare redirect QR code in nuove schede browser (`sessionStorage` è per-tab); `checkQueryCode` reso più robusto con `setTimeout(150ms)` per stabilità DOM e toast warning quando cinema non ancora selezionato in Auto Click mode

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**

---

### Iterazione 4 - Fase 12: Frontend admin per sale, show, ricarica credito e validazione biglietti

#### Added
- `frontend/CineBase.Web/wwwroot/sale.html`: nuova pagina admin gestione sale con filtro cinema, tabella sale (numero, nome, tipologia, supplemento, stato, posti) e modale crea/modifica sala
- `frontend/CineBase.Web/wwwroot/js/pages/sale.js`: logica CRUD sale con edit modale, editor visuale piantina posti interattiva (generazione griglia per settore/file/posti, toggle posto disabile, toggle attivo/disattivo, anteprima clickabile, salvataggio completo configurazione posti via `PUT /sale/{salaId}/posti`)
- `frontend/CineBase.Web/wwwroot/ricarica-credito.html`: nuova pagina admin per PowerUser/Admin con ricerca utente per email, visualizzazione saldo, form ricarica con cinema operativo e note opzionali, storico ricariche recenti
- `frontend/CineBase.Web/wwwroot/js/pages/ricarica-credito.js`: logica ricerca utenti via `GET /admin/credito/users?email=`, selezione utente, form ricarica con `POST /admin/credito/ricariche`, storico movimenti filtrato
- `frontend/CineBase.Web/wwwroot/validazione-biglietti.html`: nuova pagina staff per validazione biglietti con selettore cinema operativo (persistito in `sessionStorage`), input manuale codice, scanner QR/barcode via `BarcodeDetector` API con fallback manuale, lookup dettaglio biglietto, validazione con pulsante e feedback visivo
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`: logica completa validazione con `GET /admin/tickets/validate/{code}`, `POST /admin/tickets/validate`, supporto `?codice=` query string, scanner via `BarcodeDetector` (con `getSupportedFormats`, `getUserMedia` facingMode environment, detection loop via `requestAnimationFrame`), cronologia validazioni recenti

#### Changed
- `frontend/CineBase.Web/wwwroot/proiezioni.html`: completamente rifatta da workspace proiezioni legacy a workspace show multi-sala — colonne (ID, Film, Cinema, Sala, Tipologia, Inizio, Prezzo), cascading dropdown cinema→sala nel form crea/modifica, filtri per cinema/sala/film/data, paginazione
- `frontend/CineBase.Web/wwwroot/js/pages/proiezioni.js`: riscritto per consumare endpoint `/shows` invece di `/proiezioni`, aggiunte `normalizeCollection` e `normalizePaged`, cascading load sale per cinema selezionato, supporto `datetime-local` per `StartAtUtc`, form con durata e prezzo opzionali
- `frontend/CineBase.Web/wwwroot/dashboard.html`: aggiunti quick link card a Sale, Ricarica Credito e Validazione Biglietti; migrata sezione "Proiezioni in Programma" a "Show in Programma" usando endpoint `/shows`; bottone rapido ora crea show invece di proiezione
- `frontend/CineBase.Web/wwwroot/js/api.js`: aggiunti 17 nuovi metodi API (gruppi Sale, Shows, Credito Admin, Validazione Biglietti) e aggiornata `isAdminAreaPath` con i nuovi percorsi admin
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: aggiunte `/sale.html`, `/ricarica-credito.html`, `/validazione-biglietti.html` con ruoli `['poweruser', 'admin']` e `authRequired: true`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`: aggiunte le 3 nuove pagine a `adminShellPaths`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`: aggiunte le 3 nuove pagine a `ADMIN_PATHS` e `PAGE_TITLES`; sidebar estesa con sezione dedicata "Sale", "Ricarica Credito", "Validazione" con icone `fa-chair`, `fa-coins`, `fa-qrcode`
- `frontend/CineBase.Web/wwwroot/css/styles.css`: aggiunti stili per seat editor (`.seat-btn`, `.seat-available`, `.seat-inactive`, `.seat-wheelchair` con hover effects), scanner area, validazione esito card (successo/errore)

#### Verified
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS**
- Nessuna modifica backend (tutti gli endpoint già esposti dalle fasi precedenti)

---

## 2026-04-19

### Iterazione 4 - Fase 11.1: migrazione da Stripe Elements a Stripe Checkout hosted

#### Added
- `backend/FilmAPI/Model/OrdineState.cs`: aggiunto stato `CheckoutInProgress = 5` per distinguere il checkout hosted dal pending tradizionale
- `backend/FilmAPI/Model/Ordine.cs`: nuovi campi `StripeCheckoutSessionId`, `CheckoutExpiresAtUtc`, `CheckoutCompletedAtUtc`, `LastPaymentError`, `CreditoRiservato`
- `backend/FilmAPI/Services/StripeGateway.cs`: metodi `CreateCheckoutSessionAsync`, `GetCheckoutSessionAsync`, snapshot `StripeCheckoutSessionSnapshot`, parsing webhook per `checkout.session.*`
- `backend/FilmAPI/Services/IPagamentoService.cs` + `Services/PagamentoService.cs`: `CreateCheckoutSessionAsync`, `GetCheckoutStatusAsync`, `ReconcileCheckoutSessionAsync`, handler webhook `checkout.session.completed`, `checkout.session.expired`, `payment_intent.*` aggiornati per supportare `CheckoutInProgress`
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: nuovi endpoint `POST /checkout/orders/{orderId}/stripe-checkout-session`, `GET /checkout/orders/{orderId}/checkout-status`, `POST /checkout/orders/{orderId}/reconcile-checkout-session`
- `backend/FilmAPI/DTO/OrdineDTO.cs`: DTO `CreateCheckoutSessionRequestDTO`, `CreateCheckoutSessionResponseDTO`, `CheckoutStatusDTO`
- `backend/FilmAPI/DTO/CheckoutDTO.cs`: `OrdineSummaryDTO` esteso con `StripeCheckoutSessionId`, `CheckoutExpiresAtUtc`, `CheckoutCompletedAtUtc`, `CreditoRiservato`, `LastPaymentError`
- `backend/FilmAPI/Migrations/20260419152609_AddStripeCheckoutFieldsToOrdine.cs`: migration per nuovi campi Ordine
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`: riscritto per flusso hosted — solo credito finalizza direttamente, carta e misto creano sessione Stripe e redirect a pagina hosted, rimossi Stripe Elements embedded
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`: polling stato ordine ogni 3s per `Pending` e `CheckoutInProgress`, header distinti per annullato/scaduto, badge `CheckoutInProgress`, riconciliazione automatica al ritorno da Stripe e fix listener duplicati sul download PDF
- `frontend/CineBase.Web/wwwroot/pagamento.html`: rimosso Stripe Elements card form, semplificato a scelta metodo di pagamento
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs`: 13 test integrazione per checkout hosted (creazione sessione carta e mista, stato, webhook completed, webhook expired, riconciliazione, duplicati webhook, cancellazione checkout in corso, rilascio credito, finalizzazione senza doppio addebito e regressioni `payment_intent.failed/canceled`)
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: `FakeStripePaymentGateway` esteso con `CreateCheckoutSessionAsync`, `GetCheckoutSessionAsync`, `SetCheckoutSessionStatus`, `CreateCheckoutWebhook`

#### Changed
- `backend/FilmAPI/Services/PagamentoService.cs`: `HandleStripeWebhookAsync` ora gestisce sia `PaymentIntent` che `CheckoutSession` come source of truth, transizioni stato `CheckoutInProgress -> Paid/Cancelled/Expired/Failed`, validazione hold rilassata per `CheckoutInProgress` (nessun TTL check durante checkout hosted), supporto reale al pagamento misto hosted con credito riservato/rilasciato e `CheckoutCompletedAtUtc`, `CancelPendingOrdineAsync` gestisce anche `CheckoutInProgress` con rilascio credito riservato, fix regressioni su `payment_intent.failed/canceled` durante sessione hosted aperta e corretto rilascio posti nel ramo legacy `canceled`
- `backend/FilmAPI/Services/CreditoService.cs`: aggiunti metodi di riserva e rilascio credito per checkout hosted (`ReserveOrderCreditAsync`, `ReleaseReservedOrderCreditAsync`)
- `backend/FilmAPI/Services/ExpiredHoldCleanupService.cs`: oltre agli hold scaduti ora scade automaticamente anche gli ordini hosted `CheckoutInProgress`, rilascia i posti e ripristina il credito riservato
- `backend/FilmAPI/Services/CheckoutService.cs`: `MapToSummary` esteso con nuovi campi checkout
- `frontend/CineBase.Web/wwwroot/js/api.js`, `pagamento.html`, `esito-acquisto.html`: aggiunti metodi hosted e cache-busting querystring sugli asset per evitare runtime con vecchie versioni cached del browser; `CheckoutEndpoints` ora restituisce `400` corretto sui payload hosted invalidi

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **231/231 PASS** (218 esistenti + 13 nuovi)
- Build frontend `CineBase.Web`: **OK**
- verifica manuale reale del flusso Stripe Checkout hosted: **OK** per solo carta e per pagamento misto credito + carta

### Iterazione 4 - Pianificazione Fase 11.1: migrazione da Stripe Elements a Stripe Checkout hosted

#### Added
- `docs/tutorials/TUTORIAL_STRIPE_ELEMENTS_VS_CHECKOUT_CINEBASE.md`: nuovo tutorial in italiano che confronta il flusso attuale `Stripe Elements` con il flusso target `Stripe Checkout`, includendo snippet completi frontend/backend per solo credito, solo carta e pagamento misto

#### Changed
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: aggiunta `FASE 11.1` dedicata alla migrazione verso `Stripe Checkout` hosted
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: fase resa prescrittiva con decisioni già fissate, vincoli implementativi obbligatori, transizioni stato ordine, criteri di accettazione vincolanti e riferimento esplicito al caso solo credito senza Stripe e al caso misto con credito riservato
- `docs/project/status.md`: registrata come pianificata la prossima fase `11.1`, con sintesi dell'ambito e dei vincoli principali del nuovo flusso hosted

#### Notes
- la pianificazione della `FASE 11.1` stabilisce che il redirect di ritorno da Stripe non sia fonte sufficiente di verità, che il backend resti l'unica source of truth economica e che cancel, expire, webhook duplicati e ritardo webhook siano coperti come requisiti di completamento della fase

### Iterazione 4 - Fase 11 refinement: checkout reale, Stripe runtime config e fix prezzi backend

#### Added
- `backend/FilmAPI/Services/TicketPriceNormalizer.cs`: nuovo normalizzatore centralizzato per prezzi ticket/show, usato per gestire correttamente seed e valori espressi in centesimi senza correggere nulla nel frontend
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: nuovo endpoint `POST /checkout/orders/{orderId}/cancel` per annullare ordini `Pending` e rilasciare i posti bloccati
- `frontend/CineBase.Web/wwwroot/acquista.html`, `pagamento.html`, `esito-acquisto.html`: nuove pagine del flusso acquisto/pagamento/esito
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`, `pagamento.js`, `esito-acquisto.js`: logica completa per seat-map, pagamento embedded Stripe ed esito ordine

#### Changed
- `backend/FilmAPI/Program.cs`: corretto il bootstrap `.env` per caricare `backend/.env` dai path reali del repository e aggiunta la configurazione runtime `GET /config/frontend` per la publishable key Stripe
- `backend/FilmAPI/Services/PagamentoService.cs` + `IPagamentoService.cs`: estesi per supportare l'annullamento di ordini `Pending`, il rilascio posti e la finalizzazione coerente del pagamento nel flusso reale
- `backend/FilmAPI/Data/DataSeeder.cs` + `backend/scripts/FilmApiSeeder/Program.cs`: parsing di `DEFAULT_TICKET_PRICE` reso robusto e riallineato ai prezzi decimali attesi dal backend
- `backend/FilmAPI/Services/ShowService.cs`, `SeatHoldService.cs`, `CheckoutService.cs`, `BigliettoService.cs`: allineati a usare prezzi normalizzati lato server come source of truth economica
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`: rimosse fonti duplicate della Stripe publishable key; ora il frontend legge solo `/config/frontend` e richiama il backend dopo `stripe.confirmCardPayment(...)` per chiudere davvero l'ordine
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js` + `frontend/CineBase.Web/wwwroot/css/styles.css`: seat-map rifinita per desktop con layout piu compatto, sidebar sticky, controlli zoom `+`/`-`/`Reset`, range piu ampio e supporto `Ctrl + wheel` o pinch-trackpad
- `frontend/CineBase.Web/wwwroot/profilo.html` + `wwwroot/js/pages/profilo.js`: profilo migrato da prenotazioni legacy a ordini, biglietti, credito e cinema preferito
- `frontend/CineBase.Web/wwwroot/js/api.js`, `route-guard.js`, `template-loader.js`: integrazione delle nuove pagine protette e dei nuovi endpoint checkout

#### Fixed
- `pagamento.html`: risolto il caso in cui il pagamento carta risultava confermato su Stripe ma l'ordine restava `Pending` per mancanza di una finalizzazione backend successiva alla conferma client
- checkout reale: risolto il blocco dei posti quando l'utente annulla il pagamento e torna alla seat-map
- configurazione Stripe locale: eliminata la dipendenza da una `STRIPE_PUBLISHABLE_API_KEY` duplicata nel frontend; la chiave e ora gestita una sola volta nel backend
- seed/show pricing: corretti i casi in cui `PrezzoBase` veniva interpretato come `850` invece di `8.50`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **218/218 PASS**
- Build frontend `CineBase.Web`: **OK**

### Iterazione 4 - Fase 9 refinement: `programmazione.html`, paginazione backend e tutorial frontend

#### Added
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`: nuovo `ProgrammazioneFilmPagedResultDTO` per il listing film paginato di `GET /programmazione/films`
- `docs/tutorials/TUTORIAL_INDEX_PROGRAMMAZIONE_FRONTEND_CINEBASE.md`: tutorial dettagliato in terza persona su `index.html`, `home.js`, `programmazione.html`, geolocalizzazione, ordinamento cinema per distanza, cinema preferito, caroselli, card film, filtri categoria e paginazione

#### Changed
- `backend/FilmAPI/Endpoints/ProgrammazioneEndpoints.cs`: endpoint `GET /programmazione/films` esteso con query `page` e `pageSize`
- `backend/FilmAPI/Services/IProgrammazioneService.cs` + `backend/FilmAPI/Services/ProgrammazioneService.cs`: `GetFilmsAsync(...)` aggiornato per restituire un payload paginato e per correggere la logica `In uscita` in presenza di show attivi oggi o disponibilita nel cinema selezionato
- `wwwroot/programmazione.html` + `wwwroot/js/pages/programmazione.js`: UX evoluta con caroselli orizzontali per `In evidenza` e `In uscita`, caricamento incrementale automatico, `Carica altri film` per `Tutti i film`, contatore elementi e uso coerente della paginazione backend
- `wwwroot/js/api.js`: `getProgrammazioneFilms` aggiornato per inviare `page` e `pageSize`
- `wwwroot/css/styles.css`: aggiunti stili per caroselli, controlli di navigazione e stati della nuova programmazione pubblica

#### Fixed
- `programmazione.html`: geolocalizzazione browser resa non bloccante rispetto al bootstrap iniziale della pagina
- `scheda-film.html` e `programmazione.html`: risolto il disallineamento delle date causato da conversioni UTC/local time basate su `toISOString()`

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **216/216 PASS**
- Build frontend `CineBase.Web`: **OK**

### Iterazione 4 - Fase 10: Frontend `scheda-film.html` + `my-cinemas.html`

#### Added
- `wwwroot/scheda-film.html`: nuova pagina dettaglio film con copertina, metadati, descrizione, cast, regista, rail date orizzontale e show raggruppati per tipologia sala
- `wwwroot/js/pages/scheda-film.js`: logica completa per scheda film con:
  - caricamento dati da `GET /films/{id}/scheda?cinemaId=`
  - rail date orizzontale riusabile con frecce e selezione data
  - raggruppamento show per `TipoSala -> orari` con ordinamento 2D/3D/ISENSE/XL
  - bottoni orario auth-aware (autenticato -> acquista, anonimo -> login con redirect)
  - badge `Sala #N` per show allo stesso orario su sale diverse
  - modale selezione cinema con sincronizzazione cinema preferito
- `wwwroot/my-cinemas.html`: nuova pagina cinema-centric con due viste:
  - vista lista cinema: card con nome, citta, indirizzo, tipologie sala, distanza
  - vista dettaglio cinema: header con info cinema, rail date, lista film del giorno con show raggruppati
- `wwwroot/js/pages/my-cinemas.js`: logica completa per lista e dettaglio cinema con:
  - caricamento cinema da `GET /my-cinemas`
  - caricamento programmazione da `GET /my-cinemas/{cinemaId}/schedule?date=`
  - rail date con caricamento dinamico programmazione per data selezionata
  - bottoni orario auth-aware come scheda-film
- `wwwroot/js/date-rail.js`: componente riusabile per rail date orizzontale con:
  - generazione dinamica giorni (oggi + N giorni)
  - frecce sinistra/destra per scroll
  - selezione data con evento callback
  - stile coerente con design system CineBase
- `wwwroot/js/api.js`: aggiunti metodi `getFilmScheda`, `getMyCinemas`, `getCinemaSchedule`
- `wwwroot/css/styles.css`: aggiunti stili per date rail, show time buttons, tipo sala badges, film schedule cards

#### Changed
- `wwwroot/js/route-guard.js`: aggiunte `/scheda-film.html` e `/my-cinemas.html` come pagine pubbliche (anonimo/user/poweruser/admin)
- `wwwroot/js/template-loader.js`: aggiunte nuove pagine ai landing paths per caricamento navbar/footer landing

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **216/216 PASS**

## 2026-04-18

### Iterazione 4 - Fase 9.1: Progetto `FilmApiSeeder` e seed realistico database

#### Added
- `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: nuovo progetto console standalone per seed dati reali e credibili del dominio cinema multisala
- `backend/scripts/FilmApiSeeder/Program.cs`: orchestrazione completa del seed con supporto CLI, reset sicuri e connessione allo stesso DB di `FilmAPI`
- `backend/scripts/FilmApiSeeder/TmdbClient.cs`: client TMDB con ricerca film, dettagli, crediti, registi e risoluzione URL copertine
- `backend/scripts/FilmApiSeeder/SeedCatalog.cs`: catalogo seed di film target, cinema italiani, categorie e supplementi sala
- `backend/scripts/FilmApiSeeder/README.md`: documentazione locale del seeder con configurazione, opzioni e casi d'uso

#### Changed
- `backend/.env.example`: consolidato come sorgente environment condivisa tra backend API e seeder, con placeholder `TMDB_BEARER_TOKEN`
- `backend/FilmAPI/Program.cs`: caricamento variabili ambiente spostato a `backend/.env`
- struttura repository aggiornata: seeder spostato in `backend/scripts/FilmApiSeeder`
- `CineBase.slnx`: aggiunto progetto `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`
- documentazione progetto aggiornata ai nuovi path `backend/.env` e `backend/.env.example`

#### Verified
- esecuzione completa seeder: **64 film**, **20 cinema**, **83 sale** generate/aggiornate
- reset programmazione con `--reset-shows --force`: **OK**
- query DB su `Films`, `Registi`, `Shows`, `Sale`, `SalaPosti`: **OK**
- endpoint backend usati da home e programmazione pubblica con dati seedati reali: **OK**

### Iterazione 4 - Fase 9: Frontend `programmazione.html` v2 + modale scelta cinema

#### Added
- `wwwroot/programmazione.html`: pagina completamente riprogettata come esperienza film-centric con:
  - header cinema selezionato con nome, citta e indirizzo
  - bottone "Cambia cinema" che apre modale selezione
  - tabs "In evidenza", "In uscita", "Tutti i film"
  - search input per titolo film con debounce
  - filtro categoria
  - griglia card film con copertina, titolo, durata, categorie, indicatore disponibilita
  - stati empty: nessun cinema selezionato, nessun film trovato
- `wwwroot/js/pages/programmazione.js`: riscritto completamente con:
  - `CinemaManager` per persistenza cinema preferito (localStorage per anonimo, backend per autenticato)
  - sincronizzazione cinema preferito al caricamento pagina (backend -> localStorage o viceversa)
  - modale selezione cinema con search, ordinamento per distanza (geolocalizzazione), card cinema
  - caricamento film da `GET /programmazione/films` con tab/search/categoria/cinemaId
  - rendering card film con indicatore disponibilita nel cinema selezionato
  - navigazione a `scheda-film.html` al click su card
  - evento `cinema:changed` per sincronizzazione navbar
- `wwwroot/components/navbar-landing.html`: aggiunto indicatore cinema selezionato (desktop + mobile)
- `wwwroot/js/api.js`: aggiunti metodi `getProgrammazioneFilms`, `getProgrammazioneCinemas`, `getCinemaPreferito`, `setCinemaPreferito`
- `wwwroot/css/styles.css`: aggiunti stili per tabs, line-clamp, modal scrollbar

#### Changed
- `wwwroot/programmazione.html`: da pagina proiezione-centric a pagina film-centric
- `wwwroot/js/pages/programmazione.js`: da logica basata su proiezioni/films/cinemas separati a logica film-centric con API aggregata

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **213/213 PASS**
- Build frontend `CineBase.Web`: **OK**

### Iterazione 4 - Fase 8: Backend ticketing digitale, PDF/email e validazione biglietti

#### Added
- `backend/FilmAPI/Services/IBigliettoService.cs` + `backend/FilmAPI/Services/BigliettoService.cs`: emissione ticket idempotente per ordine/posto, codici univoci `CB-...`, read model documento ordine
- `backend/FilmAPI/Services/IPdfService.cs` + `backend/FilmAPI/Services/PdfService.cs`: PDF multipagina con QR code, barcode grafico e dati completi biglietto
- `backend/FilmAPI/Services/IEmailService.cs` + `backend/FilmAPI/Services/EmailService.cs`: invio email SMTP provider-agnostic con allegato PDF
- `backend/FilmAPI/Services/IValidazioneBigliettoService.cs` + `backend/FilmAPI/Services/ValidazioneBigliettoService.cs`: lookup e validazione ticket con controllo cinema operativo
- `backend/FilmAPI/Endpoints/ValidazioneBigliettiEndpoints.cs`: endpoint `GET /admin/tickets/validate/{code}` e `POST /admin/tickets/validate`
- `tests/backend/Integration/TicketIntegrationTests.cs` e `tests/backend/Integration/ValidazioneTicketIntegrationTests.cs`: 6 test integrazione dedicati per ticket, PDF, email e validazione

#### Changed
- `backend/FilmAPI/Services/PagamentoService.cs`: ticket emission ed email spostate in servizi dedicati; PDF/email restano attività post-pagamento senza rollback dell'ordine pagato
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: aggiunto `GET /checkout/orders/{orderId}/pdf`
- `backend/FilmAPI/Services/CheckoutService.cs`: ordini e ticket esposti con stato invio email e dati di validazione
- `backend/FilmAPI/DTO/BigliettoDTO.cs` e `backend/FilmAPI/DTO/CheckoutDTO.cs`: aggiunti DTO per validazione e documento PDF ordine
- `backend/FilmAPI/Program.cs`: registrati nuovi servizi ticketing, mappati endpoint validazione, configurata licenza `QuestPDF` community
- `backend/FilmAPI/FilmAPI.csproj` e `tests/backend/FilmAPI.Tests.csproj`: aggiunti `MailKit`, `QRCoder`, `QuestPDF`, `ZXing.Net` e `PdfPig`
- `tests/backend/Integration/CustomWebApplicationFactory.cs`: sostituito `IEmailService` con fake testabile per evitare dipendenza da SMTP reale

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **213/213 PASS**
- smoke test SMTP reale eseguito con configurazione locale `SMTP_*`, email inviata a `gennaro.malafronte@issgreppi.it` con PDF ticket finto allegato: **OK**

### Iterazione 4 - Documentazione Fase 8: ticketing digitale, SMTP Google e Twilio SendGrid

#### Added
- `docs/tutorials/TUTORIAL_FASE8_STRATEGIA_TICKETING_EMAIL_PDF_VALIDAZIONE.md`: documento strategico per la Fase 8 con architettura servizi, flusso ticketing, PDF, email e validazione
- `docs/tutorials/TUTORIAL_EMAIL_MAILKIT_BIGLIETTI_PDF_QRCODE.md`: tutorial didattico su `MailKit`, email HTML con allegati, `QuestPDF`, `QRCoder` e gestione completa del biglietto digitale
- `docs/tutorials/TUTORIAL_SMTP_GOOGLE_TWILIO_SENDGRID_SETUP_E_TROUBLESHOOTING.md`: guida operativa per configurazione SMTP Google e `Twilio SendGrid`, collaudo manuale e troubleshooting

#### Changed
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: Fase 8 aggiornata con riferimenti operativi espliciti, strategia approvata `Google SMTP` come baseline e predisposizione architetturale per `Twilio SendGrid`
- `docs/project/dev_iteration/4/PianoDiLavoro.md`: sezione environment aggiornata con variabili coerenti al repository e template commentati per Google SMTP e `Twilio SendGrid` SMTP relay
- `backend/.env.example`: esteso con esempi commentati per i due scenari SMTP supportati dalla documentazione
- `docs/tutorials/TUTORIAL_FASE8_STRATEGIA_TICKETING_EMAIL_PDF_VALIDAZIONE.md`: arricchito con riferimenti ufficiali provider email, variabili `SMTP_*` del repository e strategia provider-agnostic
- `docs/tutorials/TUTORIAL_EMAIL_MAILKIT_BIGLIETTI_PDF_QRCODE.md`: approfondito con procedure passo passo, URL ufficiali, blocchi `.env` pronti all'uso e chiarimenti di compatibilità architetturale

#### Verified
- riferimenti ufficiali Google, Microsoft e `Twilio SendGrid` verificati manualmente durante la redazione dei tutorial
- coerenza tra tutorial, piano di lavoro e `backend/.env.example` verificata manualmente
- nessun test automatico eseguito, perché le modifiche sono limitate a documentazione e configurazione esempio

### Iterazione 4 - Fase 7: Pagamento, credito piattaforma e finalizzazione checkout

#### Added
- `backend/FilmAPI/DTO/OrdineDTO.cs`, `BigliettoDTO.cs`, `CreditoDTO.cs`: DTO per ordini, ticket e credito
- `backend/FilmAPI/Services/IPagamentoService.cs` + `Services/PagamentoService.cs`: finalizzazione checkout con pagamento carta, credito e misto
- `backend/FilmAPI/Services/CreditoService.cs`: consultazione credito utente e ricariche admin con audit `MovimentoCredito`
- `backend/FilmAPI/Services/StripeGateway.cs`: gateway astratto per `Stripe.net`
- `backend/FilmAPI/Endpoints/PagamentoEndpoints.cs`: endpoint pagamento e webhook Stripe
- `backend/FilmAPI/Endpoints/CreditoEndpoints.cs`: endpoint user/admin per credito e ricariche
- `tests/backend/Integration/PagamentoCreditoIntegrationTests.cs`: test integrazione per carta, credito, misto, saldo insufficiente e replay webhook

#### Changed
- `backend/FilmAPI/Services/CheckoutService.cs`: esposizione liste ordini e ticket per il profilo utente
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: completato il flusso checkout con endpoint ordine e dettaglio ordine
- `backend/FilmAPI/Program.cs`: registrati i servizi pagamento/credito e i nuovi endpoint
- `backend/FilmAPI/Model/Ordine.cs` e `backend/FilmAPI/Model/Biglietto.cs`: estesi per supportare finalizzazione e tracciamento economico
- `backend/FilmAPI/Data/FilmDbContext.cs`: aggiornato con vincoli e relazioni per il dominio pagamento/credito
- `.env.example` backend e frontend: aggiunti placeholder Stripe e URL applicativi necessari al flusso

#### Verified
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **207/207 PASS**
- Pagamento carta in test mode verificato con `tok_visa`
- Webhook Stripe verificato in locale con `Stripe CLI`

## 2026-04-17

### Iterazione 4 - Fase 6: Backend seat map, hold posti e ordine pendente

#### Added
- `backend/FilmAPI/DTO/CheckoutDTO.cs`: nuovi DTO per checkout e seat selection:
  - `SeatStatus`: enum con `Available`, `HeldByOther`, `HeldByMe`, `Sold`
  - `SeatMapDTO`: piantina posti con summary show/sala, `ScadeAtUtc` hold corrente, lista `SeatInfoDTO`
  - `SeatInfoDTO`: singolo posto con `SalaPostoId`, `Settore`, `Fila`, `Numero`, `IsWheelchair`, `Stato`
  - `SeatHoldRequestDTO`: richiesta hold con `ShowId` e `SalaPostoIds`
  - `SeatHoldResponseDTO`: risposta hold con `HoldToken`, `ScadeAtUtc`, `SalaPostoIds`, `Conflitti`
  - `CreateOrdineRequestDTO`: richiesta ordine con `HoldToken` e `IdempotencyKey` opzionale
  - `OrdineSummaryDTO`: riepilogo ordine con film/cinema/sala, importi, stato
- `backend/FilmAPI/Services/ISeatHoldService.cs` + `Services/SeatHoldService.cs`: servizio hold posti su `ShowPostoStato`:
  - `GetSeatMapAsync`: restituisce seat map con stati aggiornati (lazy cleanup scaduti incluso)
  - `CreateHoldAsync`: crea hold in transazione atomica con:
    - cleanup hold scaduti per lo show
    - validazione appartenenza posti alla sala dello show
    - controllo conflitti (posti gia venduti o holdati da altri)
    - generazione `HoldToken` univoco (`{userId}_{showId}_{guid}`)
    - TTL configurabile via `HOLD_TTL_MINUTES` (default 10 min)
  - `RefreshHoldAsync`: estende TTL hold corrente (keep-alive)
  - `ReleaseHoldAsync`: rilascia esplicitamente hold (rimuove record)
  - `CleanupExpiredHoldsAsync`: cleanup globale hold scaduti
  - validazione limite massimo 10 posti per ordine
- `backend/FilmAPI/Services/ICheckoutService.cs` + `Services/CheckoutService.cs`: servizio checkout:
  - `CreateOrdineAsync`: crea ordine `Pending` da hold valido con:
    - verifica ownership hold e validita temporale
    - idempotenza su stesso `HoldToken` (ritorna ordine esistente)
    - idempotenza su `IdempotencyKey` client-generated
    - calcolo totale lato backend (`PrezzoBase + SupplementoSala` × numero posti)
    - linking `OrdineId` su record `ShowPostoStato`
  - `GetOrdiniByUserAsync`: lista ordini utente con ownership check
  - `GetOrdineByIdAsync`: dettaglio ordine con ownership check
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`: 7 endpoint checkout (tutti `Authenticated`):
  - `GET /checkout/shows/{showId}/seat-map` — piantina posti con stati
  - `POST /checkout/holds` — crea hold posti (409 Conflict con dettagli se posti non disponibili)
  - `POST /checkout/holds/{holdToken}/refresh` — estendi TTL hold
  - `DELETE /checkout/holds/{holdToken}` — rilascia hold
  - `POST /checkout/orders` — crea ordine pendente da hold valido
  - `GET /checkout/orders` — lista ordini utente
  - `GET /checkout/orders/{orderId}` — dettaglio ordine
- `backend/FilmAPI/Services/ExpiredHoldCleanupService.cs`: hosted service per cleanup periodico hold scaduti:
  - intervallo configurabile con `HOLD_CLEANUP_INTERVAL_MINUTES` (default 5 min)
  - rimozione record `ShowPostoStato` con `Stato=Hold` e `ScadeAtUtc` scaduto
- `tests/backend/Integration/CheckoutIntegrationTests.cs`: 20 test integrazione:
  - `CH1`: seat map con posti disponibili
  - `CH2`: seat map show non trovato
  - `CH3`: crea hold con successo
  - `CH4`: hold supera max 10 posti → BadRequest
  - `CH5`: hold stesso posto da altro utente → Conflict
  - `CH6`: stesso utente puo estendere hold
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

#### Changed
- `backend/FilmAPI/Program.cs`: registrati `ISeatHoldService`/`SeatHoldService`, `ICheckoutService`/`CheckoutService`, `ExpiredHoldCleanupService`, mappati `CheckoutEndpoints`

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK** (0 warning, 0 errori)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **201/201 PASS** (181 esistenti + 20 nuovi)

## 2026-04-17

### Iterazione 4 - Fase 5: Backend show e bridge legacy proiezioni

#### Added
- `backend/FilmAPI/DTO/ShowDTO.cs`: DTO per gestione show (`ShowDTO`, `ShowCreateDTO`, `ShowUpdateDTO`, `ShowPagedResultDTO`)
- `backend/FilmAPI/Services/IShowService.cs` + `Services/ShowService.cs`: service CRUD show con:
  - validazione esistenza film, cinema, sala
  - validazione coerenza sala appartiene al cinema
  - validazione anti-overlap temporale completa nella stessa sala (`[NuovoStart, NuovoEnd)` vs `[Start, Start+Durata)`)
  - fallback durata da film se non specificata
  - fallback prezzo base a 10m
  - supplemento sala copiato da Sala.Supplemento
  - blocco delete se esistono biglietti emessi
  - query specializzate per cinema, film, data
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`: 5 endpoint show:
  - `GET /shows` [AllowAnonymous] — lista completa o paginata con filtri cinemaId/filmId/date
  - `GET /shows/{id}` [AllowAnonymous] — dettaglio
  - `POST /shows` [PowerUserOrAdmin] — crea
  - `PUT /shows/{id}` [PowerUserOrAdmin] — aggiorna
  - `DELETE /shows/{id}` [PowerUserOrAdmin] — elimina
- `tests/backend/Integration/ShowIntegrationTests.cs`: 28 test integrazione per CRUD show, anti-overlap, RBAC, filtri
- `tests/backend/Integration/ProiezioneCompatIntegrationTests.cs`: 10 test compatibilita bridge legacy

#### Changed
- `backend/FilmAPI/Services/ProiezioneService.cs`: riscritto come adapter sul dominio Show:
  - read: projection da Shows verso ProiezioneDTO
  - write: bridge temporaneo verso ShowService con assegnazione sala default del cinema
  - update: gestisce cambio cinema con assegnazione nuova sala default
- `backend/FilmAPI/DTO/ProiezioneDTO.cs`: `ProiezioneUpdateDTO` reso nullable per partial updates
- `backend/FilmAPI/Program.cs`: registrato `IShowService`/`ShowService`, mappati `ShowsEndpoints`
- `tests/backend/Unit/ProiezioneServiceTests.cs`: aggiunto IShowService + SalaService al DI container, seed sala
- `tests/backend/Integration/ApiIntegrationTests.cs`: CreateProiezioneAsync ora crea sala automaticamente se mancante

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **181/181 PASS** (143 esistenti + 38 nuovi)

## 2026-04-17

### Refactor backend: separazione interfacce/classi nei Services

#### Changed
- Applicata best practice "one type per file" a tutti i service con interfaccia e classe nello stesso file
- Creati 8 nuovi file interfaccia:
  - `backend/FilmAPI/Services/IFilmService.cs`
  - `backend/FilmAPI/Services/ICategoriaService.cs`
  - `backend/FilmAPI/Services/ICinemaService.cs`
  - `backend/FilmAPI/Services/IMediaService.cs`
  - `backend/FilmAPI/Services/IProgrammazioneService.cs`
  - `backend/FilmAPI/Services/IProiezioneService.cs`
  - `backend/FilmAPI/Services/IRegistaService.cs`
  - `backend/FilmAPI/Services/ISalaService.cs`
- Rimosse definizioni interfaccia inline dai file delle classi:
  - `backend/FilmAPI/Services/FilmService.cs`
  - `backend/FilmAPI/Services/CategoriaService.cs`
  - `backend/FilmAPI/Services/CinemaService.cs`
  - `backend/FilmAPI/Services/MediaService.cs`
  - `backend/FilmAPI/Services/ProgrammazioneService.cs`
  - `backend/FilmAPI/Services/ProiezioneService.cs`
  - `backend/FilmAPI/Services/RegistaService.cs`
  - `backend/FilmAPI/Services/SalaService.cs`
- Nessun file di test o endpoint modificato (interfacce pubbliche invariate)

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **143/143 PASS**

## 2026-04-17

### Iterazione 4 - Fase 4: Backend sale e piantina posti

#### Added
- `backend/FilmAPI/DTO/SalaDTO.cs`: DTO per gestione sale e piantina (`SalaDTO`, `SalaCreateDTO`, `SalaUpdateDTO`, `SalaPostoDTO`, `SalaLayoutSaveDTO`)
- `backend/FilmAPI/Services/SalaService.cs`: service CRUD sale con validazioni:
  - unicità numero progressivo nel cinema
  - blocco delete con show futuri o biglietti emessi
  - salvataggio piantina completa (replace-all)
- `backend/FilmAPI/Endpoints/SaleEndpoints.cs`: 7 endpoint sale/piantina:
  - `GET /cinemas/{cinemaId}/sale` [AllowAnonymous]
  - `POST /cinemas/{cinemaId}/sale` [PowerUserOrAdmin]
  - `GET /sale/{salaId}` [AllowAnonymous]
  - `PUT /sale/{salaId}` [PowerUserOrAdmin]
  - `DELETE /sale/{salaId}` [PowerUserOrAdmin]
  - `GET /sale/{salaId}/posti` [AllowAnonymous]
  - `PUT /sale/{salaId}/posti` [PowerUserOrAdmin]
- `tests/backend/Integration/SalaIntegrationTests.cs`: 20 test integrazione per CRUD sale, piantina, validazioni

#### Changed
- `backend/FilmAPI/Program.cs`: registrato `ISalaService`/`SalaService`, mappati `SaleEndpoints`

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **143/143 PASS** (123 esistenti + 20 nuovi)

## 2026-04-16

### Iterazione 4 - Fase 3: Backend catalogo pubblico, scheda film e cinema preferito

#### Added
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`: nuovi DTO per catalogo pubblico (`ProgrammazioneFilmDTO`, `FilmSchedaDTO`, `CinemaCardDTO`, `CinemaScheduleDayDTO`, `CinemaSintesiDTO`, `CinemaPreferitoDTO`)
- `backend/FilmAPI/Services/IProgrammazioneService.cs` + `Services/ProgrammazioneService.cs`: service completo per programmazione pubblica, scheda film, my-cinemas, cinema preferito
- `backend/FilmAPI/Endpoints/ProgrammazioneEndpoints.cs`: 5 endpoint pubblici (`/programmazione/films`, `/programmazione/cinemas`, `/films/{id}/scheda`, `/my-cinemas`, `/my-cinemas/{cinemaId}/schedule`)
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: 20 test integrazione per tabs, search, categoria, cinema preferito, ordinamento distanza

#### Changed
- `backend/FilmAPI/DTO/FilmDTO.cs`: aggiunto `DescrizioneLunga`, `CastText`, `DataRilascio` a `FilmDTO`, `FilmCreateDTO`, `FilmUpdateDTO`
- `backend/FilmAPI/Services/FilmService.cs`: tutte le proiezioni ora includono i nuovi campi film
- `backend/FilmAPI/Services/IProfiloService.cs` + `Services/ProfiloService.cs`: aggiunti `GetCinemaPreferitoAsync` e `SetCinemaPreferitoAsync`
- `backend/FilmAPI/Endpoints/ProfiloEndpoints.cs`: aggiunti `GET/PUT /profilo/cinema-preferito`
- `backend/FilmAPI/Program.cs`: registrato `IProgrammazioneService` e mappati `ProgrammazioneEndpoints`

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **123/123 PASS** (103 esistenti + 20 nuovi)

### Iterazione 4 - Fase 2: Migration, seed e data migration legacy

#### Added
- `backend/FilmAPI/Migrations/20260416171534_AddMultisalaTicketing.cs`: migration schema + data migration legacy per multisala/ticketing
- `backend/FilmAPI/Migrations/20260416171534_AddMultisalaTicketing.Designer.cs`: designer EF della migration
- `backend/FilmAPI/Data/DataSeeder.cs`: seed dev esteso con cinema, registi, film, sale e show di esempio

#### Changed
- Data migration legacy in `AddMultisalaTicketing` aggiornata per aderire al piano Fase 2:
  - `CreditoResiduo` inizializzato a `0` solo se `NULL`
  - creazione `Sala 1` default per cinema senza sale
  - migrazione `Proiezione -> Show` con `StartAtUtc` calcolato da `Data + Ora`
  - gestione conflitti per sovrapposizione temporale con creazione di `Sala auto-migrata N`
  - valorizzazione `PrezzoBase` con `DEFAULT_TICKET_PRICE` (fallback `8.50`)
  - nessuna conversione automatica `Prenotazione -> Biglietto`

#### Verified
- `dotnet ef database drop --project backend/FilmAPI/FilmAPI.csproj --force`: **OK**
- `dotnet ef database update --project backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet ef migrations list --project backend/FilmAPI/FilmAPI.csproj`: migration applicata fino a `AddMultisalaTicketing`
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **103/103 PASS**

### Iterazione 4 - Fase 1: Modello dati v2 e compat layer

#### Added
- Nuovi enum per il dominio multisala/ticketing:
  - `backend/FilmAPI/Model/TipoSala.cs`: DueD=0, TreD=1, ISENSE=2, XL=3
  - `backend/FilmAPI/Model/ShowPostoState.cs`: Hold=0, Sold=1
  - `backend/FilmAPI/Model/OrdineState.cs`: Pending=0, Paid=1, Failed=2, Cancelled=3, Expired=4
  - `backend/FilmAPI/Model/BigliettoState.cs`: Issued=0, Validated=1, Cancelled=2
  - `backend/FilmAPI/Model/MovimentoCreditoTipo.cs`: TopUp=0, DebitOrder=1, Refund=2, Adjustment=3
- Nuove entità per il dominio multisala/ticketing:
  - `backend/FilmAPI/Model/Sala.cs`: sala cinema con numero progressivo, tipo, nome, supplemento
  - `backend/FilmAPI/Model/SalaPosto.cs`: posto con settore, fila, numero, coordinate, wheelchair
  - `backend/FilmAPI/Model/Show.cs`: spettacolo con cinema/sala/film/data-ora/prezzo
  - `backend/FilmAPI/Model/ShowPostoStato.cs`: stato hold/sold per ogni posto-show
  - `backend/FilmAPI/Model/Ordine.cs`: ordine con holdToken, importi, stato, payment info
  - `backend/FilmAPI/Model/Biglietto.cs`: biglietto con codice, barcode, validazione
  - `backend/FilmAPI/Model/MovimentoCredito.cs`: movimento credito con tipo, importo, saldo pre/post
- Entità estese con nuovi campi e navigazioni:
  - `Film.cs`: DescrizioneLunga, CastText, DataRilascio, ICollection<Show>
  - `Cinema.cs`: Latitudine, Longitudine, Telefono, CodiceLocale, ICollection<Sala>
  - `User.cs`: CinemaPreferitoId, CreditoResiduo, ICollection<Ordine>, ICollection<Biglietto>
- `Data/FilmDbContext.cs`: aggiornato con 7 nuovi DbSet, relazioni complete, indici unici e delete behavior

#### Changed
- `.env.example`: aggiunti placeholder Stripe, SMTP, ticketing e URL applicativi (porte allineate a 5001 per frontend)

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet build tests/backend/FilmAPI.Tests.csproj`: **OK**
- Proiezione e Prenotazione legacy: **ancora presenti** (non rimosse in questa fase)

## 2026-04-13

### Iterazione 4 - Hardening refresh token lifecycle (device-aware + cleanup + route guard proattivo)

#### Added
- `backend/FilmAPI/Services/RefreshTokenCleanupService.cs`: hosted service per cleanup periodico token revocati/scaduti
- `backend/FilmAPI/Migrations/20260413200358_AddRefreshTokenDeviceId.cs` (+ `.Designer.cs`): migrazione DB con colonna `DeviceId` su `RefreshTokens`
- `RefreshToken.DeviceId` con indice composto `(UserId, DeviceId)` per supportare policy per-device
- `auth.js`: chiave `cb_device_id` in `localStorage` con generazione UUID e fallback legacy `web-default`

#### Changed
- `backend/FilmAPI/DTO/AuthDTO.cs`: aggiunto `DeviceId` a `LoginRequestDTO`, `RegisterRequestDTO`, `RefreshTokenRequestDTO`
- `backend/FilmAPI/Services/IAuthService.cs` e `AuthService.cs`:
  - `RefreshAsync`/`LogoutAsync` ora accettano `deviceId`
  - validazione refresh token vincolata al device
  - revoca token attivi preesistenti per stessa coppia `UserId+DeviceId` prima di emetterne uno nuovo
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`: propagazione `deviceId` ai metodi service
- `backend/FilmAPI/Program.cs`: registrato hosted service cleanup
- `frontend/CineBase.Web/wwwroot/js/auth.js`: invio `deviceId` su login/register/refresh/logout
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`: tentativo refresh proattivo prima di redirect login

#### Fixed
- Migrazione iniziale fallita su MySQL per drop indice `IX_RefreshTokens_UserId` richiesto da FK
  - risolto mantenendo indice singolo `UserId` e aggiungendo indice composto senza drop distruttivi
- Migrazione aggiornata con default/backfill `DeviceId = 'web-default'` per compatibilita record storici

#### Verified
- `dotnet build backend/FilmAPI/FilmAPI.csproj`: **OK**
- `dotnet ef database update --project backend/FilmAPI/FilmAPI.csproj`: **OK** (migrazione `20260413200358_AddRefreshTokenDeviceId` applicata)
- `dotnet test tests/backend/FilmAPI.Tests.csproj`: **103/103 PASS**

### Iterazione 4 - Refactor navigazione admin + cleanup landing/mobile UX

#### Added
- `wwwroot/js/admin-shell.js`: nuova shell admin condivisa con:
  - sidebar laterale unica per tutta l'area admin
  - topbar secondaria con menu utente (profilo, prenotazioni, logout)
  - gestione link attivo, toggle sidebar mobile e backdrop
- Integrazione admin shell su pagine:
  - `dashboard.html`
  - `films.html`
  - `registi.html`
  - `cinemas.html`
  - `proiezioni.html`
  - `categorie.html`

#### Changed
- `dashboard.html`: rimosso layout sidebar inline legacy, adottata shell unificata come le altre pagine admin
- `template-loader.js`: escluso caricamento navbar/footer legacy per pagine coperte da admin shell
- `navbar-landing.html`:
  - rimossi link ridondanti `Film`/`Sale`
  - menu mobile riorganizzato in sezioni (`Navigazione`, `Account`, `Preferenze`)
  - CTA mobile allineate ai token desktop (`btn-outline-brand`, `btn-gold`) con proporzioni coerenti
  - palette mobile allineata al desktop (`glass-panel`, gerarchie colore consistenti)
- `index.html`: rimossi CTA ridondanti in hero (`Area Admin`, `Programmazione`) per ridurre duplicazione con navbar/featured
- `footer-landing.html`: rimosso testo `API Docs | Swagger`
- `styles.css` + `js/pages/home.js`: overlay hero alleggerito e visibilita immagine di sfondo aumentata

#### Fixed
- Incoerenza UX area admin: transizione da dashboard (sidebar) a CRUD (navbar orizzontale) eliminata con layout unico
- Navbar landing mobile: migliorata leggibilita e ordine dei link account/navigation
- Duplicazione controlli tema in area admin: rimosso toggle dalla topbar (presente solo in sidebar)

#### Verified
- Build frontend `CineBase.Web`: **OK**
- Verifica manuale:
  - sidebar unificata presente su tutte le pagine admin
  - topbar secondaria coerente e senza duplicazioni
  - menu mobile landing ordinato e cromaticamente allineato a desktop/tablet

## 2026-04-12

### Iterazione 3 - Fase 11: Verifica finale, hardening e documentazione

#### Verified
- Test suite backend completa: **103/103 PASS**
- RBAC backend verificato su tutti gli endpoint:
  - Endpoint pubblici (GET films/cinemas/proiezioni/categorie): `AllowAnonymous`
  - Endpoint auth (register/login/refresh): `AllowAnonymous`; (logout/me): `Authenticated`
  - CRUD registi/films/proiezioni/categorie: `PowerUserOrAdmin`
  - CRUD cinemas: GET pubblico, CUD `AdminOnly`
  - Media upload: `PowerUserOrAdmin`
  - Profilo/prenotazioni: `Authenticated` con ownership check
  - Admin utenti: `AdminOnly`
- RBAC frontend verificato (route-guard.js):
  - Pagine pubbliche: `index.html`, `programmazione.html`
  - Anonimo-only: `login.html`, `registrazione.html` (redirect se gia loggati)
  - PowerUser/Admin: `dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`, `categorie.html`
  - User/PowerUser/Admin: `profilo.html`
  - Redirect coerenti: non autenticati -> login con redirect; ruolo insufficiente -> index con forbidden
- Tutti i 11 criteri di accettazione iterazione 3 soddisfatti

## 2026-04-12

### Iterazione 3 - Fase 10 estesa: UX listing admin + paginazione backend

#### Added
- Paginazione backend server-side per endpoint lista:
  - `GET /registi?page=&pageSize=&search=`
  - `GET /cinemas?page=&pageSize=&search=`
  - `GET /proiezioni?page=&pageSize=&search=`
- Nuovi DTO paginati backend:
  - `RegistaPagedResultDTO`
  - `CinemaPagedResultDTO`
  - `ProiezionePagedResultDTO`
- Ricerca + paginazione UI su pagine admin:
  - `registi.html`
  - `cinemas.html` (inclusa nuova search bar)
  - `proiezioni.html` (inclusa nuova search bar)
- Test integrazione backend aggiunti per paginazione e compatibilita legacy:
  - `R10_GetRegisti_WithPaginationAndSearch_ReturnsPagedResult`
  - `R11_GetRegisti_WithoutPaginationParams_ReturnsLegacyArrayPayload`
  - `C6_GetCinemas_WithPaginationAndSearch_ReturnsPagedResult`
  - `C7_GetCinemas_WithoutPaginationParams_ReturnsLegacyArrayPayload`
  - `P9_GetProiezioni_WithPaginationAndSearch_ReturnsPagedResult`
  - `P10_GetProiezioni_WithoutPaginationParams_ReturnsLegacyArrayPayload`

#### Changed
- `api.js`: `getRegisti`, `getCinemas`, `getProiezioni` ora accettano params opzionali `page`, `pageSize`, `search`
- `dashboard.html`: stato proiezioni uniformato a pill arrotondata con `chip-status`
- `proiezioni.js`:
  - stato non piu hardcoded su "Pianificata", ora calcolato (`Passata` / `In programma`)
  - colonne film/cinema arricchite con nome/titolo + ID visualmente secondario
- `home.js` / `index.html`: tuning UX della sezione "In Evidenza" (hero + compact cards), bilanciamento altezze, overlay meno aggressivo, comportamento piu stabile su mobile/desktop

#### Fixed
- Home hero mobile: eliminato clipping verticale in alto/basso della sezione hero principale
- Featured card mobile: eliminato taglio laterale sinistro e migliorato scaling con viewport
- `profilo.html`: fix accessibilita/lint su campo email (label associata con `for="profilo-email"`)

#### Verified
- Build backend `FilmAPI`: **OK**
- Test suite backend completa: **103/103 PASS**
- Verifica endpoint paginati:
  - `cinemas` e `proiezioni` verificati anonimi
  - `registi` verificato autenticato admin
  - compatibilita legacy (senza query params) mantenuta

## 2026-04-12

### Iterazione 3 - Fase 10: Area Personale utente (profilo + prenotazioni)

#### Added
- `wwwroot/profilo.html`: pagina area personale con sezione dati personali (nome, cognome, telefono) aggiornabili e sezione prenotazioni (lista, cancellazione, creazione)
- `wwwroot/js/pages/profilo.js`: logica completa per update profilo (`PUT /profilo`), CRUD prenotazioni (`GET/POST/DELETE /prenotazioni`), creazione prenotazione da `?prenota=<proiezioneId>` e da form manuale con selettore proiezioni future
- Sezione prenotazione dedicata: carica automaticamente dettagli proiezione (film, cinema, data/ora) quando `?prenota=` presente; dropdown proiezioni future per creazione manuale
- Feedback UI: toast successo/errore, indicatore "Salvato" su update profilo, conferma cancellazione prenotazione
- Scroll automatico a sezione prenotazioni quando si accede via `#prenotazioni` anchor
- `route-guard.js`: aggiunto `/profilo.html` con `authRequired: true`, ruoli `['user', 'poweruser', 'admin']`
- `template-loader.js`: aggiunto `/profilo.html` ai landing paths

#### Changed
- `navbar-landing.html`: link "Prenotazioni" punta a `/profilo.html#prenotazioni` invece di `/prenotazioni.html` (desktop + mobile)
- `programmazione.js`: bottone "Accedi per prenotare" per anonimi ora redirecta a `/login.html?redirect=/profilo.html?prenota=<id>` per flusso diretto login->prenotazione

#### Verified
- Test backend: **97/97 PASS** (nessuna modifica backend)
- API e2e: register→login→profilo→update→crea prenotazione→lista→cancella prenotazione **OK**
- Route guard: `/profilo.html` blocca accesso anonimo, redirect login con URL completo
- Flusso programmazione→login→profilo→prenotazione verificato end-to-end

### Iterazione 3 - Home refresh: Featured section allineata a pagina Programmazione

#### Changed
- `wwwroot/index.html`: sostituita la sezione "Film in Programmazione" con "In Evidenza Questa Settimana"
  - rimossi i filtri operativi (ora presenti solo in `programmazione.html`)
  - aggiunta CTA esplicita "Vai alla Programmazione"
  - aggiornato copy hero per comunicare in modo definitivo la visione di piattaforma completa per la gestione delle sale cinematografiche
- `wwwroot/js/pages/home.js`: nuova logica featured
  - selezione film top in base al numero di proiezioni nei prossimi 7 giorni
  - fallback su nuove uscite quando non ci sono proiezioni utili
  - layout: hero card grande + card laterali compatte
  - CTA card orientate a discovery (`/programmazione.html`) invece di prenotazione diretta
- `wwwroot/components/footer-landing.html`: navigazione footer resa role-aware (anonimo/user/poweruser/admin) in coerenza con la navbar

#### Fixed
- Risolta inconsistenza di rendering non deterministico tra film/proiezioni causata da caricamento asincrono non sincronizzato
- Risolto caricamento navbar errata su `/programmazione.html` (ora usa layout landing tramite `template-loader.js`)

### Iterazione 3 - Fase 9: Programmazione pubblica + gestione categorie admin

#### Added
- `wwwroot/programmazione.html`: nuova pagina pubblica con elenco proiezioni e filtri (citta/data/categoria/orario)
- `wwwroot/js/pages/programmazione.js`: logica di caricamento proiezioni, popolamento filtri dinamici (citta da cinema, categorie da API), rendering card proiezioni con badge categorie e bottone prenota auth-aware
- `wwwroot/categorie.html`: nuova pagina CRUD categorie per admin/poweruser
- `wwwroot/js/pages/categorie.js`: create, update, delete categorie con feedback UI (toast)
- `wwwroot/js/pages/home.js`: badge categorie multiple sulle card film invece di genere singolo, bottone prenota auth-aware
- `route-guard.js`: aggiunte regole per `/programmazione.html` (accessibile a tutti) e `/categorie.html` (solo poweruser/admin)
- `api.js`: aggiunto `/categorie.html` ai path admin per enforcement accesso frontend

#### Changed
- `navbar-landing.html`: link "Programmazione" ora punta a `/programmazione.html` invece di `#programmazione`
- `index.html`: hero button "Programmazione" punta a `/programmazione.html`
- `films.html`: aggiunta colonna "Categorie" nella tabella, sostituito filtro hardcoded "genere" con select dinamico categorie, aggiunto gruppo checkbox categorie nel form
- `films.js`: caricamento e popolamento categorie, filtro per categoria funzionante, visualizzazione badge categorie in tabella, gestione categorieIds nel submit form

#### Verified
- Test backend: **97/97 PASS**
- Route guard: `/programmazione.html` accessibile ad anonimi (verificato tramite PAGE_PERMISSIONS), `/categorie.html` protetto per poweruser/admin

## 2026-04-07

### Iterazione 3 - Fase 8.2: Fix loop redirect su login con token valido

#### Fixed
- **Loop redirect login.html**: quando un utente con token valido accedeva direttamente a una pagina admin (es. `/proiezioni.html`), il route-guard nell'`<head>` non vedeva `window.Auth` (non ancora caricato) e reindirizzava al login, che a sua volta vedeva il token valido e reindirizzava alla pagina → loop infinito
  - Causa: `route-guard.js` dipendeva da `window.Auth` che non esiste quando lo script viene eseguito nell'`<head>` (prima del body dove `auth.js` e' incluso)
  - Fix: `route-guard.js` ora e' completamente self-contained — legge token da `localStorage` e fa parsing JWT internamente, senza alcuna dipendenza da `Auth`

## 2026-04-07

### Iterazione 3 - Fase 8.1: Fix Route Guard (redirect sincrono + navbar role-aware)

#### Fixed
- **Flash pagina non autorizzata**: route-guard.js riscritto come IIFE con esecuzione immediata, spostato nell'`<head>` di tutte le pagine — il redirect avviene PRIMA che il body venga parsato/renderizzato
- **Pulsante "indietro" del browser**: usato `window.location.replace()` invece di `window.location.href` per evitare che la pagina bloccata resti nella history
- **Navbar-landing mostra Film/Sale a utenti non autorizzati**: link "Film" e "Sale" ora nascosti di default (`class="hidden"`), visibili solo a `PowerUser`/`Admin` (desktop + mobile)
- Parsing JWT diretto da localStorage nel route-guard (senza dipendenza da `Auth` inizializzato) per decisione di redirect prima del DOMContentLoaded

#### Changed
- `wwwroot/js/route-guard.js`: riscritto come IIFE con `check()` eseguito immediatamente
- `wwwroot/components/navbar-landing.html`: `updateAuthUI` gestisce visibilita completa di Film/Sale oltre ad Area Admin
- Tutte le pagine HTML: `<script src="/js/route-guard.js">` spostato nell'`<head>` dopo `theme.js`

#### Verified
- Nessun flash di pagina non autorizzata su accesso diretto
- History browser non include pagina bloccata (replace invece di href)
- Navbar landing mostra solo voci permesse per ciascun ruolo
- Test backend: **97/97 PASS**

## 2026-04-07

### Iterazione 3 - Fase 8: Route guard e navigazione per ruolo

#### Added
- `wwwroot/js/route-guard.js`: route guard con mappa pagina->ruoli (`PAGE_PERMISSIONS`)
  - redirect anonimi su pagine admin -> `login.html?redirect=<pagina>`
  - redirect loggati da `login.html`/`registrazione.html` -> `index.html` (o redirect originale)
  - redirect ruolo insufficiente (`User` su pagine admin) -> `index.html?forbidden=true`
- Bottone "Area Admin" in `navbar-landing.html` (desktop + mobile), visibile solo a `PowerUser`/`Admin`
- Link "Categorie" in `navbar-admin.html` (desktop + mobile)
- Menu dropdown utente in `navbar-admin.html` con profilo e logout reale
- Avatar utente con iniziali dinamiche in navbar admin

#### Changed
- `wwwroot/components/navbar-landing.html`: `updateAuthUI` nasconde "Area Admin" per ruolo `User` e anonimi
- `wwwroot/components/navbar-admin.html`: rimosso mock "Admin" hardcoded, sostituito con dati utente reali da `Auth.getUser()`
- Tutte le pagine HTML (`index.html`, `login.html`, `registrazione.html`, `dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`): incluso `route-guard.js`

#### Verified
- Redirect URL diretto a pagina non consentita -> corretto (route-guard.js)
- Utente `User` non vede bottone/entry "Area Admin" nella navbar
- Test backend: **97/97 PASS** (nessuna modifica backend)

## 2026-04-06

### Iterazione 3 - Fase 7.1: Manutenzione frontend (lint/accessibilita + config condivisa + fix home)

#### Added
- `wwwroot/js/tailwind-config.js`: configurazione Tailwind centralizzata (theme `brand` + dark mode)

#### Changed
- Pagine HTML (`dashboard.html`, `films.html`, `index.html`, `login.html`, `registi.html`, `registrazione.html`, `cinemas.html`, `proiezioni.html`): rimosso blocco inline `tailwind.config` e sostituito con include condiviso `/js/tailwind-config.js`
- `wwwroot/js/pages/home.js`: normalizzazione payload film in ingresso (`array`, `items`, `$values`) prima del rendering

#### Fixed
- Accessibilita HTML: aggiunti `title`/`aria-label` ai pulsanti icon-only e nomi accessibili ai controlli `select`
- Form markup: aggiunti collegamenti `for`/`id` tra `label` e campi dove mancanti
- Inline CSS segnalato dal linter: rimosso e sostituito con classi utility
- Home cards: risolto fallback errato "Regista sconosciuto" usando i campi backend `registaNome`/`registaCognome` (con fallback su struttura annidata)

#### Verified
- Linter frontend sulle pagine HTML coinvolte: **No errors found**
- Coerenza backend/frontend verificata rispetto a `FilmDTO` (`RegistaNome`, `RegistaCognome`)

## 2026-04-06

### Iterazione 3 - Fase 7: Frontend Auth reale e token lifecycle

#### Added
- `wwwroot/js/auth.js`: gestione completa token lifecycle (login, register, logout, refresh) con salvataggio in localStorage
- `wwwroot/login.html`: pagina login con supporto `?redirect=` e `?expired=true`
- `wwwroot/js/pages/login.js`: logica login con toggle password, gestione errori, redirect post-login
- `wwwroot/registrazione.html`: pagina registrazione con validazioni client-side
- `wwwroot/js/pages/registrazione.js`: validazione email, strength password, conferma password
- `wwwroot/components/navbar-landing.html` aggiornato: voci auth-aware (mostra/nasconde login/registrati vs dropdown utente)

#### Changed
- `wwwroot/js/api.js`: aggiunto Bearer token automaticamente su tutte le richieste, retry con refresh su 401, fallback logout + redirect login
- `wwwroot/js/api.js`: aggiunti metodi API per profilo, prenotazioni, categorie, utenti admin
- Rimosso mock auth da `navbar.js` (funzioni `mockLogin`/`mockLogout` e `sessionStorage`)
- `wwwroot/js/template-loader.js`: caricamento dinamico navbar/footer landing o admin in base alla pagina (inclusi `login.html` e `registrazione.html`)
- `wwwroot/js/navbar.js`: inizializzazione navbar senza dipendenze da mock auth e integrazione con `updateAuthUI`
- `wwwroot/components/navbar-landing.html`: link Programmazione corretto a `/index.html#programmazione`; logout stilisticamente allineato alle altre voci menu
- `wwwroot/css/styles.css`: fix icone native duplicate sui campi password e classe tema `nav-menu-danger` per azioni logout
- Pagine admin (`dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`): incluso `auth.js` per coerenza auth runtime
- `wwwroot/js/api.js`: hardening accesso area admin lato frontend con redirect uniforme (anonimo -> login, ruolo insufficiente -> index)
- `wwwroot/js/pages/home.js`: toast user-friendly su redirect `?forbidden=true`

#### Verified
- Backend build: **0 Errori**
- Test backend: **97/97 PASS**
- Login/register end-to-end: flusso completo dal frontend al backend con JWT
- Token salvati correttamente in localStorage (`cb_access_token`, `cb_refresh_token`, `cb_user`)
- Chiamate protette includono Bearer token automaticamente
- Refresh token lifecycle implementato con retry automatico su 401
- Login/logout/registrazione verificati manualmente da UI: **OK**
- Redirect uniforme su accesso pagine admin non autorizzato: **OK**

## 2026-04-06

### Iterazione 3 - Fase 6: Aggiornamento e ampliamento test backend

#### Added
- `Integration/AuthIntegrationTests.cs`: suite A1-A8 (register, login, refresh, logout, me)
- `Integration/RbacIntegrationTests.cs`: suite RB1-RB8 (401/403 per ruolo, endpoint pubblici/protetti)
- `Integration/CategoriaIntegrationTests.cs`: suite CAT1-CAT5 (CRUD categorie, duplicati)
- `Integration/PrenotazioneIntegrationTests.cs`: suite PR1-PR5 (create, isolamento utente, ownership delete, admin vede tutte, not found)

#### Changed
- `Integration/CustomWebApplicationFactory.cs`: aggiunto supporto user ID configurabile (`X-Test-UserId`), email (`X-Test-Email`), nome (`X-Test-Nome`) tramite header
- `Integration/CustomWebApplicationFactory.cs`: nuovo metodo `CreateAuthenticatedClient(role, userId, email, nome)` per test con identita multiple
- `TestAuthHandler`: ora legge userId, email, nome dagli header invece di valori hardcoded

#### Verified
- Test totali: **97/97 PASS** (da 71 a 97, +26 nuovi test)
- Copertura: auth (A1-A8), RBAC (RB1-RB8), categorie (CAT1-CAT5), prenotazioni (PR1-PR5)
- Isolamento prenotazioni per utente verificato
- Ownership delete prenotazioni verificata
- Admin vede tutte le prenotazioni verificato
- Nessun test esistente rotto

## 2026-04-06

### Iterazione 3 - Fase 5: Area Personale, Prenotazioni, Gestione Utenti Admin

#### Added
- `DTO/ProfiloPrenotazioniAdminDTO.cs`: ProfiloUpdateDTO, PrenotazioneCreateDTO, PrenotazioneDTO, UserAdminDTO, UpdateRuoloDTO
- `Services/IProfiloService.cs` + `Services/ProfiloService.cs`: GetProfiloAsync, UpdateProfiloAsync
- `Services/IPrenotazioneService.cs` + `Services/PrenotazioneService.cs`: GetPrenotazioniAsync (own), GetAllPrenotazioniAsync (admin), CreatePrenotazioneAsync, DeletePrenotazioneAsync
- `Services/IUserAdminService.cs` + `Services/UserAdminService.cs`: GetAllUsersAsync, UpdateUserRoleAsync con vincolo ultimo admin
- `Endpoints/ProfiloEndpoints.cs`: GET/PUT /profilo (policy: Authenticated)
- `Endpoints/PrenotazioniEndpoints.cs`: GET/POST/DELETE /prenotazioni (User vede/modifica proprie, Admin vede tutte)
- `Endpoints/AdminUtentiEndpoints.cs`: GET /admin/utenti, PUT /admin/utenti/{id}/ruolo (policy: AdminOnly)
- Ownership check su eliminazione prenotazioni (user puo eliminare solo proprie)
- Vincolo sicurezza: impedisce degradazione dell'ultimo admin

#### Changed
- `Program.cs`: registrato DI per IProfiloService, IPrenotazioneService, IUserAdminService; mappati ProfiloEndpoints, PrenotazioniEndpoints, AdminUtentiEndpoints

#### Verified
- User vede/modifica solo dati propri: **OK**
  - due utenti distinti aggiornano `/profilo` e vedono solo i propri dati
- User gestisce solo prenotazioni proprie: **OK**
  - `GET /prenotazioni` isolato per utente
  - tentativo delete su prenotazione altrui -> `404`
- Admin vede tutte le prenotazioni e gestisce ruoli: **OK**
  - admin vede entrambe le prenotazioni create da due user diversi
  - update ruolo user -> `PowerUser` riuscito
  - tentativo degradazione ultimo admin -> `400`
- Test automatici: **71/71 PASS** (nessuna regressione)

#### Notes
- Verifica manuale end-to-end completata con successo su tutte le feature Fase 5

## 2026-04-06

### Iterazione 3 - Fase 4: Enforcement RBAC globale su tutte le API

#### Added
- Middleware `UseAuthentication()` e `UseAuthorization()` attivati in `Program.cs`
- Policy autorizzazione: `AdminOnly`, `PowerUserOrAdmin`, `Authenticated`
- CORS configurato con `WithExposedHeaders("Authorization")` per header token

#### Changed
- Endpoint auth: `AllowAnonymous` su register/login/refresh; `RequireAuthorization("Authenticated")` su logout/me
- Endpoint CRUD: applicate policy RBAC secondo matrice sezione 2.2 del PianoDiLavoro
- Endpoint films/proiezioni/categorie: GET pubblico, CUD PowerUserOrAdmin
- Endpoint cinemas: GET pubblico, CUD AdminOnly
- Endpoint registi: PowerUserOrAdmin
- Endpoint media upload: PowerUserOrAdmin

#### Verified
- 401 senza token su endpoint protetti: OK
- 403 con ruolo insufficiente: OK
- Permessi allineati alla matrice documentata

## 2026-04-06

### Iterazione 3 - Fase 3: Auth Service e endpoint autenticazione

#### Added
- `DTO/LoginRequestDTO.cs`: Email, Password (required)
- `DTO/RegisterRequestDTO.cs`: Email, Password, Nome, Cognome, Telefono (required)
- `DTO/AuthResponseDTO.cs`: AccessToken, RefreshToken, ExpiresAt, User (UserInfoDTO)
- `DTO/UserInfoDTO.cs`: Id, Email, Nome, Cognome, Telefono, Ruolo, DataRegistrazione
- `DTO/RefreshTokenRequestDTO.cs`: RefreshToken (required)
- `Services/IAuthService.cs` + `Services/AuthService.cs`: register/login/refresh/logout/me
- `Endpoints/AuthEndpoints.cs`: 5 endpoint `/auth/register|login|refresh|logout|me`
- Generazione JWT HS256 con claim `sub`, `email`, `role`, `nome`
- Refresh token rotation: revoca vecchio + generazione nuovo ad ogni refresh
- Parsing manuale JWT su `/auth/me` (senza middleware auth attivo)

#### Changed
- `Program.cs`: registrato DI `IAuthService`/`AuthService`, mappati `AuthEndpoints`

#### Fixed
- **Bug critico**: aggiunto `SaveChangesAsync()` mancante dopo `GenerateRefreshToken()` in `RegisterAsync` e `LoginAsync` di `AuthService.cs`. Il refresh token veniva restituito al client ma non persistito nel database, rendendo impossibile qualsiasi operazione di refresh.

#### Verified
- Register crea utente con ruolo User: OK
- Login ritorna coppia access + refresh token: OK
- Refresh rinnova token e revoca il precedente: OK
- Credenziali errate -> 401: OK
- Vecchio refresh token dopo refresh -> 401: OK

## 2026-04-06

### Iterazione 3 - Fase 2: Categorie CRUD e integrazione Film many-to-many

#### Added
- `DTO/CategoriaDTO.cs`: CategoriaDTO, CategoriaCreateDTO, CategoriaUpdateDTO
- `Services/ICategoriaService.cs` + `Services/CategoriaService.cs`: CRUD completo con validazione duplicati (409 Conflict)
- `Endpoints/CategorieEndpoints.cs`: 5 endpoint (GET list, GET by id, POST, PUT, DELETE) con codici 201/204/404/409
- `FilmDTO`: aggiunta proprieta `List<CategoriaDTO> Categorie`
- `FilmCreateDTO`/`FilmUpdateDTO`: aggiunta proprieta `List<int>? CategorieIds`
- `FilmService`: gestione CategorieIds in create/update con sync record ponte FilmCategoria
- Query read film (GetAll, GetPaged, GetById) includono `FilmCategorie -> Categoria`

#### Changed
- `Program.cs`: registrato DI `ICategoriaService`/`CategoriaService`, mappati `CategorieEndpoints`
- `FilmService`: riscritto con metodi helper `MapToDTO`, `MapToDTOAsync`, `SyncFilmCategorieAsync`

#### Verified
- CRUD categorie funzionante con validazione duplicati
- Film creati/aggiornati con categorie multiple
- Output film include categorie
- Test regressione: **71/71 PASS**

## 2026-04-06

### Iterazione 3 - Fase 2: Categorie CRUD e integrazione Film many-to-many

#### Added
- `DTO/CategoriaDTO.cs`: CategoriaDTO, CategoriaCreateDTO, CategoriaUpdateDTO
- `Services/ICategoriaService.cs` + `Services/CategoriaService.cs`: CRUD completo con validazione duplicati (409 Conflict)
- `Endpoints/CategorieEndpoints.cs`: 5 endpoint (GET list, GET by id, POST, PUT, DELETE) con codici 201/204/404/409
- `FilmDTO`: aggiunta proprieta `List<CategoriaDTO> Categorie`
- `FilmCreateDTO`/`FilmUpdateDTO`: aggiunta proprieta `List<int>? CategorieIds`
- `FilmService`: gestione CategorieIds in create/update con sync record ponte FilmCategoria
- Query read film (GetAll, GetPaged, GetById) includono `FilmCategorie -> Categoria`

#### Changed
- `Program.cs`: registrato DI `ICategoriaService`/`CategoriaService`, mappati `CategorieEndpoints`
- `FilmService`: riscritto con metodi helper `MapToDTO`, `MapToDTOAsync`, `SyncFilmCategorieAsync`

#### Verified
- CRUD categorie funzionante con validazione duplicati
- Film creati/aggiornati con categorie multiple
- Output film include categorie
- Test regressione: **71/71 PASS**

## 2026-04-06

### Iterazione 3 - Fase 1: Modello Dati, JWT Infrastructure, Migration e Seed

#### Added
- Package NuGet `Microsoft.AspNetCore.Authentication.JwtBearer` 9.0.11
- Package NuGet `BCrypt.Net-Next` 4.1.0
- Entita `User` con campi: Email, PasswordHash, Nome, Cognome, Telefono, Ruolo, DataRegistrazione
- Entita `RefreshToken` con campi: Token, UserId, ExpiresAt, CreatedAt, RevokedAt, computed property `IsActive`
- Entita `Prenotazione` con campi: UserId, ProiezioneId, NumeroPosti, Note, DataPrenotazione
- Entita `Categoria` con campo Nome (unique, max 100)
- Entita `FilmCategoria` con PK composita (FilmId, CategoriaId) per relazione many-to-many
- Enum `UserRole` con valori: User=0, PowerUser=1, Admin=2
- Navigation property `FilmCategorie` su entita `Film`
- `DataSeeder` per seed automatico admin e 12 categorie iniziali
- Configurazione JWT in `Program.cs` (Authentication + JwtBearer con HS256)
- Variabili environment JWT: `JWT_SECRET`, `JWT_ISSUER`, `JWT_AUDIENCE`, `JWT_ACCESS_TOKEN_EXPIRY_MINUTES`, `JWT_REFRESH_TOKEN_EXPIRY_DAYS`
- Variabili environment admin seed: `ADMIN_SEED_EMAIL`, `ADMIN_SEED_PASSWORD`
- Migration `AddCategorieAndAuth` con tabelle: Categorie, Users, RefreshTokens, Prenotazioni, FilmCategorie
- Indici unici su: `Categoria.Nome`, `User.Email`, `RefreshToken.Token`

#### Changed
- `FilmDbContext`: aggiunti 5 nuovi DbSet, configurate relazioni con delete behaviors (Cascade/Restrict)
- `Film.cs`: aggiunta navigation property `ICollection<FilmCategoria> FilmCategorie`
- `Program.cs`: aggiunta configurazione JWT senza middleware auth attivi (preparazione per Fase 4)
- `.env` e `.env.example`: aggiunte 7 variabili per JWT e admin seed

#### Verified
- Migration `AddCategorieAndAuth` applicata con successo
- Seed admin e 12 categorie verificato su DB
- Test regressione: **71/71 PASS** (nessuna regressione)

## 2026-04-06

### Added

- Design system "Cinema Graphite" documentato in `docs/project/dev_iteration/2.2/DesignSystem.md`
- File `theme.js`: gestione tema light/dark con localStorage + system preference (`prefers-color-scheme`)
- Toggle tema nella sidebar della dashboard e nelle navbar landing/admin
- Classi CSS brand: `glass-panel`, `sidebar-glass`, `card-elevated`, `ghost-input`, `btn-gold`, `btn-gold-lg`, `btn-gold-sm`, `btn-outline-brand`, `btn-outline-brand-light`, `chip-active`, `chip-past`, `row-hover`, `btn-page`, `label-caps`, `hero-overlay`, `modal-backdrop`, `theme-toggle-btn`, `sidebar-theme-toggle`
- Sidebar flottante mobile per dashboard con hamburger button e backdrop
- `overflow-x-auto` su tutte le tabelle per scroll orizzontale mobile
- Colonna ID alla tabella proiezioni della dashboard (allineata a proiezioni.html)

### Changed

- Riscritto completamente `styles.css` con CSS custom properties per 30+ token brand
- Tema LIGHT in `:root`, tema DARK in `.dark` con palette completa
- `index.html`: hero overlay dark per leggibilità testo, testo bianco in light mode, `btn-outline-brand-light` per Programmazione
- `dashboard.html`: header responsive con bottone "+ Proiezione" abbreviato su mobile, tabella proiezioni con 6 colonne
- `films.html`, `registi.html`, `cinemas.html`, `proiezioni.html`: classi brand su card, tabelle, bottoni, modali
- `navbar-landing.html`, `navbar-admin.html`: glass-panel, theme toggle, bottoni brand
- `footer-landing.html`, `footer-admin.html`: brand surface colors
- `js/navbar.js`: active links con `text-brand-gold`
- `js/pages/home.js`, `films.js`, `registi.js`, `cinemas.js`, `proiezioni.js`: template con brand tokens
- Rimossi `bg-white` hardcoded da tbody e modali, sostituiti con brand surface tokens
- Bottoni "Salva" modali: rimosso padding override `px-4 py-2`, usano padding integrato di `btn-gold`

### Fixed

- Select dropdown dark mode: frecce duplicate rimosse con `appearance: none !important`
- Hero overlay light mode: da near-white a dark per leggibilità testo
- Hero text accent "Gestita in un Click": colore oro brillante `#D4AF37` in dark mode con `!important`
- Dashboard mobile: sidebar fixed fuori dal document flow, contenuto full-width
- Dashboard mobile: hamburger menu funzionante con `initializeNavbar()` chiamato dopo caricamento componente
- Dashboard mobile: tabella proiezioni scrollabile orizzontalmente
- `btn-gold` dark mode: testo da bianco a `#0A0A12` per contrasto su oro
- `btn-outline-brand-light`: nuova variante con bordo e testo bianco per uso su overlay scuri

## 2026-03-29

### Added

- Endpoint backend `POST /media/covers` per upload copertine immagini
- Servizio `MediaService` con validazioni MIME, estensione, dimensione (max 5MB)
- DTO `MediaUploadResultDTO` per risposta upload (path, fileName, contentType, size)
- Metodo `uploadCover(file)` in `api.js` per multipart upload lato frontend
- Test integration per upload media:
  - `M1_UploadCover_ReturnsOk_WithValidImage`
  - `M2_UploadCover_ReturnsBadRequest_WhenNoFile`
  - `M3_UploadCover_ReturnsBadRequest_WhenUnsupportedMimeType`
- Test integration per validazione filmatoPath:
  - `F9_PostFilms_ReturnsBadRequest_WhenFilmatoPathIsInvalidUrl`
  - `F10_PostFilms_AcceptsValidFilmatoUrl`

### Changed

- Configurato static file serving in backend (`app.UseStaticFiles()`)
- Aggiunta validazione `filmatoPath` come URL assoluto http/https in `FilmService`
- Aggiornato `films.html`: campo input file per copertina + campo Trailer URL
- Aggiornato `films.js`: upload copertina integrato nel flusso create/update film
- Aggiornato `CustomWebApplicationFactory` per supportare WebRoot nei test
- Aggiornati test esistenti per rimuovere `filmatoPath` con URL non validi

### Fixed

- Rendering immagini copertina caricati da backend (path `/media/*` risolti verso `http://localhost:5000`)
- Gestione file mancante in endpoint upload con messaggio BadRequest appropriato
- Fallback WebRoot in `MediaService` quando non configurato nell'ambiente

## 2026-03-18

### Added

- Nuovo progetto frontend `CineBase.Web` con struttura `wwwroot` completa.
- Pagine frontend: `index.html`, `dashboard.html`, `registi.html`, `films.html`, `cinemas.html`, `proiezioni.html`.
- Componenti riusabili: navbar/footer admin e landing.
- Moduli JS base: `api.js`, `utils.js`, `template-loader.js`, `form-handlers.js`, `navbar.js`.
- File environment frontend: `frontend/CineBase.Web/.env` e `frontend/CineBase.Web/.env.example`.
- File environment backend: `backend/.env` e `backend/.env.example`.
- Piano Iterazione 2.1: `docs/project/dev_iteration/2.1/PianoLavoro.md` con specifiche complete per media upload copertine + trailer URL.
- Modal proiezione aggiunto alla dashboard.

### Changed

- Repository riorganizzato in cartelle top-level `frontend/`, `backend/`, `tests/`, con `docs/` mantenuta top-level.
- Progetto backend annidato in `backend/FilmAPI/` per simmetria con `frontend/CineBase.Web/`.
- Progetto test backend spostato in `tests/backend/`.
- Configurazione porte rimossa dal codice (`Program.cs`) e gestita via environment (`ASPNETCORE_URLS`) + launch settings.
- Aggiornata configurazione CORS in backend per richieste da `http://localhost:5001`.
- Corretto `FilmAPI.csproj` per evitare inclusione dei file C# del progetto frontend annidato.
- Uniformato routing endpoint Minimal API su route di gruppci (`MapGet("")`, `MapPost("")`).
- Allineamento payload frontend ai DTO backend:
  - Film: `dataProduzione`, `copertinaPath`, `filmatoPath`, `registaId`
  - Cinema: rimosso `telefono` dal payload
  - Proiezione: formato e campi coerenti con DTO (`cinemaId`, `filmId`, `data`, `ora`)

### Fixed

- Risolti errori JavaScript bloccanti (`Invalid left-hand side in assignment`) nelle pagine CRUD.
- Ripristinato caricamento elenco registi in `registi.html`.
- Migliorata gestione errori API nel frontend con messaggi espliciti in caso di backend non raggiungibile o risposta non valida.
- Corretto stato attivo navbar nelle pagine admin con componenti caricati async.
- Uniformata UI frontend in italiano nelle pagine admin e footer.
- Rimossi dai modali frontend i campi non supportati dal backend (`telefono`, `postiTotali`, `dataDiMorte`).

### Verified

- Smoke test API CRUD backend: OK (create/delete su cinema/film/proiezione).
- Test suite backend: `71` test passati su `71` (`tests/backend/FilmAPI.Tests.csproj`).
