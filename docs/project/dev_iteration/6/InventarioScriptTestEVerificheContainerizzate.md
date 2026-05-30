# Inventario Script Test E Verifiche Containerizzate

## Scopo

Questo documento elenca gli script versionati che oggi orchestrano smoke e verifiche locali sullo stack containerizzato di CineBase, chiarendo in modo esplicito cosa controlla ciascuno script e quale artefatto produce.

## Nota importante

Lo smoke FASE 7 continua a essere orchestrato da `scripts/docker/compose-smoke.ps1` e `scripts/docker/compose-smoke.sh`, ma dalla FASE 7.1 il passo browser non dipende più da un Playwright locale host-based: viene eseguito tramite runner Playwright containerizzato definito da `docker-compose.e2e.yml` e `tests/frontend/Dockerfile`.

## Inventario attuale

| Script | Shell | Scopo | Output principale |
| --- | --- | --- | --- |
| `scripts/docker/compose-smoke.ps1` | PowerShell 7+ | Smoke end-to-end FASE 7 su stack `docker compose` con porte isolate | `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md` |
| `scripts/docker/compose-smoke.sh` | Bash | Stesso smoke end-to-end FASE 7, pensato per Linux/macOS/WSL | `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md` |

## Componenti versionati di supporto al testing containerizzato

| File | Ruolo |
| --- | --- |
| `docker-compose.e2e.yml` | Override E2E per browser containerizzato con URL same-site compatibili con l'auth reale |
| `tests/frontend/Dockerfile` | Immagine Playwright versionata e riproducibile |
| `tests/frontend/docker-compose.smoke.spec.cjs` | Smoke browser contro stack compose |
| `tests/frontend/playwright.config.cjs` | Config Playwright parametrica per server locale, stack esterno e output dir configurabile |

## Cosa verifica `compose-smoke`

Entrambe le varianti, PowerShell e Bash, verificano lo stesso flusso applicativo.

1. `F7-1` bootstrap pulito con `docker compose down -v` seguito da `docker compose up -d --build`.
2. `F7-2` raggiungibilità della home pubblica del frontend.
3. `F7-3` disponibilità del catalogo seedato tramite `GET /api/films`.
4. `F7-4` login admin reale con `admin@cinebase.it` e accesso browser alla dashboard admin.
5. `F7-5` registrazione utente reale e presenza della mail di verifica in Mailpit.
6. `F7-6` upload copertina su backend, associazione al film e persistenza del file dopo `docker compose restart filmapi`.
7. `F7-7` rilancio del seeder one-shot con `docker compose run --rm seeder --reset-shows --force` senza incoerenze sul conteggio show.
8. `F7-8` verifica UI reale di login e registrazione con provider OAuth non configurati, quindi non mostrati.
9. reset finale completo con `down -v` e nuovo `up -d`, per confermare che il percorso clone-and-run resta ripetibile anche dopo distruzione dello stato.

## Cosa fanno operativamente gli script

| Passo | `compose-smoke.ps1` | `compose-smoke.sh` |
| --- | --- | --- |
| Scelta porte isolate | Sì | Sì |
| Merge temporaneo env base + override porte/URL | Sì | Sì |
| Bootstrap stack con `docker compose` | Sì | Sì |
| Health check backend `/api/health/ready` e frontend `/healthz` | Sì | Sì |
| Login API admin e upload media | Sì | Sì |
| Registrazione e verifica Mailpit | Sì | Sì |
| Esecuzione Playwright `docker-compose.smoke.spec.cjs` | Sì, via servizio `playwright` containerizzato | Sì, via servizio `playwright` containerizzato |
| Reset finale `down -v` + `up -d` | Sì | Sì |
| Generazione report markdown | Sì | Sì |

## Prerequisiti

### Per entrambe le varianti

- Docker Desktop o Docker Engine funzionante.
- repository aperto alla root di `CineBase`.
- file `.env.docker.example` presente e coerente.
- build Docker consentita per il runner `tests/frontend/Dockerfile`.

### Per PowerShell

- `pwsh` 7+.

### Per Bash

- Bash.
- `node`, `curl`, `git` e `docker` disponibili nel `PATH`.

## Comandi consigliati

### PowerShell

```powershell
pwsh -File "scripts/docker/compose-smoke.ps1"
```

### Bash

```bash
bash scripts/docker/compose-smoke.sh
```

### Mantenere lo stack acceso a fine smoke

PowerShell:

```powershell
pwsh -File "scripts/docker/compose-smoke.ps1" -KeepStackUp
```

Bash:

```bash
bash scripts/docker/compose-smoke.sh --keep-stack-up
```

## Parametri supportati

Le due versioni espongono lo stesso set logico di parametri.

| Parametro logico | PowerShell | Bash | Significato |
| --- | --- | --- | --- |
| Env file base | `-EnvFile` | `--env-file` | File `.env` di partenza |
| Compose file | `-ComposeFile` | `--compose-file` | File Compose da usare |
| Compose file E2E | `-ComposeE2eFile` | `--compose-e2e-file` | Override E2E per il runner browser containerizzato |
| Project name isolato | `-ProjectName` | `--project-name` | Prefisso stack Docker dedicato allo smoke |
| Report path | `-ReportPath` | `--report-path` | Report markdown generato |
| Porta backend | `-FilmApiPort` | `--filmapi-port` | Porta host preferita per `filmapi` |
| Porta frontend | `-FrontendPort` | `--frontend-port` | Porta host preferita per `cinebase-web` |
| Porta Mailpit UI | `-MailpitPort` | `--mailpit-port` | Porta host preferita per Mailpit |
| Mantieni stack acceso | `-KeepStackUp` | `--keep-stack-up` | Salta il `down` finale |

## Artefatti prodotti

- report markdown: `docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md`.
- output Playwright: `frontend/CineBase.Web/test-results/`.
- container e volumi Compose temporanei con prefisso `cinebase-fase7-smoke`, rimossi a fine esecuzione salvo modalità keep-up.

## Nota FASE 7.1

La migrazione al runner browser containerizzato elimina il workaround precedente WSL -> Windows PowerShell -> `playwright.cmd` usato solo per superare il limite del pipe transport verso Edge Windows. Il percorso condiviso e verificato ora è unico e basato su Docker.

## Cosa non è ancora scriptato

Questi flussi esistono e sono usati durante lo sviluppo, ma oggi non sono incapsulati in uno script dedicato versionato:

- `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` per la suite backend completa.
- esecuzioni Playwright mirate diverse dallo smoke FASE 7.
- comandi diagnostici manuali come `docker compose ps`, `docker compose logs`, `curl` verso health endpoint o `runtime-config.js`.

Per questi casi il percorso standard resta l'uso diretto di `docker compose`, `dotnet test`, `curl` e Playwright CLI.
