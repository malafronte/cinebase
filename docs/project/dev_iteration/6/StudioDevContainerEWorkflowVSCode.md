# Studio Devcontainer E Workflow VS Code

## Esito sintetico

L'adozione dei Dev Containers per CineBase ha esito positivo, ma con una scelta architetturale precisa:

- il `devcontainer` deve essere l'ambiente condiviso di toolchain, editor, terminale e debug;
- `docker compose` deve restare la baseline canonica dello stack applicativo;
- i test browser riproducibili devono usare un runner Playwright containerizzato dedicato, non browser host come Edge Windows.

In altre parole, CineBase beneficia di un modello `container-first`, non di un modello `everything-inside-one-devcontainer`.

## Stato reale del repository alla partenza

- stack locale già versionato e verificato via `docker-compose.yml`;
- servizi reali già chiusi: `mariadb`, `mailpit`, `filmapi`, `seeder`, `cinebase-web`;
- smoke end-to-end già presenti: `scripts/docker/compose-smoke.ps1`, `scripts/docker/compose-smoke.sh`, `tests/frontend/docker-compose.smoke.spec.cjs`;
- toolchain già implicito nel repository: .NET `10`, Node `20`, npm, Playwright, Docker/Compose;
- nessuna `.devcontainer/` o `.vscode/` condivisa prima di questa fase.

## Decisione architetturale

### Opzione scartata

Devcontainer come contenitore unico che ingloba anche backend, frontend e tutti i servizi applicativi.

Perché è stata scartata:

- duplica la topologia già codificata in `docker-compose.yml`;
- crea una seconda orchestrazione difficile da mantenere allineata;
- rende più opaca la distinzione tra ambiente di sviluppo e runtime applicativo reale;
- non risolve bene il problema browser/E2E, che richiede comunque una topologia specifica.

### Opzione adottata

Devcontainer come ambiente di sviluppo e task runner sopra lo stack applicativo esistente.

Perché è la scelta corretta:

- riusa esattamente lo stack già validato nelle FASI 6 e 7;
- standardizza SDK, Node, Docker CLI, estensioni e task VS Code;
- non introduce un secondo source of truth;
- si integra naturalmente con un runner Playwright E2E dedicato.

## Componenti introdotti

### Devcontainer condiviso

- `.devcontainer/devcontainer.json`

Scelte adottate:

- base image `mcr.microsoft.com/dotnet/sdk:10.0`;
- feature Node `20`;
- feature `docker-outside-of-docker` per riusare il Docker host;
- cache persistenti separate per NuGet e npm;
- `git safe.directory` configurato per il mount del workspace Windows;
- porte forwardate per `5000`, `5001`, `8025`, `3307`, `1025`.

### Workflow VS Code condiviso

- `.vscode/tasks.json`
- `.vscode/launch.json`
- `.vscode/extensions.json`

Scelte adottate:

- task standardizzati per bootstrap stack, varianti di debug, smoke FASE 7 e suite browser containerizzata;
- launch config condivise per backend e frontend in debug dal devcontainer;
- set di estensioni minimo e condivisibile.

### Runner browser riproducibile

- `tests/frontend/Dockerfile`
- `docker-compose.e2e.yml`

Scelte adottate:

- immagine Playwright versionata `mcr.microsoft.com/playwright:v1.60.0-noble`;
- dipendenze npm del frontend installate dentro l'immagine del runner;
- fixture upload inclusa nel build context del runner;
- topologia E2E separata dal compose standard ma derivata da esso.

## Punto tecnico decisivo: same-site auth nei test browser containerizzati

Il primo tentativo di eseguire Playwright da container contro `filmapi` e `cinebase-web` con i soli nomi servizio Docker falliva sul login admin.

La causa non era Playwright, ma il modello auth:

- frontend e API risultavano su host diversi (`cinebase-web` vs `filmapi`);
- il refresh cookie `SameSite=Strict` diventava cross-site per il browser in container;
- il redirect post-login rimbalzava di nuovo su `/accedi`.

La soluzione adottata è stata introdurre alias same-site nella rete Docker E2E:

- frontend: `app.cinebase.test`
- backend: `api.cinebase.test`

Questo mantiene il browser containerizzato in un modello compatibile con l'architettura auth reale dell'applicazione.

## Verifiche reali eseguite

### Verifiche configurazione

- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example config` -> **OK**
- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example --profile e2e config` -> **OK**
- `docker compose -f docker-compose.yml -f docker-compose.debug.devcontainer-backend.yml --env-file .env.docker.example config` -> **OK**
- `bash -n scripts/docker/compose-smoke.sh` -> **OK**
- parse JSON di `.devcontainer/devcontainer.json`, `.vscode/tasks.json`, `.vscode/launch.json`, `.vscode/extensions.json` -> **OK**

### Verifiche runner browser containerizzato

- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example --profile e2e build playwright` -> **OK**
- `pwsh -File scripts/docker/compose-smoke.ps1` con Playwright containerizzato -> **OK**
- report FASE 7 rigenerato con topologia browser containerizzata -> **OK**

### Verifiche devcontainer

- `npx -y @devcontainers/cli up --workspace-folder .` -> **OK**
- `npx -y @devcontainers/cli exec --workspace-folder . dotnet --info` -> **OK**
- `npx -y @devcontainers/cli exec --workspace-folder . node --version` -> **OK**
- `npx -y @devcontainers/cli exec --workspace-folder . docker compose version` -> **OK**
- `npx -y @devcontainers/cli exec --workspace-folder . sh -lc "cd /workspaces/CineBase && git rev-parse --show-toplevel"` -> **OK**
- `npx -y @devcontainers/cli exec --workspace-folder . sh -lc "cd /workspaces/CineBase && npm --prefix frontend/CineBase.Web run test:browser:matrix"` -> **OK**; durante la validazione è stata individuata e chiusa una differenza host/container dovuta a line ending CRLF su workspace Windows bind-mounted, che faceva apparire file frontend modificati solo al Git Linux del devcontainer
- `npx -y @devcontainers/cli exec --workspace-folder . sh -lc "docker compose --env-file .env.docker.example up -d --build && docker compose ps --all"` -> **OK**

## Implicazioni pratiche sui workflow

### Sviluppo quotidiano

Il flusso consigliato diventa:

1. aprire il repository in devcontainer da VS Code;
2. usare il terminale del devcontainer per `docker compose`, `dotnet`, `npm` e test backend;
3. usare i task/launch condivisi per debug backend o frontend;
4. usare il compose standard per sviluppo umano e troubleshooting applicativo;
5. usare il compose E2E con runner Playwright containerizzato per smoke e test browser riproducibili.

### Testing frontend

La baseline condivisa non deve più dipendere da Edge Windows.

Il percorso raccomandato diventa:

- `docker-compose.yml` + `docker-compose.e2e.yml` per smoke/E2E riproducibili;
- browser host solo per debug visuale/manuale o analisi specifiche macchina/browser.

## Limiti residui da esplicitare

- il bind mount degli artefatti Playwright verso il workspace host usa `LOCAL_WORKSPACE_FOLDER`; in VS Code Dev Containers questo valore è disponibile, mentre con `devcontainer CLI exec` puro non è sempre propagato allo stesso modo;
- il validator `tests/frontend/validate-browser-audit-matrix.cjs` continua a dipendere dallo stato reale del worktree Git: se esistono file pagina modificati ma non ancora rappresentati nella matrice, fallirà anche dentro il devcontainer; per evitare falsi positivi su checkout Windows bind-mounted, il rilevamento usa ora `git diff --numstat --ignore-cr-at-eol` e ignora le sole differenze di line ending;
- su Windows il bind mount del workspace dentro il devcontainer resta meno performante di Linux nativo;
- il modello introdotto non elimina la necessità di documentare bene quando usare compose standard, override debug e override E2E.

## Conclusione

La FASE 7.1 ha confermato che il percorso giusto per CineBase è:

- `devcontainer` per ambiente di sviluppo condiviso;
- `docker compose` standard come sorgente di verità dello stack;
- override mirati per debug e per E2E;
- Playwright containerizzato come baseline dei test browser riproducibili.

Questo assetto riduce dipendenze dalla macchina locale, rimuove il collo di bottiglia Edge Windows/WSL dagli smoke browser e prepara il repository a uno sviluppo futuro più disciplinato e più vicino alle pratiche usate in team maturi.
