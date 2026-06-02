# Tutorial Debug E Sviluppo Containerizzato Con VS Code

Data: 2026-05-30
Stato: guida operativa principale per sviluppo locale, debug e test browser dopo la FASE 7.1

---

## 1. Scopo

Questo documento è la guida operativa principale di CineBase per il lavoro locale con VS Code dopo l'introduzione del `devcontainer` condiviso, degli override `docker compose` versionati e del runner Playwright containerizzato.

L'obiettivo è spiegare in modo pratico e completo:

- come si combinano `docker compose`, `devcontainer` e task VS Code;
- cosa fa ogni container coinvolto nello sviluppo locale;
- cosa fa ogni file di configurazione realmente usato dal repository;
- quali modalità di lancio sono supportate oggi;
- come si eseguono bootstrap, debug backend, debug frontend, smoke e test browser riproducibili;
- quali operazioni quotidiane sono previste e quali invece appartengono a scenari particolari.

Questo tutorial integra in un unico flusso operativo le decisioni architetturali chiuse tra FASE 6 e FASE 7.1.

---

## 2. Relazione Con Gli Altri Documenti

Questo documento non sostituisce ogni altro materiale del repository: ne diventa però il punto di ingresso operativo principale.

| Documento | Ruolo | Quando serve davvero |
| --- | --- | --- |
| `TutorialDebugESviluppoContainerizzatoConVSCode.md` | guida operativa completa | quando serve lavorare ogni giorno su CineBase con `devcontainer`, `docker compose`, task VS Code, smoke script e test browser |
| `TutorialDockerComposeCineBase_PassoPasso.md` | lettura commentata del `docker-compose.yml` | quando serve capire il file Compose quasi riga per riga |
| `TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md` | spiegazione delle modifiche di codice e dei motivi architetturali introdotti in FASE 6 | quando serve capire perché il bootstrap oggi funziona in questo modo |
| `StudioDevContainerEWorkflowVSCode.md` | studio di fattibilità e decisioni architetturali | quando serve il contesto decisionale, non il flusso operativo |

In sintesi:

- questo documento è la guida di utilizzo;
- `TutorialDockerComposeCineBase_PassoPasso.md` è la guida di lettura del Compose;
- `TutorialFASE6_ModificheCodiceEOpzioniDockerCompose.md` è il documento di razionale tecnico.

---

## 3. Principi Architetturali Da Tenere Fissi

Il repository oggi segue questi principi, che conviene leggere come regole operative e non come preferenze stilistiche:

1. `docker compose` resta la sorgente di verità dello stack applicativo.
2. Il `devcontainer` non sostituisce lo stack applicativo: fornisce toolchain, terminale condiviso, task e debug.
3. Gli override Compose servono a cambiare topologia solo quando esiste un bisogno reale:
   - `docker-compose.no-seeder.yml` per partire senza popolamento snapshot/live;
   - `docker-compose.debug.devcontainer-backend.yml` per esporre DB e SMTP all'host durante il debug backend dal devcontainer;
   - `docker-compose.e2e.yml` per usare un browser dentro container in modo riproducibile.
4. Il browser host resta utile per debug manuale e ispezione visuale.
5. Il browser containerizzato è il percorso condiviso raccomandato per smoke e test browser riproducibili.

Il comando baseline resta questo:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

---

## 4. Topologia Complessiva

La topologia reale non è un solo container, ma una combinazione di livelli distinti.

```text
Host (Windows / macOS / Linux)
|
|-- VS Code
|   |
|   |-- Devcontainer "CineBase Dev"
|       |-- .NET SDK 10
|       |-- Node.js 20
|       |-- Docker CLI / Compose
|       |-- task e launch condivise
|
|-- Docker host / Docker Desktop
    |
    |-- Stack standard Compose
    |   |-- mariadb
    |   |-- mailpit
    |   |-- filmapi
    |   |-- seeder
    |   |-- cinebase-web
    |
    |-- Stack E2E Compose
        |-- stessi servizi applicativi dello stack standard
        |-- override URL/CORS same-site
        |-- servizio playwright nel profilo e2e
```

Questa distinzione è importante:

- il `devcontainer` è l'ambiente di sviluppo condiviso;
- i servizi applicativi continuano a vivere nello stack Compose;
- il servizio `playwright` esiste solo per i test browser automatizzati.

## 4.1 Relazione Tra Devcontainer E Stack `docker compose`

Il punto più importante da chiarire è questo: il `devcontainer` e lo stack `docker compose` non coincidono.

Il `devcontainer` crea un container di sviluppo separato, chiamato logicamente `CineBase Dev`, che fornisce:

- terminale Linux condiviso;
- SDK .NET;
- Node.js;
- Docker CLI / Compose;
- task e launch VS Code.

Lo stack applicativo viene invece creato solo quando viene eseguito `docker compose` e comprende i servizi dell'applicazione:

- `mariadb`
- `mailpit`
- `filmapi`
- `seeder`
- `cinebase-web`
- opzionalmente `playwright` nel profilo `e2e`

Quindi la relazione corretta non è:

- "il devcontainer contiene già lo stack applicativo"

ma questa:

- il devcontainer è la postazione di lavoro;
- `docker compose` è il meccanismo che crea e orchestra lo stack applicativo sul Docker host;
- il devcontainer usa il Docker host per lanciare e gestire quello stack.

In pratica:

- dal terminale del devcontainer si può eseguire `docker compose up -d --build`;
- quel comando non crea nuovi servizi dentro il devcontainer;
- quel comando crea invece i container applicativi sullo stesso Docker host già usato dal repository.

Effetto pratico:

- il devcontainer può essere chiuso senza necessariamente spegnere lo stack Compose;
- lo stack Compose può restare attivo anche se VS Code non è più aperto nel devcontainer;
- il devcontainer non è un prerequisito tecnico assoluto per usare `docker compose`.

## 4.2 Il Devcontainer È Opzionale, Non Obbligatorio

Il `devcontainer` è un valore aggiunto operativo, non una dipendenza architetturale obbligatoria del progetto.

Serve soprattutto quando si vuole:

- evitare di installare o mantenere `.NET SDK`, Node.js e tool accessori direttamente sulla macchina host;
- avere un ambiente di sviluppo condiviso e coerente tra sviluppatori;
- usare task e launch VS Code già predisposte per debug backend e frontend.

Il progetto però continua a funzionare anche senza `devcontainer`, perché lo stack applicativo resta basato su `docker compose`.

Questo significa che sono validi entrambi i modelli:

1. workflow con devcontainer:
   - VS Code apre `CineBase Dev`;
   - dal devcontainer si esegue `docker compose`;
   - eventuale debug backend/frontend avviene con le launch config versionate.
2. workflow host-only:
   - il repository resta aperto sul filesystem host;
   - i comandi `docker compose` vengono eseguiti direttamente dalla macchina host;
   - si rinuncia al vantaggio del container di sviluppo condiviso, ma non alla possibilità di usare lo stack.

Formula pratica:

- `devcontainer` = comodità, isolamento toolchain e uniformità del team;
- `docker compose` = baseline reale dell'applicazione, con o senza devcontainer.

---

## 5. Mappa Rapida Dei File Coinvolti

| File | Ruolo operativo |
| --- | --- |
| `.devcontainer/devcontainer.json` | definisce l'ambiente di sviluppo condiviso aperto da VS Code nel container |
| `.vscode/extensions.json` | raccomanda le estensioni necessarie o utili al workflow |
| `.vscode/tasks.json` | centralizza build, test, bootstrap Compose, smoke e preparazione del debug |
| `.vscode/launch.json` | definisce i due flussi di debug supportati dal devcontainer |
| `docker-compose.yml` | baseline dello stack locale reale |
| `docker-compose.no-seeder.yml` | override per partire senza job `seeder` |
| `docker-compose.debug.devcontainer-backend.yml` | override per esporre MariaDB e SMTP all'host durante il debug backend |
| `docker-compose.e2e.yml` | override per topologia browser-in-container e servizio `playwright` |
| `.env.docker.example` | baseline Docker committata, realmente eseguibile |
| `.env.docker` | override locale opzionale non tracciato |
| `tests/frontend/Dockerfile` | immagine versionata del runner Playwright |
| `tests/frontend/playwright.config.cjs` | configurazione Playwright per modalità locale o server esterno |
| `tests/frontend/validate-browser-audit-matrix.cjs` | guardrail di copertura della matrice browser |
| `scripts/docker/compose-smoke.sh` | smoke end-to-end Bash con porte isolate e report markdown |
| `.dockerignore` | filtra il build context e riapre solo gli input necessari al runner E2E |

---

## 6. Cosa Fa Ogni Container E Ogni Servizio

### 6.1 Vista sintetica

| Servizio o container | Dove è definito | Porte host | Persistenza | Ruolo reale |
| --- | --- | --- | --- | --- |
| `mariadb` | `docker-compose.yml` | nessuna nello stack standard; `3307` solo nell'override debug backend | volume `mariadb-data` | database locale persistente |
| `mailpit` | `docker-compose.yml` | `8025` per UI; `1025` solo nell'override debug backend | nessuna | catcher email locale e SMTP di sviluppo |
| `filmapi` | `docker-compose.yml` | `5000` | volume `media-uploads` per le copertine | backend pubblico locale, bootstrap DB, API, auth, media |
| `seeder` | `docker-compose.yml` | nessuna | nessuna | job one-shot snapshot/live che popola il catalogo |
| `cinebase-web` | `docker-compose.yml` | `5001` | nessuna | frontend pubblico locale con `runtime-config.js` dinamico |
| `playwright` | `docker-compose.e2e.yml` | nessuna | bind mount sugli artefatti `test-results` | runner browser containerizzato per smoke e suite E2E |
| `CineBase Dev` | `.devcontainer/devcontainer.json` | forward delle porte 5000, 5001, 8025, 3307, 1025 | cache NuGet/npm su volumi dedicati | toolchain condivisa per sviluppo e debug |

### 6.2 `mariadb`

`mariadb` è il database persistente dello stack locale.

Caratteristiche principali:

- usa immagine `mariadb:10.11`;
- salva i dati nel volume named `mariadb-data`;
- nello stack standard non espone alcuna porta verso l'host;
- viene esposto su `3307` solo quando serve il debug backend dal devcontainer.

Effetto pratico:

- lo stack standard è più vicino a una topologia reale, perché il DB non è pubblico sull'host;
- durante il debug backend dal devcontainer si rende però necessario esporre MariaDB, perché il processo `FilmAPI.dll` gira nel devcontainer e non nel container `filmapi`.

### 6.3 `mailpit`

`mailpit` è il catcher email locale.

Caratteristiche principali:

- espone sempre la UI web su `http://localhost:8025` nello stack standard;
- nello stack standard non espone la porta SMTP verso l'host;
- l'override `docker-compose.debug.devcontainer-backend.yml` espone `1025:1025` per consentire al backend avviato dal devcontainer di inviare email verso `host.docker.internal:1025`.

Effetto pratico:

- nello stack standard le email restano intra-stack, con `filmapi` che parla a `mailpit` direttamente via rete Docker;
- nel debug backend dal devcontainer si passa invece dall'host Docker, quindi serve la porta `1025` pubblicata.

### 6.4 `filmapi`

`filmapi` è il perno dello stack locale.

Caratteristiche principali:

- viene buildato da `backend/FilmAPI/Dockerfile`;
- espone `8080` nel container e `5000` sull'host;
- usa il probe `GET /api/health/ready`;
- monta `media-uploads` in `/app/wwwroot/media/covers`;
- esegue bootstrap reale del DB e seed minimo prima di diventare `ready`.

Effetto pratico:

- il backend può partire su database vuoto;
- il job `seeder` non deve più precederlo;
- i media caricati restano disponibili anche dopo il restart del container backend.

### 6.5 `seeder`

`seeder` è un job one-shot, non un servizio long-running.

Caratteristiche principali:

- viene buildato da `backend/scripts/FilmApiSeeder/Dockerfile`;
- dipende da `mariadb` healthy e `filmapi` healthy;
- in baseline usa `SEED_SOURCE_MODE=snapshot`;
- termina una volta completato il popolamento del catalogo.

Effetto pratico:

- `docker compose ps --all` mostrerà spesso `seeder` in `Exited (0)`;
- questo stato è corretto e indica completamento del job, non errore.

### 6.6 `cinebase-web`

`cinebase-web` è il frontend pubblico locale.

Caratteristiche principali:

- viene buildato da `frontend/CineBase.Web/Dockerfile`;
- espone `8080` nel container e `5001` sull'host;
- usa il probe `GET /healthz`;
- dipende da `filmapi` healthy e, nella topologia standard, dal completamento del `seeder`.

Effetto pratico:

- il frontend standard parte solo quando il backend è pronto e il catalogo è disponibile;
- con l'override `docker-compose.no-seeder.yml` questa dipendenza diventa non obbligatoria.

### 6.7 `playwright`

`playwright` non fa parte del percorso umano standard di sviluppo. Esiste per test browser riproducibili.

Caratteristiche principali:

- è definito solo in `docker-compose.e2e.yml`;
- vive sotto il profilo `e2e`;
- usa `tests/frontend/Dockerfile`;
- monta gli artefatti nel workspace host;
- usa URL same-site `app.cinebase.test` e `api.cinebase.test`.

Effetto pratico:

- non dipende da Edge o Chrome installati sulla macchina locale;
- evita i problemi di cookie `SameSite=Strict` che si presenterebbero con host cross-site casuali.

### 6.8 `CineBase Dev` (devcontainer)

Il devcontainer non sostituisce alcun servizio applicativo.

Fornisce invece:

- `.NET SDK 10`;
- `Node.js 20`;
- Docker CLI / Compose via Docker-outside-of-Docker;
- cache NuGet e npm persistenti;
- terminale Linux coerente per il team;
- configurazione VS Code condivisa.

Effetto pratico:

- il lavoro quotidiano avviene nel devcontainer;
- lo stack applicativo continua però a partire tramite `docker compose`.

---

## 7. Cosa Fa Ogni File Di Configurazione

## 7.1 `.devcontainer/devcontainer.json`

Questo file definisce il container di sviluppo condiviso aperto da VS Code.

### Scelte principali

- `image: mcr.microsoft.com/dotnet/sdk:10.0`
  - il devcontainer parte da un'immagine SDK .NET già pronta;
- feature `common-utils`
  - fornisce utilità Linux standard e l'utente `vscode` coerente con l'ecosistema Dev Containers;
- feature `node:20`
  - installa `Node.js 20`, necessario per build asset e test frontend;
- feature `docker-outside-of-docker`
  - rende disponibile `docker compose` dentro il devcontainer parlando con il Docker host, senza Docker-in-Docker.

### Montaggi e cache

- `cinebase-devcontainer-nuget` -> `/var/cache/devcontainer/nuget-packages`
- `cinebase-devcontainer-npm` -> `/var/cache/devcontainer/npm-cache`

Questi volumi evitano reinstallazioni complete a ogni rebuild del devcontainer.

### Variabili di ambiente importanti

- `DOTNET_CLI_HOME=/home/vscode`
- `NUGET_PACKAGES=/var/cache/devcontainer/nuget-packages`
- `npm_config_cache=/var/cache/devcontainer/npm-cache`
- `LOCAL_WORKSPACE_FOLDER=${localWorkspaceFolder}`

L'ultima è importante perché viene usata dall'override E2E per montare `frontend/CineBase.Web/test-results` sul filesystem host.

### Porte forwardate

- `5000` -> FilmAPI
- `5001` -> CineBase.Web
- `8025` -> Mailpit UI
- `3307` -> MariaDB esposto solo nel debug backend
- `1025` -> SMTP Mailpit esposto solo nel debug backend

### Lifecycle commands

`onCreateCommand` e `postStartCommand` fanno due cose:

- creano e correggono ownership delle cache;
- aggiungono `git safe.directory /workspaces/CineBase`.

`postCreateCommand` fa invece:

```bash
dotnet restore CineBase.slnx && npm ci --prefix frontend/CineBase.Web
```

Effetto pratico:

- al primo avvio il devcontainer prepara già soluzione .NET e dipendenze frontend;
- a ogni restart ripristina ownership e configurazione Git sicure.

## 7.2 `.vscode/extensions.json`

Le estensioni raccomandate sono versionate per allineare l'ambiente del team.

| Estensione | Ruolo |
| --- | --- |
| `ms-vscode-remote.remote-containers` | apertura del repository nel devcontainer |
| `ms-azuretools.vscode-docker` | supporto Docker e Compose da VS Code |
| `ms-dotnettools.csdevkit` | tooling principale .NET |
| `ms-dotnettools.csharp` | debugger C# e supporto CoreCLR |
| `ms-playwright.playwright` | supporto Playwright |
| `ms-vscode.powershell` | esecuzione e lettura degli script PowerShell |
| `bradlc.vscode-tailwindcss` | supporto CSS/Tailwind sul frontend |

## 7.3 `.vscode/tasks.json`

Le task condivise fanno da ponte tra editor e comandi reali.

### Task di build e test

| Task | Comando reale | Scopo |
| --- | --- | --- |
| `Backend: Build` | `dotnet build backend/FilmAPI/FilmAPI.csproj --no-restore` | build backend |
| `Backend: Test` | `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` | suite backend |
| `Frontend: Build` | `dotnet build frontend/CineBase.Web/CineBase.Web.csproj --no-restore` | build frontend ASP.NET |
| `Frontend: Build assets` | `npm --prefix frontend/CineBase.Web run build:assets` | build CSS/vendor frontend |
| `Frontend: Browser matrix` | `npm --prefix frontend/CineBase.Web run test:browser:matrix` | validazione matrice browser |

### Task Compose standard e override

| Task | Comando reale | Scopo |
| --- | --- | --- |
| `Compose: Up (standard)` | `docker compose --env-file .env.docker.example up -d --build` | stack standard con seeder |
| `Compose: Up (no seeder)` | `docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file .env.docker.example up -d --build` | stack senza popolamento snapshot/live |
| `Compose: Up (backend debug in devcontainer)` | `docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file .env.docker.example up -d --build` | stack con DB e SMTP esposti all'host |
| `Compose: Up (E2E stack)` | `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example up -d --build` | stack pronto per browser containerizzato |
| `Compose: Stop FilmAPI` | stop del servizio `filmapi` sulla topologia debug backend | libera la porta `5000` per il processo avviato dal debugger |
| `Compose: Start FilmAPI` | start del servizio `filmapi` sulla topologia debug backend | ripristina lo stack standard dopo il debug backend |
| `Compose: Stop CineBase.Web` | stop del servizio `cinebase-web` nello stack standard | libera la porta `5001` per il frontend avviato dal debugger |
| `Compose: Start CineBase.Web` | start del servizio `cinebase-web` nello stack standard | ripristina il frontend containerizzato dopo il debug frontend |
| `Compose: Down (standard)` | `docker compose --env-file .env.docker.example down --remove-orphans` | stop pulito dello stack standard |
| `Compose: Down (E2E stack)` | `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example down --remove-orphans` | stop dello stack E2E |

### Task composte per il debug

| Task | Catena interna | Scopo |
| --- | --- | --- |
| `Compose: Prepare backend debug (devcontainer)` | `Compose: Up (backend debug in devcontainer)` -> `Compose: Stop FilmAPI` | prepara lo stack per il debug backend |
| `Compose: Prepare frontend debug (devcontainer)` | `Compose: Up (standard)` -> `Compose: Stop CineBase.Web` | prepara lo stack per il debug frontend |
| `Backend: Prepare debug in devcontainer` | `Backend: Build` -> `Compose: Prepare backend debug (devcontainer)` | build + topologia debug backend |
| `Frontend: Prepare debug in devcontainer` | `Frontend: Build assets` -> `Frontend: Build` -> `Compose: Prepare frontend debug (devcontainer)` | build asset + build frontend + topologia debug frontend |

### Task browser e smoke

| Task | Comando reale | Scopo |
| --- | --- | --- |
| `Playwright: Compose smoke (container)` | `docker compose ... --profile e2e run --rm --build playwright` | smoke browser containerizzato |
| `Playwright: Browser suite (container)` | `docker compose ... --profile e2e run --rm --build playwright test -c playwright.config.cjs browser-audit.spec.cjs` | suite browser completa nel runner containerizzato |
| `Compose smoke: Bash` | `bash scripts/docker/compose-smoke.sh` | smoke end-to-end completo FASE 7 |

Effetto pratico:

- le task rendono ripetibili flussi che altrimenti sarebbero facili da eseguire in modo incoerente;
- il team lavora sugli stessi nomi operativi e sugli stessi parametri.

## 7.4 `.vscode/launch.json`

Il file espone due sole launch config condivise, che corrispondono ai due scenari di debug realmente supportati.

### `Backend: Debug in devcontainer`

Questa launch config:

- esegue `Backend: Prepare debug in devcontainer` come `preLaunchTask`;
- al termine del debug riavvia il container backend con `Compose: Start FilmAPI`;
- lancia `FilmAPI.dll` dal devcontainer con env di sviluppo mirate.

Le env più importanti sono:

- `ASPNETCORE_URLS=http://0.0.0.0:5000`
- `DB_HOST=host.docker.internal`
- `DB_PORT=3307`
- `SMTP_HOST=host.docker.internal`
- `SMTP_PORT=1025`
- `FRONTEND_PUBLIC_BASE_URL=http://localhost:5001`
- `CORS_ALLOWED_ORIGINS=http://localhost:5001,http://127.0.0.1:5001`

Queste variabili fanno sì che il processo backend lanciato nel devcontainer usi i servizi Docker già avviati sull'host.

### `Frontend: Debug in devcontainer`

Questa launch config:

- esegue `Frontend: Prepare debug in devcontainer` come `preLaunchTask`;
- al termine del debug riavvia il container frontend con `Compose: Start CineBase.Web`;
- lancia `CineBase.Web.dll` dal devcontainer su `5001`.

Le env più importanti sono:

- `ASPNETCORE_URLS=http://0.0.0.0:5001`
- `API_BASE_URL=http://localhost:5000/api`
- `MEDIA_BASE_URL=http://localhost:5000/media`
- `DEPLOYMENT_MODE=direct-backend`

Effetto pratico:

- il frontend gira dal devcontainer;
- backend, DB e mail restano nello stack Compose standard.

## 7.5 `docker-compose.yml`

Questo è il file base dello stack locale reale.

Definisce:

- `mariadb`
- `mailpit`
- `filmapi`
- `seeder`
- `cinebase-web`

Caratteristiche operative principali:

- `filmapi` usa `/api/health/ready` come probe reale di readiness;
- `cinebase-web` usa `/healthz`;
- `seeder` parte dopo backend healthy;
- il frontend parte dopo backend healthy e dopo completamento del `seeder`;
- `media-uploads` persiste le copertine;
- `.env.docker.example` corrisponde alla baseline verificata di questo file.

## 7.6 `docker-compose.no-seeder.yml`

Questo override non crea un secondo stack: modifica il comportamento della baseline.

Fa due cose:

- sposta `seeder` nel profilo `with-seeder`;
- rende opzionale per il frontend la dipendenza dal completamento del one-shot.

Effetto pratico:

- senza `--profile with-seeder`, il popolamento snapshot/live non parte;
- il frontend può comunque avviarsi.

## 7.7 `docker-compose.debug.devcontainer-backend.yml`

Questo override serve solo al debug backend dal devcontainer.

Fa una sola cosa, ma molto importante:

- espone `mariadb` su `3307`;
- espone `mailpit` SMTP su `1025`.

Non cambia la logica applicativa: cambia solo i punti di accesso necessari a un processo backend che gira fuori dal container `filmapi`.

## 7.8 `docker-compose.e2e.yml`

Questo override prepara lo stack per un browser che gira dentro container.

Fa quattro cose operative importanti:

1. cambia `FRONTEND_PUBLIC_BASE_URL` del backend in `http://app.cinebase.test:8080`;
2. cambia `API_BASE_URL` e `MEDIA_BASE_URL` del frontend verso `http://api.cinebase.test:8080/...`;
3. aggiunge alias di rete same-site:
   - `app.cinebase.test`
   - `api.cinebase.test`
4. introduce il servizio `playwright` nel profilo `e2e`.

Punto importante:

- `Compose: Up (E2E stack)` non attiva il profilo `e2e`, quindi prepara lo stack ma non avvia il runner `playwright`;
- il runner parte solo con `--profile e2e run --rm --build playwright`.

## 7.9 `.env.docker.example` E `.env.docker`

`.env.docker.example` è la baseline Docker committata e realmente eseguibile.

Contiene gruppi di variabili per:

- porte pubbliche;
- MariaDB;
- JWT e bootstrap backend;
- URL/CORS e `runtime-config.js`;
- parametri applicativi principali;
- seeder snapshot/live;
- email locale su `mailpit`;
- OAuth Google/Microsoft opzionali;
- Stripe opzionale.

`.env.docker` è invece il file locale non tracciato da usare solo per override reali, ad esempio:

- SMTP reale;
- OAuth reale;
- `TMDB_BEARER_TOKEN`;
- porte diverse o credenziali locali.

Ordine corretto di precedenza quando serve un override locale:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

## 7.10 `tests/frontend/Dockerfile`, `playwright.config.cjs` E `.dockerignore`

Questi file definiscono il runner browser condiviso.

### `tests/frontend/Dockerfile`

Fa questo:

- parte da `mcr.microsoft.com/playwright:v1.60.0-noble`;
- installa le dipendenze npm del frontend;
- copia le spec Playwright e la fixture upload;
- usa come `ENTRYPOINT` il binario `playwright` locale del workspace;
- ha come `CMD` di default lo smoke `docker-compose.smoke.spec.cjs`.

### `tests/frontend/playwright.config.cjs`

Supporta due modalità:

- modalità locale: se `CINEBASE_USE_EXTERNAL_SERVER` non è `true`, Playwright avvia localmente `CineBase.Web` con `dotnet run`;
- modalità stack esterno: se `CINEBASE_USE_EXTERNAL_SERVER=true`, Playwright punta allo stack già avviato da Compose.

Variabili importanti:

- `CINEBASE_PLAYWRIGHT_BASE_URL`
- `CINEBASE_PLAYWRIGHT_API_ORIGIN`
- `CINEBASE_PLAYWRIGHT_OUTPUT_DIR`
- `CINEBASE_USE_EXTERNAL_SERVER`
- `CINEBASE_PLAYWRIGHT_EXECUTABLE_PATH`

### `.dockerignore`

`.dockerignore` continua a escludere quasi tutto il rumore di repository, ma riapre esplicitamente:

- `tests/frontend/**`
- la fixture upload usata dai test browser

Questo è necessario perché il build context del runner Playwright parte dalla root del repository.

## 7.11 `scripts/docker/compose-smoke.sh`

Questo script esegue lo smoke FASE 7 completo.

Invece di affidarsi a porte fisse e a browser host, lo script:

- scelgono porte host libere;
- generano un env file temporaneo derivato da `.env.docker.example`;
- avviano lo stack con `docker-compose.yml` + `docker-compose.e2e.yml`;
- eseguono verifiche API, UI, Mailpit, media persistenti e reseed;
- lanciano lo smoke browser nel container `playwright`;
- rigenerano il report markdown finale.

I parametri supportati vengono documentati in dettaglio nella sezione 14.

---

## 8. Prerequisiti Reali

## 8.1 Host

Lavorare correttamente con questa guida richiede:

- Docker Desktop o Docker Engine funzionante;
- VS Code;
- estensione `Dev Containers` installata;
- repository locale disponibile;
- spazio sufficiente per immagini Docker, cache npm/NuGet e volumi del DB.

## 8.2 Windows

Su Windows conviene che siano veri questi punti:

- Docker Desktop usa engine Linux;
- se è presente WSL, l'integrazione Docker con WSL è attiva;
- VS Code apre il repository in un percorso locale stabile.

## 8.3 File locali opzionali

Non è obbligatorio creare `.env.docker`.

La baseline verificata del progetto usa direttamente:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

`.env.docker` serve solo quando esiste un override reale da applicare.

---

## 9. Apertura Del Repository Nel Devcontainer Passo Per Passo

## 9.1 Apertura iniziale

Il flusso corretto è questo:

1. si apre il repository in VS Code sul filesystem host;
2. si verifica che Docker sia disponibile;
3. si esegue il comando `Dev Containers: Reopen in Container`;
4. si attende la build del devcontainer;
5. si lascia completare `onCreateCommand`, `postCreateCommand` e `postStartCommand`.

## 9.2 Cosa succede al primo avvio

Durante il primo avvio il devcontainer:

- crea e corregge ownership delle cache NuGet e npm;
- configura `git safe.directory`;
- esegue `dotnet restore CineBase.slnx`;
- esegue `npm ci --prefix frontend/CineBase.Web`.

Punto importante:

- il devcontainer non esegue automaticamente `docker compose up -d --build` durante l'apertura;
- in `.devcontainer/devcontainer.json` non esiste un lifecycle command che avvii l'intero stack applicativo;
- l'apertura del devcontainer prepara la toolchain, ma non accende da sola `mariadb`, `filmapi`, `cinebase-web` o gli altri servizi.

## 9.3 Verifiche minime consigliate

Nel terminale del devcontainer conviene eseguire:

```bash
dotnet --info
node --version
docker compose version
git rev-parse --show-toplevel
```

Risultato atteso:

- SDK .NET `10.x`;
- Node.js `20.x`;
- `docker compose` disponibile;
- repository risolto come `/workspaces/CineBase`.

## 9.4 Come parte davvero lo stack applicativo

Lo stack applicativo può partire in tre modi distinti.

### Modalità 1: comando manuale dal terminale del devcontainer

Esempio:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

Questo è il caso più semplice:

- il comando viene lanciato dal terminale del devcontainer;
- Docker CLI parla con il Docker host;
- i container applicativi vengono creati sul Docker host, non dentro il devcontainer.

### Modalità 2: task VS Code versionate

Le task `.vscode/tasks.json` possono avviare lo stack senza che il comando venga digitato a mano.

Esempi:

- `Compose: Up (standard)`
- `Compose: Up (no seeder)`
- `Compose: Up (E2E stack)`
- `Compose: Up (backend debug in devcontainer)`

In questo caso l'avvio non è automatico all'apertura del devcontainer, ma è comunque codificato nel repository e richiamabile da VS Code.

### Modalità 3: launch config di debug

Le launch config possono avviare indirettamente lo stack tramite `preLaunchTask`.

Esempi:

- `Backend: Debug in devcontainer`
- `Frontend: Debug in devcontainer`

In questo caso VS Code non esegue un semplice debug isolato del processo applicativo, ma prima prepara la topologia corretta usando le task versionate.

Riassunto corretto:

- apertura del devcontainer: non avvia automaticamente lo stack Compose;
- task e launch VS Code: possono avviarlo in modo guidato;
- terminale del devcontainer: può avviarlo su comando esplicito;
- terminale host: può fare esattamente la stessa cosa senza passare dal devcontainer.

---

## 10. Tutte Le Modalità Di Lancio Supportate

## 10.1 Vista d'insieme

| Modalità | File compose | File env | Profili | Quando ha senso |
| --- | --- | --- | --- | --- |
| workflow host-only standard | `docker-compose.yml` | `.env.docker.example` oppure fallback inline | nessuno | quando non si vuole usare il devcontainer e si accetta di lavorare direttamente dalla macchina host |
| avvio rapido con fallback inline | `docker-compose.yml` | nessuno esplicito | nessuno | bootstrap veloce non documentale |
| baseline committata | `docker-compose.yml` | `.env.docker.example` | nessuno | percorso standard raccomandato |
| baseline + override locale | `docker-compose.yml` | `.env.docker.example` + `.env.docker` | nessuno | OAuth, SMTP reale, TMDB, porte diverse |
| modalità no-seeder | `docker-compose.yml` + `docker-compose.no-seeder.yml` | `.env.docker.example` o anche `.env.docker` | di default nessuno | debug bootstrap, auth, email, empty states |
| no-seeder con seeder riabilitato | `docker-compose.yml` + `docker-compose.no-seeder.yml` | come sopra | `with-seeder` | quando si vuole tenere l'override ma riattivare il job |
| debug backend dal devcontainer | `docker-compose.yml` + `docker-compose.debug.devcontainer-backend.yml` | `.env.docker.example` | nessuno | breakpoint backend dal devcontainer |
| stack pronto per E2E | `docker-compose.yml` + `docker-compose.e2e.yml` | `.env.docker.example` | nessuno | preparazione topologia browser-in-container |
| esecuzione runner Playwright | `docker-compose.yml` + `docker-compose.e2e.yml` | `.env.docker.example` | `e2e` | smoke o suite browser containerizzata |
| smoke completo FASE 7 | script PowerShell o Bash | `.env.docker.example` derivato e fuso con porte isolate | `e2e` internamente | simulazione clone-and-run riproducibile |

## 10.1.1 Workflow host-only: supportato ma meno guidato

Il repository continua a funzionare anche senza `devcontainer`.

Questo significa che dalla macchina host si possono eseguire direttamente comandi come:

```bash
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" ps --all
docker compose --env-file ".env.docker.example" logs -f filmapi seeder cinebase-web
```

Questo workflow è corretto e supportato.

La differenza rispetto al devcontainer è operativa, non architetturale:

- con il devcontainer si ottiene una toolchain condivisa e isolata dall'host;
- senza devcontainer si lavora direttamente sulla macchina host;
- in entrambi i casi, la baseline dell'applicazione resta comunque `docker compose`.

In pratica il devcontainer è un "di più" utile quando si vuole evitare di sporcare l'host o quando si vuole lavorare in un ambiente più uniforme, ma non è il motore che rende possibile lo stack applicativo.

## 10.2 Avvio rapido con fallback inline

Comando:

```bash
docker compose up -d --build
```

Questa modalità:

- usa i fallback `${VAR:-default}` già presenti nel `docker-compose.yml`;
- è comoda per un bootstrap veloce;
- non rende però esplicito che si sta usando la baseline committata.

Quando ha senso:

- prove rapide personali;
- contesti in cui la tracciabilità della baseline usata conta poco.

## 10.3 Baseline committata ufficiale

Comando:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

Questa è la modalità raccomandata per:

- onboarding;
- tutorial;
- verifiche riproducibili;
- troubleshooting iniziale;
- lavoro quotidiano standard.

Con la baseline attuale verificata, questo comando produce anche questi comportamenti operativi importanti:

- il catalogo snapshot arriva già pronto con poster locali sotto `/media/posters/snapshot/...` e trailer esterni reali, senza dipendere da `TMDB_BEARER_TOKEN` durante il bootstrap;
- se le variabili `STRIPE_*` restano vuote nella baseline, il backend espone `stripeCheckoutEnabled=false` tramite `/api/config/frontend` ma lo stack continua comunque ad avviarsi correttamente;
- la pagina `/prenotazione/pagamento/{orderId}` mostra l'avviso `#stripe-disabled-notice`, disabilita le opzioni carta e misto e degrada in modo sicuro verso il solo credito quando disponibile, senza mostrare stack trace raw;
- la pagina `/admin/rimborsi/revisioni` resta consultabile anche senza Stripe, mostra `#refund-stripe-disabled-notice` e blocca solo le decisioni che richiedono davvero l'integrazione Stripe;
- la home pubblica mantiene il layer blur animato `.animate-cinematic-pan` nella hero principale, oggi coperto anche dallo smoke browser contro stack Compose reale.

## 10.4 Baseline committata con override locale

Comando:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Questa modalità serve quando lo sviluppatore deve sovrascrivere solo alcune variabili, per esempio:

- SMTP reale;
- OAuth reale;
- chiavi Stripe reali;
- `TMDB_BEARER_TOKEN`;
- porte diverse.

Nel caso di `TMDB_BEARER_TOKEN`, la baseline `docker compose --env-file ".env.docker.example" up -d --build` non lo usa durante il bootstrap standard: serve solo per import TMDB manuali o per la manutenzione separata di `--refresh-snapshot`.

Nel caso di Stripe, l'override locale è il punto corretto in cui impostare `STRIPE_SECRET_API_KEY` oppure `STRIPE_API_KEY`, insieme a `STRIPE_PUBLISHABLE_API_KEY` oppure `STRIPE_PUBLISHABLE_KEY`.

Punto importante:

- `stripeCheckoutEnabled` diventa `true` solo quando il backend rileva sia una chiave secret sia una chiave publishable valide;
- se manca una delle due, la baseline resta volutamente in modalità Stripe disabilitato, con bootstrap funzionante ma UX degradata in modo esplicito sulle pagine di pagamento e revisione rimborsi.

## 10.5 Modalità `no-seeder`

Comando:

```bash
docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file ".env.docker.example" up -d --build
```

Effetto pratico:

- `seeder` non parte automaticamente;
- il backend continua a fare bootstrap minimo;
- il frontend può partire anche senza completamento del one-shot;
- il catalogo può restare vuoto.

Quando ha senso:

- debug auth;
- debug OAuth;
- debug email;
- verifica empty states;
- diagnosi rapida del bootstrap backend senza catalogo snapshot.

## 10.6 Modalità `no-seeder` con profilo `with-seeder`

Comando:

```bash
docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file ".env.docker.example" --profile with-seeder up -d --build
```

Questo scenario è meno comune ma pienamente supportato.

Serve quando si vuole mantenere caricato l'override `no-seeder` ma riabilitare esplicitamente il servizio `seeder` tramite profilo.

## 10.7 Topologia per debug backend dal devcontainer

Comando:

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" up -d --build
```

Effetto pratico:

- `mariadb` è raggiungibile su `localhost:3307`;
- `mailpit` SMTP è raggiungibile su `localhost:1025`;
- il debugger può lanciare il backend dal devcontainer usando servizi Compose già vivi.

## 10.8 Topologia pronta per E2E browser containerizzato

Comando:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" up -d --build
```

Punto importante:

- questo comando prepara `filmapi` e `cinebase-web` con gli URL same-site e gli alias di rete corretti;
- non avvia ancora `playwright`, perché quel servizio vive nel profilo `e2e`.

## 10.9 Avvio del runner Playwright

Comando:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright
```

Questo è lo smoke browser containerizzato condiviso.

## 10.10 Suite browser completa nel runner containerizzato

Comando:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright test -c playwright.config.cjs browser-audit.spec.cjs
```

Questa modalità usa lo stesso runner, ma sostituisce il `CMD` di default con la suite browser principale.

## 10.11 Smoke FASE 7 via Bash

Comando:

```bash
bash scripts/docker/compose-smoke.sh
```

Lo script richiede `bash`, `node`, `curl`, `git` e `docker` nel `PATH`.

---

## 11. Operazioni Quotidiane Sullo Stack Standard

## 11.1 Verifica della configurazione risolta

Prima dell'avvio conviene spesso controllare la configurazione finale di Compose.

Stack standard:

```bash
docker compose --env-file ".env.docker.example" config
```

Stack con override locale:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" config
```

Stack E2E:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" config
```

## 11.2 Avvio dello stack standard

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

## 11.2.1 Dove aprire il browser dopo `up`

Dopo che `docker compose --env-file ".env.docker.example" up -d --build` ha completato il bootstrap, il browser umano va aperto sull'host a questo URL:

- `http://localhost:5001/` per il frontend pubblico CineBase

URL utili aggiuntivi:

- `http://localhost:5000/` per il backend pubblico locale
- `http://localhost:5000/api/health/ready` per la readiness API
- `http://localhost:5001/healthz` per la readiness frontend
- `http://localhost:8025/` per la UI di Mailpit

Punto importante:

- `http://localhost:8080/` non e' l'URL giusto da aprire sull'host;
- `8080` e' la porta interna dei container `filmapi` e `cinebase-web`;
- nello stack standard le porte pubblicate sull'host sono `5000` per `filmapi` e `5001` per `cinebase-web`.

## 11.3 Controllo stato servizi

Per i servizi attivi:

```bash
docker compose --env-file ".env.docker.example" ps
```

Per includere anche il job `seeder` terminato:

```bash
docker compose --env-file ".env.docker.example" ps --all
```

Stato atteso tipico:

- `mariadb`, `mailpit`, `filmapi`, `cinebase-web` attivi;
- `seeder` in `Exited (0)`.

## 11.4 Lettura log

```bash
docker compose --env-file ".env.docker.example" logs -f filmapi seeder cinebase-web
```

Questo è il comando più utile quando serve capire:

- se il backend è diventato `ready`;
- se il `seeder` ha popolato il catalogo;
- se il frontend ha completato l'avvio.

## 11.5 Health check e controlli rapidi

```bash
curl -i http://localhost:5000/api/health/ready
curl -i http://localhost:5001/healthz
curl -s http://localhost:5001/js/runtime-config.js
curl -s http://localhost:5000/api/auth/external/providers
curl -s http://localhost:5000/api/films
```

Risultato atteso in baseline:

- `/api/health/ready` -> `200 OK`;
- `/healthz` -> `200 OK`;
- `runtime-config.js` coerente con `API_BASE_URL=http://localhost:5000/api`;
- `/api/auth/external/providers` -> `[]` se OAuth non è configurato;
- `/api/films` -> catalogo non vuoto nello stack standard con seeder attivo.

Nota importante sulla baseline `snapshot`:

- il catalogo snapshot committato congela anche `posterFullUrl` locali e `trailerUrl` reali;
- le copertine baseline vengono servite come file statici dal backend sotto `/media/posters/snapshot/...`;
- il fallback `/media/defaults/cover-default.jpg` resta solo una rete di sicurezza se un record runtime non ha una cover valida;
- la manutenzione del dataset offline non avviene durante `docker compose up -d --build`: si esegue separatamente con `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot`, usando `TMDB_BEARER_TOKEN`, che rigenera `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json` e `backend/FilmAPI/wwwroot/media/posters/snapshot/`.

## 11.6 Stop pulito senza distruggere volumi

```bash
docker compose --env-file ".env.docker.example" down --remove-orphans
```

## 11.7 Reset completo dei volumi

```bash
docker compose --env-file ".env.docker.example" down -v --remove-orphans
```

Questa modalità distrugge anche:

- `mariadb-data`;
- `media-uploads`.

## 11.8 Restart del solo backend

```bash
docker compose --env-file ".env.docker.example" restart filmapi
```

Questo comando è utile per verificare persistenza media o rilettura di alcune env in contesti di test locali.

## 11.9 Operazioni sul seeder

Il seeder (`FilmApiSeeder`) supporta diverse modalità operative, tutte eseguibili tramite `docker compose run` senza ricostruire l'intero stack.

### 11.9.1 Reset della sola programmazione

```bash
docker compose --env-file ".env.docker.example" run --rm seeder --reset-shows --force
```

Elimina show, ordini, biglietti e dati ticketing. **Preserva** film, registi, cinema, sale, posti, utenti e dati auth. Rigenera la programmazione per 28 giorni da oggi.

### 11.9.2 Reset completo

```bash
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force
```

Elimina tutto tranne utenti e dati auth, poi riseeda da zero. Equivalente a un "factory reset" del catalogo.

### 11.9.3 Append non distruttivo

```bash
# Auto-detect: trova l'ultimo show e aggiunge 28 giorni
docker compose --env-file ".env.docker.example" run --rm seeder --append-schedule

# 3 settimane esplicite
docker compose --env-file ".env.docker.example" run --rm seeder --append-schedule --weeks 3

# Da data specifica per 30 giorni
docker compose --env-file ".env.docker.example" run --rm seeder --append-schedule --start-date 2026-08-01 --days 30

# Con TMDB per arricchimento (se riserva offline esaurita)
docker compose --env-file ".env.docker.example" --env-file ".env.docker" run --rm seeder --append-schedule --weeks 4
```

Aggiunge programmazione senza cancellare dati esistenti. I film `InArrivo` vengono graduati a `InCartellone` e nuovi `InArrivo` vengono selezionati dalla riserva. Se la riserva offline (80 film snapshot) è esaurita, il seeder tenta il recupero da TMDB.

Gli show per film `InArrivo` vengono creati con `IsPublished = false` e `PublishAtUtc = DataRilascio`; il `CatalogLifecycleService` del backend li auto-pubblica alla data di rilascio. Dopo la graduation, i nuovi show nel periodo append vengono creati con `IsPublished = true`.

La generazione show usa un algoritmo dinamico basato sulla durata reale del film, non più slot fissi. I parametri di scheduling sono configurabili via env var:

| Variabile | Default | Descrizione |
|---|---|---|
| `SHOW_PRESHOW_MINUTES` | `15` | Minuti pre-show (pubblicità/trailer) prima del film |
| `SHOW_INTERVAL_MINUTES` | `15` | Minuti di intervallo (pausa tra primo e secondo tempo) |
| `SHOW_TURNAROUND_MINUTES` | `30` | Minuti di buffer pulizia sala tra show successivi |

La durata lorda di pianificazione = `durata_film + preshow + interval`, con `turnaround` come buffer tra uno show e il successivo. `DurataMinutiSnapshot` persiste la durata TMDB reale a fini di consultazione.

### 11.9.4 Seed da data personalizzata

```bash
# Reset completo con partenza dal 1° luglio per 14 giorni
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force --start-date 2026-07-01 --days 14

# Seed standard da data specifica (senza reset)
docker compose --env-file ".env.docker.example" run --rm seeder --start-date 2026-09-01 --days 21
```

`--start-date` funziona con tutte le modalità (default, `--reset-shows`, `--reset-all`, `--append-schedule`).

### 11.9.5 Controllo durata

```bash
# 14 giorni invece dei 28 di default
docker compose --env-file ".env.docker.example" run --rm seeder --days 14

# 6 settimane (42 giorni)
docker compose --env-file ".env.docker.example" run --rm seeder --weeks 6
```

`--days` e `--weeks` sono mutuamente esclusivi. Default: 28 giorni.

### 11.9.6 Refresh snapshot offline

```bash
# Richiede TMDB_BEARER_TOKEN in .env.docker
docker compose --env-file ".env.docker.example" --env-file ".env.docker" run --rm seeder --refresh-snapshot
```

Rigenera `catalog-snapshot.json` e riscarica i poster offline. Non tocca il database.

### 11.9.7 Riepilogo flag

| Flag | Descrizione |
|---|---|
| `--reset-shows --force` | Reset programmazione (preserva reference data) |
| `--reset-all --force` | Reset completo (preserva solo utenti/auth) |
| `--append-schedule` | Append non distruttivo con auto-detect |
| `--start-date YYYY-MM-DD` | Data partenza personalizzata (default: oggi) |
| `--days N` | Giorni di programmazione (default: 28) |
| `--weeks N` | Settimane di programmazione (shortcut per `--days N*7`) |
| `--refresh-snapshot` | Rigenera snapshot e poster offline |
| `--help` | Mostra help |

---

## 12. Debug Backend Dal Devcontainer Passo Per Passo

Questo è il flusso corretto quando il lavoro principale è sul backend C# ma si vuole continuare a usare lo stack Docker per DB, mail e frontend.

## 12.1 Topologia usata

Durante questo debug:

- `mariadb` gira in Docker ma viene esposto su `3307`;
- `mailpit` gira in Docker ma il suo SMTP viene esposto su `1025`;
- il processo backend non gira nel container `filmapi`, ma nel devcontainer tramite il debugger VS Code;
- il frontend resta disponibile su `http://localhost:5001`.

## 12.2 Avvio via VS Code

Passi:

1. si apre il repository nel devcontainer;
2. si apre la vista `Run and Debug`;
3. si seleziona `Backend: Debug in devcontainer`;
4. si avvia la launch config.

## 12.3 Cosa fa la launch config dietro le quinte

La sequenza reale è questa:

1. `Backend: Build`
2. `Compose: Up (backend debug in devcontainer)`
3. `Compose: Stop FilmAPI`
4. avvio di `FilmAPI.dll` dal devcontainer con env dedicate

Motivo della sequenza:

- il backend containerizzato deve essere fermato, altrimenti occuperebbe già `localhost:5000`;
- DB e SMTP restano però vivi nello stack Docker;
- il debugger aggancia il processo lanciato dentro il devcontainer.

## 12.4 Variabili usate nel debug backend

Le env più rilevanti sono già versionate nella launch config:

```text
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=http://0.0.0.0:5000
DB_HOST=host.docker.internal
DB_PORT=3307
DB_NAME=film-api-db
DB_USER=cinebase
DB_PASSWORD=cinebase
SMTP_HOST=host.docker.internal
SMTP_PORT=1025
SMTP_REQUIRE_AUTH=false
SMTP_SECURE_SOCKET_OPTIONS=None
FRONTEND_PUBLIC_BASE_URL=http://localhost:5001
CORS_ALLOWED_ORIGINS=http://localhost:5001,http://127.0.0.1:5001
```

Effetto pratico:

- il backend avviato dal debugger usa lo stesso DB dello stack Compose;
- le email continuano a finire in Mailpit;
- il frontend standard resta compatibile con il backend debuggato.

## 12.5 Verifiche consigliate durante il debug

Durante il debug conviene verificare:

- breakpoint C# raggiunti;
- `GET http://localhost:5000/api/health/ready`;
- UI frontend ancora raggiungibile su `http://localhost:5001`;
- eventuali email in `http://localhost:8025`.

## 12.6 Cosa succede quando il debug termina

La `postDebugTask` esegue:

```text
Compose: Start FilmAPI
```

Questo ripristina il container `filmapi` standard, così lo stack torna nello stato Compose canonico.

## 12.7 Equivalente manuale del flusso backend

### Variante PowerShell

```powershell
docker compose -f "docker-compose.yml" -f "docker-compose.debug.devcontainer-backend.yml" --env-file ".env.docker.example" up -d --build
docker compose -f "docker-compose.yml" -f "docker-compose.debug.devcontainer-backend.yml" --env-file ".env.docker.example" stop filmapi

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://0.0.0.0:5000'
$env:DB_HOST = 'host.docker.internal'
$env:DB_PORT = '3307'
$env:DB_NAME = 'film-api-db'
$env:DB_USER = 'cinebase'
$env:DB_PASSWORD = 'cinebase'
$env:DB_USE_AUTODETECT = 'false'
$env:DB_SERVER_VERSION = '10.11.0-mariadb'
$env:SMTP_HOST = 'host.docker.internal'
$env:SMTP_PORT = '1025'
$env:SMTP_USER = 'mailpit'
$env:SMTP_PASSWORD = 'mailpit'
$env:SMTP_REQUIRE_AUTH = 'false'
$env:SMTP_SECURE_SOCKET_OPTIONS = 'None'
$env:FRONTEND_PUBLIC_BASE_URL = 'http://localhost:5001'
$env:CORS_ALLOWED_ORIGINS = 'http://localhost:5001,http://127.0.0.1:5001'

dotnet run --project "backend/FilmAPI/FilmAPI.csproj" --no-launch-profile
```

### Variante Bash

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" up -d --build
docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" stop filmapi

ASPNETCORE_ENVIRONMENT=Development \
ASPNETCORE_URLS=http://0.0.0.0:5000 \
DB_HOST=host.docker.internal \
DB_PORT=3307 \
DB_NAME=film-api-db \
DB_USER=cinebase \
DB_PASSWORD=cinebase \
DB_USE_AUTODETECT=false \
DB_SERVER_VERSION=10.11.0-mariadb \
SMTP_HOST=host.docker.internal \
SMTP_PORT=1025 \
SMTP_USER=mailpit \
SMTP_PASSWORD=mailpit \
SMTP_REQUIRE_AUTH=false \
SMTP_SECURE_SOCKET_OPTIONS=None \
FRONTEND_PUBLIC_BASE_URL=http://localhost:5001 \
CORS_ALLOWED_ORIGINS=http://localhost:5001,http://127.0.0.1:5001 \
dotnet run --project backend/FilmAPI/FilmAPI.csproj --no-launch-profile
```

---

## 13. Debug Frontend Dal Devcontainer Passo Per Passo

Questo è il flusso corretto quando il lavoro principale è su HTML, JavaScript, CSS o `runtime-config.js`.

## 13.1 Topologia usata

Durante questo debug:

- backend, DB, mail e seeder restano nel Compose standard;
- il container `cinebase-web` viene fermato;
- il frontend gira dal devcontainer sulla porta `5001`;
- il browser resta sull'host.

## 13.2 Avvio via VS Code

Passi:

1. si apre il repository nel devcontainer;
2. si apre `Run and Debug`;
3. si seleziona `Frontend: Debug in devcontainer`;
4. si avvia la launch config.

## 13.3 Cosa fa la launch config dietro le quinte

La sequenza reale è questa:

1. `Frontend: Build assets`
2. `Frontend: Build`
3. `Compose: Up (standard)`
4. `Compose: Stop CineBase.Web`
5. avvio di `CineBase.Web.dll` dal devcontainer

Motivo della sequenza:

- gli asset devono essere aggiornati prima del run;
- il container frontend standard deve essere fermato, altrimenti occuperebbe `localhost:5001`;
- il backend resta però quello containerizzato e reale.

## 13.4 Variabili usate nel debug frontend

```text
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=http://0.0.0.0:5001
API_BASE_URL=http://localhost:5000/api
MEDIA_BASE_URL=http://localhost:5000/media
DEPLOYMENT_MODE=direct-backend
```

Effetto pratico:

- il frontend lanciato dal devcontainer continua a consumare il backend Compose standard su `5000`;
- i media restano serviti dal backend containerizzato.

## 13.5 Verifiche consigliate durante il debug

Conviene verificare:

- `http://localhost:5001/healthz`;
- `http://localhost:5001/js/runtime-config.js`;
- caricamento della UI host in browser;
- chiamate API verso `http://localhost:5000/api`.

## 13.6 Cosa succede quando il debug termina

La `postDebugTask` esegue:

```text
Compose: Start CineBase.Web
```

Questo riporta in vita il frontend containerizzato standard.

## 13.7 Equivalente manuale del flusso frontend

### Variante PowerShell

```powershell
npm --prefix "frontend/CineBase.Web" run build:assets
dotnet build "frontend/CineBase.Web/CineBase.Web.csproj" --no-restore
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" stop cinebase-web

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://0.0.0.0:5001'
$env:API_BASE_URL = 'http://localhost:5000/api'
$env:MEDIA_BASE_URL = 'http://localhost:5000/media'
$env:DEPLOYMENT_MODE = 'direct-backend'

dotnet run --project "frontend/CineBase.Web/CineBase.Web.csproj" --no-launch-profile
```

### Variante Bash

```bash
npm --prefix frontend/CineBase.Web run build:assets
dotnet build frontend/CineBase.Web/CineBase.Web.csproj --no-restore
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" stop cinebase-web

ASPNETCORE_ENVIRONMENT=Development \
ASPNETCORE_URLS=http://0.0.0.0:5001 \
API_BASE_URL=http://localhost:5000/api \
MEDIA_BASE_URL=http://localhost:5000/media \
DEPLOYMENT_MODE=direct-backend \
dotnet run --project frontend/CineBase.Web/CineBase.Web.csproj --no-launch-profile
```

---

## 14. Test Browser, Matrice E Smoke Riproducibili

## 14.1 Validazione matrice browser

Comando:

```bash
npm --prefix frontend/CineBase.Web run test:browser:matrix
```

Questo comando:

- non apre alcun browser reale;
- controlla la coerenza tra `browser-audit.matrix.cjs` e `browser-audit.spec.cjs`;
- controlla che le pagine frontend realmente modificate siano rappresentate in matrice.

Nota importante:

- se una pagina reale viene modificata ma non compare in matrice, il comando deve fallire;
- il validator ora ignora il rumore Git dovuto ai soli line ending CRLF su workspace Windows bind-mounted nel devcontainer;
- quindi un errore residuo indica ormai una mancanza semantica reale, non un falso positivo da line ending.

## 14.2 Suite browser locale con Playwright

Comandi:

```bash
npm --prefix frontend/CineBase.Web run test:browser
npm --prefix frontend/CineBase.Web run test:browser:full
```

Comportamento:

- `test:browser` usa `tests/frontend/playwright.config.cjs`;
- se `CINEBASE_USE_EXTERNAL_SERVER` non è `true`, Playwright avvia localmente `CineBase.Web` con `dotnet run`;
- questa modalità è ottima per regressioni browser mockate e veloci.

## 14.3 Stack E2E con browser containerizzato

Bootstrap stack:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" up -d --build
```

Smoke browser containerizzato:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright
```

Suite browser principale nel runner containerizzato:

```bash
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright test -c playwright.config.cjs browser-audit.spec.cjs
```

## 14.4 Perché servono `app.cinebase.test` E `api.cinebase.test`

Il browser nel container non deve vedere il frontend come `cinebase-web` e il backend come `filmapi`, perché questo cambierebbe il contesto site-origin del browser rispetto alla logica auth reale.

La scelta same-site:

- `http://app.cinebase.test:8080`
- `http://api.cinebase.test:8080`

serve a preservare il comportamento dei cookie `SameSite=Strict`.

## 14.5 Dove finiscono gli artefatti

Il runner containerizzato scrive in:

```text
frontend/CineBase.Web/test-results/
```

Il bind mount dipende dalla variabile `LOCAL_WORKSPACE_FOLDER` pubblicata dal devcontainer.

## 14.6 Equivalente via task VS Code

Le task raccomandate sono:

- `Frontend: Browser matrix`
- `Playwright: Compose smoke (container)`
- `Playwright: Browser suite (container)`

La seconda e la terza preparano automaticamente anche lo stack E2E.

---

## 15. Smoke Script FASE 7: Cosa Fanno E Come Si Usano

## 15.1 Obiettivo degli script

Lo script `compose-smoke.sh` serve quando si vuole una simulazione completa e riproducibile del percorso clone-and-run, con verifica di API, UI, media persistenti, Mailpit, reseed e smoke browser.

## 15.2 Parametri supportati

| Parametro | Significato |
| --- | --- |
| `--env-file` | file env base da cui partire |
| `--compose-file` | file Compose principale |
| `--compose-e2e-file` | override E2E da usare per il browser containerizzato |
| `--project-name` | nome progetto Compose isolato |
| `--report-path` | percorso report markdown finale |
| `--filmapi-port` | porta host preferita per backend |
| `--frontend-port` | porta host preferita per frontend |
| `--mailpit-port` | porta host preferita per Mailpit UI |
| `--keep-stack-up` | evita il `down` finale dello stack |

## 15.3 Sequenza reale eseguita dagli script

Gli script fanno davvero queste operazioni:

1. verificano l'esistenza dei file richiesti;
2. scelgono porte host libere;
3. creano un env file temporaneo fuso con gli override di porta e URL;
4. eseguono `docker compose down -v --remove-orphans` sul progetto isolato;
5. eseguono `up -d --build`;
6. attendono `GET /api/health/ready` e `GET /healthz`;
7. verificano home pubblica, catalogo, programmazione e provider OAuth baseline;
8. eseguono login admin via API;
9. caricano una copertina film, riavviano `filmapi` e verificano persistenza media;
10. registrano un nuovo utente e verificano l'email in Mailpit;
11. eseguono `docker compose run --rm seeder --reset-shows --force`;
12. eseguono lo smoke browser nel servizio `playwright`;
13. rigenerano il report `FASE7_ReportTestDockerCompose.md`;
14. eseguono cleanup finale, salvo richiesta esplicita di `KeepStackUp`.

Nel perimetro attuale dello smoke browser condiviso rientrano anche questi controlli sullo stack Compose reale:

- presenza della hero home con layer `.animate-cinematic-pan`;
- scheda film con poster snapshot locale e trailer embeddabile;
- login admin con provider OAuth baseline nascosti;
- pagina `/prenotazione/pagamento/{orderId}` con avviso Stripe disabilitato, opzioni carta/misto bloccate e messaggio utente rassicurante invece di una `System.InvalidOperationException` raw;
- pagina `/admin/rimborsi/revisioni` consultabile con avviso Stripe disabilitato e assenza di stack trace raw.

## 15.4 Esempi

Smoke standard:

```bash
bash scripts/docker/compose-smoke.sh
```

Smoke con porte preferite e stack lasciato attivo:

```bash
bash scripts/docker/compose-smoke.sh \
  --filmapi-port 5500 \
  --frontend-port 5501 \
  --mailpit-port 8525 \
  --keep-stack-up
```

---

## 16. Esempi Di `.env.docker` Per Gli Override Locali

## 16.1 Solo SMTP reale

```dotenv
SMTP_HOST=smtp.example.com
SMTP_PORT=587
SMTP_USER=account@example.com
SMTP_PASSWORD=app-password-o-secret
SMTP_FROM_EMAIL=account@example.com
SMTP_FROM_NAME=CineBase
SMTP_REQUIRE_AUTH=true
SMTP_SECURE_SOCKET_OPTIONS=StartTls
```

Comando:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

## 16.2 Solo OAuth reale

Esempio Google:

```dotenv
GOOGLE_OAUTH_CLIENT_ID=...
GOOGLE_OAUTH_CLIENT_SECRET=...
GOOGLE_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/google/callback
```

Esempio Microsoft:

```dotenv
MICROSOFT_OAUTH_CLIENT_ID=...
MICROSOFT_OAUTH_CLIENT_SECRET=...
MICROSOFT_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/microsoft/callback
MICROSOFT_AUTHORITY=common
```

## 16.3 OAuth reale + SMTP reale + TMDB

```dotenv
GOOGLE_OAUTH_CLIENT_ID=...
GOOGLE_OAUTH_CLIENT_SECRET=...

SMTP_HOST=smtp.example.com
SMTP_PORT=587
SMTP_USER=account@example.com
SMTP_PASSWORD=...
SMTP_FROM_EMAIL=account@example.com
SMTP_FROM_NAME=CineBase
SMTP_REQUIRE_AUTH=true
SMTP_SECURE_SOCKET_OPTIONS=StartTls

TMDB_BEARER_TOKEN=...
```

Scenario tipico associato:

```bash
docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Questo scenario è utile quando si vuole:

- evitare il seed automatico snapshot/live;
- usare integrazioni reali;
- importare catalogo in modo manuale dal backoffice.

---

## 17. Troubleshooting Operativo

## 17.1 `git` segnala `dubious ownership` nel devcontainer

La configurazione corrente esegue già:

```bash
git config --global --add safe.directory /workspaces/CineBase
```

Se il problema ricompare, conviene verificare che `postStartCommand` sia partito correttamente.

## 17.2 La matrice browser fallisce nel devcontainer

Oggi il validator è già CRLF-safe. Se il comando fallisce ancora, la causa più probabile è reale:

- una pagina modificata non è stata mappata in `tests/frontend/browser-audit.matrix.cjs`;
- oppure la matrice punta a un test title non esistente.

## 17.3 I pulsanti OAuth non compaiono

Nella baseline senza credenziali OAuth questo è il comportamento corretto.

Il controllo utile è:

```bash
curl -s http://localhost:5000/api/auth/external/providers
```

Se restituisce `[]`, il frontend deve nascondere Google e Microsoft.

## 17.4 `seeder` risulta terminato in `Exited (0)`

Questo stato è atteso. `seeder` è un job one-shot, non un servizio long-running.

## 17.5 Il catalogo è vuoto ma il backend è `ready`

La causa più probabile è l'uso dell'override `docker-compose.no-seeder.yml` senza profilo `with-seeder`.

## 17.6 Il debug backend non raggiunge DB o SMTP

In questo scenario conviene verificare che sia stato avviato l'override corretto:

```text
docker-compose.debug.devcontainer-backend.yml
```

Senza questo file, `3307` e `1025` non vengono esposti all'host.

## 17.7 I test browser containerizzati falliscono sul login

In questo caso conviene verificare di non avere sostituito gli alias same-site con i nomi servizio Docker.

I nomi corretti sono:

- `app.cinebase.test`
- `api.cinebase.test`

## 17.8 Gli artefatti Playwright non compaiono nel percorso atteso

La causa più comune è l'assenza o la diversa propagazione di `LOCAL_WORKSPACE_FOLDER` fuori dal workflow VS Code Dev Containers.

In quel caso conviene:

- lanciare le task direttamente da VS Code;
- oppure esportare esplicitamente la variabile lato chiamante.

## 17.9 Le porte `5000`, `5001` o `8025` sono già occupate

Ci sono tre strategie corrette:

1. fermare il processo che occupa la porta;
2. usare un override locale `.env.docker` con porte diverse;
3. usare gli script smoke con porte preferite alternative.

## 17.10 Il browser host vede configurazioni inattese

In quel caso conviene verificare il file realmente servito:

```bash
curl -s http://localhost:5001/js/runtime-config.js
```

Questo permette di capire subito quale `API_BASE_URL` e quale `MEDIA_BASE_URL` stia usando il frontend in quel momento.

---

## 18. Percorsi Consigliati Per Scenario

| Scenario | Percorso consigliato |
| --- | --- |
| uso solo host senza devcontainer | esecuzione diretta da host di `docker compose --env-file ".env.docker.example" up -d --build` -> verifica di `ps --all`, endpoint di health e Mailpit |
| onboarding o bootstrap standard | apertura del repository nel devcontainer -> `docker compose --env-file ".env.docker.example" up -d --build` -> verifica di `ps --all`, health endpoint e Mailpit |
| feature backend | uso del devcontainer -> launch `Backend: Debug in devcontainer` -> suite backend -> eventuale smoke Compose |
| feature frontend | uso del devcontainer -> launch `Frontend: Debug in devcontainer` -> browser host -> matrice browser -> eventuale suite containerizzata finale |
| feature full-stack | devcontainer come shell standard -> un solo lato in debug attivo per volta -> chiusura con stack standard e smoke o suite browser containerizzata |
| diagnosi auth/email/OAuth | stack `no-seeder` quando il catalogo non serve -> Mailpit su `8025` -> endpoint `/api/auth/external/providers` -> eventuale debug backend |
| verifica clone-and-run completa | esecuzione di `compose-smoke.sh` |

---

## 19. Guida Rapida Comandi Docker E Docker Compose

Questa sezione raccoglie tutti i comandi `docker` e `docker compose` più rilevanti per il workflow quotidiano di sviluppo e debug sulla piattaforma CineBase. I comandi presuppongono di essere eseguiti dalla root del repository, con `docker compose` disponibile.

> **Nota sui file env:** `.env.docker.example` è la baseline committata (mailpit, OAuth disabilitato, Stripe disabilitato). Per attivare le integrazioni reali (SMTP Gmail, Google/Microsoft OAuth, Stripe test, TMDB), aggiungere `--env-file ".env.docker"` come secondo file dopo la baseline:
> ```bash
> docker compose --env-file ".env.docker.example" --env-file ".env.docker" [comando]
> ```
> Il secondo file sovrascrive solo le variabili in esso definite; tutto il resto resta dalla baseline. Nei comandi che seguono, la variante con override è mostrata dove rilevante.

---

### 19.1 Bootstrap da zero — database pulito, stack nuovo

Distrugge volumi, ricostruisce immagini e riavvia l'intero stack da zero:

```bash
# Baseline (mailpit, OAuth/Stripe disabilitati)
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d --build

# Con override locale (SMTP reale, OAuth, Stripe, TMDB)
docker compose --env-file ".env.docker.example" --env-file ".env.docker" down -v --remove-orphans
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Dopo il bootstrap, verificare lo stato:

```bash
docker compose --env-file ".env.docker.example" ps --all
```

Stato atteso: `mariadb`, `mailpit`, `filmapi`, `cinebase-web` attivi; `seeder` in `Exited (0)`.

**Variante con reset seeder esplicito** (database già presente, solo riseed):

```bash
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force
```

---

### 19.2 Ricostruire le immagini mantenendo i volumi (dati DB preservati)

Ricostruisce tutte le immagini ma conserva `mariadb-data` e `media-uploads`:

```bash
# Baseline
docker compose --env-file ".env.docker.example" up -d --build

# Con override locale
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Se il database ha già dati coerenti con lo snapshot, il seeder aggiornerà i record esistenti senza errori. Se invece lo snapshot è cambiato radicalmente (es. nuovi titoli), usare prima `--reset-all --force` (vedi 19.1).

---

### 19.3 Ricostruire e riavviare un singolo container

**Solo backend (`filmapi`):**

```bash
docker compose --env-file ".env.docker.example" build filmapi
docker compose --env-file ".env.docker.example" up -d --force-recreate filmapi
```

**Solo frontend (`cinebase-web`):**

```bash
docker compose --env-file ".env.docker.example" build cinebase-web
docker compose --env-file ".env.docker.example" up -d --force-recreate cinebase-web
```

**Solo seeder:**

```bash
docker compose --env-file ".env.docker.example" build seeder
```

Il seeder è un job one-shot: per eseguirlo dopo la build usare `run` invece di `up`:

```bash
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force
```

---

### 19.4 Riavviare un container senza ricostruire

```bash
docker compose --env-file ".env.docker.example" restart filmapi
docker compose --env-file ".env.docker.example" restart cinebase-web
docker compose --env-file ".env.docker.example" restart mariadb
```

Utile per forzare la rilettura di file di configurazione, verificare persistenza media o testare scenari di recovery.

---

### 19.5 Fermare uno o più container

**Fermare un container specifico (mantiene il container, solo stop del processo):**

```bash
docker compose --env-file ".env.docker.example" stop filmapi
docker compose --env-file ".env.docker.example" stop cinebase-web
```

**Fermare tutto lo stack senza rimuovere i container (`stop`):**

```bash
docker compose --env-file ".env.docker.example" stop
```

Questo comando:
- arresta i processi di tutti i container dello stack;
- **mantiene** i container, le reti e i volumi (`mariadb-data`, `media-uploads`);
- i container restano visibili con `docker compose ps --all` in stato `Exited`;
- ideale per una pausa temporanea (es. fine giornata) con ripresa rapida.

**Fermare tutto lo stack e rimuovere i container (`down`):**

```bash
docker compose --env-file ".env.docker.example" down --remove-orphans
```

Questo comando:
- ferma e **rimuove** tutti i container dello stack;
- rimuove le reti create da Compose;
- **non** distrugge i volumi `mariadb-data` e `media-uploads`;
- i dati del database e i media caricati sopravvivono al `down`.

**Distruggere anche i volumi (reset completo):**

```bash
docker compose --env-file ".env.docker.example" down -v --remove-orphans
```

---

### 19.6 Riavviare lo stack: `start` vs `up` — qual è la differenza?

Docker Compose offre due modi diversi di riavviare i container, e usarli correttamente evita rebuild inutili.

#### `docker compose start` — riprende container già esistenti

```bash
docker compose --env-file ".env.docker.example" start
```

- **Non ricostruisce nulla**: riavvia i container così come sono, con la stessa immagine che avevano prima dello `stop`.
- Funziona solo se i container esistono già (cioè sono stati creati in precedenza da `up` e poi fermati con `stop`).
- **Non** funziona dopo un `down`, perché `down` rimuove i container.
- Tempo di avvio: pochi secondi (nessuna build, nessun pull).

**Comando equivalente per un singolo servizio:**

```bash
docker compose --env-file ".env.docker.example" start filmapi
```

#### `docker compose up -d` — crea e avvia container

```bash
# Baseline
docker compose --env-file ".env.docker.example" up -d

# Con override locale
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d
```

- Crea i container se non esistono, altrimenti li riavvia così come sono.
- **Senza `--build`**: usa l'immagine già presente in locale. Se l'immagine non esiste, la costruisce. Se esiste ma è obsoleta rispetto al codice, **non** la aggiorna.
- **Con `--build`**: forza la ricostruzione delle immagini prima di creare/avviare i container.
- Funziona sempre: dopo `stop`, dopo `down`, o da zero.

#### Quando usare `start` e quando `up -d` senza `--build`

| Scenario | Comando corretto | Perché |
| --- | --- | --- |
| Stack fermato con `stop` (container intatti) | `start` | I container esistono già. `start` li riavvia in 2 secondi senza toccare build. |
| Stack fermato con `down` (container rimossi) | `up -d` (senza `--build`) | I container non esistono più, vanno ricreati. Le immagini sono già presenti in locale, quindi niente rebuild. |
| Codice sorgente **non** modificato, container rimossi | `up -d` (senza `--build`) | Le immagini esistenti in locale sono ancora valide. Saltare `--build` risparmia tempo. |
| Codice sorgente modificato (`.cs`, `.js`, `.css`, `.html`, ecc.) | `up -d --build` | L'immagine attuale non riflette il codice aggiornato. Serve rebuild. |
| Snapshot JSON o poster modificati | `up -d --build` | I file statici sono dentro l'immagine (`COPY` nel Dockerfile). Serve rebuild. |

**Regola pratica:** dopo `stop` usa `start`; dopo `down` usa `up -d`; dopo modifiche al codice o ai file statici aggiungi `--build`.

#### `docker compose restart` — stop + start immediato

```bash
docker compose --env-file ".env.docker.example" restart
docker compose --env-file ".env.docker.example" restart filmapi
```

- Equivale a `stop` + `start` sullo stesso container, senza ricrearlo.
- Utile per forzare la rilettura di file di configurazione o variabili d'ambiente propagate da Compose.
- **Non** ricostruisce l'immagine.

#### Schema riepilogativo

```text
stop  -> container fermo ma intatto -> start lo riprende
down  -> container rimosso          -> solo up -d può ricrearlo
build -> nuova immagine             -> up -d --build la usa
```

---

### 19.7 Entrare in un container per ispezione

**Dentro il container backend (`filmapi`):**

```bash
docker compose --env-file ".env.docker.example" exec filmapi bash
```

**Dentro il container frontend (`cinebase-web`):**

```bash
docker compose --env-file ".env.docker.example" exec cinebase-web bash
```

**Dentro il container database (`mariadb`):**

```bash
docker compose --env-file ".env.docker.example" exec mariadb bash
```

**Dentro il container Mailpit:**

```bash
docker compose --env-file ".env.docker.example" exec mailpit sh
```

Una volta dentro il container è possibile esplorare il filesystem, verificare file di configurazione, log applicativi, connettività di rete, ecc.

**Esempi pratici di ispezione da dentro il container:**

```bash
# dentro filmapi: verificare file statici e media
ls -la /app/wwwroot/media/posters/snapshot/
ls -la /app/wwwroot/media/covers/

# dentro filmapi: verificare connettività verso mariadb
curl -v telnet://mariadb:3306

# dentro cinebase-web: verificare runtime-config.js generato
cat /app/wwwroot/js/runtime-config.js

# dentro mariadb: accedere al database
mariadb -u cinebase -pcinebase film-api-db
```

---

### 19.8 Eseguire un comando one-shot in un container (senza entrare)

```bash
# vedere i processi nel backend
docker compose --env-file ".env.docker.example" exec filmapi ps aux

# vedere i file di log del backend
docker compose --env-file ".env.docker.example" exec filmapi ls -la /app/logs

# eseguire una query SQL diretta
docker compose --env-file ".env.docker.example" exec mariadb mariadb -u cinebase -pcinebase -e "SELECT COUNT(*) FROM Films;" film-api-db
```

---

### 19.9 Leggere i log

**Log in tempo reale (follow) dei servizi principali:**

```bash
docker compose --env-file ".env.docker.example" logs -f filmapi seeder cinebase-web
```

**Log di un singolo servizio:**

```bash
docker compose --env-file ".env.docker.example" logs filmapi
docker compose --env-file ".env.docker.example" logs --tail 100 filmapi
docker compose --env-file ".env.docker.example" logs -f mariadb
```

**Log del seeder (anche dopo che è terminato):**

```bash
docker compose --env-file ".env.docker.example" logs seeder
```

---

### 19.10 Health check e diagnostica rapida

```bash
# readiness backend (controlla DB + bootstrap + seed minimo)
curl -i http://localhost:5000/api/health/ready

# readiness frontend
curl -i http://localhost:5001/healthz

# configurazione runtime del frontend
curl -s http://localhost:5001/js/runtime-config.js

# provider OAuth attivi
curl -s http://localhost:5000/api/auth/external/providers

# catalogo film (primi risultati)
curl -s http://localhost:5000/api/films | head -c 500

# programmazione show
curl -s "http://localhost:5000/api/shows?page=1&pageSize=5"

# configurazione frontend esposta dal backend
curl -s http://localhost:5000/api/config/frontend
```

---

### 19.11 Stato e ispezione dello stack

```bash
# container attivi
docker compose --env-file ".env.docker.example" ps

# container attivi + terminati (include seeder completato)
docker compose --env-file ".env.docker.example" ps --all

# verifica configurazione risolta con override locale
docker compose --env-file ".env.docker.example" --env-file ".env.docker" config

# uso risorse (CPU, RAM) dei container
docker stats

# reti Docker create da Compose
docker network ls | Select-String cinebase

# volumi Docker
docker volume ls | Select-String cinebase

# ispezione dettagliata di un container
docker inspect cinebase-filmapi-1
docker inspect cinebase-cinebase-web-1

# spazio occupato da immagini, container e volumi
docker system df
```

---

### 19.12 Pulizia e manutenzione Docker

```bash
# rimuovere container fermi, reti inutilizzate, immagini dangling
docker system prune

# rimuovere anche volumi inutilizzati (attenzione: distrugge dati)
docker system prune -a --volumes

# rimuovere solo le immagini cinebase non più referenziate
docker images | Select-String cinebase
docker rmi <image_id>

# rimuovere tutti i container dello stack (equivale a down)
docker compose --env-file ".env.docker.example" down --remove-orphans
```

---

### 19.13 Gestione snapshot e manutenzione catalogo offline

**Rigenerare lo snapshot offline (richiede `TMDB_BEARER_TOKEN` in `.env.docker`):**

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot
```

Questo comando:
- interroga TMDB per ogni film definito in `SeedCatalog.MovieTargets`;
- scarica i poster nella directory `backend/FilmAPI/wwwroot/media/posters/snapshot/`;
- rigenera `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`;
- dopo l'operazione, ricostruire le immagini e riseedare con `docker compose up -d --build` seguito da `run --rm seeder --reset-all --force`.

---

### 19.14 Seeder: opzioni complete e comportamento

Il seeder (`FilmApiSeeder`) è il job one-shot che popola il database con catalogo film, registi, cinema, sale, posti e programmazione show. Può essere eseguito sia all'interno dello stack Compose (`docker compose run --rm seeder ...`) sia direttamente via `dotnet run`.

#### Opzioni CLI

| Opzione | Effetto reale |
| --- | --- |
| `--reset-shows` | Elimina tutta la programmazione (show, biglietti, ordini, prenotazioni, stati posto, rimborsi, revisioni manuali, movimenti credito, cancellazioni show), poi rigenera gli show per i prossimi 28 giorni. **Non** tocca film, registi, cinema, sale, posti e utenti. |
| `--reset-all` | Elimina **tutto** il catalogo seedato: show (come `--reset-shows`), film, categorie film, registi, cinema, sale, posti, assegnazioni utente-cinema. Poi rigenera l'intero dataset da zero (categorie, film, registi, cinema, sale, posti, show). |
| `--refresh-snapshot` | **Non** interagisce con il database. Contatta TMDB, scarica poster, rigenera `catalog-snapshot.json` e la directory `media/posters/snapshot/`. Richiede `TMDB_BEARER_TOKEN`. Non può essere combinato con `--reset-shows` o `--reset-all`. |
| `--force` | Obbligatorio insieme a `--reset-shows` o `--reset-all`. Senza `--force`, le operazioni di reset vengono rifiutate con un messaggio esplicito. |
| `--help` / `-h` / `/?` | Mostra l'help a schermo. |

#### Regole di combinazione

- `--reset-shows` e `--reset-all` sono **mutuamente esclusivi**: non possono essere usati insieme.
- `--refresh-snapshot` **non può** essere combinato con `--reset-shows` o `--reset-all`.
- `--force` deve **sempre** accompagnare `--reset-shows` o `--reset-all`.

#### Esempi pratici

```bash
# Reset della sola programmazione (film e cinema restano intatti)
docker compose --env-file ".env.docker.example" run --rm seeder --reset-shows --force

# Reset completo di tutto il catalogo seedato (database pulito e ripopolato)
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force

# Reset completo DOPO aver rigenerato lo snapshot (flusso completo offline)
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot
docker compose --env-file ".env.docker.example" build seeder filmapi
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force

# Mostrare l'help
docker compose --env-file ".env.docker.example" run --rm seeder --help
```

#### Variabili d'ambiente rilevanti

| Variabile | Default | Ruolo |
| --- | --- | --- |
| `SEED_SOURCE_MODE` | `snapshot` | `snapshot` = carica da `catalog-snapshot.json`; `live` = interroga TMDB in tempo reale (richiede `TMDB_BEARER_TOKEN`). |
| `SEED_SNAPSHOT_FILE` | `/app/data/catalog-snapshot.json` | Percorso del file snapshot JSON. |
| `TMDB_BEARER_TOKEN` | *(vuoto)* | Token Bearer TMDB. Obbligatorio per `--refresh-snapshot` e per `SEED_SOURCE_MODE=live`. |
| `DEFAULT_TICKET_PRICE` | `8.50` | Prezzo base biglietti in euro. |
| `DB_HOST` / `DB_PORT` / `DB_NAME` / `DB_USER` / `DB_PASSWORD` | *(da compose)* | Connessione al database. |
| `DB_STARTUP_MAX_RETRIES` | `10` | Tentativi massimi di attesa DB prima di fallire. |
| `DB_STARTUP_RETRY_DELAY_SECONDS` | `3` | Secondi tra un tentativo di connessione DB e il successivo. |

#### Cosa succede esattamente durante ogni operazione

**`--reset-shows --force`:**
1. Dentro una transazione SQL, elimina: `ManualRefundReviews`, `Biglietti`, `ShowPostiStato`, `OrdineRefunds`, `ShowCancellations`, `MovimentiCredito`, `Ordini`, `Shows`.
2. Rigenera gli show per 28 giorni su tutti i cinema e sale.
3. Rigenera i prezzi per categoria posto (`ShowSeatPrices`).

**`--reset-all --force`:**
1. Esegue `--reset-shows` (punto precedente).
2. In una seconda transazione, elimina: `UserCinemaAssignments`, `SalaPosti`, `Sale`, `FilmCategorie`, `Films`, `Registi`, `Cinemas`.
3. Reinserisce le 12 categorie (`CategoriaNames`).
4. Carica i film da snapshot (o TMDB live) e li inserisce/aggiorna con `UpsertFilmsAsync`.
5. Reinserisce i 20 cinema con le rispettive sale e posti.
6. Rigenera gli show come nel passo `--reset-shows`.

**`--refresh-snapshot`:**
1. Per i primi 50 film in `SeedCatalog.MovieTargets`, interroga TMDB per dettagli, poster, trailer e regista.
2. Scarica i poster in `backend/FilmAPI/wwwroot/media/posters/snapshot/`.
3. Salva `catalog-snapshot.json` con titoli in italiano, trame, cast, categorie e URL locali dei poster.

**Nessuna opzione (run default):**
1. Carica il catalogo da snapshot (o TMDB se `SEED_SOURCE_MODE=live`).
2. Esegue `UpsertFilmsAsync` per inserire/aggiornare i film nel DB.
3. Esegue `PrepareComingSoonFilmsAsync` per designare 8 film come "in arrivo".
4. Esegue `UpsertCinemasAndSaleAsync` per inserire/aggiornare cinema e sale.
5. Esegue `UpsertShowsAsync` per generare 28 giorni di programmazione.

---

### 19.15 Topologie Compose: riepilogo comandi

| Scenario | Comando |
| --- | --- |
| Stack standard (produzione locale) | `docker compose --env-file ".env.docker.example" up -d --build` |
| Stack senza seeder | `docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file ".env.docker.example" up -d --build` |
| Stack debug backend (espone DB:3307, SMTP:1025) | `docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" up -d --build` |
| Stack E2E (pronto per browser containerizzato) | `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" up -d --build` |
| Runner Playwright smoke | `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright` |
| Runner Playwright suite completa | `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright test -c playwright.config.cjs browser-audit.spec.cjs` |
| Verifica configurazione (senza avviare) | `docker compose --env-file ".env.docker.example" config` |
| Verifica configurazione E2E | `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" config` |

---

### 19.16 Debug: sequenze di comandi essenziali

**Preparare il debug backend:**

```bash
# 1. avvia stack con override debug backend
docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" up -d --build

# 2. ferma il container filmapi per liberare la porta 5000
docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" stop filmapi

# 3. avvia il backend dal devcontainer (o host) con env appropriate
ASPNETCORE_URLS=http://0.0.0.0:5000 \
DB_HOST=host.docker.internal \
DB_PORT=3307 \
SMTP_HOST=host.docker.internal \
SMTP_PORT=1025 \
dotnet run --project backend/FilmAPI/FilmAPI.csproj --no-launch-profile

# 4. al termine, ripristina il container filmapi
docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file ".env.docker.example" start filmapi
```

**Preparare il debug frontend:**

```bash
# 1. build asset e frontend
npm --prefix frontend/CineBase.Web run build:assets
dotnet build frontend/CineBase.Web/CineBase.Web.csproj --no-restore

# 2. avvia stack standard
docker compose --env-file ".env.docker.example" up -d --build

# 3. ferma il container cinebase-web per liberare la porta 5001
docker compose --env-file ".env.docker.example" stop cinebase-web

# 4. avvia il frontend dal devcontainer (o host)
ASPNETCORE_URLS=http://0.0.0.0:5001 \
API_BASE_URL=http://localhost:5000/api \
MEDIA_BASE_URL=http://localhost:5000/media \
DEPLOYMENT_MODE=direct-backend \
dotnet run --project frontend/CineBase.Web/CineBase.Web.csproj --no-launch-profile

# 5. al termine, ripristina il container cinebase-web
docker compose --env-file ".env.docker.example" start cinebase-web
```

---

### 19.17 Comandi rapidi di uso frequente

```bash
# ── Avvio ────────────────────────────────────────────────────────────
# Baseline (mailpit, OAuth/Stripe disabilitati)
docker compose --env-file ".env.docker.example" up -d --build

# Con override locale (SMTP reale, Google/Microsoft OAuth, Stripe, TMDB)
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build

# ── Verifica stato ───────────────────────────────────────────────────
docker compose --env-file ".env.docker.example" ps --all

# ── Log in tempo reale ──────────────────────────────────────────────
docker compose --env-file ".env.docker.example" logs -f filmapi seeder cinebase-web

# ── Stop / pausa / riavvio ──────────────────────────────────────────
docker compose --env-file ".env.docker.example" stop
docker compose --env-file ".env.docker.example" start
docker compose --env-file ".env.docker.example" down --remove-orphans

# ── Reset completo (volume DB distrutto) ────────────────────────────
docker compose --env-file ".env.docker.example" down -v --remove-orphans

# ── Riseed dopo modifica snapshot ────────────────────────────────────
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force

# ── Riavvio singolo servizio ────────────────────────────────────────
docker compose --env-file ".env.docker.example" restart filmapi

# ── Entrare in un container ─────────────────────────────────────────
docker compose --env-file ".env.docker.example" exec filmapi bash

# ── Verifica configurazione con override ────────────────────────────
docker compose --env-file ".env.docker.example" --env-file ".env.docker" config

# ── URL da aprire nel browser ───────────────────────────────────────
# Frontend:  http://localhost:5001/
# Backend:   http://localhost:5000/api/health/ready
# Mailpit:   http://localhost:8025/
```

---

## 20. Riassunto Finale

Il modo corretto di leggere e usare il repository oggi è questo:

1. `docker compose` è la baseline dello stack applicativo, anche senza devcontainer;
2. il `devcontainer` è l'ambiente condiviso di sviluppo consigliato, ma opzionale;
3. gli override Compose cambiano topologia solo per casi precisi;
4. VS Code usa task e launch versionate per rendere il workflow ripetibile;
5. i test browser condivisi e affidabili passano dal runner Playwright containerizzato.

Per lavoro quotidiano, la sequenza più solida resta:

```bash
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" ps --all
docker compose --env-file ".env.docker.example" logs -f filmapi seeder cinebase-web
```

Quando serve cambiare topologia, il repository non richiede convenzioni verbali: mette già a disposizione file, task, launch config e script versionati per farlo in modo esplicito, leggibile e riproducibile.
