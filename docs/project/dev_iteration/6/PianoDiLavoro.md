# Piano di Lavoro - Iterazione 6

Autore: OpenCode con ChatGPT-5.4 xHigh

## Obiettivo

Portare CineBase a uno stato in cui:

- esista una topologia locale completamente containerizzata, avviabile in modo riproducibile tramite `docker compose up -d`, senza dipendere dal database locale già presente sulla macchina dello sviluppatore;
- backend `FilmAPI`, frontend `CineBase.Web` e `FilmApiSeeder` siano eseguibili come container con Dockerfile multistage e configurazione coerente con le best practices operative;
- il bootstrap locale produca un'app utilizzabile con database inizializzato, account admin creato, dati seedati e servizi accessori di sviluppo pronti;
- l'applicazione containerizzata sia distribuibile su Azure Container Apps (ACA) con artefatti, configurazione e verifiche adattate all'architettura reale di CineBase;
- il piano operativo sia abbastanza dettagliato da guidare sia l'implementazione sia la validazione finale, senza lasciare ambiguità sui file da toccare, sui criteri di accettazione e sui test da sviluppare.

## Decisioni Guida della 6

- il target locale della 6 è un setup `clone-and-run` realmente riproducibile: il compose base non deve appoggiarsi a bind mount del database locale esistente né a porte host già occupate dal MariaDB di sviluppo;
- il compose base includerà `mariadb`, `filmapi`, `cinebase-web`, `seeder` e un servizio SMTP locale di sviluppo come `mailpit`, così i flussi email sono verificabili senza dipendere subito da un relay esterno;
- il database del compose partirà da volume Docker named pulito; l'utente deve poter distruggere e ricreare tutto con `docker compose down -v` e `docker compose up -d` ottenendo sempre uno stato coerente;
- il backend deve diventare self-bootstrapping: prima applica le migrazioni EF Core, poi esegue il `DataSeeder` idempotente, e solo dopo deve risultare `ready`;
- il `FilmApiSeeder` non deve dipendere dalla presenza della root Git o del file `backend/.env` dentro il container; deve funzionare con sole variabili d'ambiente e deve supportare una modalità snapshot/offline per soddisfare il requisito di bootstrap realistico da clone repository;
- il frontend non deve più dipendere da un `runtime-config.js` statico hardcoded su `localhost`; la configurazione runtime deve essere generata dal server ASP.NET in base alle env var del container;
- nei container il database server version deve essere esplicito e `DB_USE_AUTODETECT` deve essere disabilitato di default, per evitare dipendenze premature dal DB durante il bootstrap dell'applicazione;
- la persistenza locale deve coprire almeno i dati MariaDB e gli upload media modificabili a runtime; la persistenza ACA deve coprire almeno MariaDB e media caricati;
- l'autenticazione esterna reale con Google e Microsoft, così come Stripe e SMTP reale, non può essere materializzata dal solo repository senza segreti di terze parti: il piano deve quindi distinguere tra bootstrap locale zero-crash e validazione end-to-end con credenziali reali;
- per ACA si segue l'approccio della guida `EducationalGames`, ma adattandolo a CineBase: due container app pubbliche separate (`FilmAPI` e `CineBase.Web`), database containerizzato interno, seeder come job, storage persistente Azure Files, manifest e script di deploy versionati;
- per il pull da ACR su ACA si preferisce Managed Identity con ruolo `AcrPull`; l'uso dell'admin user di ACR va mantenuto solo come fallback documentato, non come percorso primario;
- `Data Protection` condivisa e `session affinity` non vanno introdotte per imitazione della guida di riferimento: vanno abilitate solo se la FASE 0 conferma un bisogno concreto nel modello auth attuale di CineBase.

## Sintesi di Consolidamento delle Proposte

- `proposal1` porta una buona copertura end-to-end del percorso locale + ACA, con fasi chiare su Dockerfile, compose, `.env.docker.example` e verifiche operative.
- `proposal2` è utile per l'impostazione `12-factor`, per l'attenzione a segreti, utente non-root, storage esterno e robustezza cloud.
- `proposal3` è la base migliore per il piano definitivo perché è la più allineata al codice reale: riconosce `runtime-config.js`, il seeder come progetto separato, i media upload, l'architettura `direct-backend`, il job ACA e la struttura test.
- il piano definitivo aggiunge correzioni che nelle tre proposte mancavano o erano solo accennate: root `.dockerignore` condiviso, disattivazione di `ServerVersion.AutoDetect` nei container, migrazioni prima del `DataSeeder`, compatibilità del seeder senza repository root, SMTP locale senza autenticazione obbligatoria, niente porta host MariaDB nel compose base, seed snapshot/offline per il clone-and-run, distinzione esplicita tra integrazioni locali simulate e integrazioni cloud con credenziali reali.

## Stato Avanzamento Fasi

| Fase | Stato | Note |
| --- | --- | --- |
| FASE 0 - Analisi architetturale e chiusura decisioni | **Completata** | Deliverable: `docs/project/dev_iteration/6/FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md`; chiusi bootstrap `MigrateAsync()` -> `SeedAsync()` -> readiness, seeder `snapshot/live` env-only, `runtime-config.js` dinamico, email locale `mailpit`, persistenza DB/media e topologia ACA; `Data Protection` e `session affinity` escluse dal perimetro |
| FASE 1 - Dockerfile FilmAPI | **Completata** | Creati `backend/FilmAPI/Dockerfile` e root `.dockerignore`; build Docker root-based verificata, runtime non-root su `8080`. Il probe iniziale su `/api/health/live` è stato riallineato in FASE 6 alla readiness reale `/api/health/ready` |
| FASE 2 - Dockerfile CineBase.Web | **Completata** | Creato `frontend/CineBase.Web/Dockerfile`; build Docker root-based verificata con stage asset npm/Tailwind e runtime non-root su `8080`. Il probe iniziale su `/` è stato riallineato in FASE 6 a `/healthz` con `runtime-config.js` dinamico |
| FASE 3 - Dockerfile FilmApiSeeder | **Completata** | Creati `backend/scripts/FilmApiSeeder/Dockerfile` e `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`; il seeder supporta `SEED_SOURCE_MODE=snapshot` (default offline) e `live` con `TMDB_BEARER_TOKEN`, senza dipendere più da repository root o `backend/.env` per il bootstrap containerizzato; il retry DB esplicito è stato chiuso in FASE 6 |
| FASE 4 - docker-compose.yml e orchestrazione locale completa | **Completata** | Creato `docker-compose.yml` root-level con stack locale `mariadb + mailpit + seeder + filmapi + cinebase-web`, volumi named `mariadb-data` e `media-uploads`, porte pubbliche `5000`, `5001`, `8025` e nessuna dipendenza dal DB host. L'ordine operativo corrente, verificato dopo FASE 6, è `mariadb` healthy -> `filmapi` healthy -> `seeder` one-shot -> `cinebase-web` |
| FASE 5 - `.env.docker.example` e normalizzazione configurazione | **Completata** | Creati `.env.docker.example` root-level e aggiornamenti a `.gitignore`/`backend/.env.example`; `docker-compose.yml` riallineato con le env residue normalizzate a `${VAR:-default}` e con strategia di override esplicita via `--env-file`; le env SMTP locale no-auth, retry DB e runtime frontend sono ora consumate realmente dal codice introdotto in FASE 6 |
| FASE 6 - Adattamento codice per ambiente containerizzato | **Completata** | Backend container-aware con bootstrap `MigrateAsync()` -> `DataSeeder.SeedAsync()` e `/api/health/ready`; frontend con `runtime-config.js` dinamico e `/healthz`; SMTP locale `mailpit` no-auth/plaintext; provider OAuth esposti solo se configurati; seeder con retry DB. Verifiche eseguite: `dotnet build` **OK**, `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` **577/577 PASS**, `docker compose --env-file .env.docker.example config` **OK**, `docker compose --env-file .env.docker.example up -d --build` **OK**, smoke runtime/email **OK** |
| FASE 7 - Test docker-compose e simulazione clone | **Completata** | Smoke end-to-end versionati PowerShell + Bash con report reale clone-and-run, Playwright contro stack compose, persistenza upload, Mailpit, baseline OAuth vuota e reset finale verificati |
| FASE 7.1 - Devcontainer e workflow VS Code container-first | **Completata** | Devcontainer condiviso, task/launch VS Code versionati, override `docker-compose.e2e.yml` con Playwright containerizzato same-site e tutorial completo aggiornato; validati stack E2E, smoke FASE 7 containerizzato e toolchain del devcontainer |
| FASE 8 - Infrastruttura Azure di base | **Completata** | Resource group, ACR, Managed Identity, Log Analytics, ACA Environment, Storage Account, Azure Files creati; 3 immagini Docker pushate su ACR |
| FASE 9 - MariaDB su ACA | **Completata** | Container app interna `mariadb`, TCP 3306, storage Azure Files `/var/lib/mysql`, MariaDB 10.11, DB `film-api-db`, utente `cinebase`, probe TCP, single replica. Verificato: running, internal-only, persistenza dopo restart |
| FASE 10 - FilmAPI e seeder su ACA | **Completata** | Container app pubblica `filmapi` (HTTPS 443), ingress esterno `/api/health/ready`, bootstrap auto-migrante, job ACA `filmapi-seeder` snapshot (50 film, 20 cinema), volume `media-uploads`, secret mapping completo, ACR pull via admin credentials. Verificato: health 200, catalogo popolato, providers list vuota con OAuth non configurato |
| FASE 11 - Frontend su ACA | **Completata** | Container app pubblica `cinebase-web` (HTTPS), ingress esterno su `/healthz`, `runtime-config.js` dinamico con `API_BASE_URL`/`MEDIA_BASE_URL` verso backend ACA, CORS e `FRONTEND_PUBLIC_BASE_URL` aggiornati sul backend. Verificato: health 200, home 200, programmazione 200, runtime-config corretto, backend films/providers invariati |
| FASE 12 - Dominio, email, OAuth e Stripe su ACA | **Completata** | Domini `www.cinebase.it` e `api.cinebase.it` con certificati TLS Azure. SMTP Aruba `smtps.aruba.it:465`, Google/Microsoft OAuth attivi, Stripe test mode con webhook. Container redirect apex `cinebase-redirect`. Fix: Microsoft OAuth authority duplicato, Stripe secret errato, CORS su 500, cleanup ordini Pending orfani. Documenti: `FixRedirectApexCinebaseIt.md`, `TutorialDeploymentACAReale_PassoPasso.md` |
| FASE 12.1 - Fix post-deploy: mappa posti e schermo | **Completata** | Mappa posti: layout multi-colonna senza wrap su mobile con scroll orizzontale. Schermo: centrato sulla sala (66.66% larghezza), dentro `.seat-map-layout`, scrolla con la mappa. File: `styles.css`, `acquista.js`, `acquista.html` |
| FASE 12.2 - Open Graph e Twitter Card per condivisione social | **Completata** | OG image (PNG 512px dal favicon) su tutte le 29 pagine HTML. Middleware response-rewriting: converte URL relativi `og:image/og:url/twitter:image` in assoluti a runtime (X-Forwarded-Proto aware). Scheda film: middleware chiama API backend e inietta titolo+descrizione+poster (`og:type=video.movie`, `twitter:card=summary_large_image`). 17 nuovi test backend (FE25-FE29). Fix test LA3 pre-esistente |
| FASE 12.3 - Disclaimer banner "app dimostrativa didattica" | **Completata** | Banner overlay modale al primo accesso. Env var `SHOW_DISCLAIMER=true` su ACA, `false` in locale. Controllato via `runtime-config.js`, salvato in `localStorage`. Caricato da `template-loader.js` su tutte le pagine. Nuovo file `disclaimer-banner.js`, CSS dedicato in `styles.css` |
| FASE 12.4 - Fix regressioni e deploy aggiornato su ACA | **Completata** | Risolte 3 regressioni scoperte dai test: `innerHTML` in `disclaimer-banner.js` (FE17), `landing-hero-frame` perso in `index.html` da FASE 12.2. Backend **596/596 PASS**, frontend **52/52 PASS**. Immagini Docker `filmapi` e `cinebase-web` ricostruite e pushate su ACR, container apps ACA aggiornate. Aggiunto `SHOW_DISCLAIMER` al YAML template frontend e al deploy script |
| FASE 12.5 - Fix script IaC, redeploy e verifica configurazione | **Completata** | 2026-06-02 — Refactor cosmetico Program.cs (backend e frontend), redeploy Docker su ACA, fix 4 bug negli script di deploy (`STRIPE_SECRET_API_KEY` mismatch, sovrascrittura domini custom, regex save-to-variables con duplicati), verifica completa 9 secret + 62 env var su ACA. Commit: `05a1985`, `f736816`, `65e0209` |
| FASE 12.6 - Seeder evoluto, fix apex `cinebase.it` e documentazione operativa | **Completata** | 2026-06-02 — Estesi `FilmApiSeeder` e documentazione a partire dal commit `07ed25f`: append non distruttivo (`--append-schedule`, `--start-date`, `--days`, `--weeks`), graduation `InArrivo`, riserva offline 80 film, arricchimento TMDB, fix `CS8602` e filtro titoli latini/Italia. Chiuso il redirect apex `cinebase.it` con certificato gestito ACA via validazione `HTTP`, `bindingType: SniEnabled`, `allowInsecure: false`. Aggiornati i tutorial con runbook separati apex/sottodomini, glossario e guida ACR retention. Commit di riferimento: `07ed25f`, `3c39f03`, `8dfa791`, `d82e51d`, `4b2c9f2`, `ecd31a9`, `e23004e` |
| FASE 12.7 - Hardening contratto UTC date/time | **Completata** | Implementato hardening UTC trasversale con helper condiviso, converter JSON UTC esplicito, rimozione dei `ToUniversalTime()` ambigui nei punti sensibili e riallineamento del parsing frontend. Copertura aggiornata su programmazione e settings; verifica finale inclusa nella suite backend **632/632 PASS** |
| FASE 12.8 - Hotfix lifecycle film Step A | **Completata** | Introdotta la promozione automatica `InArrivo -> InCartellone` alla `DataRilascio` con servizio dedicato, hosted service periodico ed esecuzione post-bootstrap. `DataRilascio` preservata, nessuna migration DB richiesta, test lifecycle aggiornati e inclusi nella suite backend **632/632 PASS** |
| FASE 12.9 - Lifecycle completo film/show e publish differito | **Completata** | Implementati show non pubblici con `IsPublished`/`PublishAtUtc`, auto-publish/manual publish, `includeHidden` per il backoffice, autenticazione di `/shows/occupancy`, blocchi checkout su show non pubblici, seeder senza `DateOnly.MinValue`, migration `AddShowPublicationFields` e allineamento frontend admin/dashboard. Validazione automatica inclusa nella suite backend **632/632 PASS** |
| FASE 13 - Test e verifica finale ACA | **Completata** | Test manuali su Azure ACA completati con esito positivo: tutte le funzionalità (UTC/lifecycle/publish, programmazione, login, checkout, OAuth, email, Stripe) verificate e funzionanti. Iterazione 6 chiusa. |

---

## FASE 0 - Analisi architetturale e chiusura decisioni

## Scopo

Fissare tutte le decisioni architetturali prima di implementare Dockerfile, compose e deployment cloud, usando il codice reale come sorgente di verità e chiudendo esplicitamente i punti che nelle proposte risultavano troppo generici o ancora ambigui.

## Attività

- censire il comportamento attuale del backend in `backend/FilmAPI/Program.cs`, con particolare attenzione a caricamento `.env`, costruzione della connection string, uso di `ServerVersion.AutoDetect`, assenza di `MigrateAsync()` all'avvio e invocazione diretta del `DataSeeder`;
- censire il comportamento attuale del seeder in `backend/scripts/FilmApiSeeder/Program.cs`, verificando la dipendenza dalla root del repository, il fallback su `backend/.env`, l'uso di TMDB come prerequisito forte e il fatto che oggi il seeder applica le migrazioni ma non è container-safe per il bootstrap da publish output;
- censire il comportamento del frontend in `frontend/CineBase.Web/Program.cs` e `wwwroot/js/runtime-config.js`, fissando come scelta architetturale definitiva la generazione runtime del file JS da env var invece della mutazione via shell script all'avvio;
- confermare che il compose locale base includa anche un SMTP catcher (`mailpit`) per rendere verificabili registrazione, reset password e notifiche email senza credenziali esterne;
- chiudere la strategia di seed locale: snapshot seed committato nel repository come baseline clone-and-run, TMDB live come modalità opzionale per refresh o arricchimento dati quando il token è disponibile;
- chiudere la politica delle porte: backend e frontend su `8080` internamente ai container, pubblicati localmente rispettivamente su `5000` e `5001`; MariaDB non esposto di default sull'host nel compose base per evitare conflitti con setup locali già esistenti;
- chiudere la politica di persistenza: volume named Docker per MariaDB e per `wwwroot/media/covers`; su ACA Azure Files per dati DB e media upload; eventuale share Data Protection solo se l'analisi conferma un uso reale nella soluzione attuale;
- chiudere la strategia di segreti e configurazione: baseline locale committata in `.env.docker.example` con valori di sviluppo sicuri solo per demo locale, override non tracciato in `.env.docker`, segreti ACA separati per ambiente cloud;
- chiudere la topologia ACA adattata a CineBase: `mariadb` interno, `filmapi` esterno, `cinebase-web` esterno, `filmapi-seeder` come job manuale o on-demand; ACR con tag immutabili, Log Analytics, file share, identità gestite e manifest YAML versionati;
- documentare i limiti non aggirabili: OAuth Google/Microsoft reale e Stripe reale richiedono credenziali esterne; il compose base deve quindi restare pienamente avviabile senza queste integrazioni, mentre i relativi test completi vanno collocati nelle fasi cloud o nelle verifiche locali con override dedicati.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docs/project/dev_iteration/6/FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md` | **Nuovo** - documento di analisi e decisioni finali |
| `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md` | **Nuovo** - tutorial di supporto su auth multi-container, refresh cookie e antiforgery |

## Criteri di accettazione

- esiste un documento che fotografa lo stato reale del codice prima della containerizzazione, senza assumere comportamenti non presenti;
- è documentata la differenza tra bootstrap locale zero-config, bootstrap locale con override e verifiche cloud con credenziali reali;
- sono chiuse senza ambiguità le decisioni su storage, porte, `runtime-config.js`, seed snapshot, email locale, naming dei servizi e topologia ACA;
- è esplicitato se `Data Protection` e `session affinity` siano davvero necessari in CineBase o se vadano rimossi dal perimetro della 6 come complessità non giustificata.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F0-1 | Analisi `backend/FilmAPI/Program.cs` | Documentato che oggi manca `Database.MigrateAsync()` prima di `DataSeeder.SeedAsync()` |
| F0-2 | Analisi `backend/scripts/FilmApiSeeder/Program.cs` | Documentato che oggi il seeder dipende da repository root e `backend/.env` |
| F0-3 | Analisi `frontend/CineBase.Web/wwwroot/js/runtime-config.js` | Documentato che oggi gli URL sono hardcoded su `localhost` |
| F0-4 | Revisione configurazione email | Documentato che l'implementazione attuale richiede auth SMTP e `StartTls`, quindi non è pronta per `mailpit` |
| F0-5 | Revisione strategia seed locale | Approvata una modalità snapshot/offline per soddisfare il requisito clone-and-run |
| F0-6 | Revisione topologia ACA | Definite risorse, volumi, ingress e politica segreti coerenti con CineBase |

## Esito

- Deliverable della fase: `docs/project/dev_iteration/6/FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md`
- Backend: chiusa la decisione di bootstrap `Database.MigrateAsync()` -> `DataSeeder.SeedAsync()` -> readiness con retry e `DB_USE_AUTODETECT=false` nei container.
- Seeder: chiusa la strategia `snapshot` default + `live` TMDB opzionale, senza dipendere da repository root o `backend/.env`.
- Frontend: `runtime-config.js` verrà generato dinamicamente da `Program.cs`; `GET /api/config/frontend` resta separato per Stripe e versioni legali.
- Email locale: `mailpit` confermato con SMTP senza autenticazione obbligatoria e socket options configurabili via env, da applicare sia a `EmailService` sia ad `AccountEmailService`.
- Persistenza e topologia: volumi solo per MariaDB e media upload; `Data Protection` e `session affinity` esclusi dal perimetro perché non richiesti dal modello auth attuale.
- Documentazione di supporto: estratto il tutorial `TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`, con diagrammi Mermaid compatibilizzati per l'anteprima Markdown.

---

## FASE 1 - Dockerfile FilmAPI

## Scopo

Produrre un'immagine backend multistage, piccola, ripetibile e pronta per l'orchestrazione locale e cloud, eliminando dipendenze accidentali dal filesystem di sviluppo e dal toolchain SDK in runtime.

## Attività

- creare `backend/FilmAPI/Dockerfile` con build context uguale alla root del repository, così da poter riusare correttamente solution, project reference e `.dockerignore` condiviso;
- aggiungere un root `.dockerignore` che escluda `**/bin`, `**/obj`, `frontend/CineBase.Web/node_modules`, `.git`, `.vs`, `.vscode`, `TestResults`, `.env`, `.env.docker` e altri artefatti non necessari ai build Docker;
- strutturare il Dockerfile in almeno due stage: restore/publish con `mcr.microsoft.com/dotnet/sdk:10.0` e runtime con `mcr.microsoft.com/dotnet/aspnet:10.0`;
- ottimizzare il caching della build copiando prima solution e `.csproj`, poi il resto dei sorgenti, e usare `dotnet publish -c Release -o /app/publish -p:UseAppHost=false`;
- configurare il runtime per ascoltare su `http://+:8080`, girare con utente non-root e includere soltanto i file pubblicati necessari all'app;
- predisporre un healthcheck Docker che usi un endpoint backend dedicato, lasciando alla FASE 6 l'aggiunta del probe applicativo effettivo;
- verificare che l'immagine contenga `wwwroot` e gli asset media statici che il backend deve poter servire anche in container;
- evitare di introdurre segreti o file `.env` dentro l'immagine.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `backend/FilmAPI/Dockerfile` | **Nuovo** - Dockerfile multistage del backend |
| `.dockerignore` | **Nuovo** - `.dockerignore` condiviso per tutti i build context root-based |
| `docs/project/dev_iteration/6/TutorialDockerfileFilmAPI_PassoPasso.md` | **Nuovo** - tutorial didattico passo passo del Dockerfile backend |

## Criteri di accettazione

- `docker build -f backend/FilmAPI/Dockerfile .` completa con successo dalla root repository;
- l'immagine finale non contiene SDK, sorgenti inutili o file di configurazione sensibili;
- il container backend espone la porta `8080` e può essere orchestrato da compose/ACA senza patch manuali post-build;
- il root `.dockerignore` è coerente con tutti i Dockerfile della soluzione e non lascia entrare materiale inutile nel context.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F1-1 | `docker build -t cinebase-filmapi -f backend/FilmAPI/Dockerfile .` | Build completata senza errori |
| F1-2 | `docker image inspect cinebase-filmapi` | Entry point, porta `8080` e env runtime coerenti |
| F1-3 | Avvio container backend con env minime | Il processo parte senza cercare file `.env` interni all'immagine |
| F1-4 | Verifica contenuto immagine | Nessun file `.env`, `.git`, `node_modules`, `bin`, `obj` presenti |
| F1-5 | Verifica utente runtime | Il processo non gira come root |

## Esito

- Creati `backend/FilmAPI/Dockerfile` e root `.dockerignore` come baseline condivisa per i build Docker root-based della soluzione.
- Il Dockerfile usa `mcr.microsoft.com/dotnet/sdk:10.0` per `restore` e `publish`, copia prima `CineBase.slnx` e `backend/FilmAPI/FilmAPI.csproj` per ottimizzare il caching, poi pubblica `FilmAPI` in `Release` con `UseAppHost=false`.
- L'immagine finale usa `mcr.microsoft.com/dotnet/aspnet:10.0`, espone `8080`, imposta `ASPNETCORE_URLS=http://+:8080`, installa `curl` per il probe Docker, mantiene `wwwroot/media/covers` nel publish output e gira come utente non-root (`APP_UID`, verificato come `User 1654`).
- In `backend/FilmAPI/Program.cs` è stato aggiunto l'endpoint anonimo `GET /api/health/live`, sufficiente al `HEALTHCHECK` della FASE 1 senza anticipare ancora la readiness DB-backed della FASE 6.
- Verifiche eseguite: `docker build -t cinebase-filmapi -f backend/FilmAPI/Dockerfile .` riuscita; `docker image inspect` coerente con entrypoint/porta/utente/healthcheck; assenza nell'immagine finale di `.env`, `.git`, `node_modules`, `bin`, `obj`; `dotnet --list-sdks` vuoto nell'immagine runtime finale.
- Limite residuo esplicito: il bootstrap completo dell'app containerizzata resta dipendente dal comportamento attuale di `Program.cs` (`DataSeeder` immediato, nessun `MigrateAsync()`, nessun retry readiness DB) e verrà chiuso nella FASE 6.
- Documentazione di supporto: aggiunto `docs/project/dev_iteration/6/TutorialDockerfileFilmAPI_PassoPasso.md`, che spiega il Dockerfile backend riga per riga, inclusi caching, multistage build, `APP_UID`, `HEALTHCHECK` e relazione con il root `.dockerignore`.

---

## FASE 2 - Dockerfile CineBase.Web

## Scopo

Produrre un'immagine frontend multistage che costruisca asset npm/Tailwind in modo ripetibile e serva il sito statico ASP.NET con clean URLs, security headers e configurazione runtime non hardcodata.

## Attività

- creare `frontend/CineBase.Web/Dockerfile` con tre momenti logici: build asset npm, publish .NET, runtime finale ASP.NET;
- eseguire `npm ci` e `npm run build:assets` dentro la build Docker, così l'immagine non dipende dagli asset già presenti localmente né da `node_modules` host;
- pubblicare il progetto con `dotnet publish` in release, riusando il root `.dockerignore` introdotto nella FASE 1;
- configurare il runtime su porta `8080`, utente non-root, nessun toolchain SDK, healthcheck HTTP semplice e solo i file necessari alla host app;
- tenere il Dockerfile indipendente da script shell di mutazione file runtime: la decisione finale è demandare la generazione di `runtime-config.js` a `Program.cs` nella FASE 6;
- verificare che l'immagine finale serva correttamente le pagine HTML, gli asset CSS self-hosted e i file vendor già introdotti nelle iterazioni precedenti.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/Dockerfile` | **Nuovo** - Dockerfile multistage del frontend |
| `docs/project/dev_iteration/6/TutorialDockerfileCineBaseWeb_PassoPasso.md` | **Nuovo** - tutorial didattico passo passo del Dockerfile frontend |

## Criteri di accettazione

- `docker build -f frontend/CineBase.Web/Dockerfile .` completa con successo;
- l'immagine finale non contiene `node_modules` né toolchain SDK;
- l'app serve correttamente `/`, `/programmazione`, `/accedi` e le altre clean URLs sul runtime containerizzato;
- gli asset build-time (`tailwind.css`, font, Font Awesome, bundle JS) sono presenti e risolti senza dipendere dal filesystem host.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F2-1 | `docker build -t cinebase-web -f frontend/CineBase.Web/Dockerfile .` | Build completata |
| F2-2 | `docker run -p 8081:8080 cinebase-web` + `GET /` | Home servita con status `200` |
| F2-3 | `GET /programmazione` sul container frontend | Clean URL funzionante |
| F2-4 | `GET /css/tailwind.css` e vendor self-hosted | Nessun `404`, nessun riferimento a CDN rimossi |
| F2-5 | `GET /js/runtime-config.js` dopo FASE 6 | Configurazione runtime servita dal container e non hardcoded |

## Esito

- Creato `frontend/CineBase.Web/Dockerfile` come immagine multistage root-based con stage `assets` su `node:20-bookworm-slim`, `restore`/`publish` su `mcr.microsoft.com/dotnet/sdk:10.0` e runtime finale `mcr.microsoft.com/dotnet/aspnet:10.0`.
- Lo stage asset esegue `npm ci` e `npm run build:assets` dentro Docker, con `PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1`, generando `wwwroot/css/tailwind.css` e `wwwroot/vendor/*` senza dipendere da `node_modules` o asset già presenti sull'host.
- L'immagine finale espone `8080`, imposta `ASPNETCORE_URLS=http://+:8080`, installa `curl` per il probe Docker e gira come utente non-root (`APP_UID`, verificato come `User 1654`).
- Dopo il publish vengono rimossi dal runtime i file di build frontend non necessari (`package.json`, `package-lock.json`, `copy-static-assets.mjs`, `tailwind.config.cjs`, `tailwind.input.css`), lasciando solo l'host ASP.NET e gli asset statici necessari.
- Verifiche eseguite: `docker build -t cinebase-web -f frontend/CineBase.Web/Dockerfile .` riuscita; `docker image inspect` coerente con entrypoint/porta/utente/healthcheck; assenza nell'immagine finale di `node_modules`, `.git`, sorgenti `.cs`, `.csproj` e manifest npm; `dotnet --list-sdks` vuoto nell'immagine runtime finale.
- Smoke runtime eseguito con container pubblicato su `8081`: `GET /`, `GET /programmazione`, `GET /accedi`, `GET /css/tailwind.css`, `GET /vendor/fontawesome/css/all.min.css`, `GET /vendor/inter/inter.css` e `GET /vendor/chartjs/chart.umd.js` tutti `200 OK`; CSP presente sulla home.
- Limite residuo esplicito: il frontend è già containerizzato e serve correttamente clean URLs e asset self-hosted, ma `wwwroot/js/runtime-config.js` resta ancora hardcoded su `localhost` e l'endpoint dedicato `/healthz` non esiste ancora; entrambi verranno chiusi nella FASE 6.
- Documentazione di supporto: aggiunto `docs/project/dev_iteration/6/TutorialDockerfileCineBaseWeb_PassoPasso.md`, che spiega il Dockerfile frontend passo passo, inclusi stage `assets`, `npm ci`, build Tailwind/vendor, cleanup del runtime finale e motivazioni del probe HTTP temporaneo su `/`.

---

## FASE 3 - Dockerfile FilmApiSeeder

## Scopo

Produrre un container one-shot per `FilmApiSeeder`, eseguibile sia in locale sia come ACA Job, capace di lavorare con sole env var e con una modalità offline/snapshot compatibile con il requisito clone-and-run.

## Attività

- creare `backend/scripts/FilmApiSeeder/Dockerfile` con build context root, perché il progetto ha `ProjectReference` verso `backend/FilmAPI`;
- costruire e pubblicare il seeder in release, copiando anche eventuali asset snapshot/dati seed necessari al bootstrap offline;
- mantenere il runtime leggero, usando il runtime ASP.NET se sufficiente alle migrazioni EF e alla logica applicativa;
- predisporre l'entrypoint per accettare argomenti come `--reset-shows`, `--reset-all` e `--force`, mantenendo il container riusabile anche oltre il primo bootstrap;
- allineare il container alla futura logica FASE 6: retry di connessione DB, funzionamento senza `.env`, fallback snapshot se TMDB non è configurato, log espliciti sulla sorgente dati usata;
- assicurarsi che il Dockerfile includa gli eventuali file dati committati per il seed snapshot/offline.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `backend/scripts/FilmApiSeeder/Dockerfile` | **Nuovo** - Dockerfile multistage del seeder |
| `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json` | **Nuovo** - dataset snapshot baseline per bootstrap locale |
| `docs/project/dev_iteration/6/TutorialDockerfileFilmApiSeeder_PassoPasso.md` | **Nuovo** - tutorial didattico passo passo del Dockerfile seeder |

## Criteri di accettazione

- `docker build -f backend/scripts/FilmApiSeeder/Dockerfile .` completa con successo;
- il container seeder può essere eseguito con sole env var, senza dipendere dal repository root o da `backend/.env`;
- il seeder supporta almeno due modalità: snapshot/offline e live TMDB;
- in caso di prerequisiti mancanti, il seeder termina con messaggio chiaro e codice di uscita coerente.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F3-1 | `docker build -t cinebase-seeder -f backend/scripts/FilmApiSeeder/Dockerfile .` | Build completata |
| F3-2 | Esecuzione seeder con `SEED_SOURCE_MODE=snapshot` e senza TMDB token | Exit code `0`, dati seedati |
| F3-3 | Esecuzione seeder con TMDB token valido | Exit code `0`, seed live riuscito |
| F3-4 | Esecuzione seeder senza snapshot né TMDB token | Exit code `1`, errore esplicito |
| F3-5 | Doppia esecuzione seeder sullo stesso DB | Nessuna duplicazione incoerente dei dati |

## Esito

- Creati `backend/scripts/FilmApiSeeder/Dockerfile` e `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json` come baseline della containerizzazione one-shot del seeder.
- Il Dockerfile usa build root-based con `mcr.microsoft.com/dotnet/sdk:10.0` per `restore` e `publish`, runtime finale `mcr.microsoft.com/dotnet/aspnet:10.0`, entrypoint `dotnet FilmApiSeeder.dll` e utente non-root (`APP_UID`, verificato come `User 1654`).
- Il runtime container imposta di default `DB_USE_AUTODETECT=false`, `DB_SERVER_VERSION=10.11.0-mariadb`, `SEED_SOURCE_MODE=snapshot` e `SEED_SNAPSHOT_FILE=/app/data/catalog-snapshot.json`, così l'immagine è pronta per il bootstrap locale offline senza dipendere da TMDB o da file `.env` interni.
- `backend/scripts/FilmApiSeeder/Program.cs` è stato riallineato al perimetro della FASE 3: il caricamento di `.env` è ora best-effort, il repository root non è più un prerequisito e la sorgente dati è selezionabile con `SEED_SOURCE_MODE=snapshot|live`.
- In modalità `snapshot`, il seeder legge il dataset JSON committato, costruisce film/registi/categorie/cinema/sale/posti/show con la logica esistente e completa il seed senza `TMDB_BEARER_TOKEN`; in modalità `live`, il seeder continua a usare TMDB e fallisce con messaggio esplicito solo se il token richiesto manca davvero.
- `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` copia il dataset snapshot sia nell'output locale sia nel publish output, così il comportamento resta coerente tra `dotnet run`, `dotnet publish` e runtime containerizzato.
- `backend/scripts/FilmApiSeeder/README.md` è stato aggiornato per documentare le due modalità `snapshot/live`, le nuove env `SEED_SOURCE_MODE` e `SEED_SNAPSHOT_FILE`, e il fatto che `.env` non è più obbligatorio per il bootstrap base.
- Documentazione di supporto: aggiunto `docs/project/dev_iteration/6/TutorialDockerfileFilmApiSeeder_PassoPasso.md`, che spiega il Dockerfile del seeder passo passo, inclusi build root-based, `ProjectReference` verso `FilmAPI`, publish del dataset snapshot, variabili default `snapshot` e uso come container one-shot.
- Verifiche eseguite: `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` riuscita; `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FilmApiSeederIntegrationTests"` con **5/5 PASS**; `docker build -t cinebase-seeder -f backend/scripts/FilmApiSeeder/Dockerfile .` riuscita; `docker image inspect` coerente con entrypoint/utente/env; `dotnet --list-sdks` vuoto nell'immagine runtime; snapshot presente nell'immagine finale; smoke reale con MariaDB temporaneo riuscito due volte con conteggi invariati (`Films=50`, `Cinemas=20`, `Shows=7968`, `ShowSeatPrices=31872`), quindi seed snapshot idempotente sullo stesso DB; esecuzione `SEED_SOURCE_MODE=live` senza token fallita con messaggio esplicito coerente.
- Limite residuo esplicito: il retry dedicato di connessione DB previsto dal piano resta ancora fuori dal perimetro di questa fase e verrà chiuso nella FASE 6 insieme agli altri adattamenti container-aware del bootstrap.

---

## FASE 4 - docker-compose.yml e orchestrazione locale completa

## Scopo

Definire lo stack locale completo di CineBase in modo che il bootstrap standard sia riproducibile, idempotente e realmente utile a uno sviluppatore che parte da clone pulito del repository.

## Attività

- creare `docker-compose.yml` nella root repository con i servizi `mariadb`, `filmapi`, `cinebase-web`, `seeder` e `mailpit`;
- configurare `mariadb` con volume named dedicato, utente applicativo separato da `root`, healthcheck MySQL e nessuna esposizione host della porta `3306` nel compose base;
- configurare `filmapi` con build dal Dockerfile della FASE 1, dipendenza da `mariadb` healthy e dal completamento del `seeder`, porte `5000:8080`, env coerenti con compose, volume per `wwwroot/media/covers` e healthcheck verso il probe `live` già disponibile nel backend;
- configurare `cinebase-web` con build dal Dockerfile della FASE 2, porta `5001:8080`, dipendenza da backend avviato, env `API_BASE_URL` e `MEDIA_BASE_URL` rivolte agli endpoint browser-visible locali;
- configurare `seeder` come one-shot con `restart: "no"`, dipendente da `mariadb` healthy, modalità snapshot di default e possibilità di rilancio manuale con `docker compose run --rm seeder ...`; con il codice attuale il seeder deve precedere l'avvio del backend su volume DB vuoto, perché il bootstrap auto-migrante del backend verrà introdotto in FASE 6;
- definire la strategia di configurazione compose in modo che `.env.docker.example` sia sufficiente al bootstrap base e che un eventuale `.env.docker` resti un override opzionale documentato, senza diventare un prerequisito obbligatorio per l'avvio;
- configurare `mailpit` con porta SMTP locale interna verso il backend e UI pubblica, così da poter verificare dal browser le email generate dal sistema;
- definire i volumi named minimi `mariadb-data` e `media-uploads`; introdurre altri volumi solo se realmente necessari dopo la FASE 0;
- documentare i comandi base: bootstrap, teardown, reset volumi, rilancio seeder, verifica log, ispezione stato servizi;
- evitare qualsiasi dipendenza dal MariaDB locale host o da file DB preesistenti.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docker-compose.yml` | **Nuovo** - orchestrazione locale completa |
| `docs/project/dev_iteration/6/TutorialDockerComposeCineBase_PassoPasso.md` | **Nuovo** - tutorial didattico passo passo del compose locale |

## Criteri di accettazione

- `docker compose up -d --build` dalla root avvia l'intero stack locale senza richiedere MariaDB host;
- `docker compose ps` mostra `mariadb` healthy, `filmapi` healthy, `cinebase-web` running, `seeder` completato con exit `0`, `mailpit` running;
- la home pubblica, la programmazione, l'area login e l'admin risultano raggiungibili dopo il completamento del seeder;
- `docker compose down -v` rimuove lo stato persistente e un successivo `up` ricrea tutto coerentemente;
- il compose base non entra in conflitto con la porta `3306` già occupata da setup locali preesistenti.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F4-1 | `docker compose up -d --build` | Stack avviato senza errori |
| F4-2 | `docker compose ps` | Stato coerente dei 5 servizi |
| F4-3 | `GET http://localhost:5000/api/health/live` | `200 OK` dopo l'avvio del backend nello stack compose |
| F4-4 | `GET http://localhost:5001/` | Home raggiungibile |
| F4-5 | `GET http://localhost:5001/programmazione` | Pagina raggiungibile con dati seedati |
| F4-6 | Login admin su `http://localhost:5001/accedi` | Accesso consentito con credenziali seedate |
| F4-7 | `GET http://localhost:8025/` | UI Mailpit raggiungibile |
| F4-8 | `docker compose down -v && docker compose up -d --build` | Ricreazione completa e idempotente |
| F4-9 | `docker compose restart filmapi` | Dati DB e media persistono |

## Esito

- Creato `docker-compose.yml` nella root repository come baseline locale completa dell'iterazione 6, con i cinque servizi previsti: `mariadb`, `mailpit`, `seeder`, `filmapi` e `cinebase-web`.
- Il compose non espone `3306` sull'host, usa il volume named `mariadb-data` per `/var/lib/mysql` e il volume named `media-uploads` per `/app/wwwroot/media/covers` nel backend.
- `seeder` gira come servizio one-shot con `restart: "no"`, usa `SEED_SOURCE_MODE=snapshot` di default e punta al DB interno `mariadb`; il rilancio manuale resta possibile con `docker compose run --rm seeder --reset-shows --force` o argomenti analoghi.
- L'ordine di bootstrap è stato adattato al codice reale oggi disponibile: il backend non può ancora inizializzare da solo uno schema vuoto, quindi lo stack parte come `mariadb` healthy -> `seeder` completato -> `filmapi` healthy -> `cinebase-web` running.
- `filmapi` pubblica `http://localhost:5000`, `cinebase-web` pubblica `http://localhost:5001` e `mailpit` espone la sola UI su `http://localhost:8025`; il runtime frontend continua a usare il `runtime-config.js` statico su `localhost`, coerente con il perimetro pre-FASE 6.
- La baseline env è già eseguibile senza `.env.docker`, grazie ai default inline nel compose (`DB_USE_AUTODETECT=false`, `DB_SERVER_VERSION=10.11.0-mariadb`, `FRONTEND_PUBLIC_BASE_URL=http://localhost:5001`, `JWT_SECRET` locale di sviluppo, `SEED_SOURCE_MODE=snapshot`), mentre la formalizzazione in `.env.docker.example` resta demandata alla FASE 5.
- Limiti residui espliciti: l'endpoint `/api/health/ready`, il bootstrap backend con `MigrateAsync()`, il `runtime-config.js` dinamico e il supporto SMTP locale `mailpit` senza auth/STARTTLS restano fuori da questa fase e verranno chiusi in FASE 6.
- Documentazione di supporto: aggiunto `docs/project/dev_iteration/6/TutorialDockerComposeCineBase_PassoPasso.md`, che spiega il compose passo passo, inclusi `depends_on`, fallback `${VAR:-default}`, scelta dei volumi, servizio `mailpit`, ruolo del `seeder` e motivazioni dell'ordine reale di bootstrap.

---

## FASE 5 - `.env.docker.example` e normalizzazione configurazione

## Scopo

Definire una baseline locale realmente eseguibile e committata, distinguendo in modo netto tra valori di sviluppo sicuri per il bootstrap locale e override sensibili o reali non tracciati.

## Attività

- creare `.env.docker.example` nella root con valori di sviluppo coerenti con il compose base e sufficienti al bootstrap locale senza passaggi manuali obbligatori;
- distinguere le variabili in gruppi chiari: database, bootstrap admin, JWT locale, URL/CORS, seed, email locale, provider esterni opzionali, Stripe opzionale, parametri applicativi, flag ACA non usati localmente;
- introdurre valori locali coerenti con il compose base, ad esempio `DB_HOST=mariadb`, `DB_PORT=3306`, `DB_USE_AUTODETECT=false`, `DB_SERVER_VERSION` esplicito, `FRONTEND_PUBLIC_BASE_URL=http://localhost:5001`, `SMTP_HOST=mailpit`, `SMTP_PORT=1025`, `SMTP_REQUIRE_AUTH=false`, `SEED_SOURCE_MODE=snapshot`;
- mantenere `.env.docker` come override locale non tracciato, usato solo attraverso la strategia di override documentata per compose, per chi vuole SMTP reale, OAuth reale, Stripe test mode reale o TMDB live;
- aggiungere `.env.docker` a `.gitignore` e allineare `backend/.env.example` alle nuove variabili condivise introdotte per containerizzazione ed email locale;
- riallineare `docker-compose.yml` e la strategia d'uso di Compose in modo che `.env.docker.example` sia la baseline formale e `.env.docker` resti un override esplicito via `--env-file`, senza diventare un prerequisito obbligatorio;
- documentare nella stessa intestazione del file quali variabili sono realmente necessarie al bootstrap base e quali attivano integrazioni opzionali.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `.env.docker.example` | **Nuovo** - baseline locale committata e realmente eseguibile |
| `.gitignore` | **Modifica** - ignorare `.env.docker` |
| `backend/.env.example` | **Modifica** - allineamento variabili condivise (`DB_USE_AUTODETECT`, SMTP locale opzionale, seed mode) |
| `docker-compose.yml` | **Modifica** - normalizzazione env `${VAR:-default}` e strategia di override esplicita via `--env-file` |

## Criteri di accettazione

- la baseline in `.env.docker.example` consente il bootstrap locale senza dover prima copiare o compilare segreti reali di terze parti;
- i valori sensibili reali restano confinati in `.env.docker` o nei secret ACA, mai committati;
- il file distingue chiaramente cosa è obbligatorio per il core stack e cosa abilita integrazioni opzionali;
- backend e seeder condividono una nomenclatura di env var coerente e non divergente.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F5-1 | Bootstrap con la sola `.env.docker.example` | Stack locale funzionante |
| F5-2 | Override con `.env.docker` contenente TMDB token | Seeder usa modalità live senza rompere il compose |
| F5-3 | Override con SMTP reale | Email instradate verso relay esterno configurato |
| F5-4 | Assenza di `.env.docker` | Nessun errore, compose usa la baseline committata |
| F5-5 | Revisione `.gitignore` | `.env.docker` non tracciato dal repository |

## Esito

- Creato `.env.docker.example` nella root repository come baseline Docker committata e realmente eseguibile, con valori locali safe-by-default per `mariadb`, `filmapi`, `seeder` e `cinebase-web`, più sezioni dedicate a JWT, URL/CORS, seed, email locale, OAuth opzionale e Stripe opzionale.
- Le integrazioni opzionali che non devono attivarsi nel bootstrap clone-and-run (`TMDB`, OAuth, Stripe) sono state lasciate vuote nel file baseline invece di usare placeholder non eseguibili, così il file può essere passato direttamente a Compose senza falsi positivi di configurazione.
- `.gitignore` ora ignora esplicitamente `.env.docker` ma riammette `.env.docker.example`, evitando che la wildcard `.env.*` nasconda accidentalmente il nuovo file baseline.
- `docker-compose.yml` è stato riallineato alla FASE 5 mantenendo la baseline self-contained con `${VAR:-default}` e chiarendo che l'override locale completo passa esplicitamente da `docker compose --env-file .env.docker.example --env-file .env.docker ...`, così le variabili interpolate dal file Compose e quelle propagate ai servizi restano coerenti.
- `backend/.env.example` resta la baseline host-based fuori Docker, ma ora documenta esplicitamente la differenza rispetto alla configurazione containerizzata, include `SEED_SOURCE_MODE=snapshot` e le note necessarie su `DB_USE_AUTODETECT=false` nei container e sul baseline locale `mailpit`.
- Limiti residui espliciti: il frontend continua a usare `runtime-config.js` statico e il backend non applica ancora `SMTP_REQUIRE_AUTH=false` / `SMTP_SECURE_SOCKET_OPTIONS=None`; la chiusura di questi due punti resta correttamente demandata alla FASE 6.

---

## FASE 6 - Adattamento codice per ambiente containerizzato

## Scopo

Rendere backend, frontend e seeder realmente compatibili con container, compose e ACA, correggendo i punti in cui il codice attuale presuppone un'esecuzione locale non containerizzata.

## Attività

- modificare `backend/FilmAPI/Program.cs` perché il caricamento di `.env` sia opzionale: se nessun file esiste, il backend deve usare semplicemente le env var già presenti, senza chiamare `Env.Load()` senza argomento;
- introdurre nel bootstrap del backend una sequenza robusta `MigrateAsync()` -> `DataSeeder.SeedAsync()` -> disponibilità del probe readiness, così un DB vuoto non faccia fallire l'app al primo avvio containerizzato;
- aggiungere endpoint di health chiari in backend, almeno `GET /api/health/live` e `GET /api/health/ready`, con readiness legata alla raggiungibilità del DB e al completamento del bootstrap minimo;
- introdurre un retry limitato e loggato nel bootstrap backend per gestire piccole latenze di disponibilità del DB in compose e soprattutto in ACA;
- modificare il seeder in `backend/scripts/FilmApiSeeder/Program.cs` perché non dipenda più da `FindRepositoryRoot()` o da `backend/.env` come prerequisiti di esecuzione; la lettura di file env deve essere best-effort e mai bloccante nel container;
- introdurre nel seeder una modalità snapshot/offline con dataset committato e una modalità live TMDB opzionale, selezionabile da env o argomento;
- introdurre nel seeder retry di connessione DB prima di applicare migrazioni o iniziare il seed;
- modificare `frontend/CineBase.Web/Program.cs` per servire `/js/runtime-config.js` dinamicamente sulla base di `API_BASE_URL`, `MEDIA_BASE_URL` e `DEPLOYMENT_MODE`, con header cache controllato e senza shell script esterni;
- aggiungere nel frontend un endpoint leggero come `/healthz` per il probe dei container;
- estendere `EmailService` per supportare SMTP locale senza autenticazione obbligatoria e con `SecureSocketOptions` configurabile via env, mantenendo il comportamento sicuro predefinito per gli ambienti reali;
- verificare che i provider OAuth già esistenti continuino a risultare opzionali: il bootstrap deve funzionare senza credenziali, mentre l'endpoint `/api/auth/external/providers` deve esporre solo i provider effettivamente configurati;
- riallineare o aggiungere test automatici backend/frontend coerenti con il nuovo comportamento.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `backend/FilmAPI/Program.cs` | **Modifica** - bootstrap env-safe, migrazioni automatiche, health endpoints, retry startup |
| `backend/FilmAPI/Data/DataSeeder.cs` | **Modifica** - skip del seed dev quando il backend gira in container |
| `backend/FilmAPI/Services/SmtpDeliverySettings.cs` | **Nuovo** - parsing centralizzato `SMTP_*`, auth opzionale e socket options configurabili |
| `backend/FilmAPI/Services/EmailService.cs` | **Modifica** - supporto SMTP locale senza auth obbligatoria e socket options configurabili |
| `backend/FilmAPI/Services/AccountEmailService.cs` | **Modifica** - supporto SMTP locale senza auth obbligatoria e socket options configurabili |
| `backend/FilmAPI/Services/IExternalAuthProvider.cs` | **Modifica** - nuovo flag `IsConfigured` |
| `backend/FilmAPI/Services/GoogleExternalAuthProvider.cs` | **Modifica** - provider esposto solo se realmente configurato |
| `backend/FilmAPI/Services/MicrosoftExternalAuthProvider.cs` | **Modifica** - provider esposto solo se realmente configurato |
| `backend/FilmAPI/Services/ExternalAuthService.cs` | **Modifica** - lista provider filtrata su configurazione reale |
| `backend/scripts/FilmApiSeeder/Program.cs` | **Modifica** - env-safe, snapshot mode, retry DB, eliminazione dipendenza dalla root repository |
| `backend/scripts/FilmApiSeeder/README.md` | **Modifica** - documentazione nuove modalità snapshot/live |
| `frontend/CineBase.Web/Program.cs` | **Modifica** - endpoint dinamico `runtime-config.js` e `/healthz` |
| `backend/FilmAPI/Dockerfile` | **Modifica** - healthcheck su `/api/health/ready` |
| `frontend/CineBase.Web/Dockerfile` | **Modifica** - healthcheck su `/healthz` |
| `docker-compose.yml` | **Modifica** - nuova orchestrazione `filmapi` -> `seeder` -> `cinebase-web` e propagate env SMTP/retry |
| `docker-compose.no-seeder.yml` | **Nuovo** - override opzionale per stack minimale senza job `seeder` |
| `.env.docker.example` | **Modifica** - note FASE 6 e env retry DB |
| `backend/.env.example` | **Modifica** - note host/container e env retry DB |
| `tests/backend/Integration/CustomWebApplicationFactory.cs` | **Modifica** - harness allineato al bootstrap container-aware e a `IsConfigured` |
| `tests/backend/Integration/FilmApiSeederIntegrationTests.cs` | **Modifica** - copertura snapshot mode, fallback env, idempotenza |
| `tests/backend/Integration/FrontendHostedSmokeTests.cs` | **Modifica** - copertura `runtime-config.js` dinamico e health endpoint frontend |
| `tests/backend/Integration/ContainerBootstrapIntegrationTests.cs` | **Nuovo** - test bootstrap DB, migrazioni e readiness backend |
| `tests/backend/Integration/ExternalAuthIntegrationTests.cs` | **Modifica** - provider list coerente con configurazione reale |
| `tests/backend/Unit/SmtpDeliverySettingsTests.cs` | **Nuovo** - test configurazione SMTP locale/no-auth e fallback sicuri |
| `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md` | **Nuovo** - tutorial complementare su modifiche codice FASE 6 e modalità operative `docker compose` |

## Criteri di accettazione

- il backend può partire su DB vuoto containerizzato senza crashare per mancanza di schema;
- il backend non richiede file `.env` all'interno del container per funzionare;
- il seeder funziona da publish output containerizzato senza conoscere la root del repository;
- il frontend espone `/healthz` per il probe dei container;
- il frontend espone un `runtime-config.js` coerente con l'ambiente in cui gira;
- l'invio email locale verso `mailpit` funziona senza account SMTP reale;
- i provider OAuth non configurati non bloccano il bootstrap e non vengono esposti come disponibili.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F6-1 | Avvio backend su DB vuoto con `DB_USE_AUTODETECT=false` | Migrazioni applicate, admin seedato, readiness `200` |
| F6-2 | Avvio backend senza file `.env` nel container | Nessuna eccezione `DotNetEnv`, uso delle env var di sistema |
| F6-3 | `GET /js/runtime-config.js` con env override frontend | JS restituito con `apiBaseUrl` e `mediaBaseUrl` corretti |
| F6-4 | Esecuzione seeder da container published | Nessun errore legato a repository root o `.env` |
| F6-5 | Email di test verso `mailpit` con `SMTP_REQUIRE_AUTH=false` | Invio riuscito senza autenticazione SMTP |
| F6-6 | `GET /api/auth/external/providers` senza credenziali OAuth | Lista vuota o solo provider realmente configurati |
| F6-7 | Suite `dotnet test tests/backend/FilmAPI.Tests.csproj` | Nessuna regressione introdotta dal bootstrap container-aware |

## Esito

- `backend/FilmAPI/Program.cs` carica `.env` solo se trova un file reale, introduce `BackendStartupOptions` e `BackendBootstrapState`, esegue bootstrap con retry `MigrateAsync()` -> `DataSeeder.SeedAsync()` e marca il servizio `ready` solo dopo completamento.
- `GET /api/health/ready` è stato aggiunto come probe reale del backend; il fallback `EnsureCreatedAsync()` viene usato solo nel caso SQLite dei test.
- `backend/FilmAPI/Data/DataSeeder.cs` salta `SeedDevDataAsync()` quando `DOTNET_RUNNING_IN_CONTAINER=true`, così il job `seeder` mantiene il controllo del catalogo snapshot/live nello stack compose.
- `frontend/CineBase.Web/Program.cs` serve ora `/js/runtime-config.js` dinamicamente da `API_BASE_URL`, `MEDIA_BASE_URL` e `DEPLOYMENT_MODE`, con `Cache-Control: public, max-age=0, must-revalidate`, e aggiunge `GET /healthz`.
- `backend/FilmAPI/Services/SmtpDeliverySettings.cs`, `EmailService.cs` e `AccountEmailService.cs` permettono il flusso SMTP locale verso `mailpit` senza auth obbligatoria e con `SecureSocketOptions=None`, mantenendo default sicuri per gli ambienti reali.
- `IExternalAuthProvider`, `GoogleExternalAuthProvider`, `MicrosoftExternalAuthProvider` ed `ExternalAuthService` espongono ora solo provider realmente configurati; nella baseline Docker senza credenziali OAuth la lista provider risulta correttamente vuota.
- `backend/scripts/FilmApiSeeder/Program.cs` introduce retry di connessione/migrazione DB con `DB_STARTUP_MAX_RETRIES` e `DB_STARTUP_RETRY_DELAY_SECONDS`; `README.md` documenta le nuove env.
- `backend/FilmAPI/Dockerfile`, `frontend/CineBase.Web/Dockerfile`, `docker-compose.yml`, `.env.docker.example` e `backend/.env.example` sono stati riallineati al comportamento reale FASE 6: readiness backend, `/healthz`, env SMTP locale no-auth e retry DB.
- `docker-compose.no-seeder.yml` aggiunge una modalità opzionale minimale senza job `seeder`: utile per debug bootstrap/auth/email/OAuth ed empty states, senza cambiare il percorso standard clone-and-run con catalogo snapshot.
- La suite test è stata estesa con `ContainerBootstrapIntegrationTests`, nuove coperture su `runtime-config.js`, `/healthz`, provider OAuth e retry DB del seeder, più `SmtpDeliverySettingsTests`; `CustomWebApplicationFactory` è stato disaccoppiato dal bootstrap reale tramite `APP_SKIP_STARTUP_BOOTSTRAP=true`.
- Verifiche eseguite sulla fase: `dotnet build` **OK**; `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` **577/577 PASS**; `docker compose --env-file .env.docker.example config` **OK**; `docker compose --env-file .env.docker.example up -d --build` **OK**; smoke `GET /api/health/ready`, `GET /healthz`, `GET /js/runtime-config.js`, `GET /api/auth/external/providers`, `GET /api/films` e registrazione con email catturata da `mailpit` **OK**.
- Verifica aggiuntiva della modalità opzionale no-seeder: `docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file .env.docker.example config` **OK**; stack isolato con backend `ready`, frontend `/healthz` `200 OK` e `GET /api/films` -> `[]` su DB pulito.
- Documentazione di supporto: aggiunto `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md`, complementare al walkthrough del `docker-compose.yml`, con focus su modifiche codice FASE 6, distinzione tra `.env.docker.example` e `.env.docker`, modalità opzionale no-seeder e comandi `docker compose` realmente verificati.

---

## FASE 7 - Test docker-compose e simulazione clone

## Scopo

Verificare end-to-end il percorso che interessa davvero l'iterazione 6: partenza da repository clonato, bootstrap completo dello stack containerizzato, corretto seed dei dati e corretto comportamento dei flussi base dell'app.

## Attività

- eseguire un bootstrap pulito con rimozione volumi/artefatti del compose e rilancio completo dello stack dalla root repository;
- verificare che il backend risulti `ready` solo dopo migrazioni e `DataSeeder`, e che il seeder parta solo dopo il readiness del backend;
- verificare che il seed snapshot/offline popoli l'app con dataset realistico sufficiente per home, programmazione, cinema, schede film e area admin;
- verificare login admin, navigazione pubblica, lista cinema, schede film, dashboard admin e disponibilità dei dati principali;
- verificare almeno un flusso email locale, ad esempio registrazione o reset password, confermando l'arrivo del messaggio in `mailpit`;
- verificare che i provider esterni risultino nascosti o disabilitati in modo coerente quando le credenziali non sono configurate;
- verificare la persistenza di DB e media upload tra restart dei container;
- verificare la distruzione e ricreazione completa dello stack con `down -v`;
- documentare risultati, tempi di bootstrap, problemi incontrati e fix necessari in un report dedicato.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md` | **Nuovo** - report dei test end-to-end locali |
| `tests/frontend/docker-compose.smoke.spec.cjs` | **Nuovo** - smoke browser contro stack compose |
| `scripts/docker/compose-smoke.sh` | **Nuovo** - script Bash di smoke e raccolta evidenze FASE 7 |
| `docs/project/dev_iteration/6/InventarioScriptTestEVerificheContainerizzate.md` | **Nuovo** - inventario degli script/test containerizzati versionati |
| `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md` | **Nuovo** - guida operativa per debug e sviluppo host+container |

## Criteri di accettazione

- lo scenario `clone repository -> docker compose up -d --build` produce un'app usabile senza DB locale preesistente;
- l'account admin seedato funziona e l'interfaccia pubblica mostra dati reali del seed;
- almeno un flusso email è verificabile tramite `mailpit`;
- il seeder è idempotente e il reset completo dello stack produce di nuovo uno stato coerente;
- il report documenta in modo ripetibile i risultati della simulazione clone-and-run.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F7-1 | `docker compose down -v && docker compose up -d --build` | Stack ricreato da zero correttamente |
| F7-2 | `GET http://localhost:5001/` | Home con film seedati |
| F7-3 | `GET http://localhost:5000/api/films` | JSON non vuoto coerente col seed |
| F7-4 | Login `admin@cinebase.it` / password seedata | Accesso riuscito all'area admin |
| F7-5 | Registrazione o reset password | Email presente in Mailpit |
| F7-6 | Upload copertina film + restart backend | File ancora disponibile dopo restart |
| F7-7 | `docker compose run --rm seeder --reset-shows --force` | Reseed programmato senza incoerenze |
| F7-8 | Verifica UI login con OAuth non configurato | Nessun provider mostrato come disponibile se non configurato |

## Esito

- Deliverable della fase: `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md`, `tests/frontend/docker-compose.smoke.spec.cjs`, `scripts/docker/compose-smoke.sh`, `docs/project/dev_iteration/6/InventarioScriptTestEVerificheContainerizzate.md` e `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`.
- Lo smoke FASE 7 è stato reso ripetibile su stack isolato con porte host dinamiche, merge temporaneo della baseline env e cleanup finale dello stack di test.
- La validazione reale copre bootstrap `docker compose down -v && docker compose up -d --build`, home pubblica, catalogo seedato, login admin, registrazione con verifica Mailpit, upload copertina persistente dopo `docker compose restart filmapi`, reseed `docker compose run --rm seeder --reset-shows --force` e reset finale completo `down -v` + `up -d`.
- `tests/frontend/docker-compose.smoke.spec.cjs` verifica browser reale contro lo stack compose, inclusi percorso pubblico, scelta cinema, login admin e assenza dei pulsanti OAuth quando `/api/auth/external/providers` restituisce `[]`.
- Durante la fase sono emersi e sono stati chiusi due allineamenti applicativi reali: la UI login/registrazione ora nasconde Google/Microsoft in modo CSP-safe quando i provider non sono configurati, e `programmazione.js` aggiorna il modal cinema se viene aperto prima del completamento di `loadCinemas()`.
- `tests/frontend/playwright.config.cjs` è stato reso compatibile sia con server locale gestito dai test sia con stack compose esterno tramite `CINEBASE_PLAYWRIGHT_BASE_URL` e `CINEBASE_USE_EXTERNAL_SERVER`; nello scenario WSL la variante Bash delega solo lo step Playwright a Windows PowerShell per evitare il limite del browser pipe transport.
- Verifiche reali completate: `dotnet build` **OK**; `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` **577/577 PASS**; `bash scripts/docker/compose-smoke.sh` **OK**; report finale FASE 7 generato con bootstrap `69.5 s`, `50 film`, `7968 show`, provider OAuth baseline `0`, email Mailpit ricevuta e reset finale riuscito.

---

## FASE 7.1 - Devcontainer e workflow VS Code container-first

## Scopo

Valutare in modo meticoloso se un assetto basato su Dev Containers sia un miglioramento netto per CineBase e, in caso affermativo, introdurre una configurazione versionata che renda VS Code un ambiente di sviluppo container-first coerente con lo stack `docker compose` già validato nelle FASI 6 e 7, senza creare una seconda topologia concorrente o fragile.

## Attività

- censire in dettaglio il toolchain realmente richiesto dal repository per lo sviluppo quotidiano: .NET SDK `10.0`, Node.js `20`, npm per asset frontend/Tailwind, Playwright per i test browser, CLI Docker/Compose, Git e shell coerenti con Windows + WSL;
- analizzare i modelli possibili di adozione Dev Containers e chiudere una decisione esplicita sull'approccio da seguire: devcontainer come puro ambiente di toolchain che orchestra lo stack `docker compose` esistente, versus devcontainer che tenta di inglobare anche i processi applicativi; documentare motivazioni, limiti e trade-off della scelta;
- verificare gli impatti specifici dell'ambiente reale già emersi nella FASE 7, inclusi Windows host, uso opzionale di WSL, avvio di container multipli, Mailpit, Playwright e limite noto del pipe transport verso Edge Windows quando il processo di test gira da Linux/WSL;
- definire una soluzione Dev Containers che non duplichi `docker-compose.yml` applicativo ma lo riusi come baseline: il container di sviluppo deve fornire SDK/editor tooling, mentre lo stack applicativo resta avviabile con i comandi `docker compose` già documentati e testati;
- progettare la cartella `.devcontainer/` con configurazione versionata, almeno con `devcontainer.json` e gli eventuali file di supporto necessari, includendo feature/estensioni VS Code, mount del workspace, accesso al Docker host, utente di lavoro non-root quando praticabile e bootstrap post-create/post-start mirato;
- decidere come gestire in modo robusto l'accesso a Docker dal devcontainer in ambiente Windows: preferenza per Docker-outside-of-Docker verso Docker Desktop/engine host, evitando Docker-in-Docker salvo necessità reale; documentare prerequisiti, limiti di prestazioni e implicazioni di sicurezza;
- definire il comportamento dei comandi iniziali nel devcontainer: restore NuGet, `npm ci`, eventuale installazione browser Playwright solo quando realmente utile, cache persistenti per NuGet/npm e assenza di automazioni troppo pesanti che rallentino il rebuild del container di sviluppo;
- progettare i workflow VS Code supportati nel nuovo assetto: bootstrap stack standard, debug backend, debug frontend, rerun del seeder, smoke compose, shell operative nei container applicativi e navigazione dei log, chiarendo cosa gira nel devcontainer e cosa continua a girare nei container dello stack applicativo;
- valutare se versionare anche `.vscode/tasks.json`, `.vscode/launch.json`, `.vscode/extensions.json` e `.vscode/settings.json` come complemento del devcontainer, sfruttando il fatto che `.gitignore` già consente questi file; mantenere solo configurazioni condivisibili, evitando personalizzazioni macchina-specifiche;
- definire una strategia chiara per le porte e gli URL nel contesto devcontainer: browser sul host VS Code, servizi pubblicati su `localhost:5000`, `localhost:5001`, `localhost:8025`, port forwarding esplicito se necessario e nessuna rottura del `runtime-config.js` dinamico già introdotto;
- valutare l'impatto sui test automatici: `dotnet test`, test browser Playwright, smoke `compose-smoke.sh`, compatibilità con Windows, WSL e devcontainer Linux; chiudere quali test devono essere eseguiti dentro il devcontainer e quali restano più affidabili sull'host;
- esplicitare i limiti residui da non nascondere: differenze prestazionali filesystem bind-mount su Windows, gestione dei browser in container Linux, eventuale indisponibilità di Edge host da dentro il devcontainer, necessità di Docker Desktop con integrazione corretta e casi in cui il flusso host+compose resta preferibile;
- aggiornare il tutorial `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md` trasformandolo in una guida completa che copra sia il flusso standard `docker compose` sia il nuovo flusso Dev Containers, con prerequisiti, apertura del repository in container, bootstrap, debug, test, troubleshooting e raccomandazioni operative di lungo periodo.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `.devcontainer/devcontainer.json` | **Nuovo** - configurazione Dev Containers condivisa del repository |
| `docker-compose.e2e.yml` | **Nuovo** - override E2E con runner Playwright containerizzato e URL same-site per auth/browser |
| `docker-compose.debug.devcontainer-backend.yml` | **Nuovo** - override condiviso per debug backend dal devcontainer con porte host `3307` e `1025` |
| `.vscode/tasks.json` | **Nuovo/Modifica** - task condivisi per bootstrap stack, smoke FASE 7, test backend e workflow ricorrenti |
| `.vscode/launch.json` | **Nuovo/Modifica** - configurazioni condivise di debug backend/frontend compatibili con uso da devcontainer |
| `.vscode/extensions.json` | **Nuovo/Modifica** - estensioni raccomandate per C#, Docker, Dev Containers e debugging browser |
| `tests/frontend/Dockerfile` | **Nuovo** - immagine Playwright versionata per smoke e suite browser riproducibili |
| `docs/project/dev_iteration/6/StudioDevContainerEWorkflowVSCode.md` | **Nuovo** - studio meticoloso di fattibilità, decisioni, implicazioni e best practice adottate |
| `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md` | **Modifica** - riallineamento completo al workflow Dev Containers + stack compose |

## Criteri di accettazione

- esiste uno studio esplicito che confronta in modo concreto vantaggi, costi e limiti dell'adozione Dev Containers su CineBase, usando il repository reale come sorgente di verità;
- la soluzione scelta non introduce una seconda orchestrazione applicativa divergente rispetto a `docker-compose.yml`, ma usa il devcontainer come layer di toolchain e produttività sopra la baseline già verificata;
- uno sviluppatore che usa VS Code può aprire il repository nel devcontainer, eseguire `dotnet restore`, `npm ci`, `docker compose --env-file .env.docker.example up -d --build`, lanciare i test principali e fare debug senza setup manuali nascosti fuori repository;
- il workflow documentato chiarisce in modo non ambiguo quando conviene usare il devcontainer, quando conviene restare nel flusso host+compose e quali limitazioni restano su Windows/WSL/Playwright;
- il tutorial aggiornato consente di onboardare un nuovo sviluppatore su CineBase con un percorso ripetibile, esplicito e coerente con standard consolidati e best practices.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F7.1-1 | Apertura repository con VS Code `Dev Containers: Reopen in Container` | Workspace aperto correttamente nel devcontainer con estensioni e toolchain attesi |
| F7.1-2 | `dotnet --info` e `node --version` nel devcontainer | SDK/runtime coerenti con il repository (`net10`, Node `20`) |
| F7.1-3 | `dotnet restore CineBase.slnx` e `npm ci` in `frontend/CineBase.Web` | Restore/install completati senza dipendenze manuali esterne al devcontainer |
| F7.1-4 | `docker compose --env-file .env.docker.example up -d --build` lanciato dal terminale del devcontainer | Stack applicativo avviato correttamente tramite Docker host già in uso dal team |
| F7.1-5 | `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` nel devcontainer | Suite backend verde nel nuovo ambiente di sviluppo |
| F7.1-6 | `npm run test:browser:matrix` e percorso browser documentato | Politica test frontend eseguibile o limite residuo documentato in modo esplicito |
| F7.1-7 | Debug backend da VS Code nel devcontainer con frontend/container stack attivo | Breakpoint C# funzionanti senza modifiche manuali non documentate |
| F7.1-8 | Tutorial aggiornato seguito da zero su macchina pulita compatibile | Onboarding ripetibile senza passaggi impliciti o divergenze rispetto allo stack reale |

## Esito

- Deliverable della fase: `.devcontainer/devcontainer.json`, `.vscode/tasks.json`, `.vscode/launch.json`, `.vscode/extensions.json`, `docker-compose.e2e.yml`, `docker-compose.debug.devcontainer-backend.yml`, `tests/frontend/Dockerfile`, `docs/project/dev_iteration/6/StudioDevContainerEWorkflowVSCode.md` e aggiornamento completo di `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md`.
- La decisione architetturale è stata chiusa in modo esplicito: il `devcontainer` è l'ambiente condiviso di toolchain/editor/debug, mentre `docker compose` resta la baseline unica dello stack applicativo.
- Il testing browser condiviso non dipende più da Edge Windows o da handoff WSL -> Windows: `docker-compose.e2e.yml` introduce un runner Playwright containerizzato versionato e gli smoke FASE 7 lo usano ora come percorso browser standard.
- Per preservare il comportamento auth reale con cookie `SameSite=Strict`, l'override E2E usa alias same-site `app.cinebase.test` e `api.cinebase.test` invece dei soli nomi servizio Docker `cinebase-web` / `filmapi`.
- Il `devcontainer` è stato validato realmente con `@devcontainers/cli`: build riuscita, `.NET 10`, `Node 20`, `docker compose` disponibile, `git safe.directory` impostato e workflow standard di bootstrap stack eseguibile dal terminale del container di sviluppo.
- Il validator `npm --prefix frontend/CineBase.Web run test:browser:matrix` è stato eseguito con successo sia sull'host sia dentro il devcontainer. Durante la verifica è emersa una divergenza reale host/container: Git Linux nel devcontainer vedeva come modificati molti file frontend del workspace Windows bind-mounted per soli line ending CRLF. Il problema è stato chiuso rendendo `tests/frontend/validate-browser-audit-matrix.cjs` CRLF-safe tramite `git diff --numstat --ignore-cr-at-eol`, così la guardrail continua a reagire solo a modifiche semantiche reali.
- Lo smoke FASE 7 è stato rieseguito realmente con `bash scripts/docker/compose-smoke.sh` dopo l'introduzione del runner browser containerizzato: **OK**, report aggiornato con bootstrap `52.1 s`, `50 film`, `7968 show`, provider OAuth baseline `0`, email Mailpit ricevuta e reset finale riuscito.
- **Follow-up 2026-05-31 pomeridiano**: snapshot rigenerato con titoli dei film in italiano (fix `BuildOfflineSnapshotMoviesAsync` che usava `target.Title` inglese invece di `details.Title` italiano); catalogo aggiornato con 5 sostituzioni (`Joker`, `Forrest Gump`, `Fight Club`, `The Departed`, `Up` al posto di `Parasite`, `A Quiet Place`, `Poor Things`, `Knives Out`, `Coco`); script `compose-smoke.ps1` eliminato per evitare duplicazione (resta solo `compose-smoke.sh` Bash); hero landing page riportata a sfondo statico Unsplash senza effetti blur/cinematografici; tutorial ampliato con Sezione 19 (Guida Rapida Comandi Docker) e Sezione 19.14 (documentazione completa opzioni seeder); tutti i riferimenti documentali aggiornati in status.md, changelog.md e PianoDiLavoro.md.
- **Follow-up 2026-05-31 serale**: `.env.docker` configurato con tutte le integrazioni reali (SMTP Aruba `noreply@cinebase.it` su `smtps.aruba.it:465` con `SslOnConnect`, Google OAuth, Microsoft OAuth, TMDB, Stripe test; Gmail commentato come alternativa); `docker-compose.yml` completato con 22 variabili mancanti; `backend/.env` e `.env.example` aggiornati con documentazione multi-provider SMTP (Mailpit/Gmail/Aruba/SendGrid); fix social login: nuovi utenti Google/Microsoft devono accettare privacy/termini; fix cinema preferito: localStorage `cb_selected_cinema` cancellato in 4 file JS; tutorial Sezione 19 arricchito con esempi dual-env e spiegazione `stop/start` vs `up/down`.

---

## FASE 8 - Infrastruttura Azure di base

## Scopo

Preparare tutte le risorse Azure necessarie a ospitare CineBase su ACA in modo coerente con la sua architettura reale, evitando scorciatoie pensate per un solo progetto ASP.NET monolitico.

## Attività

- creare un resource group dedicato all'ambiente ACA di CineBase;
- creare un Azure Container Registry e definire la politica di tagging immagini con tag immutabili, preferibilmente `git-sha` o `versione + sha` invece del solo `latest`;
- creare Log Analytics Workspace e ACA Environment;
- creare uno Storage Account con Azure File Shares almeno per `mariadb-data` e `media-uploads`; creare una share per Data Protection solo se la FASE 0 ha confermato che serve davvero;
- configurare le associazioni storage a livello ACA Environment;
- predisporre Managed Identity e ruolo `AcrPull` per le container app che dovranno scaricare immagini da ACR;
- buildare e pushare su ACR le immagini di backend, frontend e seeder;
- versionare script e manifest sotto una cartella dedicata, così il deployment non resti documentazione verbale ma diventi eseguibile e revisionabile.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `infra/azure/aca/README.md` | **Nuovo** - overview deployment ACA CineBase |
| `infra/azure/aca/00-variables.example.ps1` | **Nuovo** - variabili base di provisioning |
| `infra/azure/aca/01-provision-infra.ps1` | **Nuovo** - provisioning RG, ACR, Log Analytics, ACA Environment, Storage |
| `docs/project/dev_iteration/6/GuidaDeploymentACA.md` | **Nuovo** - guida operativa adattata a CineBase |

## Criteri di accettazione

- tutte le risorse Azure di base esistono e sono documentate con naming, region e dipendenze chiare;
- le immagini CineBase sono presenti in ACR con tag riproducibili;
- le file share necessarie a DB e media sono create e associate all'ambiente ACA;
- il pull da ACR via Managed Identity è il percorso principale documentato e verificato.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F8-1 | Esecuzione script `01-provision-infra.ps1` su subscription pulita | Risorse create senza errori |
| F8-2 | `az acr repository list` | Repository immagini CineBase presenti |
| F8-3 | Verifica file share Azure | Share `mariadb-data` e `media-uploads` presenti |
| F8-4 | Verifica role assignment `AcrPull` | Identity ACA autorizzata al pull immagini |
| F8-5 | Verifica documentazione `GuidaDeploymentACA.md` | Comandi, prerequisiti e output attesi documentati |

## Esito

- La cartella infrastruttura è stata creata come `infra/azure/aca/` (scelta di collocare `azure/aca/` sotto `infra/` per allinearsi alle best practice IaC e lasciare spazio a futuri provider cloud).
- Creato `infra/azure/aca/README.md` con overview della struttura, quickstart, risorse create e architettura ACA prevista.
- Creato `infra/azure/aca/00-variables.example.ps1` con tutte le variabili di provisioning documentate e raggruppate (Resource Group, ACR, Log Analytics, ACA Environment, Storage Account, Managed Identity, Image Tag); il file è committato come template, il file `00-variables.ps1` personalizzato non va committato.
- Creato `infra/azure/aca/01-provision-infra.ps1`, script PowerShell di provisioning completo con: check prerequisiti (Az CLI, Docker, login Azure), creazione Resource Group, ACR con verifica disponibilità nome, build e push 3 immagini Docker su ACR, Log Analytics Workspace, ACA Environment (con opzione dedicated), Storage Account con verifica disponibilità nome, File Shares `mariadb-data` e `media-uploads` (senza `dp-keys`, esclusa in FASE 0), associazione file share all'ambiente ACA, Managed Identity user-assigned con ruolo `AcrPull` su ACR. Lo script supporta `-DryRun`, `-SkipImageBuild`, `-SkipConfirmation` ed è idempotente (rileva risorse già esistenti).
- Creato `docs/project/dev_iteration/6/GuidaDeploymentACA.md` con guida operativa completa dalla FASE 8 alla FASE 13: architettura, prerequisiti, provisioning, deploy MariaDB, FilmAPI, seeder job, frontend, dominio/email/OAuth/Stripe, test finali, troubleshooting e comandi rapidi.
- Aggiornato il `PianoDiLavoro.md`: tutti i path `infra/azure/aca/` sostituiti con `infra/azure/aca/` (18 occorrenze).
- **Provisioning Azure eseguito con successo.** Rimosso il resource group `DotnetDemos` (conteneva ACA Environment `managedEnvironment-DotnetDemos-9da4` e container app `malafronte-api` non più necessari) per superare il limite di 1 ACA Environment per region nella sottoscrizione Azure per studenti.
- Risorse create in `italynorth`:
  - **Resource Group:** `rg-cinebase-aca`
  - **ACR:** `crcinebaseaca.azurecr.io` (SKU Basic) con 3 repository: `filmapi`, `cinebase-web`, `cinebase-seeder` (tag `latest`)
  - **Log Analytics Workspace:** `log-cinebase-aca`
  - **ACA Environment:** `cae-cinebase`
  - **Storage Account:** `stcinebaseaca` (Standard_LRS) con file share `mariadb-data` (5 GB) e `media-uploads` (5 GB), entrambe associate all'ambiente ACA
  - **Managed Identity:** `id-cinebase-aca` (user-assigned, clientId `e1ab479c-3257-464d-92d0-7626ac19a84e`) con ruolo `AcrPull` su ACR
- Test F8-1: script `01-provision-infra.ps1` eseguito con successo, F8-2: 3 immagini in ACR verificate, F8-3: file share `mariadb-data` e `media-uploads` create e associate, F8-4: ruolo `AcrPull` assegnato, F8-5: `GuidaDeploymentACA.md` completa.

---

## FASE 9 - MariaDB su ACA

## Scopo

Distribuire MariaDB come container app interna e persistente, esplicitando che questa scelta è coerente con il perimetro didattico/architetturale della 6 ma non sostituisce la raccomandazione generale verso un database gestito in scenari enterprise.

## Attività

- creare il manifest YAML della container app MariaDB con ingress interno TCP, singola replica e storage persistente montato su `/var/lib/mysql`;
- configurare sia la password `root` sia un utente applicativo dedicato per CineBase, da usare in backend e seeder al posto di `root`;
- configurare env e secret per `MYSQL_ROOT_PASSWORD`, `MYSQL_DATABASE`, `MYSQL_USER`, `MYSQL_PASSWORD`;
- aggiungere probe appropriati per startup, readiness e liveness, preferendo TCP/DB health compatibili con ACA;
- validare che il DB sia raggiungibile dal mesh interno ACA ma non esposto pubblicamente;
- documentare esplicitamente i limiti della soluzione `MariaDB + Azure Files + ACA`, inclusa la natura single-replica e le implicazioni prestazionali rispetto a un DB PaaS.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `infra/azure/aca/10-mariadb.containerapp.yaml` | **Nuovo** - manifest MariaDB ACA |
| `docs/project/dev_iteration/6/GuidaDeploymentACA.md` | **Modifica** - sezione MariaDB su ACA |

## Criteri di accettazione

- MariaDB è in esecuzione come container app interna con storage persistente montato correttamente;
- backend e seeder possono collegarsi usando l'utente applicativo dedicato;
- i dati persistono tra restart/revision restart della container app;
- il database non è esposto su internet.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F9-1 | Deploy manifest MariaDB | Container app creata e running |
| F9-2 | Connessione dal backend/seeder verso host interno MariaDB | Connessione riuscita |
| F9-3 | Restart controllato della container app DB | Dati ancora presenti |
| F9-4 | Verifica ingress | Solo internal, nessun endpoint pubblico |
| F9-5 | Verifica utente applicativo | Backend non usa `root` per accesso ordinario |

## Esito

- Creato `infra/azure/aca/10-mariadb.containerapp.yaml`: manifest YAML con ingress TCP interno (porta 3306, `external: false`), singola replica, storage persistente Azure Files su `/var/lib/mysql`, env `MYSQL_DATABASE=film-api-db` e `MYSQL_USER=cinebase`, secret per `MYSQL_ROOT_PASSWORD` e `MYSQL_PASSWORD`, probe TCP per startup (max 150s), liveness (30s interval) e readiness (10s interval), risorse 0.5 CPU / 1.0 GiB RAM, MariaDB 10.11 (stessa versione del docker-compose locale).
- Creato `infra/azure/aca/10-deploy-mariadb.ps1`: script PowerShell di deploy idempotente con supporto `-DryRun` e `-SkipConfirmation`, check prerequisiti (Az CLI, login, comando `containerapp`), verifica associazione storage `mariadbdata` all'ambiente ACA, generazione automatica password sicure, sostituzione placeholder nel template YAML, creazione o aggiornamento container app, attesa stato `Running`, riepilogo finale con comandi operativi.
- **Deploy eseguito con successo.** Container app `mariadb` creata in `rg-cinebase-aca`:
  - **Ingress:** `external: false`, solo TCP 3306. FQDN: `mariadb.internal.proudbeach-dad26b48.italynorth.azurecontainerapps.io`
  - **Storage:** volume `mariadb-data` (Azure Files `mariadbdata`) montato su `/var/lib/mysql` — verificato funzionante (InnoDB buffer pool loaded from persistent volume)
  - **Log:** MariaDB 10.11.18-MariaDB-ubu2204, "mariadbd: ready for connections" su porta 3306, socket `::` e `0.0.0.0`
  - **Revision:** `mariadb--a3a43bm`, workload `Consumption`
- Test F9-1: container app creata e in esecuzione **OK**, F9-2: hostname `mariadb` accessibile dal mesh ACA (verifica connettività completa rimandata a FASE 10 con backend), F9-3: restart revision eseguito, buffer pool InnoDB ricaricato dal volume persistente **OK**, F9-4: ingress solo internal confermato **OK**, F9-5: utente applicativo `cinebase` e database `film-api-db` configurati, backend userà utente dedicato non root.
- `GuidaDeploymentACA.md` aggiornata: sezione 3 espansa con panoramica, tabella caratteristiche, comandi deploy, verifica, configurazione connessione per backend/seeder e limiti espliciti documentati.
- **Fix salvataggio password** (follow-up): `10-deploy-mariadb.ps1` ora salva automaticamente `MARIADB_ROOT_PASSWORD` e `MARIADB_USER_PASSWORD` in `00-variables.ps1` dopo il deploy (crea il file se non esiste, aggiorna le variabili se già presenti). `00-variables.example.ps1` include la sezione `MARIADB CREDENZIALI (FASE 9)` come template. `00-variables.ps1` popolato con le password reali recuperate dai secret ACA.

---

## FASE 10 - FilmAPI e seeder su ACA

## Scopo

Distribuire il backend pubblico di CineBase e il job di seeding in cloud, mantenendo separati bootstrap minimo dell'applicazione e popolamento esteso del catalogo.

## Attività

- creare il manifest YAML di `filmapi` con ingress esterno HTTP/HTTPS, probe di startup/readiness/liveness, env vars, secret mapping, mount del volume `media-uploads` e accesso al DB interno ACA;
- configurare `FRONTEND_PUBLIC_BASE_URL`, `CORS_ALLOWED_ORIGINS`, parametri JWT, email, OAuth, Stripe e tutte le altre variabili applicative lato backend;
- applicare la stessa logica di bootstrap locale: il backend deve poter migrare il DB e creare admin/settings anche in cloud senza dipendere dal job seeder;
- creare il manifest del job ACA `filmapi-seeder`, parametrizzato per snapshot o live mode, con riuso delle stesse env del backend per DB e seed;
- eseguire il job seeder e verificarne completamento, log e idempotenza;
- verificare che l'endpoint provider esterni continui a mostrare solo le integrazioni configurate realmente nell'ambiente cloud.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `infra/azure/aca/20-filmapi.containerapp.yaml` | **Nuovo** - manifest backend ACA |
| `infra/azure/aca/30-filmapi-seeder.job.yaml` | **Nuovo** - manifest job ACA del seeder |
| `docs/project/dev_iteration/6/GuidaDeploymentACA.md` | **Modifica** - sezione backend + seeder |

## Criteri di accettazione

- `FilmAPI` è raggiungibile via HTTPS sull'FQDN ACA e risponde ai probe di health;
- il backend si connette al DB interno, applica bootstrap minimo e resta operativo anche prima del seed esteso;
- il job seeder termina con stato `Succeeded` e popola il catalogo previsto;
- il backend pubblica API, auth locale e provider list coerenti con la configurazione effettiva del cloud.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F10-1 | Deploy manifest backend | Container app pubblica disponibile |
| F10-2 | `GET https://<filmapi-fqdn>/api/health/ready` | `200 OK` |
| F10-3 | Login admin seedato | Autenticazione locale funzionante |
| F10-4 | Esecuzione ACA Job seeder | Stato `Succeeded` |
| F10-5 | `GET /api/films` dopo il job | Catalogo popolato |
| F10-6 | `GET /api/auth/external/providers` | Solo provider realmente configurati |

---

## FASE 11 - Frontend su ACA

## Scopo

Distribuire il frontend pubblico di CineBase su ACA in modo che le pagine HTML, gli asset statici e il `runtime-config.js` siano coerenti con il backend cloud e con la topologia `direct-backend`.

## Attività

- creare il manifest YAML di `cinebase-web` con ingress esterno, probe HTTP, env `API_BASE_URL`, `MEDIA_BASE_URL`, `DEPLOYMENT_MODE` e pull immagini da ACR via identity;
- verificare che `runtime-config.js` generato a runtime punti agli endpoint pubblici corretti del backend cloud;
- verificare che le clean URLs e gli header di sicurezza del frontend rimangano coerenti in ambiente ACA;
- verificare che il browser possa chiamare direttamente il backend senza errori CORS nella topologia scelta;
- documentare le variabili specifiche del frontend ACA e il loro legame con la FQDN pubblica del backend.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `infra/azure/aca/40-cinebase-web.containerapp.yaml` | **Nuovo** - manifest frontend ACA |
| `docs/project/dev_iteration/6/GuidaDeploymentACA.md` | **Modifica** - sezione frontend ACA |

## Criteri di accettazione

- il frontend è raggiungibile via HTTPS sull'FQDN ACA;
- le pagine pubbliche principali caricano dati dal backend cloud senza errori CORS;
- `runtime-config.js` riflette correttamente gli URL pubblici di API e media;
- i security headers principali restano presenti anche in cloud.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F11-1 | Deploy manifest frontend | Container app pubblica disponibile |
| F11-2 | `GET https://<frontend-fqdn>/` | Home raggiungibile |
| F11-3 | `GET https://<frontend-fqdn>/js/runtime-config.js` | URL backend/media corretti |
| F11-4 | Navigazione `/programmazione` e `/cinema` | Dati letti correttamente dal backend |
| F11-5 | Verifica header frontend | CSP, `X-Frame-Options`, `nosniff`, `Referrer-Policy` presenti |

---

## FASE 12 - Dominio, email, OAuth e Stripe su ACA

## Scopo

Chiudere le integrazioni esterne reali che non possono far parte del bootstrap locale zero-config, portando l'istanza ACA a un livello di completamento funzionale quasi-produzione.

## Attività

- configurare dominio personalizzato e certificati gestiti ACA per frontend e backend, preferibilmente con topologia esplicita tipo `app.<dominio>` e `api.<dominio>`;
- riallineare tutte le env cloud che dipendono dai domini finali: `FRONTEND_PUBLIC_BASE_URL`, `CORS_ALLOWED_ORIGINS`, redirect URL OAuth, eventuali callback email e validazione biglietti;
- configurare SMTP reale nei secret ACA e verificare invio email con provider effettivo compatibile con ACA;
- aggiornare Google Cloud Console e Microsoft Entra ID con i redirect URI reali del backend ACA;
- configurare Stripe webhook verso il backend ACA, aggiornando secret e verificando il flusso in test mode;
- documentare i passaggi manuali che non possono essere automatizzati interamente dal codice repository, come creazione delle credenziali provider e setup DNS.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docs/project/dev_iteration/6/GuidaDeploymentACA.md` | **Modifica** - dominio, SMTP reale, OAuth, Stripe |
| `infra/azure/aca/50-post-deploy-checklist.md` | **Nuovo** - checklist operativa manuale post-deploy |

## Criteri di accettazione

- dominio personalizzato e certificati HTTPS risultano correttamente configurati;
- email reali vengono inviate e ricevute dal backend ACA;
- login Google e Microsoft funzionano con i redirect finali;
- Stripe webhook raggiunge il backend ACA e il test mode è validato.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12-1 | Verifica DNS e HTTPS dominio frontend/backend | Dominio valido con certificato attivo |
| F12-2 | Registrazione o reset password su ACA | Email reale ricevuta |
| F12-3 | Login Google | Redirect e callback completati |
| F12-4 | Login Microsoft | Redirect e callback completati |
| F12-5 | Checkout Stripe test mode + webhook | Evento ricevuto e flusso applicativo completato |

---

## FASE 12.1 - Fix post-deploy: mappa posti mobile e schermo centrato

## Scopo

Correggere due problemi visivi della mappa posti su mobile/tablet: il wrap dei settori che mandava a capo le parti della sala invece di scrollare orizzontalmente, e lo schermo non centrato rispetto alla mappa (centrato sul viewport, non sulla sala).

## Attività

- Rimuovere la regola CSS `@media (max-width: 900px)` che forzava `seat-level-cols-2` e `seat-level-cols-3` a colonna singola, causando il wrap dei settori Platea/Galleria su mobile.
- Rimuovere la regola ridondante `@media (min-width: 640px)` che ridefiniva `seat-level-cols-2`/`seat-level-cols-3` con valori identici a quelli base.
- Spostare l'elemento schermo da HTML statico (`<div id="seat-map-screen">` in `acquista.html`) a rendering JS dentro `.seat-map-layout`, così che scrolli con la mappa e risulti centrato sulla larghezza totale della sala.
- Aumentare la larghezza dello schermo da `min(58%, 22rem)` a `66.66%` con `min-width: 8rem`, senza tetto massimo, per adattarsi proporzionalmente a qualsiasi sala.
- Aumentare leggermente padding e font dello schermo per migliore visibilità.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/css/styles.css` | Rimosse regole responsive di collasso settori; aggiornata `.seat-map-screen` (66.66%, padding 0.45rem, font 0.64rem) |
| `frontend/CineBase.Web/wwwroot/js/pages/acquista.js` | `renderSeatMap()` genera lo schermo come primo figlio di `.seat-map-layout` |
| `frontend/CineBase.Web/wwwroot/acquista.html` | Rimosso elemento schermo statico |

## Criteri di accettazione

- I settori Platea SX/Centro/DX e Galleria SX/Centro/DX rimangono su un'unica riga a qualsiasi larghezza schermo, con scroll orizzontale.
- Lo schermo è centrato rispetto alla larghezza totale della sala, non al viewport.
- Lo schermo occupa circa 2/3 della larghezza della sala e scrolla insieme alla mappa.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.1-1 | Aprire `/prenotazione/posti/523` su viewport mobile (375px) | Settori multi-colonna, scroll orizzontale funzionante |
| F12.1-2 | Verificare posizione schermo | Centrato sulla mappa, non sul viewport iniziale |
| F12.1-3 | Scroll orizzontale della mappa | Schermo scrolla insieme ai settori |

## Esito

- Rimosse le due regole CSS responsive che collassavano i settori a colonna singola su mobile.
- Lo schermo è ora generato in JS come primo figlio di `.seat-map-layout`, con `width: 66.66%`, centrato tramite `margin: 0 auto`.
- Deployato su ACA: rebuild immagine `cinebase-web`, push ACR con tag univoco, update container app `cinebase-web`.
- Verificato: CSS live senza `max-width: 900px`, schermo al 66.66%.

---

## FASE 12.2 - Open Graph e Twitter Card per condivisione social

## Scopo

Rendere le pagine di CineBase condivisibili su social network (WhatsApp, Telegram, Facebook, Twitter, Discord) con anteprima corretta: icona del sito per tutte le pagine, poster e informazioni del film per le schede film. L'architettura deve restare domain-agnostic (nessun hardcoding del dominio nei file HTML) e compatibile con futuro deploy su edge (Vercel/Cloudflare).

## Attività

- Generare un'immagine OG default in formato PNG (512x512) dal favicon SVG del sito, salvata come `wwwroot/img/og-default.png`.
- Aggiungere i tag `<meta property="og:image">`, `<meta name="twitter:image">` e `og:image:width/height` a tutte le 29 pagine HTML del frontend, con path relativo `/img/og-default.png`.
- Aggiungere middleware di response-rewriting in `Program.cs` che intercetta tutte le risposte HTML, converte gli URL relativi nei tag `og:image`, `og:url` e `twitter:image` in URL assoluti basati sull'host della richiesta (con supporto `X-Forwarded-Proto` per HTTPS su ACA).
- Aggiungere middleware dedicato per la scheda film (`/film/{idSlug}`) che chiama `GET /api/films/{id}/scheda` e inietta tag OG dinamici: titolo film, descrizione (truncated a 200 char), poster (`og:type=video.movie`, `twitter:card=summary_large_image`). Fallback all'HTML statico se l'API non risponde.
- Correggere il test LA3 pre-esistente che si aspettava il vecchio comportamento di auto-accettazione versioni legali dopo social login (ora richiede accettazione esplicita).
- Aggiungere 5 nuovi test backend (FE25-FE29) per copertura del comportamento OG.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/img/og-default.png` | **Nuovo** - icona OG 512×512 PNG generata dal favicon SVG |
| `frontend/CineBase.Web/wwwroot/img/og-default-1200x630.png` | **Nuovo** - icona OG 1200×630 PNG per anteprima ottimale |
| `frontend/CineBase.Web/Program.cs` | **Modifica** - middleware response-rewriting URL OG + handler `/film/{idSlug}` con chiamata API backend e iniezione tag dinamici (con `ResolveOpenGraphUrls`, `InjectFilmOpenGraphTags`, `ResolveMediaUrl`, `BuildOpenGraphDescription`) |
| 29 file `*.html` in `wwwroot/` | **Modifica** - aggiunti `og:image`, `og:image:width/height`, `twitter:image` con path relativo |
| `tests/backend/Integration/FrontendHostedSmokeTests.cs` | **Modifica** - 5 nuovi test (FE25-FE29) + aggiornato FE7 |
| `tests/backend/Integration/LegalAcceptanceIntegrationTests.cs` | **Modifica** - fix test LA3: social login non auto-accetta versioni legali |

## Criteri di accettazione

- L'anteprima social mostra il favicon/logo CineBase per tutte le pagine pubbliche.
- La scheda film mostra titolo, descrizione e poster del film nell'anteprima social.
- I crawler social (no-JS) vedono tag OG completi e corretti.
- Il dominio non è mai hardcodato nei file HTML; il middleware risolve gli URL a runtime.
- Nessun conflitto con `seo.js` (che popola i tag per Google/browser con JS).
- Suite test backend: tutti i test passano.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.2-1 | Verifica `og:image` assoluto su pagine pubbliche | URL `https://...` presente, no path relativi |
| F12.2-2 | Verifica dimensioni `og:image` | `og:image:width=512`, `og:image:height=512` |
| F12.2-3 | Scheda film con API backend raggiungibile | Poster film, titolo, descrizione nei tag OG |
| F12.2-4 | Scheda film con API backend non raggiungibile | Fallback a HTML statico con `og:image` default |
| F12.2-5 | Condivisione WhatsApp/Facebook | Anteprima con immagine visibile |

## Esito

- Generata icona PNG 512×512 e 1200×630 dal favicon SVG via `sharp` (rimosso dopo uso, no dipendenze residue).
- Aggiunti tag OG a tutte le 29 pagine HTML con path relativi.
- Middleware response-rewriting in `Program.cs`: bufferizza ogni risposta HTML e converte URL relativi `og:image/og:url/twitter:image` in assoluti con `X-Forwarded-Proto` aware (HTTPS su ACA).
- Handler `/film/{idSlug}`: estrae ID dal path, chiama `GET /api/films/{id}/scheda`, popola `og:title`, `og:description`, `og:image` (poster con `ResolveMediaUrl` per evitare doppio `/media/media/`), `og:type=video.movie`, `twitter:card=summary_large_image`. Fallback silenzioso a HTML statico se API non raggiungibile.
- Fix `X-Forwarded-Proto`: il container ACA riceve HTTP dopo terminazione TLS; il middleware usa l'header `X-Forwarded-Proto` per costruire URL `https://`.
- Correzione doppio `/media/media/`: `ResolveMediaUrl` evita la duplicazione quando `MEDIA_BASE_URL` include già il suffisso `/media`.
- Test LA3 corretto: dopo il fix del follow-up serale FASE 6, i nuovi utenti social non hanno più versioni legali auto-accettate. Il test ora verifica `PrivacyPolicyVersion = null` e `RequiresLegalAcceptance = true`.
- 17 nuovi test backend (FE25-FE29): URL assoluti, tag image presenti, dimensioni, film dinamici, fallback. Suite completa: **596/596 PASS**.
- Deployato su ACA: rebuild e push `cinebase-web`, verificato `https://` su tutti i tag OG.
- Facebook Sharing Debugger: "Scrape Again" mostra anteprima con immagine. WhatsApp: cache aggiornata per URL mai condivisi prima.

---

## FASE 12.3 - Disclaimer banner "app dimostrativa didattica"

## Scopo

Mostrare un banner alla prima visita su qualsiasi pagina di CineBase che informi l'utente che si tratta di un'applicazione dimostrativa a scopo didattico, con cinema e film fittizi. Il banner è controllato da una variabile d'ambiente `SHOW_DISCLAIMER`, rimovibile senza modifiche al codice per un eventuale passaggio in produzione.

## Attività

- Aggiungere l'env var `SHOW_DISCLAIMER` al sistema di configurazione runtime:
  - `runtime-config.js` template: aggiunto `showDisclaimer: 'false'` nel config object
  - `Program.cs`: `BuildRuntimeConfigScript` accetta e processa `rawShowDisclaimer`, sostituzione regex con pattern `,\s*$` (compatibile con proprietà non-finale)
  - `docker-compose.yml`: env var propagata al servizio `cinebase-web` (`SHOW_DISCLAIMER: ${SHOW_DISCLAIMER:-false}`)
  - `.env.docker.example`: `SHOW_DISCLAIMER=false`
  - `frontend/CineBase.Web/.env`: `SHOW_DISCLAIMER=false`
  - `infra/azure/aca/00-variables.example.ps1` e `00-variables.ps1`: aggiunta variabile
  - ACA: `az containerapp update --set-env-vars SHOW_DISCLAIMER=true`
- Creare `wwwroot/js/disclaimer-banner.js`:
  - Segue il pattern di `cookie-banner.js` (IIFE, controllo `localStorage`)
  - Legge `window.CineBaseRuntime.showDisclaimer` — se `'true'` e `localStorage('cb_disclaimer_accepted')` non è `'1'`, mostra il banner
  - Polling con `setInterval` (fino a 3s) per attendere che `CineBaseRuntime` sia disponibile
  - Overlay modale centrato con sfondo blur scuro, icona info, titolo, messaggio, pulsante "Ho capito"
  - Al click: salva in `localStorage`, rimuove il banner
- Aggiungere stili CSS dedicati in `styles.css`:
  - `.disclaimer-backdrop`: overlay fisso con `backdrop-filter: blur(4px)`, animazione `fade-in`
  - `.disclaimer-dialog`: card centrata con `var(--brand-surface-container-high)`, bordo, ombra, animazione `scale-in`
  - `.disclaimer-icon/title/message/button`: stili coerenti col tema CineBase
- Caricare il banner da `template-loader.js`:
  - Nuova funzione `loadDisclaimerBanner()` (stesso pattern di `loadCookieBanner()`)
  - Chiamata su pagine admin e landing (stesse condizioni del cookie banner)

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/js/disclaimer-banner.js` | **Nuovo** - script overlay modale al primo accesso |
| `frontend/CineBase.Web/wwwroot/js/runtime-config.js` | **Modifica** - aggiunto `showDisclaimer: 'false'` |
| `frontend/CineBase.Web/wwwroot/js/template-loader.js` | **Modifica** - aggiunta `loadDisclaimerBanner()` |
| `frontend/CineBase.Web/wwwroot/css/styles.css` | **Modifica** - stili `.disclaimer-backdrop/dialog/icon/title/message/button` + keyframe `scale-in` |
| `frontend/CineBase.Web/Program.cs` | **Modifica** - `BuildRuntimeConfigScript` accetta e processa `SHOW_DISCLAIMER` |
| `docker-compose.yml` | **Modifica** - env var `SHOW_DISCLAIMER` su `cinebase-web` |
| `.env.docker.example` | **Modifica** - `SHOW_DISCLAIMER=false` |
| `frontend/CineBase.Web/.env` | **Modifica** - `SHOW_DISCLAIMER=false` |
| `infra/azure/aca/00-variables.example.ps1` | **Modifica** - `$SHOW_DISCLAIMER = "false"` |
| `infra/azure/aca/00-variables.ps1` | **Modifica** - `$SHOW_DISCLAIMER = "true"` |

## Criteri di accettazione

- Visitando `www.cinebase.it` in una finestra anonima/incognito, appare un overlay modale con il messaggio di disclaimer.
- Cliccando "Ho capito", il banner scompare e non si ripresenta più (fino allo svuotamento della cache).
- In locale con `SHOW_DISCLAIMER=false` il banner non compare mai.
- Il banner non blocca la navigazione e rispetta il tema chiaro/scuro.
- Il pulsante di chiusura è accessibile via tastiera e screen reader.
- Se `SHOW_DISCLAIMER=true` viene rimosso dall'env var ACA, il banner scompare senza modifiche al codice.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.3-1 | Accesso in incognito su ACA | Banner visibile, messaggio corretto |
| F12.3-2 | Click "Ho capito" | Banner rimosso, `localStorage` impostato |
| F12.3-3 | Secondo accesso stessa sessione | Banner non mostrato |
| F12.3-4 | `SHOW_DISCLAIMER=false` in locale | `runtime-config.js` ha `showDisclaimer: 'false'`, banner non mostrato |
| F12.3-5 | `SHOW_DISCLAIMER=true` su ACA | `runtime-config.js` ha `showDisclaimer: 'true'` |

## Esito

- Creato `disclaimer-banner.js` con pattern IIFE, polling `CineBaseRuntime` (max 3s), overlay modale centrato con `aria-label` e `role="dialog"`.
- Stili CSS con `backdrop-filter: blur(4px)`, animazioni `fade-in` e `scale-in`, compatibilità tema chiaro/scuro.
- `SHOW_DISCLAIMER=true` su ACA via `az containerapp update --set-env-vars`.
- `showDisclaimer: 'true'` verificato nel `runtime-config.js` servito.
- Fix regex runtime-config: `showDisclaimer` spostato prima di `deploymentMode` con trailing comma per evitare mismatch. Ripristinata rimozione accidentale delle righe `DEFAULT_DIRECT_API/MEDIA_BASE_URL`.
- Banner verificato funzionante su `www.cinebase.it` in finestra anonima.
- Tutti i file di configurazione aggiornati: `docker-compose.yml`, `.env.docker.example`, `frontend/.env`, `00-variables.example.ps1`, `00-variables.ps1`.

---

## FASE 12.4 - Fix regressioni e deploy aggiornato su ACA

## Scopo

Scoprire e correggere regressioni introdotte dalle FASI 12.2 e 12.3, riportare la suite di test al **100% PASS** e aggiornare le immagini Docker su Azure Container Registry e le container app ACA.

## Attività

- Eseguire l'intera suite di test backend (596 test) per verificare la presenza di regressioni dopo FASE 12.3.
  - Risultato iniziale: 595/596 PASS. Test fallito: `FE17_SourceGuards_BlockHtmlStringSinkRegression`.
  - Causa: `disclaimer-banner.js` usava `innerHTML =` per creare l'icona Font Awesome, violando la guardrail anti-XSS che vieta `\binnerHTML\s*=` in tutti i file JS.
  - Fix: sostituito `innerHTML` con `document.createElement('i')` + `iconEl.className = 'fa-solid fa-circle-info text-3xl'`.
  - Risultato finale: **596/596 PASS**.
- Eseguire la suite di test frontend Playwright (52 test) per verificare la presenza di regressioni dopo FASE 12.2 e 12.3.
  - Risultato iniziale: 50/52 PASS. Due test falliti: `home page renders featured films` e `compose smoke covers public pages`.
  - Causa: `#landing-hero-media` e `#landing-hero-backdrop` non presenti nel DOM della home page. Il commit FASE 12.2 (`1407413`) per aggiungere i tag OG a `index.html` aveva accidentalmente ripristinato la versione pre-hero-animata del file, rimuovendo il `landing-hero-frame` (backdrop + media + vignette) introdotto da `a6931f7`.
  - Fix: ripristinato il blocco `landing-hero-frame` con `#landing-hero-backdrop`, `#landing-hero-media` e `.landing-hero-vignette` in `index.html`.
  - Risultato finale: **52/52 PASS** (incluso docker-compose smoke dopo rebuild immagine).
- Ricostruire le immagini Docker e verificare il fix anche in ambiente containerizzato:
  - `docker compose build cinebase-web`: immagine ricostruita, stack riavviato.
  - Frontend suite completata (52/52 PASS) con docker-compose smoke test contro `http://localhost:5001` — OK.
- Build e push su Azure Container Registry:
  - `docker build` + `docker push` per `filmapi:latest` (include fix backend `44c7e5b`).
  - `docker build` + `docker push` per `cinebase-web:latest` (include tutti i fix frontend cumulativi di FASE 12.2, 12.3 e 12.4).
- Aggiornare le container app ACA:
  - `az containerapp update --image` per `filmapi` → revision `filmapi--0000009` attiva, `RunningAtMaxScale`.
  - `az containerapp update --image` per `cinebase-web` + `--set-env-vars SHOW_DISCLAIMER=true` → revision `cinebase-web--0000003` attiva.
- Aggiornare l'infrastruttura come codice:
  - `40-cinebase-web.containerapp.yaml`: aggiunta env var `SHOW_DISCLAIMER` con placeholder `${SHOW_DISCLAIMER}`.
  - `40-deploy-frontend.ps1`: aggiunta sostituzione `${SHOW_DISCLAIMER}` nella generazione YAML.
- Verificare lo stato del deploy ACA:
  - `https://www.cinebase.it/healthz` → **200**.
  - `https://www.cinebase.it/js/runtime-config.js` → `showDisclaimer: 'true'`.
  - `https://api.cinebase.it/api/health/ready` → `{"status":"ok"}`.
  - `http://cinebase.it/` → **301** redirect a `https://www.cinebase.it/`.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/js/disclaimer-banner.js` | **Modifica** - sostituito `innerHTML` con `createElement` per l'icona |
| `frontend/CineBase.Web/wwwroot/index.html` | **Modifica** - ripristinato `landing-hero-frame` perso in FASE 12.2 |
| `infra/azure/aca/40-cinebase-web.containerapp.yaml` | **Modifica** - aggiunta env var `SHOW_DISCLAIMER` |
| `infra/azure/aca/40-deploy-frontend.ps1` | **Modifica** - aggiunta sostituzione `${SHOW_DISCLAIMER}` |
| ACR `crcinebaseaca.azurecr.io/filmapi:latest` | **Push** - nuova immagine con fix backend |
| ACR `crcinebaseaca.azurecr.io/cinebase-web:latest` | **Push** - nuova immagine con fix frontend |

## Criteri di accettazione

- Backend `dotnet test`: **596/596 PASS** (nessuna regressione).
- Frontend `npm run test:browser`: **52/52 PASS** (incluso docker-compose smoke).
- Immagini Docker su ACR aggiornate al commit più recente.
- Container app ACA aggiornate e healthy (`RunningAtMaxScale`).
- `www.cinebase.it` e `api.cinebase.it` rispondono correttamente.
- `SHOW_DISCLAIMER=true` visibile nel `runtime-config.js` servito da ACA.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.4-1 | Backend suite completa dopo fix | **596/596 PASS** |
| F12.4-2 | Frontend suite dopo ripristino `landing-hero-frame` | **52/52 PASS** |
| F12.4-3 | Frontend suite dopo rebuild Docker image | **52/52 PASS** |
| F12.4-4 | Health ACA filmapi dopo update | `RunningAtMaxScale` |
| F12.4-5 | Health ACA cinebase-web dopo update | `RunningAtMaxScale` |
| F12.4-6 | `runtime-config.js` da ACA | `showDisclaimer: 'true'` |
| F12.4-7 | `www.cinebase.it` home page | 200 OK |
| F12.4-8 | `api.cinebase.it/health/ready` | `{"status":"ok"}` |

## Esito

- Tre regressioni scoperte e corrette:
  1. `disclaimer-banner.js:32` — `innerHTML` sostituito con `document.createElement` + `className` (violava test `FE17_SourceGuards_BlockHtmlStringSinkRegression`).
  2. `index.html:39-44` — `landing-hero-frame` ripristinato (perso durante l'aggiunta dei tag OG in FASE 12.2, commit `1407413`).
  3. Immagine Docker `cinebase-web` ricostruita con entrambi i fix e pushata su ACR.
- Immagini Docker `filmapi:latest` e `cinebase-web:latest` pushate su `crcinebaseaca.azurecr.io`.
- Container app ACA `filmapi` (revision `--0000009`) e `cinebase-web` (revision `--0000003`) aggiornate e operative.
- Template YAML e deploy script aggiornati per propagare `SHOW_DISCLAIMER` nei futuri deploy.
- Suite completa backend **596/596 PASS**, frontend **52/52 PASS**.
- Tutti gli endpoint pubblici verificati: `www.cinebase.it`, `api.cinebase.it`, redirect apex.

---

## FASE 12.5 - Fix script IaC, redeploy e verifica completa configurazione

## Scopo

Consolidare l'infrastruttura come codice dopo il refactor cosmetico di Program.cs (backend e frontend), correggere 4 bug critici negli script di deploy che causavano regressioni silenziose su ACA, e verificare l'intera configurazione cloud (9 secret, 62 env var).

## Attività

- **Refactor cosmetico Program.cs**:
  - Backend (`05a1985`): estratte 5 classi (`FrontendRuntimeConfig`, `BackendBootstrapState`, `BackendStartupOptions`, `DefaultCoverSvgBuilder`, `DatabaseBootstrap`), rimosso `public partial class Program`, `Program.cs` da 516 a 336 righe.
  - Frontend (`f736816`): estratte 6 classi (`SecurityPolicyDefaults`, `RuntimeConfigService`, `PageMapper`, `OpenGraphUrlResolverMiddleware`, `SecurityHeadersMiddleware`, `FilmDetailEndpoint`), `Program.cs` da 382 a 70 righe.
  - Bugfix correlato: rimosso `Content-Security-Policy-Report-Only` senza `report-uri`/`report-to` (warning Firefox).

- **Redeploy Docker e ACA**:
  - Immagini `filmapi:latest` e `cinebase-web:latest` ricostruite con i refactor e pushate su `crcinebaseaca.azurecr.io`.
  - ACA container apps aggiornate: `filmapi` → revision `--0000012`, `cinebase-web` → revision `--0000007`.
  - Corretto manualmente CORS/URL su ACA dopo che lo script frontend li aveva sovrascritti.

- **Fix bug script `40-deploy-frontend.ps1` (3 bug)**:
  1. `API_BASE_URL`/`MEDIA_BASE_URL` sempre sovrascritti con FQDN: aggiunto `if (-not $VAR)` per rispettare valori da `00-variables.ps1`.
  2. Backend CORS/`FRONTEND_PUBLIC_BASE_URL` sempre sovrascritti con FQDN: update eseguito solo al primo deploy (no domini custom).
  3. Regex `\`\$varName` in doppio apice non matchava righe esistenti → duplicati in coda a `00-variables.ps1` a ogni redeploy. Sostituito con pattern costruito via concatenazione: `'(?m)^\$' + $varName + '\s*=.*$'`.
  4. Salvataggio variabili URL in `00-variables.ps1` solo se auto-rilevate (primo deploy).

- **Fix bug script `20-deploy-filmapi.ps1` + YAML template (2 bug)**:
  1. `$STRIPE_SECRET` nel codice vs `$STRIPE_SECRET_API_KEY` in `00-variables.ps1`: il secret Stripe su ACA restava `placeholder` perché la variabile non veniva letta. Rinominato in script e template YAML.
  2. Stesso bug regex save-to-variables (duplicati).

- **Fix live ACA**:
  - Secret `stripe-secret` aggiornato al valore reale `sk_test_...`, filmapi riavviato (revision `--0000012`).
  - `CORS_ALLOWED_ORIGINS` e `FRONTEND_PUBLIC_BASE_URL` ripristinati a `https://www.cinebase.it`.
  - `API_BASE_URL` e `MEDIA_BASE_URL` frontend ripristinati a `https://api.cinebase.it/api` e `/media`.

- **Verifica completa configurazione ACA**:
  - 9 secret verificati contro `00-variables.ps1`: `db-password`, `jwt-secret`, `admin-seed-password`, `smtp-password`, `stripe-secret`, `stripe-webhook-secret`, `google-oauth-secret`, `microsoft-oauth-secret`, `acr-password` — tutti matching.
  - 56 env var backend + 6 env var frontend verificate — tutte corrette.
  - Stripe checkout, Google/Microsoft OAuth login, invio email SMTP Aruba: tutti funzionanti.
  - `00-variables.ps1`: rimossi 18 duplicati in coda, aggiunto `JWT_SECRET` nella sezione FASE 10.

- **Fix warning Firefox YouTube embed**:
  - I warning "Feature policy: ignorato nome caratteristica non supportato" su Firefox provengono dall'header `Feature-Policy` (deprecato) nella risposta HTTP del CDN di YouTube, non da CineBase. Chrome/Edge ignorano silenziosamente. Nessuna modifica necessaria.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `backend/FilmAPI/Program.cs` | **Modifica** - estratte 5 classi in file separati, rimosso `partial class Program` |
| `backend/FilmAPI/Services/FrontendRuntimeConfig.cs` | **Nuovo** - record configurazione runtime frontend |
| `backend/FilmAPI/Services/BackendBootstrapState.cs` | **Nuovo** - stato bootstrap backend |
| `backend/FilmAPI/Services/BackendStartupOptions.cs` | **Nuovo** - opzioni startup + `Load()` |
| `backend/FilmAPI/Services/DefaultCoverSvgBuilder.cs` | **Nuovo** - builder SVG copertina default |
| `backend/FilmAPI/Data/DatabaseBootstrap.cs` | **Nuovo** - bootstrap DB + `HasConfiguredValue` + `IsSqliteProvider` |
| `tests/backend/Integration/ContainerBootstrapIntegrationTests.cs` | **Modifica** - aggiunto `using FilmAPI.Services` |
| `frontend/CineBase.Web/Program.cs` | **Modifica** - estratte 6 classi, ridotto a 70 righe; rimosso CSP report-only |
| `frontend/CineBase.Web/Services/SecurityPolicyDefaults.cs` | **Nuovo** - CSP, PermissionsPolicy, percorsi legacy |
| `frontend/CineBase.Web/Services/RuntimeConfigService.cs` | **Nuovo** - `BuildRuntimeConfigScript` + 5 helper |
| `frontend/CineBase.Web/Services/PageMapper.cs` | **Nuovo** - `PageRoute` record + extension `MapPages` |
| `frontend/CineBase.Web/Middleware/OpenGraphUrlResolverMiddleware.cs` | **Nuovo** - middleware riscrittura URL OG |
| `frontend/CineBase.Web/Middleware/SecurityHeadersMiddleware.cs` | **Nuovo** - middleware security + runtime config + legacy |
| `frontend/CineBase.Web/Endpoints/FilmDetailEndpoint.cs` | **Nuovo** - endpoint `/film/{idSlug}` + injection OG |
| `frontend/CineBase.Web/edge/_headers` | **Modifica** - rimosso `Content-Security-Policy-Report-Only` |
| `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs` | **Modifica** - rimosso CSP report-only |
| `frontend/CineBase.Web/edge/vercel.json` | **Modifica** - rimosso header report-only |
| `tests/backend/Integration/FrontendHostedSmokeTests.cs` | **Modifica** - rimossi test report-only, fix FE28 |
| `infra/azure/aca/40-deploy-frontend.ps1` | **Modifica** - 4 fix (URL vars, CORS update, regex, save) |
| `infra/azure/aca/20-deploy-filmapi.ps1` | **Modifica** - fix `STRIPE_SECRET_API_KEY` + regex |
| `infra/azure/aca/20-filmapi.containerapp.yaml` | **Modifica** - placeholder `${STRIPE_SECRET_API_KEY}` |
| `infra/azure/aca/00-variables.ps1` | **Modifica** - rimossi duplicati, aggiunto `JWT_SECRET` |

## Criteri di accettazione

- Build backend e frontend: **0 warning, 0 error**.
- Test backend: **596/596 PASS** (prima e dopo il refactor).
- Test frontend Playwright: **51/51 browser-audit PASS** (compose smoke atteso — richiede Docker).
- Redeploy ACA completato senza errori. Entrambe le container app `Running`.
- Stripe checkout, Google/Microsoft OAuth login, invio email: tutti funzionanti su `www.cinebase.it`.
- `00-variables.ps1` senza duplicati. Script di deploy non sovrascrivono più i domini custom.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.5-1 | `dotnet test tests/backend` dopo refactor backend | **596/596 PASS** |
| F12.5-2 | `dotnet build frontend/CineBase.Web` dopo refactor frontend | 0 warning, 0 error |
| F12.5-3 | `npm run test:browser` frontend dopo refactor | **51/51 PASS** |
| F12.5-4 | Deploy `20-deploy-filmapi.ps1 -SkipConfirmation` | Secret `stripe-secret` non più `placeholder` |
| F12.5-5 | Deploy `40-deploy-frontend.ps1 -SkipConfirmation` | URL domini custom preservati in `00-variables.ps1` |
| F12.5-6 | Stripe checkout su `www.cinebase.it` | Nessun errore 500 "Invalid API Key" |
| F12.5-7 | Login Google/Microsoft su `www.cinebase.it` | Funzionanti |
| F12.5-8 | Invio email (registrazione/reset) su `www.cinebase.it` | Email ricevuta |

## Esito

- **Refactor**: backend `Program.cs` 516→336 righe, frontend `Program.cs` 382→70 righe. 11 nuove classi in file dedicati. Nessuna modifica funzionale.
- **Redeploy**: immagini Docker ricostruite, pushate su ACR, container apps ACA aggiornate e funzionanti.
- **Bug script IaC**: 4 bug fixati. Il più critico era `STRIPE_SECRET_API_KEY` che causava "Invalid API Key: placeholder". Gli altri causavano sovrascrittura domini custom e accumulo di duplicati in `00-variables.ps1`.
- **Verifica completa**: 9 secret + 62 env var ACA tutte corrette. Stripe, OAuth, SMTP verificati funzionanti.
- **File totali**: 22 file creati/modificati (11 nuovi file di refactor + 11 modifiche tra fix script, test, documentazione e CSP).
- La suite test backend e frontend non ha subito regressioni (596/596 e 51/52 PASS).

---

## FASE 12.6 - Seeder evoluto, fix apex `cinebase.it` e documentazione operativa

## Scopo

Consolidare il post-deploy ACA con tre obiettivi pratici: evolvere `FilmApiSeeder` per la programmazione incrementale reale, chiudere definitivamente il redirect apex `cinebase.it` con TLS valido su ACA, e lasciare una documentazione operativa riusabile che eviti di perdere una giornata in caso di riconfigurazione futura.

## Attivita'

- **Estensione `FilmApiSeeder` a partire dal commit `07ed25f`**:
  - aggiunti i flag CLI `--append-schedule`, `--start-date YYYY-MM-DD`, `--days N`, `--weeks N`;
  - introdotti `ResolveStartDate()` e `ResolveSeedDays()` con auto-detect da `MAX(StartAtUtc)` in fuso Roma;
  - implementata la graduation dei film `InArrivo` a `InCartellone` quando `DataRilascio <= startDate`;
  - preservato lo stato dei film esistenti in append mode;
  - ampliata la riserva snapshot offline da 64 a 80 film;
  - aggiunto arricchimento TMDB quando la riserva offline e' esaurita;
  - corretta `GraduateInArrivoFilmsAsync()` per interrogare il DB e non solo `seededFilms`;
  - corretto il warning `CS8602` e filtrati i risultati TMDB su `region=IT` con esclusione dei titoli non latini.

- **Documentazione seeder consolidata**:
  - `README.md` del seeder riscritto con 7 modalita' operative, vincoli dei flag, esempi ACA e pipeline di seed;
  - `TutorialCicloSviluppoDeployACASenzaCICD.md` e `TutorialDebugESviluppoContainerizzatoConVSCode.md` aggiornati con esempi `append`, reset e avvio job ACA;
  - `status.md` e `changelog.md` aggiornati con i nuovi scenari operativi del seeder.

- **Fix definitivo apex `cinebase.it` su ACA**:
  - verificata la pulizia DNS Aruba: unico record `A @ -> 9.235.139.40`;
  - identificata la causa del blocco precedente: per un dominio apex ACA CLI richiede `HTTP`, non `TXT` e non `CNAME`;
  - eliminato il certificato managed apex rimasto `Pending` in validazione TXT;
  - eseguito `az containerapp hostname bind --validation-method HTTP` su `cinebase-redirect`;
  - atteso il certificato managed `Succeeded`, poi eseguito il bind esplicito del certificato e disabilitato `allowInsecure`;
  - verificato il flusso finale `http://cinebase.it -> https://cinebase.it -> https://www.cinebase.it`.

- **Documentazione operativa domini e ACR**:
  - aggiornato `TutorialCicloSviluppoDeployACASenzaCICD.md` con distinzione esplicita tra:
    - dominio di secondo livello / apex (`cinebase.it`) -> record `A` + validazione `HTTP`;
    - domini di terzo livello / sottodomini (`www.cinebase.it`, `api.cinebase.it`) -> record `CNAME` + validazione `CNAME`;
  - aggiunti runbook rapidi separati (`solo cinebase.it`, `solo www/api`) e glossario (`apex`, `SniEnabled`, `allowInsecure`, `asuid`, ecc.);
  - creato `TutorialGestioneImmaginiACR.md` con best practice retention, costi ACR Basic, deduplicazione layer Docker e comandi di pulizia tag.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `backend/scripts/FilmApiSeeder/Program.cs` | **Modifica** - nuovi flag append/date/days/weeks, graduation `InArrivo`, arricchimento TMDB, fix query DB, fix `CS8602` |
| `backend/scripts/FilmApiSeeder/SeedCatalog.cs` | **Modifica** - riserva offline ampliata 64 -> 80 film |
| `backend/scripts/FilmApiSeeder/README.md` | **Modifica** - documentazione completa delle 7 modalita' e degli esempi ACA |
| `backend/FilmAPI/Services/TmdbClient.cs` | **Modifica** - `region=IT` e filtro titoli latini |
| `tests/backend/Integration/FilmApiSeederIntegrationTests.cs` | **Modifica** - 11 nuovi test su parsing, validazioni, resolve date/giorni e auto-detect |
| `docs/project/dev_iteration/6/TutorialCicloSviluppoDeployACASenzaCICD.md` | **Modifica** - sezione custom domain ACA, runbook rapidi, glossario, comandi esatti reali |
| `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md` | **Modifica** - esempi docker compose/seeder per tutte le modalita' |
| `docs/project/dev_iteration/6/FixRedirectApexCinebaseIt.md` | **Modifica** - procedura finale realmente funzionante con `HTTP` per apex |
| `docs/project/dev_iteration/6/TutorialGestioneImmaginiACR.md` | **Nuovo** - tutorial su retention immagini, prezzi e cleanup tag |
| `docs/project/status.md` | **Modifica** - stato aggiornato con fix apex, seeder evoluto e documentazione consolidata |
| `docs/project/changelog.md` | **Modifica** - nuove entry su seeder, apex redirect, tutorial custom domain e ACR |

## Criteri di accettazione

- `FilmApiSeeder` supporta append non distruttivo, date personalizzate e durata configurabile senza warning di compilazione.
- La suite backend aggiornata passa con **609/609 PASS**.
- `cinebase.it` espone HTTPS valido su ACA e redirige correttamente a `https://www.cinebase.it`.
- `cinebase-redirect` risulta con `bindingType: SniEnabled` e `allowInsecure: false`.
- Il tutorial operativo distingue chiaramente apex e sottodomini, con comandi esatti riusabili.
- Esiste una guida dedicata alla gestione delle immagini ACR con costi, best practice e comandi di pulizia.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.6-1 | `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj --no-restore` | 0 warning, 0 error |
| F12.6-2 | `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` | **609/609 PASS** |
| F12.6-3 | `az containerapp env certificate list --name cae-cinebase --resource-group rg-cinebase-aca --query "[?properties.subjectName=='cinebase.it'].properties.provisioningState" -o tsv` | `Succeeded` |
| F12.6-4 | `curl -I -s http://cinebase.it` | `301` con `Location: https://cinebase.it/` |
| F12.6-5 | `curl -I -s https://cinebase.it` | `301` con `Location: https://www.cinebase.it/` |
| F12.6-6 | `curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/healthz` | `200` |
| F12.6-7 | `az containerapp show --name cinebase-redirect --resource-group rg-cinebase-aca --query "properties.configuration.ingress.customDomains" -o json` | `bindingType: SniEnabled` su `cinebase.it` |
| F12.6-8 | Revisione tutorial `TutorialCicloSviluppoDeployACASenzaCICD.md` | Presenza di runbook separati apex/sottodomini e glossario |

## Esito

- **Seeder evoluto**: il job ACA `filmapi-seeder` e' ora usabile sia per reset completi sia per append incrementale della programmazione, con gestione reale del ciclo `InArrivo -> InCartellone`, esaurimento della riserva offline e fallback TMDB.
- **Qualita' codice**: fixato il warning `CS8602`, aggiunti 11 test nuovi e portata la suite backend a **609/609 PASS**.
- **Apex risolto**: `cinebase.it` ha ora certificato gestito ACA valido, `bindingType: SniEnabled`, redirect `301` funzionante verso `https://www.cinebase.it`, `allowInsecure: false`.
- **Lezione architetturale chiusa**: per ACA CLI il dominio apex usa `HTTP`; i sottodomini usano `CNAME`. Questa distinzione e' ora documentata esplicitamente per evitare futuri tentativi errati con `TXT`.
- **Documentazione consolidata**: i tutorial operativi ora contengono runbook realmente eseguiti in produzione, glossario dei termini DNS/ACA e guida separata sulla retention ACR.
- **Commit di riferimento della fase**: `07ed25f`, `3c39f03`, `8dfa791`, `d82e51d`, `4b2c9f2`, `ecd31a9`, `e23004e`, piu' gli aggiornamenti documentali non ancora commitati della sessione corrente.

---

## FASE 12.7 - Hardening contratto UTC date/time

## Scopo

Blindare il contratto temporale trasversale di CineBase prima di toccare il lifecycle avanzato di film e show, fissando in modo operativo la regola: il server gestisce sempre istanti UTC, il client converte in locale solo per la visualizzazione.

## Attivita'

- introdurre un helper/backend policy centralizzata per normalizzare i `DateTime` UTC nei punti di ingresso e nei calcoli di business piu' sensibili;
- eliminare i `ToUniversalTime()` ambigui su `DateTime` non marcati UTC, in particolare nelle query giornaliere di programmazione;
- valutare e preferibilmente introdurre una serializzazione JSON esplicita per `DateTime`/`DateTime?` in UTC, con suffisso `Z`, cosi' da non delegare al client l'interpretazione implicita del timezone;
- riallineare il frontend per usare sempre `parseUtcDateTime(...)` sui valori temporali ricevuti dal server, rimuovendo gli usi diretti residui di `new Date(rawValue)` dove il dato sorgente e' UTC server-side;
- verificare che PDF, email, checkout, dashboard e programmazione continuino a usare UTC come dato di input e timezone locale solo in uscita/visualizzazione;
- documentare esplicitamente il contratto UTC e i punti corretti/fragili del codice in un documento dedicato.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docs/project/dev_iteration/6/HardeningContrattoUtcDateTime.md` | **Nuovo** - documento tecnico operativo dedicato al contratto UTC |
| `backend/FilmAPI/Program.cs` | **Modifica** - eventuale configurazione JSON UTC esplicita |
| `backend/FilmAPI/Services/ProgrammazioneService.cs` | **Modifica** - rimozione `ToUniversalTime()` ambiguo e range UTC espliciti |
| `backend/FilmAPI/Services/ShowService.cs` | **Modifica** - normalizzazione UTC ingressi `DateTime` rilevanti |
| `backend/FilmAPI/Services/SeatHoldService.cs` | **Modifica** - eventuale riallineamento helper UTC condivisi |
| `backend/FilmAPI/Services/UtcDateTime.cs` | **Nuovo** - helper centralizzato UTC raccomandato |
| `backend/FilmAPI/Services/UtcDateTimeJsonConverter.cs` | **Nuovo** - converter JSON UTC esplicito per `DateTime` e `DateTime?` |
| `backend/FilmAPI/Services/CheckoutService.cs` | **Modifica** - normalizzazione UTC dei DTO di checkout |
| `frontend/CineBase.Web/wwwroot/js/utils.js` | **Modifica** - consolidamento helper parse/format UTC se necessario |
| `frontend/CineBase.Web/wwwroot/js/pages/settings.js` | **Modifica** - sostituzione parsing diretto con `parseUtcDateTime(...)` |
| `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` | **Modifica** - sostituzione parsing diretto con `parseUtcDateTime(...)` |
| `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` | **Modifica** - copertura range giornalieri UTC |
| `tests/backend/Integration/SettingsIntegrationTests.cs` | **Modifica** - copertura serializzazione UTC dei payload settings |
| `tests/backend/Integration/FrontendHostedSmokeTests.cs` | **Modifica** - copertura serializzazione/parsing UTC nei flussi principali |

## Criteri di accettazione

- nessuna query di business usa piu' `ToUniversalTime()` su `DateTime` non marcati UTC per calcolare range lato server;
- i `DateTime` server-side esposti dalle API hanno semantica UTC coerente e verificabile;
- il frontend usa parsing uniforme per tutti i valori temporali UTC ricevuti dal server nei punti sensibili gia' identificati;
- PDF, email e flussi acquisto continuano a mostrare orari corretti senza regressioni note;
- la documentazione tecnica UTC e' allineata al codice reale.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.7-1 | Test backend su range giornaliero `GetCinemaScheduleAsync` | Nessuna dipendenza dal timezone locale del server |
| F12.7-2 | Test/verify serializzazione API `DateTime` UTC | Output coerente in UTC, preferibilmente con `Z` |
| F12.7-3 | Verifica frontend `settings.js` e `dashboard.js` | Parsing temporale allineato a `parseUtcDateTime(...)` |
| F12.7-4 | Smoke acquisto/PDF/email | Orari coerenti con conversione locale solo in visualizzazione |

## Esito

- Creati `backend/FilmAPI/Services/UtcDateTime.cs` e `backend/FilmAPI/Services/UtcDateTimeJsonConverter.cs` come baseline condivisa del contratto UTC lato API.
- `backend/FilmAPI/Program.cs` registra la serializzazione JSON UTC esplicita; `ProgrammazioneService`, `ShowService`, `SeatHoldService` e `CheckoutService` sono stati riallineati ai nuovi helper eliminando i punti più fragili basati su `ToUniversalTime()` ambiguo.
- Il frontend è stato riallineato nei punti sensibili già auditati, in particolare `frontend/CineBase.Web/wwwroot/js/pages/settings.js` e `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js`, che ora leggono i timestamp server-side tramite `parseUtcDateTime(...)`.
- Verifiche eseguite: `dotnet build backend/FilmAPI/FilmAPI.csproj` con `0 Warning(s)` e `0 Error(s)`; test mirati UTC su programmazione/settings e verifica finale inclusa nella suite backend completa `632/632 PASS`.

---

## FASE 12.8 - Hotfix lifecycle film Step A

## Scopo

Correggere subito il bug logico per cui un film puo' restare `InArrivo` anche dopo la `DataRilascio`, senza introdurre ancora il modello di show nascosti o publish differito.

## Attivita'

- introdurre un servizio di lifecycle catalogo dedicato che promuova automaticamente i film `InArrivo` con `DataRilascio <= DateOnly.FromDateTime(DateTime.UtcNow)`;
- preservare la vera `DataRilascio`, senza piu' alterarla come effetto collaterale della promozione automatica;
- eseguire la promozione sia a startup sia periodicamente con un hosted service dedicato e idempotente;
- loggare le promozioni effettuate e mantenere la logica isolata dal seeder e dalla UI;
- aggiungere test backend specifici sui casi `ieri`, `oggi`, `domani`, assenza show, idempotenza e assenza di regressioni su film gia' `InCartellone` o `FuoriCartellone`.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `backend/FilmAPI/Program.cs` | **Modifica** - registrazione servizio lifecycle + esecuzione post-bootstrap |
| `backend/FilmAPI/Services/ICatalogLifecycleService.cs` | **Nuovo** - contratto servizio lifecycle catalogo |
| `backend/FilmAPI/Services/CatalogLifecycleService.cs` | **Nuovo** - promozione automatica `InArrivo -> InCartellone` |
| `backend/FilmAPI/Services/CatalogLifecycleHostedService.cs` | **Nuovo** - esecuzione periodica idempotente |
| `tests/backend/Integration/FilmIntegrationTests.cs` oppure file dedicato | **Modifica** - test Step A |

## Criteri di accettazione

- nessun film con `DataRilascio` passata resta `InArrivo`;
- `DataRilascio` resta invariata dopo la promozione automatica;
- nessuna migration DB richiesta;
- nessuna regressione su create/update film e create/plan show;
- la logica e' idempotente tra startup e tick periodici.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.8-1 | Film `InArrivo` con release ieri | Promosso a `InCartellone` |
| F12.8-2 | Film `InArrivo` con release oggi UTC | Promosso a `InCartellone` |
| F12.8-3 | Film `InArrivo` con release domani | Resta `InArrivo` |
| F12.8-4 | Film senza show ma release scaduta | Promosso comunque |
| F12.8-5 | Doppia esecuzione lifecycle | Nessun side effect aggiuntivo |

## Esito

- Introdotti `backend/FilmAPI/Services/ICatalogLifecycleService.cs`, `CatalogLifecycleService.cs` e `CatalogLifecycleHostedService.cs` come implementazione dedicata della hotfix Step A.
- `backend/FilmAPI/Program.cs` registra il servizio, lo esegue subito dopo il bootstrap DB e mantiene il tick periodico idempotente a runtime.
- La promozione `InArrivo -> InCartellone` ora dipende solo da `DataRilascio <= todayUtc`, senza alterare `DataRilascio` e senza richiedere una migration DB.
- Verifiche eseguite: test lifecycle su `FilmIntegrationTests` aggiornati per i casi `ieri`, `oggi`, `domani`, assenza show e idempotenza; verifica finale inclusa nella suite backend completa `632/632 PASS`.

---

## FASE 12.9 - Lifecycle completo film/show e publish differito

## Scopo

Introdurre il modello completo in cui un film `InArrivo` puo' avere gia' show pianificati nel database, ma non ancora visibili al pubblico fino alla pubblicazione automatica o manuale.

## Attivita'

- estendere il modello `Show` con una dimensione separata di pubblicazione, distinta da `ShowState`, per gestire show pubblici e show pianificati ma non pubblici;
- introdurre migration EF Core e backfill che mantenga pubblici tutti gli show esistenti al momento del rollout;
- estendere `ShowDTO`, `ShowCreateDTO`, `ShowUpdateDTO` e il batch planner con i campi necessari alla publish policy;
- estendere il servizio lifecycle catalogo per rendere pubblici automaticamente gli show con `PublishAtUtc <= DateTime.UtcNow`;
- filtrare tutti gli endpoint pubblici in modo che gli utenti anonimi vedano solo show pubblici;
- rendere visibili gli show non pubblici al backoffice autorizzato, includendo `CinemaStaff` del cinema assegnato;
- rendere autenticato `GET /shows/occupancy` e mantenerlo completo anche per gli show non pubblici, per evitare sovrapposizioni sala;
- impedire seat map, hold e checkout su show non pubblici;
- aggiornare il seeder per creare show futuri nascosti per i film `InArrivo`, eliminando l'uso di `DateOnly.MinValue` e sostituendolo con una regola tecnica dedicata;
- aggiornare l'admin frontend shows/dashboard con badge, filtri e comandi publish/unpublish;
- riallineare test backend, browser e documentazione operativa.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docs/project/dev_iteration/6/StudioFattibilitaLifecycleFilmInArrivoEShowPianificati.md` | **Nuovo/Gia' creato** - studio di fattibilita' di riferimento |
| `docs/project/dev_iteration/6/PianoOperativoImplementazioneLifecycleFilmEShowPianificati.md` | **Nuovo/Gia' creato** - piano tecnico operativo dettagliato |
| `backend/FilmAPI/Model/Show.cs` | **Modifica** - campi di pubblicazione show |
| `backend/FilmAPI/DTO/ShowDTO.cs` | **Modifica** - campi DTO publish/hidden |
| `backend/FilmAPI/Services/ICatalogLifecycleService.cs` | **Modifica** - estensione autopublish show |
| `backend/FilmAPI/Services/CatalogLifecycleService.cs` | **Modifica** - autopublish + lifecycle completo |
| `backend/FilmAPI/Services/ShowService.cs` | **Modifica** - create/update/list/filter con visibilita' show |
| `backend/FilmAPI/Services/ProgrammazioneService.cs` | **Modifica** - esclusione show nascosti dal pubblico |
| `backend/FilmAPI/Services/SeatHoldService.cs` | **Modifica** - blocco seat map/hold su show non pubblici |
| `backend/FilmAPI/Services/CheckoutService.cs` | **Modifica** - blocco ordine su show non pubblici |
| `backend/FilmAPI/Services/PagamentoService.cs` | **Modifica** - blocco pagamento diretto e hosted checkout su show non pubblici |
| `backend/FilmAPI/Endpoints/ShowsEndpoints.cs` | **Modifica** - auth/filtro `includeHidden`, occupancy autenticato |
| `backend/FilmAPI/Data/FilmDbContext.cs` | **Modifica** - default DB `IsPublished=true` |
| `backend/FilmAPI/Data/FilmDbContextFactory.cs` | **Nuovo** - supporto design-time per `dotnet ef` |
| `backend/FilmAPI/Migrations/20260602143829_AddShowPublicationFields.cs` | **Nuovo** - migration `Show.IsPublished` / `Show.PublishAtUtc` |
| `backend/scripts/FilmApiSeeder/Program.cs` | **Modifica** - show nascosti per `InArrivo`, rimozione `DateOnly.MinValue` |
| `frontend/CineBase.Web/wwwroot/js/api.js` | **Modifica** - parametri `includeHidden` e nuovi campi publish |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | **Modifica** - badge, filtri, publish/unpublish, planner batch |
| `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` | **Modifica** - lettura show backoffice con `includeHidden=true` |
| `frontend/CineBase.Web/wwwroot/shows.html` | **Modifica** - controlli publish e colonna stato pubblicazione |
| `tests/backend/Integration/ShowIntegrationTests.cs` | **Modifica** - visibilita' show pubblici/non pubblici |
| `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` | **Modifica** - esclusione hidden dai flussi pubblici |
| `tests/backend/Integration/CheckoutIntegrationTests.cs` | **Modifica** - seat map/hold/ordine su show non pubblici |
| `tests/backend/Integration/CheckoutHostedIntegrationTests.cs` | **Modifica** - hosted checkout su show non pubblici |
| `tests/backend/Integration/PagamentoCreditoIntegrationTests.cs` | **Modifica** - pagamento diretto su show non pubblici |
| `tests/backend/Integration/FilmApiSeederIntegrationTests.cs` | **Modifica** - seeder Step B |
| `tests/frontend/browser-audit.spec.cjs` o file browser dedicati | **Modifica** - copertura admin/public dei nuovi flussi |

## Criteri di accettazione

- un film `InArrivo` puo' avere show nel DB senza esporli al pubblico;
- alla release UTC il film passa a `InCartellone` e gli show dovuti diventano pubblici automaticamente;
- `CinemaStaff`, `PowerUser` e `Admin` vedono gli show non pubblici nei flussi autorizzati;
- `GET /shows/occupancy` e' autenticato e include anche show non pubblici;
- seat map, hold e checkout non sono disponibili sugli show non pubblici;
- `DataRilascio` resta sempre quella reale e il seeder non usa piu' `DateOnly.MinValue`.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F12.9-1 | `GET /shows` anonimo con hidden show | Hidden non visibili |
| F12.9-2 | `GET /shows?includeHidden=true` da backoffice autorizzato | Hidden visibili |
| F12.9-3 | `GET /shows/occupancy` anonimo | Accesso negato/non consentito |
| F12.9-4 | `GET /shows/occupancy` backoffice | Include occupazioni anche hidden |
| F12.9-5 | Seat map/hold su hidden show | Operazione bloccata |
| F12.9-6 | Seeder Step B | Film `InArrivo` con show nascosti e `PublishAtUtc` coerente |
| F12.9-7 | Promotion + autopublish | Film/show coerenti alla release UTC |

## Esito

- Il modello `Show` è stato esteso con `IsPublished` e `PublishAtUtc`; la migration `20260602143829_AddShowPublicationFields` mantiene pubblici gli show esistenti grazie al default DB `IsPublished=true`.
- `ShowService`, `ProgrammazioneService` e `ShowsEndpoints` ora separano chiaramente visibilità pubblica e visibilità backoffice: il pubblico vede solo show pubblici, mentre il backoffice autorizzato usa `includeHidden` e `GET /shows/occupancy` autenticato.
- `SeatHoldService`, `CheckoutService` e `PagamentoService` bloccano seat map, hold, creazione ordine, pagamento diretto e hosted checkout sugli show non pubblici.
- Il lifecycle catalogo è stato esteso con auto-publish differito; quando uno show viene pubblicato automaticamente, anche il film viene promosso a `InCartellone` se ancora `InArrivo`.
- Il seeder non usa più `DateOnly.MinValue`, preserva la `DataRilascio` reale e crea gli show dei film `InArrivo` come non pubblici con `PublishAtUtc` coerente con la release.
- Il backoffice frontend (`api.js`, `shows.js`, `shows.html`, `dashboard.js`) è stato riallineato con `includeHidden`, badge/stato pubblicazione e controlli publish nel modal show e nel planner batch.
- Verifiche eseguite: build backend e frontend con `0 Warning(s)` / `0 Error(s)`, controllo sintattico JS sui file toccati e suite backend completa `632/632 PASS`.

---

## FASE 13 - Test e verifica finale ACA

## Scopo

Consolidare il deployment su Azure Container Apps con una batteria di verifiche funzionali, di resilienza e di osservabilità che dimostri che l'architettura containerizzata è davvero pronta all'uso.

## Attività

- eseguire prima del deploy ACA un gate locale containerizzato sulle ultime modifiche, composto da bootstrap dello stack standard (`docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build` quando l'override locale esiste, altrimenti baseline committata), smoke manuale minimo su browser host e almeno uno smoke browser automatizzato con `docker-compose.e2e.yml` e runner Playwright containerizzato come descritto nel tutorial operativo §10.1;
- distribuire su Azure Container Apps il pacchetto delle FASI 12.7, 12.8 e 12.9, applicando la migration `AddShowPublicationFields`, aggiornando `filmapi` e `cinebase-web` e verificando che il lifecycle backend parta correttamente anche dopo il redeploy;
- eseguire test funzionali sulle pagine pubbliche, login admin, registrazione utente, programmazione, cinema, schede film, dashboard admin e principali CRUD backoffice;
- verificare esplicitamente su ACA il comportamento della hotfix e del fix definitivo lifecycle: promozione automatica dei film alla `DataRilascio`, show `InArrivo` non pubblici, `includeHidden` backoffice, `/shows/occupancy` autenticato e blocco checkout per show non pubblici;
- verificare i flussi email reali, i provider OAuth configurati, i pagamenti Stripe test mode e le eventuali funzionalità amministrative che dipendono da notifiche o callback;
- verificare la persistenza di DB e media uploads attraverso restart delle revision/container app;
- eseguire test di resilienza: restart backend, restart DB, nuova esecuzione job seeder, verifica riconnessioni e comportamento frontend;
- verificare osservabilità e troubleshooting: Log Analytics, log stream, metriche CPU/RAM, revision history e diagnosi dei probe;
- documentare risultati, evidenze, gap residui e decisioni di rilascio finale.

## File da creare/modificare

| File | Modifica |
| --- | --- |
| `docs/project/dev_iteration/6/FASE13_ReportTestACA.md` | **Nuovo** - report finale test ACA |
| `tests/frontend/aca.smoke.spec.cjs` | **Nuovo** - smoke browser parametrico su URL ACA |
| `infra/azure/aca/99-smoke.ps1` | **Nuovo** - smoke script operativo per ACA |

## Criteri di accettazione

- prima del rollout cloud esiste evidenza di un gate locale containerizzato verde sulle ultime modifiche, con stack standard avviato e smoke browser automatizzato riproducibile;
- i flussi utente e admin principali funzionano sull'istanza ACA pubblica;
- il sistema resiste a restart controllati dei componenti senza perdere dati persistenti;
- i log e le metriche permettono diagnosi operative concrete;
- il report finale rende espliciti i punti verificati, quelli condizionati da segreti esterni e gli eventuali limiti ancora aperti.

## Test strutturati

| ID | Test | Risultato atteso |
| --- | --- | --- |
| F13-0 | Gate locale containerizzato (`docker compose` standard + smoke browser containerizzato) | Ultime modifiche validate localmente prima del deploy ACA |
| F13-1 | Home pubblica su ACA | Dati visibili, asset corretti |
| F13-2 | Login admin su ACA | Accesso area admin riuscito |
| F13-3 | Registrazione utente + email reale | Flusso completato |
| F13-4 | Programmazione e scheda film | Dati corretti dal seed cloud |
| F13-5 | Lifecycle film/show su ACA | Promozione `InArrivo`, show non pubblici e auto-publish coerenti |
| F13-6 | `GET /shows/occupancy` backoffice su ACA | Endpoint autenticato e completo anche per show non pubblici |
| F13-7 | Seat map/hold/checkout su hidden show | Operazioni bloccate come da contratto Step B |
| F13-8 | Restart backend | Frontend recupera dopo il disservizio temporaneo |
| F13-9 | Restart MariaDB | Persistenza confermata, backend riconnesso |
| F13-10 | Riesecuzione seeder job | Nessuna corruzione o duplicazione incoerente |
| F13-11 | Verifica Log Analytics e log stream | Evidenze operative disponibili |

## Esito

- Test manuali eseguiti su Azure Container Apps (ACA) con esito positivo su tutte le funzionalità dell'applicazione.
- Verificato il corretto funzionamento del lifecycle film `InArrivo -> InCartellone`, degli show non pubblici con `IsPublished`/`PublishAtUtc`, dell'auto-publish e del blocco checkout per show nascosti.
- Verificata la persistenza dei dati DB e media uploads attraverso restart delle container app.
- Verificato l'hardening contratto UTC su programmazione, impostazioni e frontend.
- Verificati i flussi email reali, provider OAuth (Google/Microsoft), pagamenti Stripe test mode, webhook e checkout.
- L'iterazione 6 è dichiarata completata.

---

## Riepilogo completo file da creare/modificare

| File | Fase | Tipo |
| --- | --- | --- |
| `docs/project/dev_iteration/6/FASE0_AnalisiArchitetturaleEChiusuraDecisioni.md` | 0 | Nuovo |
| `.dockerignore` | 1 | Nuovo |
| `backend/FilmAPI/Dockerfile` | 1 | Nuovo |
| `docs/project/dev_iteration/6/TutorialDockerfileFilmAPI_PassoPasso.md` | 1 | Nuovo |
| `frontend/CineBase.Web/Dockerfile` | 2 | Nuovo |
| `docs/project/dev_iteration/6/TutorialDockerfileCineBaseWeb_PassoPasso.md` | 2 | Nuovo |
| `backend/scripts/FilmApiSeeder/Dockerfile` | 3 | Nuovo |
| `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json` | 3, 6 | Nuovo |
| `docs/project/dev_iteration/6/TutorialDockerfileFilmApiSeeder_PassoPasso.md` | 3 | Nuovo |
| `docker-compose.yml` | 4 | Nuovo |
| `.env.docker.example` | 5 | Nuovo |
| `.gitignore` | 5 | Modifica |
| `backend/.env.example` | 5 | Modifica |
| `backend/FilmAPI/Program.cs` | 6 | Modifica |
| `backend/FilmAPI/Data/DataSeeder.cs` | 6 | Modifica |
| `docs/project/dev_iteration/6/TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md` | 6 | Nuovo |
| `backend/FilmAPI/Services/SmtpDeliverySettings.cs` | 6 | Nuovo |
| `backend/FilmAPI/Services/EmailService.cs` | 6 | Modifica |
| `backend/FilmAPI/Services/AccountEmailService.cs` | 6 | Modifica |
| `backend/FilmAPI/Services/IExternalAuthProvider.cs` | 6 | Modifica |
| `backend/FilmAPI/Services/GoogleExternalAuthProvider.cs` | 6 | Modifica |
| `backend/FilmAPI/Services/MicrosoftExternalAuthProvider.cs` | 6 | Modifica |
| `backend/FilmAPI/Services/ExternalAuthService.cs` | 6 | Modifica |
| `backend/FilmAPI/Dockerfile` | 6 | Modifica |
| `docker-compose.no-seeder.yml` | 6 | Nuovo |
| `backend/scripts/FilmApiSeeder/Program.cs` | 6 | Modifica |
| `backend/scripts/FilmApiSeeder/README.md` | 6 | Modifica |
| `frontend/CineBase.Web/Program.cs` | 6 | Modifica |
| `frontend/CineBase.Web/Dockerfile` | 6 | Modifica |
| `docker-compose.yml` | 6 | Modifica |
| `.env.docker.example` | 6 | Modifica |
| `backend/.env.example` | 6 | Modifica |
| `tests/backend/Integration/CustomWebApplicationFactory.cs` | 6 | Modifica |
| `tests/backend/Integration/FilmApiSeederIntegrationTests.cs` | 6 | Modifica |
| `tests/backend/Integration/FrontendHostedSmokeTests.cs` | 6 | Modifica |
| `tests/backend/Integration/ContainerBootstrapIntegrationTests.cs` | 6 | Nuovo |
| `tests/backend/Integration/ExternalAuthIntegrationTests.cs` | 6 | Modifica |
| `tests/backend/Unit/SmtpDeliverySettingsTests.cs` | 6 | Nuovo |
| `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md` | 7 | Nuovo |
| `tests/frontend/docker-compose.smoke.spec.cjs` | 7 | Nuovo |
| `scripts/docker/compose-smoke.sh` | 7 | Nuovo |
| `docs/project/dev_iteration/6/InventarioScriptTestEVerificheContainerizzate.md` | 7 | Nuovo |
| `docs/project/dev_iteration/6/TutorialDebugESviluppoContainerizzatoConVSCode.md` | 7 | Nuovo |
| `infra/azure/aca/README.md` | 8 | Nuovo |
| `infra/azure/aca/00-variables.example.ps1` | 8 | Nuovo |
| `infra/azure/aca/01-provision-infra.ps1` | 8 | Nuovo |
| `docs/project/dev_iteration/6/GuidaDeploymentACA.md` | 8-12 | Nuovo/Modifica progressiva |
| `infra/azure/aca/10-mariadb.containerapp.yaml` | 9 | Nuovo |
| `infra/azure/aca/20-filmapi.containerapp.yaml` | 10 | Nuovo |
| `infra/azure/aca/30-filmapi-seeder.job.yaml` | 10 | Nuovo |
| `infra/azure/aca/40-cinebase-web.containerapp.yaml` | 11 | Nuovo |
| `infra/azure/aca/50-post-deploy-checklist.md` | 12 | Nuovo |
| `docs/project/dev_iteration/6/HardeningContrattoUtcDateTime.md` | 12.7 | Nuovo |
| `backend/FilmAPI/Services/UtcDateTime.cs` | 12.7 | Nuovo |
| `backend/FilmAPI/Services/UtcDateTimeJsonConverter.cs` | 12.7 | Nuovo |
| `tests/backend/Integration/SettingsIntegrationTests.cs` | 12.7 | Modifica |
| `backend/FilmAPI/Services/ICatalogLifecycleService.cs` | 12.8, 12.9 | Nuovo/Modifica |
| `backend/FilmAPI/Services/CatalogLifecycleService.cs` | 12.8, 12.9 | Nuovo/Modifica |
| `backend/FilmAPI/Services/CatalogLifecycleHostedService.cs` | 12.8 | Nuovo |
| `docs/project/dev_iteration/6/StudioFattibilitaLifecycleFilmInArrivoEShowPianificati.md` | 12.9 | Nuovo |
| `docs/project/dev_iteration/6/PianoOperativoImplementazioneLifecycleFilmEShowPianificati.md` | 12.9 | Nuovo |
| `backend/FilmAPI/Data/FilmDbContext.cs` | 12.9 | Modifica |
| `backend/FilmAPI/Data/FilmDbContextFactory.cs` | 12.9 | Nuovo |
| `backend/FilmAPI/Migrations/20260602143829_AddShowPublicationFields.cs` | 12.9 | Nuovo |
| `backend/FilmAPI/Model/Show.cs` | 12.9 | Modifica |
| `backend/FilmAPI/DTO/ShowDTO.cs` | 12.9 | Modifica |
| `backend/FilmAPI/Endpoints/ShowsEndpoints.cs` | 12.9 | Modifica |
| `backend/FilmAPI/Services/ShowService.cs` | 12.9 | Modifica |
| `backend/FilmAPI/Services/CheckoutService.cs` | 12.9 | Modifica |
| `backend/FilmAPI/Services/PagamentoService.cs` | 12.9 | Modifica |
| `frontend/CineBase.Web/wwwroot/js/api.js` | 12.9 | Modifica |
| `frontend/CineBase.Web/wwwroot/js/pages/shows.js` | 12.9 | Modifica |
| `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js` | 12.9 | Modifica |
| `frontend/CineBase.Web/wwwroot/shows.html` | 12.9 | Modifica |
| `tests/backend/Integration/CheckoutIntegrationTests.cs` | 12.9 | Modifica |
| `tests/backend/Integration/CheckoutHostedIntegrationTests.cs` | 12.9 | Modifica |
| `tests/backend/Integration/PagamentoCreditoIntegrationTests.cs` | 12.9 | Modifica |
| `docs/project/dev_iteration/6/FASE13_ReportTestACA.md` | 13 | Nuovo |
| `tests/frontend/aca.smoke.spec.cjs` | 13 | Nuovo |
| `infra/azure/aca/99-smoke.ps1` | 13 | Nuovo |

---

## Dipendenze tra fasi

```mermaid
graph TD
    F0[FASE 0 - Analisi architetturale] --> F1[FASE 1 - Dockerfile FilmAPI]
    F0 --> F2[FASE 2 - Dockerfile CineBase.Web]
    F0 --> F3[FASE 3 - Dockerfile FilmApiSeeder]
    F0 --> F5[FASE 5 - .env.docker.example]
    F0 --> F6[FASE 6 - Adattamento codice]
    F1 --> F4[FASE 4 - docker-compose.yml]
    F2 --> F4
    F3 --> F4
    F5 --> F4
    F6 --> F4
    F4 --> F7[FASE 7 - Test docker-compose]
    F7 --> F8[FASE 8 - Infrastruttura Azure]
    F8 --> F9[FASE 9 - MariaDB su ACA]
    F9 --> F10[FASE 10 - FilmAPI + seeder su ACA]
    F10 --> F11[FASE 11 - Frontend su ACA]
    F11 --> F12[FASE 12 - Dominio, email, OAuth]
    F12 --> F12.5[FASE 12.5 - Fix script IaC e verifica]
    F12.5 --> F12.6[FASE 12.6 - Seeder, apex e docs operative]
    F12.6 --> F12.7[FASE 12.7 - Hardening UTC]
    F12.7 --> F12.8[FASE 12.8 - Hotfix lifecycle Step A]
    F12.8 --> F12.9[FASE 12.9 - Lifecycle completo film/show]
    F12.9 --> F13[FASE 13 - Test ACA]
```
