# Tutorial Ciclo Sviluppo E Deploy Su ACA Senza CI/CD

Data: 2026-06-02
Stato: guida operativa per il ciclo completo locale → ACR → ACA senza pipeline automatizzata

---

## 1. Scopo

Questo documento è la guida operativa che copre il ciclo completo di sviluppo senza un sistema di CI/CD: dalla modifica del codice in locale, passando per build, test e verifica (con o senza Docker), fino alla ricostruzione delle immagini, push su Azure Container Registry e deploy sulle container app ACA in produzione.

L'obiettivo è fornire una routine chiara, ripetibile e a prova di errore per:

- applicare un fix o una nuova funzionalità a backend, frontend o entrambi;
- verificare che il cambiamento non introduca regressioni;
- ricostruire solo le immagini Docker necessarie;
- pushare su ACR e aggiornare le container app ACA;
- verificare che il deploy sia andato a buon fine.

---

## 2. Relazione Con Gli Altri Documenti

| Documento | Ruolo | Quando serve |
| --- | --- | --- |
| `TutorialCicloSviluppoDeployACASenzaCICD.md` | guida al ciclo dev→ACR→ACA | quando serve portare una modifica in produzione su ACA |
| `TutorialDebugESviluppoContainerizzatoConVSCode.md` | guida operativa sviluppo locale | quando serve debug, test, docker compose quotidiano |
| `TutorialDeploymentACAReale_PassoPasso.md` | cronistoria completa del deploy ACA | quando serve il contesto storico di tutti i deploy |
| `TutorialDockerComposeCineBase_PassoPasso.md` | lettura commentata del compose | quando serve capire il `docker-compose.yml` riga per riga |
| `PianoDiLavoro.md` | piano di lavoro dell'iterazione 6 | quando serve il quadro completo delle fasi |

---

## 3. Prerequisiti

### 3.1 Toolchain locale

- **Docker Desktop** o Docker Engine funzionante
- **Azure CLI** con estensione `containerapp`:
  ```powershell
  az extension add --name containerapp --yes
  az extension update --name containerapp
  ```
- **Accesso ad Azure**:
  ```powershell
  az login
  az account show
  ```
- **.NET SDK 10** (per build e test locali senza Docker)
- **Node.js 20** (per build asset frontend)
- **Repository CineBase** clonato localmente

### 3.2 File di configurazione IaC

```
infra/azure/aca/
├── 00-variables.ps1            # Variabili reali + segreti (NON committato)
├── 20-deploy-filmapi.ps1       # Deploy backend + seeder
├── 40-deploy-frontend.ps1      # Deploy frontend
├── 20-filmapi.containerapp.yaml
└── 40-cinebase-web.containerapp.yaml
```

### 3.3 Connessione ACR

```powershell
# Recupera credenziali ACR da 00-variables.ps1 o direttamente da Azure
$ACR_NAME = "crcinebaseaca"
az acr login --name $ACR_NAME

# Verifica accesso
az acr show --name $ACR_NAME --query loginServer
# → crcinebaseaca.azurecr.io
```

### 3.4 Variabili d'ambiente ricorrenti

```powershell
$RG = "rg-cinebase-aca"
$ACR = "crcinebaseaca"
$ACR_LOGIN = "crcinebaseaca.azurecr.io"
```

---

## 4. Mappa Rapida Dei File Coinvolti

| File | Ruolo nel ciclo deploy |
| --- | --- |
| `backend/FilmAPI/Dockerfile` | build immagine backend |
| `frontend/CineBase.Web/Dockerfile` | build immagine frontend |
| `docker-compose.yml` | test integrato locale pre-push |
| `.env.docker.example` | baseline env per test locale |
| `infra/azure/aca/00-variables.ps1` | variabili e segreti per ACA |
| `infra/azure/aca/20-deploy-filmapi.ps1` | script deploy backend |
| `infra/azure/aca/40-deploy-frontend.ps1` | script deploy frontend |
| ACR `crcinebaseaca.azurecr.io` | registry immagini Docker |
| ACA `filmapi` | container app backend |
| ACA `cinebase-web` | container app frontend |

---

## 5. Il Ciclo Completo: Panoramica

```text
 ┌──────────────────────────────────────────────────────────┐
 │                    AMBIENTE LOCALE                        │
 │                                                           │
 │  1. Modifica codice (backend e/o frontend)                │
 │  2. Build .NET (verifica compilazione)                    │
 │  3. dotnet test (suite backend, 596 test)                 │
 │  4. npm run test:browser (suite frontend, 51 test)        │
 │  5. docker compose up -d --build (test integrato)         │
 │  6. Verifica smoke locale (curl, browser)                 │
 │                                                           │
 ├───────────────────────────────────────────────────────────┤
 │                                                           │
 │  7. docker build + tag (immagine/i modificate)            │
 │  8. docker push (su ACR)                                  │
 │                                                           │
 ├───────────────────────────────────────────────────────────┤
 │                                                           │
 │                    AMBIENTE ACA                            │
 │                                                           │
 │  9. az containerapp update (nuova immagine)               │
 │ 10. Verifica post-deploy (health, runtime-config, smoke)  │
 │                                                           │
 └──────────────────────────────────────────────────────────┘
```

---

## 6. Step 1: Modifica Codice E Verifica Compilazione

### 6.1 Backend

Dopo aver modificato i file C#, verificare che il progetto compili senza errori o warning:

```powershell
dotnet build backend/FilmAPI/FilmAPI.csproj --no-restore
```

Per una verifica completa di tutta la soluzione (backend + frontend + test + seeder):

```powershell
dotnet build CineBase.slnx
```

Risultato atteso: `Build succeeded. 0 Warning(s), 0 Error(s)`.

### 6.2 Frontend

Dopo aver modificato HTML, CSS, JavaScript o C# del frontend:

```powershell
# Build asset (Tailwind CSS, vendor)
npm --prefix frontend/CineBase.Web run build:assets

# Build progetto .NET
dotnet build frontend/CineBase.Web/CineBase.Web.csproj --no-restore
```

Risultato atteso: `Build succeeded. 0 Warning(s), 0 Error(s)`.

### 6.3 Solo modifiche a file statici (HTML, CSS, JS)

Se la modifica riguarda solo file statici (nessuna modifica a `.cs`), la build .NET potrebbe non essere necessaria. È comunque consigliabile eseguire `npm run build:assets` se sono stati toccati file CSS/Tailwind.

---

## 7. Step 2: Esecuzione Suite Di Test

### 7.1 Backend

```powershell
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore
```

Risultato atteso: `596 passed, 0 failed, 0 skipped`.

Punto importante: la cifra esatta può cambiare nel tempo man mano che vengono aggiunti test. Verificare che il numero di test falliti sia **0**.

### 7.2 Frontend

```powershell
# Suite browser (richiede che lo stack compose sia attivo per lo smoke docker)
npm --prefix frontend/CineBase.Web run test:browser

# In alternativa, solo matrice browser (non richiede stack attivo)
npm --prefix frontend/CineBase.Web run test:browser:matrix
```

Risultato atteso: `51 passed, 0 failed` (o conteggio aggiornato). Il test `compose smoke` fallisce se eseguito da host (richiede Docker con gli alias `api.cinebase.test`) — comportamento atteso.

### 7.3 Se un test fallisce

```powershell
# Eseguire solo il test fallito per debug
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore --filter "FullyQualifiedName~NomeTest"

# Rilasciare dettaglio verboso
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore --filter "FullyQualifiedName~NomeTest" --logger "console;verbosity=detailed"
```

---

## 8. Step 3: Test Integrato Con Docker Compose

Prima di pushare su ACR, verificare che le modifiche funzionino nell'ambiente containerizzato completo.

### 8.1 Bootstrap stack pulito

```powershell
# Reset completo (distrugge volumi, ricostruisce immagini)
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d --build
```

Oppure, se il database ha già dati e non serve un reset:

```powershell
# Ricostruisce solo le immagini modificate, mantiene volumi
docker compose --env-file ".env.docker.example" up -d --build
```

### 8.2 Verifica stato

```powershell
docker compose --env-file ".env.docker.example" ps --all
```

Stato atteso:
- `mariadb` → `Up` (healthy)
- `mailpit` → `Up` (healthy)
- `filmapi` → `Up` (healthy)
- `seeder` → `Exited (0)`
- `cinebase-web` → `Up` (healthy)

### 8.3 Verifica health endpoint

```powershell
curl -i http://localhost:5000/api/health/ready
# → HTTP/1.1 200 OK
# → {"status":"ok"}

curl -i http://localhost:5001/healthz
# → HTTP/1.1 200 OK
# → {"status":"ok"}
```

### 8.4 Verifica del funzionamento (smoke rapido)

```powershell
# Home page
curl -s -o NUL -w "%{http_code}" http://localhost:5001/
# → 200

# Programmazione
curl -s -o NUL -w "%{http_code}" http://localhost:5001/programmazione
# → 200

# runtime-config.js
curl -s http://localhost:5001/js/runtime-config.js
# → apiBaseUrl corretto, showDisclaimer corretto

# Catalogo API
curl -s http://localhost:5000/api/films?pageSize=1
# → totalCount > 0

# Provider OAuth
curl -s http://localhost:5000/api/auth/external/providers
# → [] (se OAuth non configurato in locale)
```

### 8.5 Verifica browser manuale

Aprire nel browser:
- `http://localhost:5001/` — home page
- `http://localhost:5001/accedi` — login admin
- `http://localhost:5001/programmazione` — programmazione
- `http://localhost:8025/` — Mailpit (email inviate)

### 8.6 Cleanup post-test

```powershell
# Se non serve più lo stack
docker compose --env-file ".env.docker.example" down --remove-orphans

# Oppure fermare temporaneamente
docker compose --env-file ".env.docker.example" stop
```

---

## 9. Step 4: Build Immagini Docker Per ACA

**Punto importante:** ogni build riceve un tag timestamp univoco (`yyyyMMddHHmmss`) invece di usare solo `latest`. Questo permette di:
- tracciare esattamente quale versione è in esecuzione;
- fare rollback a una versione specifica senza ambiguità;
- identificare l'età di ciascuna immagine nell'ACR (la pulizia retention usa questi tag).

### 9.1 Solo backend modificato

```powershell
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
```

### 9.2 Solo frontend modificato

```powershell
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t cinebase-web:$ts -f frontend/CineBase.Web/Dockerfile .
docker tag cinebase-web:$ts crcinebaseaca.azurecr.io/cinebase-web:$ts
```

### 9.3 Entrambi modificati

```powershell
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker build -t cinebase-web:$ts -f frontend/CineBase.Web/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker tag cinebase-web:$ts crcinebaseaca.azurecr.io/cinebase-web:$ts
```

### 9.4 Verifica immagine costruita

```powershell
# Dimensione e tag (sostituire $ts con il timestamp reale)
docker images crcinebaseaca.azurecr.io/filmapi:$ts
docker images crcinebaseaca.azurecr.io/cinebase-web:$ts

# Ispezione rapida
docker image inspect crcinebaseaca.azurecr.io/filmapi:$ts --format "{{.Size}} bytes, {{.Config.User}}"
# → es. 285123456 bytes, 1654

docker image inspect crcinebaseaca.azurecr.io/cinebase-web:$ts --format "{{.Size}} bytes, {{.Config.User}}"
# → es. 210987654 bytes, 1654
```

---

## 10. Step 5: Push Su Azure Container Registry

### 10.1 Login ACR

```powershell
az acr login --name crcinebaseaca
```

Se il login fallisce, usare le credenziali admin:

```powershell
$ACR_PASSWORD = az acr credential show --name crcinebaseaca --query "passwords[0].value" -o tsv
docker login crcinebaseaca.azurecr.io -u crcinebaseaca -p $ACR_PASSWORD
```

### 10.2 Push

```powershell
# Solo backend
docker push crcinebaseaca.azurecr.io/filmapi:$ts

# Solo frontend
docker push crcinebaseaca.azurecr.io/cinebase-web:$ts

# Entrambi
docker push crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/cinebase-web:$ts
```

### 10.3 Verifica push

```powershell
# Lista tag (ordinati alfabeticamente — gli ultimi in fondo)
az acr repository show-tags --name crcinebaseaca --repository filmapi --output table
az acr repository show-tags --name crcinebaseaca --repository cinebase-web --output table

# Data ultimo aggiornamento
az acr repository show --name crcinebaseaca --repository filmapi --query lastUpdateTime
az acr repository show --name crcinebaseaca --repository cinebase-web --query lastUpdateTime
```

---

## 11. Step 6: Deploy Su ACA

### 11.1 Opzione A: deploy rapido con `az containerapp update`

Questo è il percorso più veloce quando non ci sono modifiche alle env var o ai secret:

```powershell
$RG = "rg-cinebase-aca"

# Aggiorna solo backend
az containerapp update --name filmapi --resource-group $RG --image crcinebaseaca.azurecr.io/filmapi:$ts

# Aggiorna solo frontend
az containerapp update --name cinebase-web --resource-group $RG --image crcinebaseaca.azurecr.io/cinebase-web:$ts

# Oppure entrambi
az containerapp update --name filmapi --resource-group $RG --image crcinebaseaca.azurecr.io/filmapi:$ts
az containerapp update --name cinebase-web --resource-group $RG --image crcinebaseaca.azurecr.io/cinebase-web:$ts
```

Punto importante: il tag `$ts` (timestamp `yyyyMMddHHmmss`) identifica **univocamente** l'immagine nel registry. Questo permette di:
- sapere esattamente quale versione è attiva su ogni container app;
- fare rollback a una revisione precedente specificandone il tag;
- pulire tag vecchi dall'ACR senza ambiguità (v. `TutorialGestioneImmaginiACR.md`).

Se si usa lo script IaC (`20-deploy-filmapi.ps1` o `40-deploy-frontend.ps1`), il timestamp viene generato automaticamente (salvo il caso in cui `$IMAGE_TAG = "latest"` in `00-variables.ps1`).

### 11.2 Opzione B: deploy completo con script IaC

Usare gli script versionati quando ci sono modifiche anche alle env var, ai secret o al template YAML:

```powershell
# Carica variabili e segreti
. .\infra\azure\aca\00-variables.ps1

# Deploy backend
.\infra\azure\aca\20-deploy-filmapi.ps1 -SkipConfirmation

# Deploy frontend
.\infra\azure\aca\40-deploy-frontend.ps1 -SkipConfirmation
```

Punto importante: gli script eseguono `az containerapp up` con il file YAML, che include tutte le env var, secret e volumi. Usare questa modalità quando:
- sono state aggiunte/rimosse/modificate env var;
- sono stati aggiunti/rimossi secret;
- è cambiata la configurazione dei volumi;
- è la prima volta che si fa deploy dopo modifiche al template YAML.

### 11.3 Quando usare `update` e quando lo script

| Scenario | Comando | Motivo |
| --- | --- | --- |
| Solo codice cambiato, nessuna nuova env var | `az containerapp update --image` | Veloce, non rischia di alterare env/secret esistenti |
| Nuova env var aggiunta | script IaC (`20-deploy-filmapi.ps1`) | Il YAML template contiene la nuova variabile |
| Secret modificato | `az containerapp secret set` + `update` | I secret vanno aggiornati separatamente |
| Modifiche strutturali (CPU, RAM, volumi) | script IaC | Il YAML template è la fonte di verità |

### 11.4 Monitoraggio deploy

```powershell
# Stato container app
az containerapp show --name filmapi --resource-group $RG --query "{name:name, state:properties.runningStatus, revision:properties.latestRevisionName}"
az containerapp show --name cinebase-web --resource-group $RG --query "{name:name, state:properties.runningStatus, revision:properties.latestRevisionName}"

# Elenco revisioni
az containerapp revision list --name filmapi --resource-group $RG --query "[].{name:name, active:properties.active, created:properties.createdTime}" -o table
az containerapp revision list --name cinebase-web --resource-group $RG --query "[].{name:name, active:properties.active, created:properties.createdTime}" -o table

# Log in tempo reale durante il deploy
az containerapp logs show --name filmapi --resource-group $RG --follow --tail 50
```

Risultato atteso dopo deploy: `RunningAtMaxScale` per entrambe le container app.

---

## 12. Step 7: Verifica Post-Deploy

### 12.1 Health endpoint

```powershell
# Backend
curl -i https://api.cinebase.it/api/health/ready
# → HTTP/2 200
# → {"status":"ok"}

# Frontend
curl -i https://www.cinebase.it/healthz
# → HTTP/2 200
# → {"status":"ok"}

# Redirect apex
curl -i http://cinebase.it/
# → HTTP/1.1 301
# → Location: https://www.cinebase.it/
```

### 12.2 Configurazione runtime frontend

```powershell
curl -s https://www.cinebase.it/js/runtime-config.js
```

Verificare che:
- `apiBaseUrl` punti a `https://api.cinebase.it/api`
- `mediaBaseUrl` punti a `https://api.cinebase.it/media` o `/media`
- `showDisclaimer` sia `'true'` o `'false'` come atteso
- `deploymentMode` sia `'direct-backend'`

### 12.3 Pagine pubbliche

```powershell
# Home page
curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/
# → 200

# Programmazione
curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/programmazione
# → 200

# Scheda film
curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/film/1-oppenheimer
# → 200

# Login
curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/accedi
# → 200
```

### 12.4 API backend

```powershell
# Catalogo
curl -s https://api.cinebase.it/api/films?pageSize=1 | ConvertFrom-Json | Select-Object totalCount
# → totalCount > 0

# Provider OAuth
curl -s https://api.cinebase.it/api/auth/external/providers
# → [{"name":"Google",...},{"name":"Microsoft",...}]

# Configurazione frontend
curl -s https://api.cinebase.it/api/config/frontend
# → stripeCheckoutEnabled, legalVersion, ecc.
```

### 12.5 Test manuale browser

Aprire in una finestra anonima/incognito:
1. `https://www.cinebase.it/` — home page, landing hero, film in evidenza
2. `https://www.cinebase.it/accedi` — login con credenziali admin
3. `https://www.cinebase.it/programmazione` — catalogo, date, spettacoli
4. Selezionare un film, verificare scheda con poster e trailer
5. Verificare che il disclaimer banner appaia (prima visita, se `SHOW_DISCLAIMER=true`)

### 12.6 Verifica funzionalità critiche

| Funzionalità | Come verificare | URL/Endpoint |
| --- | --- | --- |
| Login Google | Pulsante "Accedi con Google" su `/accedi` | reindirizza a Google OAuth |
| Login Microsoft | Pulsante "Accedi con Microsoft" su `/accedi` | reindirizza a Microsoft Entra ID |
| Registrazione | Form su `/registrazione` | email di conferma ricevuta |
| Reset password | Link "Password dimenticata" su `/accedi` | email di reset ricevuta |
| Stripe checkout | Selezionare biglietti, andare al pagamento | reindirizza a Stripe Checkout |
| Area admin | Login come admin, `/admin/dashboard` | dashboard accessibile, statistiche visibili |

---

## 13. Varianti Del Ciclo Per Scenario

### 13.1 Fix rapido solo frontend (HTML, CSS, JS)

```powershell
# 1. Modifica file statici
# 2. Build asset (se CSS toccato)
npm --prefix frontend/CineBase.Web run build:assets

# 3. Test browser
npm --prefix frontend/CineBase.Web run test:browser

# 4. Build, tag e push
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t cinebase-web:$ts -f frontend/CineBase.Web/Dockerfile .
docker tag cinebase-web:$ts crcinebaseaca.azurecr.io/cinebase-web:$ts
docker push crcinebaseaca.azurecr.io/cinebase-web:$ts

# 5. Deploy
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:$ts

# 6. Verifica
curl -s https://www.cinebase.it/healthz
# → {"status":"ok"}
```

### 13.2 Fix rapido solo backend (C#)

```powershell
# 1. Modifica codice C#
# 2. Build e test
dotnet build CineBase.slnx
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore
# → 596 passed

# 3. Test integrato con compose (opzionale ma consigliato)
docker compose --env-file ".env.docker.example" up -d --build
curl http://localhost:5000/api/health/ready
docker compose --env-file ".env.docker.example" down

# 4. Build, tag e push
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts

# 5. Deploy
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts

# 6. Verifica
curl -s https://api.cinebase.it/api/health/ready
# → {"status":"ok"}
```

### 13.3 Nuova feature full-stack (backend + frontend)

```powershell
# 1. Modifica codice backend e frontend

# 2. Build e test backend
dotnet build CineBase.slnx
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore

# 3. Build e test frontend
npm --prefix frontend/CineBase.Web run build:assets
dotnet build frontend/CineBase.Web/CineBase.Web.csproj --no-restore
npm --prefix frontend/CineBase.Web run test:browser

# 4. Test integrato compose
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" ps --all
# ... verifiche smoke ...
docker compose --env-file ".env.docker.example" down

# 5. Build, tag e push
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker build -t cinebase-web:$ts -f frontend/CineBase.Web/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker tag cinebase-web:$ts crcinebaseaca.azurecr.io/cinebase-web:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/cinebase-web:$ts

# 6. Deploy
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:$ts

# 7. Verifica
curl -s https://api.cinebase.it/api/health/ready
curl -s https://www.cinebase.it/healthz
```

### 13.4 Feature che richiede nuove env var

```powershell
# 1. Modifica codice + docker-compose.yml + .env.docker.example (per test locale)

# 2. Aggiorna template YAML (es. 20-filmapi.containerapp.yaml)
#    Aggiungi la nuova env var con placeholder ${NOME_VAR}

# 3. Aggiorna script di deploy (es. 20-deploy-filmapi.ps1)
#    Aggiungi la sostituzione del placeholder nel blocco YAML

# 4. Aggiorna 00-variables.example.ps1 e 00-variables.ps1

# 5. Test locale
docker compose --env-file ".env.docker.example" up -d --build

# 6. Build, push, e deploy via script (non via update singolo)
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts
. .\infra\azure\aca\00-variables.ps1
.\infra\azure\aca\20-deploy-filmapi.ps1 -SkipConfirmation

# 7. Verifica
curl -s https://api.cinebase.it/api/health/ready
```

### 13.5 Aggiornare un secret ACA

```powershell
# Esempio: aggiornare la chiave secret Stripe
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets "stripe-secret=sk_test_nuova_chiave"

# Riavviare la revisione per caricare il nuovo secret
$REVISION = az containerapp show --name filmapi --resource-group rg-cinebase-aca --query properties.latestRevisionName -o tsv
az containerapp revision restart --name filmapi --resource-group rg-cinebase-aca --revision $REVISION

# Verifica
curl -s https://api.cinebase.it/api/health/ready
```

### 13.6 Modifica al database (nuova migrazione EF Core)

Quando si aggiunge o modifica una migration Entity Framework Core, il nuovo schema viene incluso nell'assembly compilato. Il backend applica automaticamente `MigrateAsync()` all'avvio, quindi la migration viene eseguita senza comandi manuali sul database ACA.

```powershell
# 1. Aggiungere la migration nel progetto backend
dotnet ef migrations add NomeMigration --project backend/FilmAPI/FilmAPI.csproj --startup-project backend/FilmAPI/FilmAPI.csproj

# 2. Verificare che la soluzione compili (migration + eventuali modifiche al modello)
dotnet build CineBase.slnx

# 3. Eseguire la suite test backend (verifica che i test non siano rotti dal nuovo schema)
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore
# → tutti PASS

# 4. Test integrato: avviare stack pulito e verificare che MigrateAsync() venga eseguito
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" logs filmapi | Select-String "Migrate"

# 5. Verifica smoke locale
curl -s http://localhost:5000/api/health/ready
curl -s http://localhost:5000/api/films?pageSize=1
docker compose --env-file ".env.docker.example" down

# 6. Build e push immagine backend (la migration è dentro la DLL)
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts

# 7. Deploy ACA — il backend all'avvio eseguirà MigrateAsync() sul DB esistente
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts

# 8. Monitora i log per verificare che la migration sia stata applicata
Start-Sleep -Seconds 20
az containerapp logs show --name filmapi --resource-group rg-cinebase-aca --tail 50 | Select-String "Migrate"

# 9. Verifica
curl -s https://api.cinebase.it/api/health/ready
```

Punti importanti:
- **Mai eseguire `dotnet ef database update` contro il DB ACA** — il database è accessibile solo dall'interno della rete ACA. `MigrateAsync()` nel bootstrap del backend è il meccanismo corretto.
- Se la migration modifica tabelle esistenti con molti dati, il primo avvio potrebbe richiedere più tempo. Monitorare i log.
- Il seeder (`FilmApiSeeder`) ha un `ProjectReference` verso `FilmAPI`: se la migration tocca entità usate anche dal seeder, verificare che `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` compili senza errori.
- In caso di migration distruttiva (colonne rimosse, tipi cambiati) che richiede un reseed completo, seguire lo scenario 13.8.

### 13.7 Modifica allo snapshot del catalogo (catalog-snapshot.json)

Se si aggiornano i dati del catalogo (nuovi film, nuove categorie, correzioni titoli) senza modificare codice:

```powershell
# 1. Rigenerare lo snapshot (richiede TMDB_BEARER_TOKEN in .env.docker)
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot

# 2. Verificare che catalog-snapshot.json sia valido
#    Controllare a mano che i titoli, le trame e i poster siano corretti
#    Il file si trova in: backend/scripts/FilmApiSeeder/data/catalog-snapshot.json
#    I poster in: backend/FilmAPI/wwwroot/media/posters/snapshot/

# 3. Test locale con docker compose
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" ps --all
# Seeder deve risultare Exited (0)

# 4. Verifica smoke
curl -s http://localhost:5000/api/films?pageSize=1
# → totalCount corretto

# 5. Test browser: verificare qualche scheda film con poster e trailer
#    http://localhost:5001/film/475557-joker

# 6. Cleanup
docker compose --env-file ".env.docker.example" down

# 7. Build e push SOLO immagine seeder (lo snapshot è dentro l'immagine seeder)
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t cinebase-seeder:$ts -f backend/scripts/FilmApiSeeder/Dockerfile .
docker tag cinebase-seeder:$ts crcinebaseaca.azurecr.io/cinebase-seeder:$ts
docker push crcinebaseaca.azurecr.io/cinebase-seeder:$ts

# NOTA: l'immagine backend (filmapi) NON va ricostruita se il codice C# non è cambiato.
# I poster statici serviti dal backend sono già dentro l'immagine seeder e vengono
# copiati nello snapshot — ma il backend serve i poster dalla cartella wwwroot/media/posters/snapshot/
# che è nella sua immagine. Quindi:
# - se lo snapshot ha nuovi poster (immagini): ricostruire ANCHE filmapi
# - se lo snapshot ha solo dati JSON modificati: basta ricostruire il seeder

# 8. Se necessario (nuovi poster), rebuild backend
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts

# 9. Deploy ACA: aggiorna backend (se ricostruito) + riseeda il catalogo
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts

# 10. Eseguire il job seeder su ACA con reset completo
az containerapp job start --name filmapi-seeder --resource-group rg-cinebase-aca --args "--reset-all --force"

# 11. Monitorare il completamento del job
az containerapp job execution list --name filmapi-seeder --resource-group rg-cinebase-aca -o table
# Atteso: "Succeeded"

# 12. Verifica
curl -s https://api.cinebase.it/api/films?pageSize=1
# → totalCount corretto con i nuovi dati
```

Punto importante: il job seeder su ACA non viene aggiornato automaticamente quando si modifica `catalog-snapshot.json`. Per riseedare il catalogo su ACA con il nuovo snapshot occorre:
1. Pushare la nuova immagine seeder su ACR (step 7)
2. Eseguire il job ACA con `az containerapp job start --args "--reset-all --force"` (step 10)

Il job ACA usa sempre l'immagine specificata al momento dell'ultimo deploy (`20-deploy-filmapi.ps1`). Se l'immagine seeder viene aggiornata su ACR senza rieseguire il deploy script, il job va avviato manualmente con `--args`.

### 13.8 Modifica al codice del seeder (Program.cs del seeder)

Quando si modifica la logica di seed in `backend/scripts/FilmApiSeeder/Program.cs`:

```powershell
# 1. Modifica il codice del seeder

# 2. Build e test
dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj --no-restore
# Verifica anche che FilmAPI (riferimento di progetto) compili
dotnet build backend/FilmAPI/FilmAPI.csproj --no-restore

# 3. Test seeder in locale contro un DB docker-compose pulito
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d mariadb filmapi --build
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force
docker compose --env-file ".env.docker.example" logs seeder
# → verifica output, conteggi, assenza errori

# 4. Esegui la suite test (i test seeder sono dentro la suite backend)
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore --filter "FullyQualifiedName~FilmApiSeederIntegrationTests"
# → tutti PASS

# 5. Cleanup
docker compose --env-file ".env.docker.example" down -v --remove-orphans

# 6. Build e push ENTRAMBE le immagini:
#    - filmapi (perché il seeder ha ProjectReference → FilmAPI, e il codice di FilmAPI
#      potrebbe essere cambiato se il seeder tocca servizi/entità condivise)
#    - cinebase-seeder (il seeder stesso)
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker build -t cinebase-seeder:$ts -f backend/scripts/FilmApiSeeder/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker tag cinebase-seeder:$ts crcinebaseaca.azurecr.io/cinebase-seeder:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/cinebase-seeder:$ts

# 7. Deploy ACA: aggiorna backend e riseeda
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts
az containerapp job start --name filmapi-seeder --resource-group rg-cinebase-aca --args "--reset-all --force"

# 8. Monitora
az containerapp job execution list --name filmapi-seeder --resource-group rg-cinebase-aca -o table

# 9. Verifica
curl -s https://api.cinebase.it/api/health/ready
curl -s https://api.cinebase.it/api/films?pageSize=1
```

Punto importante: anche se modifichi solo `FilmApiSeeder/Program.cs`, devi **sempre** ricostruire anche `filmapi` se il seeder ha un `ProjectReference` verso `FilmAPI` e il cambiamento tocca tipi condivisi. Se la modifica è puramente interna al seeder (es. solo logging), puoi ricostruire solo `cinebase-seeder`. Nel dubbio, ricostruisci entrambe.

### 13.9 Riseedare il catalogo su ACA senza modifiche al codice

Scenario: il catalogo su ACA ha dati corrotti o si vuole semplicemente rigenerare la programmazione senza toccare film e cinema.

```powershell
$RG = "rg-cinebase-aca"

# Opzione A: riseedare solo la programmazione (show) — film e cinema restano intatti
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-shows --force"

# Opzione B: riseedare tutto (catalogo + programmazione) da zero
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-all --force"

# Opzione C: seed completo da una data specifica (es. programmazione feriale da luglio)
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-all --force --start-date 2026-07-01 --days 14"

# Monitora completamento
az containerapp job execution list --name filmapi-seeder --resource-group $RG -o table

# Verifica
curl -s https://api.cinebase.it/api/films?pageSize=1
curl -s "https://api.cinebase.it/api/shows?page=1&pageSize=5"
```

Questa operazione non richiede rebuild di immagini né deploy: il job ACA usa l'ultima immagine seeder disponibile.

### 13.10 Append non distruttivo della programmazione

Lo scenario più utile in produzione: il sistema ha già acquisti e utenti e si vuole solo **aggiungere** nuove settimane di programmazione senza toccare i dati esistenti.

```powershell
$RG = "rg-cinebase-aca"

# Modo 1: append 4 settimane (default), auto-detect dell'ultima data
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--append-schedule"

# Modo 2: append 6 settimane da una data specifica
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--append-schedule --start-date 2026-08-01 --weeks 6"

# Modo 3: append 30 giorni esatti
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--append-schedule --days 30"

# Monitora completamento
az containerapp job execution list --name filmapi-seeder --resource-group $RG -o table

# Verifica — il totalCount dovrebbe essere aumentato senza perdita di acquisti pregressi
curl -s https://api.cinebase.it/api/shows?page=1&pageSize=1 | grep totalCount
curl -s https://api.cinebase.it/api/health/ready
```

**Come funziona l'append mode:**

1. **Graduation**: i film `InArrivo` con `DataRilascio <= startDate` vengono promossi a `InCartellone` e ricevono show nel nuovo intervallo di date. La loro esclusione da future selezioni `InArrivo` è garantita dalla presenza di show attivi.
2. **Nuovi InArrivo**: vengono selezionati fino a 8 nuovi film `InArrivo` dalla riserva offline (i film dello snapshot non ancora ciclati).
3. **Esaurimento riserva**: quando tutti gli 80 film dello snapshot hanno già avuto show, la riserva è esaurita.
4. **Arricchimento TMDB**: se `TMDB_BEARER_TOKEN` è configurato sul job ACA, il seeder recupera automaticamente nuovi film da TMDB (con titoli e descrizioni in italiano) e li aggiunge come `InArrivo`.
5. **Senza TMDB**: se il token non è disponibile, il seeder avvisa che la riserva è esaurita ("Riserva offline esaurita. Per arricchire il catalogo, esegui con TMDB_BEARER_TOKEN"). L'append prosegue comunque, ma senza nuovi film `InArrivo`.

**Scheduling dinamico e pubblicazione show:**

- La generazione show usa un algoritmo iterativo basato sulla durata reale del film: ogni show occupa `durata_film + SHOW_PRESHOW_MINUTES + SHOW_INTERVAL_MINUTES` minuti, con `SHOW_TURNAROUND_MINUTES` di buffer tra show. Non più slot fissi 3/4 al giorno.
- Le env var `SHOW_PRESHOW_MINUTES` (default 15), `SHOW_INTERVAL_MINUTES` (15) e `SHOW_TURNAROUND_MINUTES` (30) sono configurabili e devono essere propagate al job seeder su ACA.
- Gli show per film `InArrivo` vengono creati con `IsPublished = false` e `PublishAtUtc = DataRilascio`; il `CatalogLifecycleService` del backend li auto-pubblica alla data di rilascio. Dopo la graduation, i nuovi show nel periodo append hanno `IsPublished = true`.

**Verifica del comportamento:**

```powershell
# Prima dell'append: conta i film InArrivo
curl -s "https://api.cinebase.it/api/films?stato=InArrivo&pageSize=1" | grep totalCount
# → 8

# Dopo l'append: dovrebbero esserci ancora 8 film InArrivo (nuovi)
curl -s "https://api.cinebase.it/api/films?stato=InArrivo&pageSize=1" | grep totalCount
# → 8 (se riserva sufficiente o TMDB disponibile)

# Se il conteggio è < 8, la riserva offline è esaurita e TMDB non è configurato
```

Punti importanti sull'append mode:
- **Nessun dato viene cancellato**: film, cinema, utenti, acquisti restano intatti
- **Auto-detect**: se non specifichi `--start-date`, il sistema trova l'ultimo show e parte dal giorno dopo
- **Rotazione film**: i film `InArrivo` vengono ruotati a ogni append (graduation + nuovi)
- **Show duplicati**: impossibili — la chiave unica `{CinemaId, SalaId, StartAtUtc}` impedisce duplicati
- **Niente `--force`**: append è sempre non distruttivo, non richiede conferma
- **Container ACA**: nessuna modifica all'immagine — i flag sono passati come args al job start
- **TMDB opzionale**: per il funzionamento base bastano gli 80 film dello snapshot (~10 append prima dell'esaurimento); per cicli illimitati serve `TMDB_BEARER_TOKEN`

**Aggiornamento immagine seeder su ACA:**

Se il codice del seeder è stato modificato, ricostruire e pushare l'immagine:

```powershell
# Build immagine seeder
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t cinebase-seeder:$ts -f backend/scripts/FilmApiSeeder/Dockerfile .

# Push su ACR
az acr login --name crcinebaseaca
docker tag cinebase-seeder:$ts crcinebaseaca.azurecr.io/cinebase-seeder:$ts
docker push crcinebaseaca.azurecr.io/cinebase-seeder:$ts

# Verifica
az acr repository show-tags --name crcinebaseaca --repository cinebase-seeder --output table
```

Il job ACA usa l'ultima immagine disponibile tramite il tag timestamp. Se l'immagine è stata pushatta dopo l'ultimo deploy dello script IaC, eseguire manualmente `az containerapp job start`.

### 13.11 Seed completo da data specifica

Per generare l'intero catalogo a partire da una data arbitraria (es. per simulare un periodo futuro):

```powershell
$RG = "rg-cinebase-aca"

# Seed completo da zero a partire dal 1° settembre per 21 giorni
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-all --force --start-date 2026-09-01 --days 21"

# Stesso, ma usando --weeks
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-all --force --start-date 2026-09-01 --weeks 3"

# Monitora
az containerapp job execution list --name filmapi-seeder --resource-group $RG -o table

# Verifica: il primo show deve essere del 1° settembre
curl -s "https://api.cinebase.it/api/shows?page=1&pageSize=1&sortBy=data" | ConvertFrom-Json | Select-Object -ExpandProperty items | Select-Object -First 1 -ExpandProperty startAtUtc
```

`--start-date` funziona con tutte le modalità (default, `--reset-shows`, `--reset-all`, `--append-schedule`). Se non specificato, il default è la data odierna.

---

## 14. Comandi Rapidi Di Riferimento

### 14.1 Sequenza completa per backend

```powershell
# === LOCALE ===
dotnet build CineBase.slnx
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore

# (opzionale) Test integrato
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" ps --all
curl -s http://localhost:5000/api/health/ready
docker compose --env-file ".env.docker.example" down

# === BUILD E PUSH ===
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts

# === DEPLOY ACA ===
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts

# === VERIFICA ===
Start-Sleep -Seconds 15
az containerapp show --name filmapi --resource-group rg-cinebase-aca --query properties.runningStatus
curl -s https://api.cinebase.it/api/health/ready
```

### 14.2 Sequenza completa per frontend

```powershell
# === LOCALE ===
npm --prefix frontend/CineBase.Web run build:assets
dotnet build frontend/CineBase.Web/CineBase.Web.csproj --no-restore
npm --prefix frontend/CineBase.Web run test:browser

# === BUILD E PUSH ===
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t cinebase-web:$ts -f frontend/CineBase.Web/Dockerfile .
docker tag cinebase-web:$ts crcinebaseaca.azurecr.io/cinebase-web:$ts
docker push crcinebaseaca.azurecr.io/cinebase-web:$ts

# === DEPLOY ACA ===
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:$ts

# === VERIFICA ===
Start-Sleep -Seconds 10
az containerapp show --name cinebase-web --resource-group rg-cinebase-aca --query properties.runningStatus
curl -s https://www.cinebase.it/healthz
```

### 14.3 Sequenza completa full-stack

```powershell
# === LOCALE ===
dotnet build CineBase.slnx
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore
npm --prefix frontend/CineBase.Web run build:assets
npm --prefix frontend/CineBase.Web run test:browser

# === BUILD E PUSH ===
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker build -t cinebase-web:$ts -f frontend/CineBase.Web/Dockerfile .
docker tag filmapi:$ts crcinebaseaca.azurecr.io/filmapi:$ts
docker tag cinebase-web:$ts crcinebaseaca.azurecr.io/cinebase-web:$ts
docker push crcinebaseaca.azurecr.io/filmapi:$ts
docker push crcinebaseaca.azurecr.io/cinebase-web:$ts

# === DEPLOY ACA ===
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:$ts
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:$ts

# === VERIFICA ===
Start-Sleep -Seconds 20
az containerapp list --resource-group rg-cinebase-aca --query "[].{Name:name, State:properties.runningStatus}" -o table
curl -s https://api.cinebase.it/api/health/ready
curl -s https://www.cinebase.it/healthz
```

### 14.4 Verifica rapida post-deploy (one-liner)

```powershell
$RG="rg-cinebase-aca"; az containerapp list --resource-group $RG --query "[].{Name:name, State:properties.runningStatus}" -o table; Write-Host "---"; curl -s https://api.cinebase.it/api/health/ready; Write-Host "---"; curl -s https://www.cinebase.it/healthz
```

---

## 15. Check-List Pre-Deploy

Prima di eseguire il push su ACR e il deploy su ACA, verificare questa lista:

- [ ] `dotnet build CineBase.slnx` → 0 error, 0 warning
- [ ] `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` → tutti PASS
- [ ] `npm --prefix frontend/CineBase.Web run test:browser` → tutti PASS (escluso compose smoke)
- [ ] `docker compose --env-file ".env.docker.example" config` → nessun errore di configurazione
- [ ] `docker compose --env-file ".env.docker.example" up -d --build` → tutti i container healthy
- [ ] `curl http://localhost:5000/api/health/ready` → 200
- [ ] `curl http://localhost:5001/healthz` → 200
- [ ] Nessuna env var nuova dimenticata nei template YAML
- [ ] `00-variables.ps1` senza duplicati
- [ ] Credenziali ACR funzionanti: `az acr login --name crcinebaseaca`

---

## 16. Troubleshooting

### 16.1 `az acr login` fallisce

```powershell
# Verifica che la sottoscrizione sia corretta
az account show

# Prova con credenziali admin
$ACR_PWD = az acr credential show --name crcinebaseaca --query "passwords[0].value" -o tsv
docker login crcinebaseaca.azurecr.io -u crcinebaseaca -p $ACR_PWD
```

### 16.2 `docker push` fallisce ("unauthorized")

```powershell
# Riloggare su ACR
az acr login --name crcinebaseaca --expose-token
docker login crcinebaseaca.azurecr.io -u 00000000-0000-0000-0000-000000000000 -p $(az acr login --name crcinebaseaca --expose-token --query accessToken -o tsv)
```

### 16.3 Container app non raggiunge `RunningAtMaxScale` dopo update

```powershell
# Controlla i log per errori di bootstrap
az containerapp logs show --name filmapi --resource-group rg-cinebase-aca --tail 100

# Controlla lo stato della revisione
az containerapp revision list --name filmapi --resource-group rg-cinebase-aca -o table

# Se una revisione è bloccata, attiva forzatamente la più recente
az containerapp revision activate --name filmapi --resource-group rg-cinebase-aca --revision filmapi--00000XX
```

### 16.4 Errore "Invalid API Key: placeholder" su Stripe

Il secret `stripe-secret` su ACA non è stato aggiornato. Vedi sezione 13.5 (Aggiornare un secret ACA).

### 16.5 Domini custom sovrascritti dopo deploy via script

Gli script di deploy (opzione B) possono sovrascrivere `CORS_ALLOWED_ORIGINS` e `API_BASE_URL`/`MEDIA_BASE_URL` con i FQDN Azure se eseguiti senza aver prima verificato `00-variables.ps1`.

Ripristino manuale:

```powershell
az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars "CORS_ALLOWED_ORIGINS=https://www.cinebase.it" "FRONTEND_PUBLIC_BASE_URL=https://www.cinebase.it"
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --set-env-vars "API_BASE_URL=https://api.cinebase.it/api"
```

### 16.6 Immagine Docker non riflette le modifiche

```powershell
# Verifica che l'immagine locale sia stata ricostruita
docker images crcinebaseaca.azurecr.io/filmapi --format "{{.CreatedAt}}"

# Forza rebuild senza cache
docker build --no-cache -t crcinebaseaca.azurecr.io/filmapi:latest -f backend/FilmAPI/Dockerfile .
```

### 16.7 La nuova revisione non riceve traffico

```powershell
# Verifica quale revisione è attiva
az containerapp revision list --name filmapi --resource-group rg-cinebase-aca --query "[?properties.active].{name:name, traffic:properties.trafficWeight}" -o table

# Se necessario, disattiva la vecchia revisione
az containerapp revision deactivate --name filmapi --resource-group rg-cinebase-aca --revision filmapi--vecchia_revisione
```

### 16.8 Timeout durante il deploy

```powershell
# Aumenta il timeout del comando (default 10 minuti è sufficiente per immagini < 500 MB)
# Se l'immagine è molto grande, verificare che il push sia completato

# Log durante il deploy
az containerapp logs show --name filmapi --resource-group rg-cinebase-aca --follow
```

---

## 17. Rollback Rapido

Se il nuovo deploy causa problemi, ripristinare la revisione precedente:

```powershell
$RG = "rg-cinebase-aca"

# Elenca revisioni per trovare quella precedente funzionante
az containerapp revision list --name filmapi --resource-group $RG --query "[].{name:name, active:properties.active, created:properties.createdTime}" -o table

# Attiva la revisione precedente (es. filmapi--0000011)
az containerapp revision activate --name filmapi --resource-group $RG --revision filmapi--0000011

# Verifica
az containerapp show --name filmapi --resource-group $RG --query "{revision:properties.latestRevisionName, state:properties.runningStatus}"
```

---

## 18. Domini Custom Su ACA: Secondo Livello Vs Terzo Livello

Questa e' la parte da seguire alla lettera quando bisogna collegare o ricreare i domini custom su Azure Container Apps con DNS Aruba.

Distinzione fondamentale:

| Caso | Esempio | Tipo DNS | Metodo corretto ACA | Container app |
| --- | --- | --- | --- | --- |
| **Dominio di secondo livello (apex)** | `cinebase.it` | `A @` | `HTTP` | `cinebase-redirect` |
| **Dominio di terzo livello (sottodominio)** | `www.cinebase.it`, `api.cinebase.it` | `CNAME` | `CNAME` | `cinebase-web`, `filmapi` |

Errore da evitare:

- **non** usare il flusso `TXT` per `cinebase.it` su ACA CLI;
- **non** usare `CNAME` per `cinebase.it`;
- **non** ricreare il certificato managed piu' volte mentre e' `Pending`;
- **non** spegnere `cinebase-redirect` se `cinebase.it` deve fare redirect a `www.cinebase.it`.

### 18.1 Variabili comuni

```powershell
$RG = "rg-cinebase-aca"
$ENV = "cae-cinebase"
```

### 18.2 Dominio di secondo livello: `cinebase.it`

Questo e' il caso che ci ha fatto perdere piu' tempo. La procedura corretta che ha funzionato e' questa.

#### DNS Aruba da impostare

Recupera i valori reali da Azure:

```powershell
az containerapp env show --name $ENV --resource-group $RG --query "properties.staticIp" -o tsv
# -> 9.235.139.40

az containerapp show --name cinebase-redirect --resource-group $RG --query "properties.customDomainVerificationId" -o tsv
# -> 1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F
```

Su Aruba configurare:

| Tipo | Nome host | Valore |
| --- | --- | --- |
| `A` | `@` | `9.235.139.40` |
| `TXT` | `asuid` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

Verifica DNS:

```powershell
nslookup cinebase.it 1.1.1.1
nslookup -type=TXT asuid.cinebase.it 1.1.1.1
```

#### Comandi ACA esatti da eseguire

1. Aggiungi il dominio custom al container `cinebase-redirect`:

```powershell
az containerapp hostname add `
  --name cinebase-redirect `
  --resource-group $RG `
  --hostname cinebase.it
```

2. Richiedi il certificato managed con il metodo corretto `HTTP`:

```powershell
az containerapp hostname bind `
  --name cinebase-redirect `
  --resource-group $RG `
  --hostname cinebase.it `
  --environment $ENV `
  --validation-method HTTP
```

3. Se il comando sopra resta a lungo in esecuzione o termina per timeout, **non rifarlo subito**. Controlla invece lo stato del certificato creato:

```powershell
az containerapp env certificate list `
  --name $ENV `
  --resource-group $RG `
  --query "[?properties.subjectName=='cinebase.it'].{name:name,state:properties.provisioningState,method:properties.validationMethod}" -o table
```

Risultato atteso:

- `method` = `HTTP`
- `state` = `Succeeded`

4. Recupera il nome reale del certificato emesso:

```powershell
$APEX_CERT = az containerapp env certificate list `
  --name $ENV `
  --resource-group $RG `
  --query "[?properties.subjectName=='cinebase.it'].name | [0]" -o tsv

$APEX_CERT
```

Nel nostro caso reale il certificato emesso era:

```powershell
mc-cae-cinebase-cinebase-it-3948
```

5. Fai il bind esplicito del certificato al dominio:

```powershell
az containerapp hostname bind `
  --name cinebase-redirect `
  --resource-group $RG `
  --hostname cinebase.it `
  --environment $ENV `
  --certificate $APEX_CERT
```

6. Disabilita HTTP insicuro sul redirect app:

```powershell
az containerapp ingress update `
  --name cinebase-redirect `
  --resource-group $RG `
  --type external `
  --target-port 8080
```

Questo porta `allowInsecure` a `false`.

#### Verifica finale apex

```powershell
curl -I -s http://cinebase.it
# -> HTTP/1.1 301 Moved Permanently
# -> Location: https://cinebase.it/

curl -I -s https://cinebase.it
# -> HTTP/2 301
# -> Location: https://www.cinebase.it/

az containerapp show `
  --name cinebase-redirect `
  --resource-group $RG `
  --query "properties.configuration.ingress.customDomains" -o json
```

Risultato atteso sul bind:

```json
[
  {
    "bindingType": "SniEnabled",
    "name": "cinebase.it"
  }
]
```

#### Perche' serve `cinebase-redirect`

`cinebase.it` non deve mostrare il frontend direttamente: deve fare redirect permanente a `https://www.cinebase.it`. Per questo serve una container app dedicata con Nginx che risponda con `301`.

Flusso finale reale:

```text
http://cinebase.it  ->  https://cinebase.it  ->  https://www.cinebase.it
```

### 18.3 Dominio di terzo livello: `www.cinebase.it`

Per i sottodomini il flusso e' diverso e molto piu' semplice: si usa `CNAME`.

#### Recupera FQDN e codice verifica

```powershell
$WEB_FQDN = az containerapp show --name cinebase-web --resource-group $RG --query "properties.configuration.ingress.fqdn" -o tsv
$WEB_ASUID = az containerapp show --name cinebase-web --resource-group $RG --query "properties.customDomainVerificationId" -o tsv

$WEB_FQDN
$WEB_ASUID
```

Nel nostro caso reale:

```powershell
$WEB_FQDN
# -> cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io

$WEB_ASUID
# -> 1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F
```

#### DNS Aruba da impostare

| Tipo | Nome host | Valore |
| --- | --- | --- |
| `CNAME` | `www` | `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| `TXT` | `asuid.www` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

#### Comandi ACA

```powershell
az containerapp hostname add `
  --name cinebase-web `
  --resource-group $RG `
  --hostname www.cinebase.it

az containerapp hostname bind `
  --name cinebase-web `
  --resource-group $RG `
  --hostname www.cinebase.it `
  --environment $ENV `
  --validation-method CNAME
```

#### Verifica finale `www`

```powershell
curl -I -s https://www.cinebase.it
curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/healthz
```

### 18.4 Dominio di terzo livello: `api.cinebase.it`

Procedura identica a `www`, ma sul container `filmapi`.

#### Recupera FQDN e codice verifica

```powershell
$API_FQDN = az containerapp show --name filmapi --resource-group $RG --query "properties.configuration.ingress.fqdn" -o tsv
$API_ASUID = az containerapp show --name filmapi --resource-group $RG --query "properties.customDomainVerificationId" -o tsv

$API_FQDN
$API_ASUID
```

Nel nostro caso reale:

```powershell
$API_FQDN
# -> filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io

$API_ASUID
# -> 1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F
```

#### DNS Aruba da impostare

| Tipo | Nome host | Valore |
| --- | --- | --- |
| `CNAME` | `api` | `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| `TXT` | `asuid.api` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

#### Comandi ACA

```powershell
az containerapp hostname add `
  --name filmapi `
  --resource-group $RG `
  --hostname api.cinebase.it

az containerapp hostname bind `
  --name filmapi `
  --resource-group $RG `
  --hostname api.cinebase.it `
  --environment $ENV `
  --validation-method CNAME
```

#### Verifica finale `api`

```powershell
curl -I -s https://api.cinebase.it/api/health/ready
curl -s https://api.cinebase.it/api/health/ready
```

### 18.5 Checklist anti-perdita-di-tempo

Se devi rifare la configurazione in futuro, segui queste regole:

1. `cinebase.it` = **Apex = HTTP**, sempre.
2. `www` e `api` = **Subdomain = CNAME**, sempre.
3. Prima sistema il DNS Aruba, poi fai il bind ACA.
4. Per l'apex, usa `cinebase-redirect`, non `cinebase-web`.
5. Se `hostname bind` per l'apex va in timeout, controlla lo stato del certificato: non ricrearlo subito.
6. Fai il bind esplicito del certificato appena passa a `Succeeded`.
7. Mantieni i record `asuid`, `asuid.www`, `asuid.api` anche dopo il successo.
8. I record TXT temporanei usati nei tentativi falliti vanno eliminati.

### 18.6 Runbook Rapido: solo `cinebase.it`

Usa questo blocco quando devi rifare solo l'apex `cinebase.it`.

#### Aruba

Deve esistere questa configurazione DNS:

| Tipo | Nome host | Valore |
| --- | --- | --- |
| `A` | `@` | `9.235.139.40` |
| `TXT` | `asuid` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

#### Azure

```powershell
$RG = "rg-cinebase-aca"
$ENV = "cae-cinebase"

az containerapp hostname add `
  --name cinebase-redirect `
  --resource-group $RG `
  --hostname cinebase.it

az containerapp hostname bind `
  --name cinebase-redirect `
  --resource-group $RG `
  --hostname cinebase.it `
  --environment $ENV `
  --validation-method HTTP

# Se il comando resta Pending o va in timeout, NON rifarlo subito.
az containerapp env certificate list `
  --name $ENV `
  --resource-group $RG `
  --query "[?properties.subjectName=='cinebase.it'].{name:name,state:properties.provisioningState,method:properties.validationMethod}" -o table

$APEX_CERT = az containerapp env certificate list `
  --name $ENV `
  --resource-group $RG `
  --query "[?properties.subjectName=='cinebase.it'].name | [0]" -o tsv

az containerapp hostname bind `
  --name cinebase-redirect `
  --resource-group $RG `
  --hostname cinebase.it `
  --environment $ENV `
  --certificate $APEX_CERT

az containerapp ingress update `
  --name cinebase-redirect `
  --resource-group $RG `
  --type external `
  --target-port 8080
```

#### Verifica

```powershell
curl -I -s http://cinebase.it
curl -I -s https://cinebase.it

az containerapp show `
  --name cinebase-redirect `
  --resource-group $RG `
  --query "properties.configuration.ingress.customDomains" -o json
```

Risultato atteso:

- `http://cinebase.it` -> `301` verso `https://cinebase.it/`
- `https://cinebase.it` -> `301` verso `https://www.cinebase.it/`
- `bindingType` = `SniEnabled`

### 18.7 Runbook Rapido: solo `www` o `api`

Usa questo blocco quando devi rifare un sottodominio.

#### Caso `www.cinebase.it`

Aruba:

| Tipo | Nome host | Valore |
| --- | --- | --- |
| `CNAME` | `www` | `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| `TXT` | `asuid.www` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

Azure:

```powershell
$RG = "rg-cinebase-aca"
$ENV = "cae-cinebase"

az containerapp hostname add `
  --name cinebase-web `
  --resource-group $RG `
  --hostname www.cinebase.it

az containerapp hostname bind `
  --name cinebase-web `
  --resource-group $RG `
  --hostname www.cinebase.it `
  --environment $ENV `
  --validation-method CNAME

curl -I -s https://www.cinebase.it
curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/healthz
```

#### Caso `api.cinebase.it`

Aruba:

| Tipo | Nome host | Valore |
| --- | --- | --- |
| `CNAME` | `api` | `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| `TXT` | `asuid.api` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

Azure:

```powershell
$RG = "rg-cinebase-aca"
$ENV = "cae-cinebase"

az containerapp hostname add `
  --name filmapi `
  --resource-group $RG `
  --hostname api.cinebase.it

az containerapp hostname bind `
  --name filmapi `
  --resource-group $RG `
  --hostname api.cinebase.it `
  --environment $ENV `
  --validation-method CNAME

curl -I -s https://api.cinebase.it/api/health/ready
curl -s https://api.cinebase.it/api/health/ready
```

---

## 19. Glossario Minimo

Questi sono i termini piu' importanti usati nella configurazione DNS e custom domain su ACA.

| Termine | Significato pratico |
| --- | --- |
| **Apex domain** | Il dominio principale, senza prefissi. Nel nostro caso: `cinebase.it`. Viene anche chiamato dominio di secondo livello o root domain. |
| **Subdomain** | Un dominio sotto il principale. Nel nostro caso: `www.cinebase.it`, `api.cinebase.it`. |
| **A record** | Record DNS che punta un nome host a un indirizzo IP. Per `cinebase.it` usiamo `A @ -> 9.235.139.40`. |
| **CNAME** | Record DNS che fa puntare un nome host a un altro nome host. Per esempio `www -> cinebase-web....azurecontainerapps.io`. |
| **TXT record** | Record DNS testuale. Su ACA serve spesso per dimostrare che il dominio e' nostro (`asuid`, token temporanei, SPF, DMARC). |
| **Host `@`** | Nel pannello DNS indica il dominio principale, cioe' `cinebase.it`. |
| **`asuid`** | Token di verifica dominio usato da Azure Container Apps per confermare che controlliamo quel dominio. Per l'apex e' `asuid`; per i sottodomini e' `asuid.www`, `asuid.api`. |
| **Managed certificate** | Certificato TLS/SSL gratuito emesso e rinnovato automaticamente da Azure Container Apps. |
| **TLS / SSL certificate** | Certificato che rende valido `https://` sul dominio. Senza certificato, `https://cinebase.it` non funziona correttamente. |
| **Ingress** | La parte di ACA che espone il container verso Internet. Se l'ingress non e' configurato correttamente, il dominio non risponde dall'esterno. |
| **Custom domain** | Un dominio nostro (`cinebase.it`, `www.cinebase.it`) associato a una container app ACA invece del dominio Azure generato automaticamente. |
| **FQDN** | Fully Qualified Domain Name. E' il nome completo generato da Azure, per esempio `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io`. |
| **Hostname bind** | Operazione con cui si associa un dominio custom a una container app e, se serve, al relativo certificato. |
| **Validation method HTTP** | Metodo corretto per validare un apex domain su ACA CLI. Nel nostro caso: `cinebase.it`. |
| **Validation method CNAME** | Metodo corretto per validare un sottodominio su ACA CLI. Nel nostro caso: `www.cinebase.it`, `api.cinebase.it`. |
| **`allowInsecure`** | Impostazione ACA che decide se accettare anche HTTP oltre a HTTPS. `true` = accetta HTTP. `false` = forza HTTPS. |
| **`bindingType: SniEnabled`** | Stato corretto di un custom domain quando il certificato TLS e' associato e attivo. Se vedi `SniEnabled`, il dominio e' protetto correttamente in HTTPS. |
| **SNI** | Server Name Indication. E' il meccanismo TLS che permette al server di sapere per quale dominio deve presentare il certificato giusto. ACA usa questo meccanismo per i custom domain. |
| **`bindingType: Disabled`** | Il dominio custom esiste sulla container app, ma non ha ancora un certificato TLS attivo associato. |
| **301 redirect** | Reindirizzamento permanente. Lo usiamo per mandare `cinebase.it` verso `https://www.cinebase.it`. |
| **`Pending`** | Stato intermedio del certificato: Azure ha accettato la richiesta ma il certificato non e' ancora stato emesso. |
| **`Succeeded`** | Stato finale corretto del certificato: il certificato e' stato emesso con successo. |

---

## 20. Riassunto Finale

Il ciclo di sviluppo senza CI/CD per CineBase segue questa routine:

1. **Modifica** → codice backend/frontend/statico, migration DB o dati seeder/snapshot
2. **Build** → `dotnet build` (0 error, 0 warning)
3. **Test** → `dotnet test` (596 PASS) + `npm run test:browser` (51 PASS)
4. **Compose** → `docker compose up -d --build` (verifica smoke locale)
5. **Docker** → `docker build` (solo immagine/i modificate)
6. **Push** → `docker push` su ACR
7. **Deploy** → `az containerapp update --image` su ACA (o script IaC per modifiche strutturali)
8. **Verifica** → health endpoint + smoke browser

La differenza chiave tra `az containerapp update --image` e lo script IaC completo:

- **`update --image`**: solo nuova immagine, env var e secret invariati. Veloce, sicuro.
- **Script IaC**: deploy completo da YAML template. Necessario quando cambiano env var, secret, volumi o risorse.

Per il deploy più frequente (fix, piccole modifiche), usare `update --image`. Per deploy infrastrutturali (nuove env var, cambio volumi), usare gli script IaC.

Regole specifiche per modifiche a database e seeder:

- **Migration EF Core**: basta ricostruire `filmapi` — `MigrateAsync()` applica la migration all'avvio.
- **Snapshot JSON (solo dati)**: basta ricostruire `cinebase-seeder` + avviare job ACA con `--reset-all --force`.
- **Snapshot con nuovi poster**: ricostruire sia `filmapi` (contiene i poster statici) sia `cinebase-seeder`.
- **Codice seeder modificato**: ricostruire sia `filmapi` (ProjectReference) sia `cinebase-seeder`.
- **Solo riseed (nessuna modifica codice)**: nessuna build — solo `az containerapp job start --args "...`.
- **Append programmazione (non distruttivo)**: `az containerapp job start --args "--append-schedule --weeks 4"` — nessuna build, nessuna cancellazione.
- **Seed da data specifica**: `az containerapp job start --args "--reset-all --force --start-date YYYY-MM-DD --days N"` — nessuna build.

Operazioni rapide sul seeder da ACA (nessun redeploy necessario):

| Operazione | Comando |
|---|---|
| Append 4 settimane (auto-detect) | `az containerapp job start --name filmapi-seeder --resource-group $RG --args "--append-schedule"` |
| Append da data specifica | `az containerapp job start ... --args "--append-schedule --start-date 2026-08-01 --weeks 6"` |
| Reset completo da data specifica | `az containerapp job start ... --args "--reset-all --force --start-date 2026-07-01 --days 14"` |
| Reset programmazione | `az containerapp job start ... --args "--reset-shows --force"` |
| Reset completo | `az containerapp job start ... --args "--reset-all --force"` |
