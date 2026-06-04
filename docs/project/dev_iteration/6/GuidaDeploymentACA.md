# Guida Deployment ACA - CineBase

Guida operativa completa per il deployment di CineBase su Azure Container Apps (ACA).

> **Versione:** Iterazione 6 (FASE 8-13)
> **Requisiti minimi:** Az CLI 2.x, Docker Desktop, sottoscrizione Azure attiva

---

## 0. Architettura

```text
                                Internet
                                    |
                    +---------------+---------------+
                    |                               |
             HTTPS (443)                      HTTPS (443)
                    |                               |
          cinebase-web (ACA)               filmapi (ACA)
          Frontend pubblico                Backend pubblico
          porta 8080 interna              porta 8080 interna
                    |                               |
                    |                    +----------+----------+
                    |                    |                     |
                    |              mariadb (ACA)       seeder (ACA Job)
                    |              Interno TCP 3306    One-shot
                    |              Azure Files mount   Snapshot/Live
                    +--------------------+
                         direct-backend
                         (CORS configurato)

Storage Account:
  ├── mariadb-data (Azure Files, ReadWrite)
  └── media-uploads (Azure Files, ReadWrite)

ACR (crcinebaseaca*):
  ├── filmapi:20260603202325
  ├── cinebase-web:20260603105704
  └── cinebase-seeder:<tag>
```

---

## 1. Prerequisiti

```powershell
# Installa/aggiorna Azure CLI
az upgrade

# Accedi ad Azure
az login

# Verifica la sottoscrizione
az account show --query "{name:name, subscriptionId:id}"

# Se hai più sottoscrizioni, seleziona quella corretta
az account set --subscription "<subscription-id>"
```

### Estensioni CLI necessarie

```powershell
az extension add --name containerapp --yes
az extension add --name log-analytics --yes
az extension update --name containerapp
```

---

## 2. Provisioning infrastruttura (FASE 8)

### 2.1 Preparazione variabili

```powershell
# Copia il template e personalizzalo
Copy-Item infra\azure\aca\00-variables.example.ps1 infra\azure\aca\00-variables.ps1

# Modifica 00-variables.ps1 con i valori desiderati
# (o lascia i default per un deploy di sviluppo)
```

### 2.2 Esecuzione provisioning

```powershell
# Dry-run (simula senza creare risorse)
.\infra\azure\aca\01-provision-infra.ps1 -DryRun

# Provisioning completo (chiede conferma ad ogni step)
.\infra\azure\aca\01-provision-infra.ps1

# Provisioning senza conferme interattive
.\infra\azure\aca\01-provision-infra.ps1 -SkipConfirmation

# Solo infrastruttura, salta build immagini
.\infra\azure\aca\01-provision-infra.ps1 -SkipImageBuild
```

### 2.3 Verifica risorse create

```powershell
$RG = "rg-cinebase-aca"

# Elenca tutte le risorse nel resource group
az resource list --resource-group $RG --output table

# Verifica ACR
az acr show --name crcinebaseaca --resource-group $RG --query "{loginServer:loginServer, sku:sku.name}"

# Verifica immagini in ACR
az acr repository list --name crcinebaseaca --output table
az acr repository show-tags --name crcinebaseaca --repository filmapi --output table

# Verifica ACA Environment
az containerapp env show --name cae-cinebase --resource-group $RG

# Verifica Storage Account e File Shares
az storage share list --account-name stcinebaseaca --account-key (az storage account keys list --resource-group $RG --account-name stcinebaseaca --query "[0].value" -o tsv) --output table

# Verifica Managed Identity
az identity show --name id-cinebase-aca --resource-group $RG --query "{principalId:principalId, clientId:clientId}"
```

---

## 3. Deploy MariaDB (FASE 9)

### 3.1 Panoramica

MariaDB viene distribuito come **container app interna**, accessibile solo dal mesh ACA (non esposto su internet). La persistenza è garantita da un volume Azure Files montato su `/var/lib/mysql` (share `mariadb-data`, creata in FASE 8).

| Caratteristica | Valore |
|---|---|
| Immagine | `docker.io/library/mariadb:10.11` |
| Ingress | Solo interno, TCP 3306 |
| Repliche | 1 (single-replica) |
| Storage | Azure Files `mariadb-data` -> `/var/lib/mysql` |
| CPU / RAM | 0.5 vCPU / 1.0 GiB |
| Database | `film-api-db` |
| Utente applicativo | `cinebase` (non root) |
| Probe | Startup/Liveness/Readiness TCP su 3306 |

> **Limiti espliciti:** questa configurazione è single-replica e usa Azure Files (latenza I/O più elevata di un disco managed). In produzione enterprise si preferisce un database PaaS (Azure Database for MySQL Flexible Server). Non è configurato backup automatico del volume; in produzione va aggiunto Azure Backup o un dump periodico.

### 3.2 Deploy

```powershell
# Dry-run (verifica senza creare)
.\infra\azure\aca\10-deploy-mariadb.ps1 -DryRun

# Deploy reale
.\infra\azure\aca\10-deploy-mariadb.ps1

# Deploy senza richieste interattive
.\infra\azure\aca\10-deploy-mariadb.ps1 -SkipConfirmation
```

Lo script:
1. Carica le variabili da `00-variables.ps1` (o default da `.example`)
2. Verifica prerequisiti (Az CLI, login, estensione `containerapp`)
3. Recupera l'ID dell'ACA Environment e verifica l'associazione storage
4. Genera password sicure per `root` e utente `cinebase` (o riusa quelle già impostate)
5. Genera lo YAML dal template `10-mariadb.containerapp.yaml` sostituendo i placeholder
6. Crea o aggiorna la container app in modo idempotente
7. Attende il completamento e verifica lo stato `Running`

Il manifest YAML (`infra/azure/aca/10-mariadb.containerapp.yaml`) è il riferimento canonico della configurazione.

### 3.3 Verifica

```powershell
$RG = "rg-cinebase-aca"

# Stato container app
az containerapp show --name mariadb --resource-group $RG --query properties.runningStatus -o tsv
# Output atteso: "Running"

# Verifica ingress (deve essere "internal", only TCP 3306)
az containerapp ingress show --name mariadb --resource-group $RG --query "{external:external, transport:transport, targetPort:targetPort, fqdn:fqdn}"

# Log in tempo reale
az containerapp logs show --name mariadb --resource-group $RG --follow

# Restart per test persistenza
$rev = az containerapp show --name mariadb --resource-group $RG --query "properties.latestRevisionName" -o tsv
az containerapp revision restart --name mariadb --resource-group $RG --revision $rev

# Rimozione (se necessario)
az containerapp delete --name mariadb --resource-group $RG --yes
```

### 3.4 Configurazione connessione per backend/seeder

Per FASE 10 (FilmAPI e seeder), le variabili di connessione da usare:

```text
DB_HOST=mariadb                  # hostname interno ACA (solo nome servizio)
DB_PORT=3306
DB_NAME=film-api-db
DB_USER=cinebase
DB_PASSWORD=<password applicativo>
DB_USE_AUTODETECT=false
DB_SERVER_VERSION=10.11.0-mariadb
```

---

## 4. Deploy FilmAPI backend (FASE 10)

### 4.1 Panoramica

FilmAPI viene distribuito come **container app pubblica** accessibile via HTTPS. Il backend effettua bootstrap auto-migrante al primo avvio (migrazioni EF + creazione admin + impostazioni piattaforma), senza dipendere dal job seeder per diventare operativo. La connessione al database avviene via mesh ACA interno (hostname `mariadb`). I media upload sono persistenti su volume Azure Files.

| Caratteristica | Valore |
|---|---|
| Immagine | `crcinebaseaca.azurecr.io/filmapi:<tag>` (tag timestamp `yyyyMMddHHmmss`) |
| Ingress | Esterno, HTTP/HTTPS su porta 8080 |
| Identity | Managed Identity `AcrPull` per pull da ACR |
| Repliche | 1 (single-replica iniziale) |
| Storage | Azure Files `media-uploads` -> `/app/wwwroot/media/covers` |
| CPU / RAM | 0.5 vCPU / 1.0 GiB |
| Probe startup | `GET /api/health/live` (max 5 min) |
| Probe readiness/liveness | `GET /api/health/ready` |
| Bootstrap | MigrateAsync() -> DataSeeder.SeedAsync() -> ready |

### 4.2 Environment variables e segreti

Il manifest YAML completo è in `infra/azure/aca/20-filmapi.containerapp.yaml`. Riepilogo delle variabili principali:

**Database (connessione a MariaDB interno):**
| Variabile | Valore | Tipo |
|---|---|---|
| `DB_HOST` | `mariadb` | env |
| `DB_PORT` | `3306` | env |
| `DB_NAME` | `film-api-db` | env |
| `DB_USER` | `cinebase` | env |
| `DB_PASSWORD` | `<password>` | secret |
| `DB_USE_AUTODETECT` | `false` | env |
| `DB_SERVER_VERSION` | `10.11.0-mariadb` | env |

**Autenticazione e JWT:**
| Variabile | Tipo |
|---|---|
| `JWT_SECRET` | secret (64 byte generato automaticamente) |
| `JWT_ISSUER` | env (`CineBaseAPI`) |
| `JWT_AUDIENCE` | env (`CineBaseWeb`) |
| `ADMIN_SEED_PASSWORD` | secret (generato automaticamente) |

**URL/CORS (da aggiornare in FASE 11 quando il frontend sarà deployato):**
| Variabile | Valore corrente |
|---|---|
| `FRONTEND_PUBLIC_BASE_URL` | FQDN del backend (placeholder) |
| `CORS_ALLOWED_ORIGINS` | FQDN del backend (placeholder) |

**Email (placeholder, configurazione reale in FASE 12):**
| Variabile | Default |
|---|---|
| `SMTP_HOST` | vuoto |
| `SMTP_PORT` | `587` |
| `SMTP_REQUIRE_AUTH` | `true` |
| `SMTP_SECURE_SOCKET_OPTIONS` | `StartTls` |

**Integrazioni opzionali (tutte vuote/disabilitate di default):**
- `TMDB_BEARER_TOKEN`, `STRIPE_*`, `GOOGLE_OAUTH_*`, `MICROSOFT_OAUTH_*`

### 4.3 Deploy

```powershell
# Dry-run (verifica senza creare)
.\infra\azure\aca\20-deploy-filmapi.ps1 -DryRun

# Deploy reale
.\infra\azure\aca\20-deploy-filmapi.ps1

# Deploy senza conferme
.\infra\azure\aca\20-deploy-filmapi.ps1 -SkipConfirmation

# Salta rebuild immagini (se già aggiornate in ACR)
.\infra\azure\aca\20-deploy-filmapi.ps1 -SkipImageBuild

# Deploy solo backend (salta seeder job)
.\infra\azure\aca\20-deploy-filmapi.ps1 -SkipSeeder
```

Lo script:
1. Carica le variabili da `00-variables.ps1`
2. Verifica prerequisiti (Az CLI, Docker, login)
3. Verifica/crea associazione storage `media-uploads`
4. Genera `JWT_SECRET` (64 byte) e `ADMIN_SEED_PASSWORD` (se non già impostati)
5. Ricostruisce e pusha le immagini Docker `filmapi` e `cinebase-seeder` su ACR
6. Genera YAML dai template sostituendo i placeholder
7. Crea o aggiorna la container app `filmapi` e il job `filmapi-seeder`
8. Attende che `filmapi` risulti `Running`
9. Salva le nuove variabili in `00-variables.ps1`

### 4.4 Verifica

```powershell
$RG = "rg-cinebase-aca"
$FILMAPI_FQDN = (az containerapp show --name filmapi --resource-group $RG --query properties.configuration.ingress.fqdn -o tsv)

# Health endpoint
curl "https://$FILMAPI_FQDN/api/health/ready"
# Output atteso: 200 OK

curl "https://$FILMAPI_FQDN/api/health/live"
# Output atteso: 200 OK

# Provider list (deve essere vuota se OAuth non configurato)
curl "https://$FILMAPI_FQDN/api/auth/external/providers"
# Output atteso: []

# Login admin (dopo bootstrap)
# Usa ADMIN_SEED_PASSWORD da 00-variables.ps1

# Log in tempo reale
az containerapp logs show --name filmapi --resource-group $RG --follow

# Stato container app
az containerapp show --name filmapi --resource-group $RG --query properties.runningStatus -o tsv
```

---

## 5. Deploy seeder job (FASE 10)

### 5.1 Panoramica

Il seeder viene distribuito come **ACA Job** (non container app continua) con trigger `Manual`. Usa l'immagine `cinebase-seeder` da ACR e le stesse variabili di connessione DB del backend. Supporta due modalità di seed, selezionabili via env `SEED_SOURCE_MODE`:

| Modalità | Descrizione | Richiede |
|---|---|---|
| `snapshot` (default) | Seed offline da catalogo JSON committato | Nessun token |
| `live` | Seed da TMDB con metadati reali | `TMDB_BEARER_TOKEN` |

| Caratteristica | Valore |
|---|---|
| Immagine | `crcinebaseaca.azurecr.io/cinebase-seeder:<tag>` (tag timestamp `yyyyMMddHHmmss`) |
| Tipo | ACA Job (Manuale) |
| Timeout | 30 minuti (`replicaTimeout: 1800`) |
| Retry | 1 (`replicaRetryLimit: 1`) |
| CPU / RAM | 0.5 vCPU / 1.0 GiB |
| Identity | Managed Identity `AcrPull` per pull da ACR |

Il manifest YAML è in `infra/azure/aca/30-filmapi-seeder.job.yaml`.

### 5.2 Esecuzione job

```powershell
$RG = "rg-cinebase-aca"

# Avvia il job seeder
az containerapp job start --name filmapi-seeder --resource-group $RG

# Monitora le esecuzioni del job
az containerapp job execution list --name filmapi-seeder --resource-group $RG --output table

# Log dell'ultima esecuzione
az containerapp logs show --name filmapi-seeder --resource-group $RG --container filmapi-seeder --tail 100

# Log in tempo reale durante l'esecuzione
az containerapp logs show --name filmapi-seeder --resource-group $RG --container filmapi-seeder --follow
```

### 5.3 Esecuzione in modalità live (TMDB)

Per eseguire il seed live con dati TMDB reali:

```powershell
$RG = "rg-cinebase-aca"

# Aggiorna il secret con il token TMDB
az containerapp job secret set `
  --name filmapi-seeder `
  --resource-group $RG `
  --secrets tmdb-token="<TUO_TMDB_BEARER_TOKEN>"

# Aggiorna le env var del job per usare modalità live
az containerapp job update `
  --name filmapi-seeder `
  --resource-group $RG `
  --set-env-vars `
    SEED_SOURCE_MODE=live `
    TMDB_BEARER_TOKEN=secretref:tmdb-token

# Avvia il job
az containerapp job start --name filmapi-seeder --resource-group $RG
```

### 5.4 Verifica catalogo

```powershell
$FILMAPI_FQDN = (az containerapp show --name filmapi --resource-group $RG --query properties.configuration.ingress.fqdn -o tsv)

# Conta film (dovrebbe essere 50 dopo seed snapshot)
curl "https://$FILMAPI_FQDN/api/films?pageSize=1" | ConvertFrom-Json | Select-Object totalCount

# Conta cinema (dovrebbe essere 20 dopo seed)
curl "https://$FILMAPI_FQDN/api/cinema?pageSize=1" | ConvertFrom-Json | Select-Object totalCount
```

### 5.5 Rimozione job (se necessario)

```powershell
az containerapp job delete --name filmapi-seeder --resource-group $RG --yes
```

---

## 6. Deploy CineBase.Web frontend (FASE 11)

### 6.1 Panoramica

Il frontend `cinebase-web` è un container app pubblica che serve l'app ASP.NET con:
- Pagine HTML server-side (clean URLs, SEO-friendly)
- `runtime-config.js` generato dinamicamente da `API_BASE_URL`/`MEDIA_BASE_URL`
- Probe HTTP su `/healthz`
- Nessun volume persistente (i media sono serviti dal backend)
- Nessun secret (solo env var pubbliche)

| Caratteristica | Valore |
|---|---|
| Nome app | `cinebase-web` |
| Tipo | Container app pubblica |
| Porta | 8080 |
| Ingress | HTTPS esterno |
| Repliche | 1 (min/max) |
| CPU / RAM | 0.5 vCPU / 1.0 GiB |
| Immagine | `crcinebaseaca.azurecr.io/cinebase-web:<tag>` (tag timestamp `yyyyMMddHHmmss`) |
| Dockerfile | `frontend/CineBase.Web/Dockerfile` |
| ACR pull | Admin credentials |

### 6.2 Environment variables

| Variabile | Valore | Note |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | |
| `ASPNETCORE_URLS` | `http://+:8080` | |
| `API_BASE_URL` | `https://<filmapi-fqdn>/api` | URL pubblico backend |
| `MEDIA_BASE_URL` | `https://<filmapi-fqdn>/media` | URL base media |
| `DEPLOYMENT_MODE` | `direct-backend` | |

### 6.3 Deploy

```powershell
# Dalla root del repository
.\infra\azure\aca\40-deploy-frontend.ps1 -SkipConfirmation
```

Opzioni:
- `-DryRun`: solo controllo, nessuna modifica
- `-SkipConfirmation`: salta la richiesta di conferma
- `-SkipImageBuild`: non ricostruire l'immagine Docker

Lo script:
1. Carica le variabili da `00-variables.ps1` (o `00-variables.example.ps1`)
2. Risolve il FQDN del backend `filmapi` e calcola `API_BASE_URL`/`MEDIA_BASE_URL`
3. Ricostruisce e pusha l'immagine `cinebase-web` su ACR
4. Genera YAML da template con sostituzione placeholder
5. Crea o aggiorna la container app `cinebase-web`
6. Attende che sia `Running`
7. Aggiorna automaticamente `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS` sul backend
8. Salva le variabili in `00-variables.ps1`

### 6.4 Verifica

```powershell
$FRONTEND_FQDN = "cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io"

# Health
curl "https://$FRONTEND_FQDN/healthz"

# runtime-config.js dinamico
curl "https://$FRONTEND_FQDN/js/runtime-config.js"

# Pagine principali
curl "https://$FRONTEND_FQDN/" -I
curl "https://$FRONTEND_FQDN/programmazione" -I
curl "https://$FRONTEND_FQDN/accedi" -I
```

### 6.5 Rideploy e aggiornamento

Per ridistribuire una nuova versione del frontend:

```powershell
# Rebuild, push e deploy (aggiorna automaticamente)
.\infra\azure\aca\40-deploy-frontend.ps1 -SkipConfirmation

# Solo deploy senza rebuild (immagine già su ACR)
.\infra\azure\aca\40-deploy-frontend.ps1 -SkipConfirmation -SkipImageBuild
```

### 6.6 Rimozione

```powershell
az containerapp delete --name cinebase-web --resource-group $RG
```

### 6.7 Log

```powershell
az containerapp logs show --name cinebase-web --resource-group $RG --follow
```

---

## 7. Dominio, email, OAuth, Stripe (FASE 12)

### 7.1 Dominio personalizzato

```powershell
# Configura dominio per frontend
az containerapp hostname bind `
  --name cinebase-web `
  --resource-group $RG `
  --hostname app.cinebase.it

# Configura dominio per backend
az containerapp hostname bind `
  --name filmapi `
  --resource-group $RG `
  --hostname api.cinebase.it

# Verifica certificati (ACA gestisce automaticamente Let's Encrypt)
az containerapp hostname list --name cinebase-web --resource-group $RG
az containerapp hostname list --name filmapi --resource-group $RG
```

### 7.2 Aggiornamento DNS

Aggiungi questi record al DNS del dominio:
- `app.cinebase.it` -> CNAME -> `<frontend-fqdn>` (es. `cinebase-web.<random>.<region>.azurecontainerapps.io`)
- `api.cinebase.it` -> CNAME -> `<filmapi-fqdn>`
- Verifica TXT record `asuid.app.cinebase.it` e `asuid.api.cinebase.it` come richiesto da Azure

### 7.3 SMTP reale

Aggiorna i secret con le credenziali SMTP reali:

```powershell
az containerapp secret set `
  --name filmapi `
  --resource-group $RG `
  --secrets `
    smtp-user="noreply@cinebase.it" `
    smtp-password="<password_smtp>"
```

E aggiorna le env var:

- `SMTP_HOST=smtps.aruba.it` (o altro provider)
- `SMTP_PORT=465`
- `SMTP_SECURE_SOCKET_OPTIONS=SslOnConnect`
- `SMTP_REQUIRE_AUTH=true`

### 7.4 OAuth Google e Microsoft

1. **Google Cloud Console**: aggiungi `https://api.cinebase.it/signin-google` ai redirect URI autorizzati
2. **Microsoft Entra ID**: aggiungi `https://api.cinebase.it/signin-microsoft` ai redirect URI
3. Aggiorna i secret su ACA con client ID e secret reali

### 7.5 Stripe webhook

1. **Stripe Dashboard**: configura webhook endpoint `https://api.cinebase.it/webhooks/stripe`
2. Aggiorna secret Stripe su ACA

---

## 8. Test e verifica finale (FASE 13)

### 8.1 Smoke test rapido

```powershell
.\infra\azure\aca\99-smoke.ps1 -FrontendUrl "https://app.cinebase.it" -BackendUrl "https://api.cinebase.it"
```

### 8.2 Checklist funzionale

- [ ] Home page carica con dati seedati
- [ ] Programmazione mostra film
- [ ] Cinema e sale accessibili
- [ ] Scheda film con dettagli
- [ ] Login admin funzionante
- [ ] Registrazione utente + email ricevuta
- [ ] Reset password funzionante
- [ ] Login Google (se configurato)
- [ ] Login Microsoft (se configurato)
- [ ] Upload copertina persistente
- [ ] Checkout Stripe test mode (se configurato)

### 8.3 Resilienza

```powershell
# Restart backend - verifica riconnessione
az containerapp revision restart --name filmapi --resource-group $RG
az containerapp logs show --name filmapi --resource-group $RG --tail 50

# Restart DB - verifica persistenza
az containerapp revision restart --name mariadb --resource-group $RG
# Attendi che sia healthy, poi verifica che i dati siano ancora presenti
curl "https://$FILMAPI_FQDN/api/films"

# Ri-esecuzione seeder - verifica idempotenza
az containerapp job start --name filmapi-seeder --resource-group $RG
```

### 8.4 Osservabilità

```powershell
# Log stream
az containerapp logs show --name filmapi --resource-group $RG --follow

# Revision history
az containerapp revision list --name filmapi --resource-group $RG --output table

# Metriche (Log Analytics)
# Accedi via Azure Portal > Log Analytics workspace > log-cinebase-aca
```

---

## A. Troubleshooting

### Container non parte (provisioningState: Failed)

```powershell
# Controlla lo stato
az containerapp show --name <nome> --resource-group $RG --query properties.runningStatus

# Controlla gli eventi
az containerapp revision list --name <nome> --resource-group $RG --query "[].properties" -o json

# Log dettagliati
az containerapp logs show --name <nome> --resource-group $RG --tail 100
```

### Problemi di connessione DB

```powershell
# Esegui shell nel container per test
az containerapp exec --name filmapi --resource-group $RG --command "/bin/bash"

# Dentro il container:
# nc -zv mariadb 3306
# ping mariadb (se disponibile)
```

### Immagini non trovate in ACR

```powershell
# Verifica login
az acr login --name $ACR_NAME

# Verifica tag
az acr repository show-tags --name $ACR_NAME --repository filmapi

# Se mancano, rebuild e push
$ts = (Get-Date -Format "yyyyMMddHHmmss")
docker build -t filmapi:$ts -f backend/FilmAPI/Dockerfile .
docker tag filmapi:$ts $ACR_LOGIN_SERVER/filmapi:$ts
docker push $ACR_LOGIN_SERVER/filmapi:$ts
```

### Certificato HTTPS non emesso

```powershell
# Verifica stato binding dominio
az containerapp hostname list --name cinebase-web --resource-group $RG

# Forza riemissione certificato (rimuovi e ri-aggiungi binding)
az containerapp hostname unbind --name cinebase-web --resource-group $RG --hostname app.cinebase.it
az containerapp hostname bind --name cinebase-web --resource-group $RG --hostname app.cinebase.it --certificate <cert-id>
```

---

## B. Comandi rapidi

```powershell
# Riepilogo completo stack
$RG = "rg-cinebase-aca"
az resource list --resource-group $RG --query "[].{Name:name, Type:type, ProvisioningState:properties.provisioningState}" -o table

# Riavvio completo stack
az containerapp revision restart --name mariadb --resource-group $RG
Start-Sleep -Seconds 30
az containerapp revision restart --name filmapi --resource-group $RG
Start-Sleep -Seconds 10
az containerapp revision restart --name cinebase-web --resource-group $RG

# Pulizia completa (CANCELLA TUTTO)
az group delete --name $RG --yes --no-wait

# FQDN dei servizi
az containerapp show --name filmapi --resource-group $RG --query "properties.configuration.ingress.fqdn" -o tsv
az containerapp show --name cinebase-web --resource-group $RG --query "properties.configuration.ingress.fqdn" -o tsv
```
