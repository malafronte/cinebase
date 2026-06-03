# Deployment su Azure Container Apps

## Panoramica

CineBase è deployato su **Azure Container Apps** (ACA), un servizio serverless per container. L'infrastruttura comprende 4 container app + 1 container registry + storage + managed identity, tutti provisionati e gestiti tramite script PowerShell.

## Architettura ACA

```
Resource Group: rg-cinebase-aca
│
├── Azure Container Registry (ACR): crcinebaseaca
│   ├── filmapi:latest
│   ├── cinebase-web:latest
│   └── filmapi-seeder:latest
│
├── Log Analytics Workspace
│
├── Storage Account
│   ├── File Share: mariadb-data
│   └── File Share: media-uploads
│
├── Managed Identity (AcrPull role)
│
└── Container Apps Environment: cae-cinebase
    │
    ├── Container App: mariadb (interno, TCP 3306)
    │   └── Volume mount: mariadb-data → /var/lib/mysql
    │
    ├── Container App: filmapi (esterno, HTTPS)
    │   ├── Custom Domain: api.cinebase.it
    │   ├── Volume mount: media-uploads → /app/wwwroot/media/covers
    │   └── Secrets: DB_PASSWORD, JWT_SECRET, SMTP_*, STRIPE_*, OAUTH_*
    │
    ├── Container App: cinebase-web (esterno, HTTPS)
    │   ├── Custom Domain: www.cinebase.it
    │   └── Env vars: API_BASE_URL, MEDIA_BASE_URL, DEPLOYMENT_MODE
    │
    ├── Container App Job: filmapi-seeder (on-demand)
    │   └── Env vars: DB_*, SEED_SOURCE_MODE, TMDB_BEARER_TOKEN
    │
    └── Container App: cinebase-redirect (esterno)
        └── Redirect 301: cinebase.it → https://www.cinebase.it
```

## Diagramma di deployment

```mermaid

graph TD
    subgraph ACA["Azure Container Apps Environment"]
        WEB["cinebase-web (www.cinebase.it)"]
        API["filmapi (api.cinebase.it)"]
        REDIRECT["cinebase-redirect (apex)"]
        DB["mariadb (TCP 3306)"]
        SEEDER["filmapi-seeder (Job)"]
    end

    subgraph AZURE["Azure Services"]
        ACR["Container Registry (crcinebaseaca)"]
        STORAGE["Storage Account (Azure Files)"]
        IDENTITY["Managed Identity (AcrPull)"]
    end

    INTERNET((Internet))
    INTERNET --> WEB
    INTERNET --> API
    INTERNET --> REDIRECT
    REDIRECT -->|301 redirect| WEB

    ACR -->|pull images| WEB
    ACR -->|pull images| API
    ACR -->|pull images| DB
    IDENTITY -->|auth| ACR

    STORAGE -->|mariadb-data share| DB
    STORAGE -->|media-uploads share| API

    API --> DB
    SEEDER --> DB
    WEB --> API
```

## Script di deployment

Tutti gli script si trovano in `infra/azure/aca/`:

| Script | Descrizione |
|---|---|
| `00-variables.ps1` | Variabili di deployment (nomi risorse, region, SKU) — da copiare da `.example` e personalizzare |
| `01-provision-infra.ps1` | Provisiona Resource Group, ACR, Log Analytics, ACA Environment, Storage Account, Managed Identity |
| `10-deploy-mariadb.ps1` + `10-mariadb.containerapp.yaml` | Deploya MariaDB come container app interna |
| `20-deploy-filmapi.ps1` + `20-filmapi.containerapp.yaml` | Deploya il backend con tutte le variabili d'ambiente e secrets |
| `30-filmapi-seeder.job.yaml` | Definizione del job seeder (esecuzione on-demand via CLI) |
| `40-deploy-frontend.ps1` + `40-cinebase-web.containerapp.yaml` | Deploya il frontend con runtime config dinamico |
| `50-configure-custom-domains.ps1` | Configura domini personalizzati e certificati TLS |
| `51-deploy-redirect.ps1` + `redirect/` | Deploya il container di redirect apex domain |
| `99-smoke.ps1` | Test post-deployment |

## Flusso di deploy

### Full deployment iniziale

```bash
# 1. Provision infrastruttura
./01-provision-infra.ps1

# 2. Deploy database
./10-deploy-mariadb.ps1

# 3. Deploy backend
./20-deploy-filmapi.ps1

# 4. Esegui seeder (job on-demand)
az containerapp job start --name filmapi-seeder --resource-group rg-cinebase-aca

# 5. Deploy frontend
./40-deploy-frontend.ps1

# 6. Configura domini custom e TLS
./50-configure-custom-domains.ps1

# 7. (Opzionale) Redirect apex domain
./51-deploy-redirect.ps1

# 8. Verifica
./99-smoke.ps1
```

### Aggiornamento (ciclo senza CI/CD)

```bash
# Backend: build → push ACR → update ACA
docker build -t crcinebaseaca.azurecr.io/filmapi:latest -f backend/FilmAPI/Dockerfile .
az acr login --name crcinebaseaca
docker push crcinebaseaca.azurecr.io/filmapi:latest
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:latest

# Frontend: build → push ACR → update ACA
docker build -t crcinebaseaca.azurecr.io/cinebase-web:latest -f frontend/CineBase.Web/Dockerfile .
docker push crcinebaseaca.azurecr.io/cinebase-web:latest
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:latest
```

### Rollback

```bash
# Ripristina un tag precedente
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:dev-2026-05-30
```

## Configurazione specifica ACA

### Runtime config dinamico

Il frontend (`cinebase-web`) riceve le seguenti variabili d'ambiente che vengono iniettate in `runtime-config.js` all'avvio:

```
API_BASE_URL=https://api.cinebase.it/api
MEDIA_BASE_URL=https://api.cinebase.it/media
DEPLOYMENT_MODE=direct-backend
```

Nessuna modifica al codice è necessaria per cambiare ambiente — lo stesso identico artefatto container funziona in locale, Docker Compose e ACA.

### Secrets e variabili d'ambiente

I valori sensibili sono gestiti come **secrets** di ACA:

```
DB_PASSWORD
JWT_SECRET
SMTP_PASSWORD
STRIPE_SECRET_API_KEY
STRIPE_WEBHOOK_SECRET
GOOGLE_OAUTH_CLIENT_SECRET
MICROSOFT_OAUTH_CLIENT_SECRET
```

Le variabili non sensibili sono configurate direttamente come environment variables del container app.

### Storage

- **MariaDB**: Azure Files share `mariadb-data` montato su `/var/lib/mysql` nel container `mariadb`
- **Media uploads**: Azure Files share `media-uploads` montato su `/app/wwwroot/media/covers` nel container `filmapi`

### Managed Identity

Un'identità gestita assegnata al Container Apps Environment con ruolo `AcrPull` sulla Container Registry permette ai container app di pullare le immagini senza credenziali. In produzione è stato usato il fallback con admin credentials per un problema tecnico con la Managed Identity.

### Domini e TLS

- `www.cinebase.it` → `cinebase-web` container app
- `api.cinebase.it` → `filmapi` container app
- `cinebase.it` → `cinebase-redirect` (nginx, 301 → `https://www.cinebase.it`)

I certificati TLS sono gestiti automaticamente da Azure Container Apps (managed certificates). La validazione del dominio è stata fatta tramite record TXT nel DNS Aruba.

## Servizi esterni configurati in produzione

| Servizio | Dettagli |
|---|---|
| **SMTP** | Aruba (`smtps.aruba.it:465`, SSL) |
| **Google OAuth** | Client ID/Secret da Google Cloud Console, redirect URI `https://api.cinebase.it/auth/external/google/callback` |
| **Microsoft OAuth** | Client ID/Secret da Microsoft Entra ID, redirect URI `https://api.cinebase.it/auth/external/microsoft/callback` |
| **Stripe** | Test mode, webhook endpoint `https://api.cinebase.it/stripe/webhook` |

## Test e verifica

Dopo ogni deploy, gli script di smoke test verificano:
1. Health endpoint backend (`/api/health/ready`)
2. Health endpoint frontend (`/healthz`)
3. Catalogo film popolato
4. Login funzionante
5. Validazione UTC nella serializzazione JSON
6. Promozione automatica film `InArrivo → InCartellone`
7. Resilienza (riavvio backend senza perdita dati)
