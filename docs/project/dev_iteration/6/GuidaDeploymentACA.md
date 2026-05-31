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
  ├── filmapi:latest
  ├── cinebase-web:latest
  └── cinebase-seeder:latest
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

### 4.1 Segreti necessari

```powershell
# Crea i secret per il backend
az containerapp secret set `
  --name filmapi `
  --resource-group $RG `
  --secrets `
    jwt-secret="<JWT_SECRET>" `
    admin-password="<ADMIN_DEFAULT_PASSWORD>"
```

### 4.2 Environment variables minime

| Variabile | Descrizione | Esempio |
|---|---|---|
| `DB_HOST` | Hostname MariaDB interno | `mariadb` |
| `DB_PORT` | Porta MariaDB | `3306` |
| `DB_USER` | Utente applicativo DB | `cinebase_app` |
| `DB_PASSWORD` | Password utente DB | *(secret)* |
| `DB_NAME` | Nome database | `film-api-db` |
| `JWT_SECRET` | Chiave firma JWT | *(secret)* |
| `FRONTEND_PUBLIC_BASE_URL` | URL pubblico frontend | `https://<frontend-fqdn>` |
| `CORS_ALLOWED_ORIGINS` | Origini CORS permesse | `https://<frontend-fqdn>` |
| `SMTP_HOST` | Host SMTP | (mailpit locale o relay reale) |
| `SMTP_PORT` | Porta SMTP | `587` |

### 4.3 Deploy via YAML manifest

Il manifest YAML è in `infra/azure/aca/20-filmapi.containerapp.yaml` (da creare in FASE 10).

### 4.4 Verifica

```powershell
# Health endpoint
$FILMAPI_FQDN = (az containerapp show --name filmapi --resource-group $RG --query properties.configuration.ingress.fqdn -o tsv)
curl "https://$FILMAPI_FQDN/api/health/ready"
curl "https://$FILMAPI_FQDN/api/health/live"

# Provider list (deve mostrare solo provider configurati)
curl "https://$FILMAPI_FQDN/api/auth/external/providers"

# Log
az containerapp logs show --name filmapi --resource-group $RG --follow
```

---

## 5. Deploy seeder job (FASE 10)

### 5.1 Esecuzione job

```powershell
# Il job viene creato come ACA Job, non come container app continua
# Una volta creato, si avvia:
az containerapp job start --name filmapi-seeder --resource-group $RG

# Monitora esecuzione
az containerapp job execution list --name filmapi-seeder --resource-group $RG

# Log del job
az containerapp logs show --name filmapi-seeder --resource-group $RG --container filmapi-seeder
```

### 5.2 Verifica catalogo

```powershell
$FILMAPI_FQDN = (az containerapp show --name filmapi --resource-group $RG --query properties.configuration.ingress.fqdn -o tsv)
curl "https://$FILMAPI_FQDN/api/films" | ConvertFrom-Json | Measure-Object | Select-Object -ExpandProperty Count
```

---

## 6. Deploy CineBase.Web frontend (FASE 11)

### 6.1 Environment variables

| Variabile | Descrizione | Esempio |
|---|---|---|
| `API_BASE_URL` | URL pubblico backend | `https://<filmapi-fqdn>` |
| `MEDIA_BASE_URL` | URL base media | `https://<filmapi-fqdn>` |
| `DEPLOYMENT_MODE` | Modalità deploy | `aca` |

### 6.2 Deploy via YAML manifest

Il manifest YAML è in `infra/azure/aca/40-cinebase-web.containerapp.yaml` (da creare in FASE 11).

### 6.3 Verifica

```powershell
$FRONTEND_FQDN = (az containerapp show --name cinebase-web --resource-group $RG --query properties.configuration.ingress.fqdn -o tsv)

# Home page
curl "https://$FRONTEND_FQDN/" -I

# runtime-config.js dinamico
curl "https://$FRONTEND_FQDN/js/runtime-config.js"

# Health endpoint
curl "https://$FRONTEND_FQDN/healthz"

# Pagine principali
curl "https://$FRONTEND_FQDN/programmazione" -I
curl "https://$FRONTEND_FQDN/accedi" -I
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
docker build -t filmapi:latest -f backend/FilmAPI/Dockerfile .
docker tag filmapi:latest $ACR_LOGIN_SERVER/filmapi:latest
docker push $ACR_LOGIN_SERVER/filmapi:latest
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
