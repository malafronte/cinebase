# Tutorial: Deployment reale CineBase su Azure Container Apps

Guida cronologica che ripercorre passo dopo passo il deployment effettivo di CineBase su ACA, inclusi tutti i problemi incontrati e le soluzioni applicate.

> **Data esecuzione:** 2026-05-31 / 2026-06-01
> **Dominio:** `cinebase.it` (Aruba)
> **Ambiente:** Azure Container Apps, sottoscrizione Azure for Students
> **Region:** `italynorth`

---

## Indice

1. [Prerequisiti e preparazione](#1-prerequisiti-e-preparazione)
2. [FASE 8 — Infrastruttura Azure di base](#2-fase-8--infrastruttura-azure-di-base)
3. [FASE 9 — MariaDB su ACA](#3-fase-9--mariadb-su-aca)
4. [FASE 10 — Backend FilmAPI e seeder su ACA](#4-fase-10--backend-filmapi-e-seeder-su-aca)
5. [FASE 11 — Frontend CineBase.Web su ACA](#5-fase-11--frontend-cinebaseweb-su-aca)
6. [FASE 12 — Domini personalizzati, email, OAuth e Stripe](#6-fase-12--domini-personalizzati-email-oauth-e-stripe)
7. [Fase 12.1 — Container redirect apex `cinebase.it`](#7-fase-121--container-redirect-apex-cinebaseit)
8. [Fase 12.2 — Fix Microsoft OAuth](#8-fase-122--fix-microsoft-oauth)
9. [Fase 12.3 — Fix Stripe checkout](#9-fase-123--fix-stripe-checkout)
10. [Fase 12.4 — Cleanup ordini Pending orfani](#10-fase-124--cleanup-ordini-pending-orfani)
11. [Riepilogo stato finale](#11-riepilogo-stato-finale)

---

## 1. Prerequisiti e preparazione

### Toolchain locale

```powershell
# Verifica versione Az CLI
az version
# Deve mostrare containerapp extension

# Installa estensione containerapp se manca
az extension add --name containerapp --yes
az extension update --name containerapp

# Login Azure
az login
az account show
```

### Struttura dei file IaC

```
infra/azure/aca/
├── 00-variables.example.ps1    # Template variabili (committato)
├── 00-variables.ps1            # Variabili reali + segreti (NON committato)
├── 01-provision-infra.ps1      # Provisioning infrastruttura (FASE 8)
├── 10-mariadb.containerapp.yaml
├── 10-deploy-mariadb.ps1       # Deploy MariaDB (FASE 9)
├── 20-filmapi.containerapp.yaml
├── 30-filmapi-seeder.job.yaml
├── 20-deploy-filmapi.ps1       # Deploy backend + seeder (FASE 10)
├── 40-cinebase-web.containerapp.yaml
├── 40-deploy-frontend.ps1      # Deploy frontend (FASE 11)
├── 50-configure-custom-domains.ps1  # Domini + integrazioni (FASE 12)
├── 51-deploy-redirect.ps1      # Redirect apex (FASE 12)
├── redirect/
│   ├── Dockerfile
│   └── nginx.conf
└── README.md
```

### Preparazione variabili

```powershell
cd C:\Users\genna\source\repos\5IA\CineBase

# Il file 00-variables.ps1 viene popolato progressivamente da ogni script di deploy.
# Alla fine contiene tutte le variabili e i segreti.
```

---

## 2. FASE 8 — Infrastruttura Azure di base

### Esecuzione

```powershell
.\infra\azure\aca\01-provision-infra.ps1 -SkipConfirmation
```

### Risorse create

| Risorsa | Nome | Dettaglio |
|---------|------|-----------|
| Resource Group | `rg-cinebase-aca` | Region `italynorth` |
| Container Registry | `crcinebaseaca` | SKU Basic, admin user abilitato |
| Log Analytics | `log-cinebase-aca` | |
| ACA Environment | `cae-cinebase` | Static IP: `9.235.139.40` |
| Storage Account | `stcinebaseaca` | Standard_LRS |
| File Share | `mariadb-data` | 5 GB, per `/var/lib/mysql` |
| File Share | `media-uploads` | 5 GB, per `/app/wwwroot/media/covers` |
| Managed Identity | `id-cinebase-aca` | User-assigned, ruolo `AcrPull` su ACR |

### Immagini Docker pushate su ACR

```powershell
# Le tre immagini iniziali:
# crcinebaseaca.azurecr.io/filmapi:latest
# crcinebaseaca.azurecr.io/cinebase-web:latest
# crcinebaseaca.azurecr.io/cinebase-seeder:latest
```

### Problema: limite 1 ACA Environment per regione

La sottoscrizione Azure for Students ha un limite di **1 ACA Environment per regione**. Era già presente `managedEnvironment-DotnetDemos-9da4` in `italynorth` dentro il RG `DotnetDemos`.

**Soluzione:** eliminato l'intero resource group `DotnetDemos` per liberare il limite.

### Problema: doppio ACR

Lo script creava un secondo ACR con suffisso random anche quando l'ACR originale esisteva già.

**Soluzione:** spostato il check di esistenza prima del name uniqueness check.

---

## 3. FASE 9 — MariaDB su ACA

### Esecuzione

```powershell
.\infra\azure\aca\10-deploy-mariadb.ps1 -SkipConfirmation
```

### Configurazione

| Parametro | Valore |
|-----------|-------|
| Container App | `mariadb` (interna, solo TCP 3306) |
| Immagine | `mariadb:10.11` |
| Database | `film-api-db` |
| Utente applicativo | `cinebase` (non root) |
| Storage | Azure Files `mariadb-data` → `/var/lib/mysql` |
| CPU/RAM | 0.5 vCPU / 1.0 GiB |

### Verifica

```powershell
az containerapp show --name mariadb --resource-group rg-cinebase-aca --query properties.runningStatus
# Output: "Running"

# Test persistenza: dopo restart, i dati sono conservati
```

### Variabili salvate in 00-variables.ps1

- `$MARIADB_ROOT_PASSWORD`
- `$MARIADB_USER_PASSWORD`

---

## 4. FASE 10 — Backend FilmAPI e seeder su ACA

### Esecuzione

```powershell
.\infra\azure\aca\20-deploy-filmapi.ps1 -SkipConfirmation
```

### Configurazione backend

| Parametro | Valore |
|-----------|-------|
| Container App | `filmapi` (pubblica, HTTPS) |
| FQDN | `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| Volume | `media-uploads` → `/app/wwwroot/media/covers` |
| CPU/RAM | 0.5 vCPU / 1.0 GiB |
| Bootstrap | `MigrateAsync()` → `DataSeeder.SeedAsync()` → ready |

### Segreti creati

- `jwt-secret` (generato automaticamente, 64 byte)
- `admin-seed-password` (generato automaticamente)
- `db-password` (da FASE 9)
- Placeholder: `google-oauth-secret`, `microsoft-oauth-secret`, `stripe-secret`, `smtp-password`

### Seeder job

| Parametro | Valore |
|-----------|-------|
| Job | `filmapi-seeder` (Manuale) |
| Modalità | `snapshot` (offline, 50 film, 20 cinema) |
| Timeout | 30 minuti |
| Retry | 1 |

```powershell
# Il job viene eseguito subito dopo la creazione
az containerapp job start --name filmapi-seeder --resource-group rg-cinebase-aca

# Verifica completamento
az containerapp job execution list --name filmapi-seeder --resource-group rg-cinebase-aca -o table
# Output: "Succeeded"
```

### Verifica

```powershell
curl https://filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io/api/health/ready
# → {"status":"ok"}

curl https://filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io/api/films?pageSize=1
# → totalCount: 50

curl https://filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io/api/auth/external/providers
# → [] (OAuth non ancora configurato, provider vuoti: corretto)
```

### Problema: Managed Identity per ACR pull non funzionante

Il deploy via YAML con user-assigned identity per il pull da ACR restituiva l'errore _"Identity with resource ID not found for registry"_.

**Soluzione:** usate credenziali admin ACR (`crcinebaseaca` + password) come fallback documentato. La Managed Identity `id-cinebase-aca` con `AcrPull` resta disponibile per switch futuro.

### Problema: ACA Job da YAML non funzionante

`az containerapp job create --yaml` falliva per mancanza di trigger configuration nel file YAML.

**Soluzione:** job creato via CLI con parametri espliciti:
```powershell
az containerapp job create --name filmapi-seeder ... --trigger-type Manual --replica-timeout 1800 --replica-retry-limit 1
```

### Problema: OAuth providers mostrati anche se non configurati

Le env var OAuth avevano valori placeholder (`<google_client_id>`) che venivano interpretati come configurati.

**Soluzione:** impostati `GOOGLE_OAUTH_CLIENT_ID=""` e `MICROSOFT_OAUTH_CLIENT_ID=""`. I secret OAuth hanno valore `"placeholder"` (ACA richiede secret non vuoti). Il backend ora nasconde correttamente i provider non configurati.

### Salvataggio variabili

`00-variables.ps1` aggiornato con `JWT_SECRET`, `ADMIN_SEED_PASSWORD`, e tutte le variabili di connessione.

### Commit

```
FASE 10 completata: FilmAPI e seeder su ACA (deploy, verifica, documentazione)
```

---

## 5. FASE 11 — Frontend CineBase.Web su ACA

### Esecuzione

```powershell
.\infra\azure\aca\40-deploy-frontend.ps1 -SkipConfirmation
```

### Configurazione

| Parametro | Valore |
|-----------|-------|
| Container App | `cinebase-web` (pubblica, HTTPS) |
| FQDN | `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| Porta | 8080 |
| CPU/RAM | 0.5 vCPU / 1.0 GiB |
| Env `API_BASE_URL` | `https://filmapi.proudbeach.../api` |
| Env `MEDIA_BASE_URL` | `https://filmapi.proudbeach.../media` |
| Env `DEPLOYMENT_MODE` | `direct-backend` |

Lo script aggiorna **automaticamente** il backend con:
- `FRONTEND_PUBLIC_BASE_URL` = FQDN del frontend
- `CORS_ALLOWED_ORIGINS` = FQDN del frontend

### Verifica

```powershell
curl https://cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io/healthz
# → {"status":"ok"}

curl https://cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io/js/runtime-config.js
# → apiBaseUrl punta al backend ACA

curl https://cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io/ -I
# → 200

curl https://cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io/programmazione -I
# → 200
```

### Commit

```
FASE 11 completata: Frontend CineBase.Web su ACA (deploy, CORS, verifica)
```

---

## 6. FASE 12 — Domini personalizzati, email, OAuth e Stripe

### 6.1 DNS Aruba: record richiesti

Dopo aver analizzato lo stato corrente del DNS su Aruba, sono state identificate le seguenti modifiche necessarie:

**Record da eliminare:**
- `A @ 62.149.128.40` (pagina parking Aruba)

**Record da aggiungere:**

| Type | Hostname | Value |
|------|----------|-------|
| CNAME | `www` | `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| CNAME | `api` | `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| TXT | `asuid.www` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |
| TXT | `asuid.api` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |

Il valore TXT è il `customDomainVerificationId` dell'ambiente ACA, ottenuto con:
```powershell
az containerapp env show --name cae-cinebase --resource-group rg-cinebase-aca --query properties.customDomainVerificationId
```

### 6.2 Bind certificati TLS gestiti

```powershell
# Aggiunta hostname ai container app
az containerapp hostname add --name cinebase-web --resource-group rg-cinebase-aca --hostname www.cinebase.it
az containerapp hostname add --name filmapi --resource-group rg-cinebase-aca --hostname api.cinebase.it

# Bind certificati gestiti (Azure provisiona automaticamente Let's Encrypt)
az containerapp hostname bind --name cinebase-web --resource-group rg-cinebase-aca --hostname www.cinebase.it --environment cae-cinebase --validation-method CNAME
az containerapp hostname bind --name filmapi --resource-group rg-cinebase-aca --hostname api.cinebase.it --environment cae-cinebase --validation-method CNAME
```

I certificati vengono creati con nomi `mc-cae-cinebase-www-cinebase-it-0774` e `mc-cae-cinebase-api-cinebase-it-2069`. Il provisioning richiede circa 5-7 minuti.

### 6.3 Aggiornamento env var con i nuovi domini

```powershell
# Backend: aggiorna CORS e URL frontend
az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars "FRONTEND_PUBLIC_BASE_URL=https://www.cinebase.it" "CORS_ALLOWED_ORIGINS=https://www.cinebase.it"

# Frontend: aggiorna API_BASE_URL e MEDIA_BASE_URL
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --set-env-vars "API_BASE_URL=https://api.cinebase.it/api" "MEDIA_BASE_URL=https://api.cinebase.it/media"
```

Dopo l'aggiornamento, disattivare la vecchia revisione che ancora serviva URL obsoleti:

```powershell
# Il frontend aveva due revisioni attive. Quella con traffico 0% è stata disattivata.
az containerapp revision deactivate --name cinebase-web --resource-group rg-cinebase-aca --revision cinebase-web--9klrvsm
```

### 6.4 Verifica domini

```powershell
curl https://www.cinebase.it/healthz          # → {"status":"ok"}
curl https://api.cinebase.it/api/health/ready  # → {"status":"ok"}
curl https://www.cinebase.it/js/runtime-config.js
# → apiBaseUrl: 'https://api.cinebase.it/api' ✓
```

### 6.5 Configurazione SMTP Aruba

```powershell
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets "smtp-password=<password_smtp>"

az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars `
  "SMTP_HOST=smtps.aruba.it" `
  "SMTP_PORT=465" `
  "SMTP_USER=noreply@cinebase.it" `
  "SMTP_FROM_EMAIL=noreply@cinebase.it" `
  "SMTP_REQUIRE_AUTH=true" `
  "SMTP_SECURE_SOCKET_OPTIONS=SslOnConnect"
```

### 6.6 Configurazione Google OAuth

**Google Cloud Console** (da configurare manualmente):
- Redirect URI: `https://api.cinebase.it/auth/external/google/callback`
- JavaScript origins: `https://www.cinebase.it`

```powershell
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets "google-oauth-secret=<google_client_secret>"

az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars `
  "GOOGLE_OAUTH_CLIENT_ID=<google_client_id>" `
  "GOOGLE_OAUTH_REDIRECT_URI=https://api.cinebase.it/auth/external/google/callback"
```

### 6.7 Configurazione Microsoft OAuth

**Microsoft Entra ID** (da configurare manualmente):
- Redirect URI: `https://api.cinebase.it/auth/external/microsoft/callback`

```powershell
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets "microsoft-oauth-secret=<microsoft_client_secret>"

az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars `
  "MICROSOFT_OAUTH_CLIENT_ID=<microsoft_client_id>" `
  "MICROSOFT_OAUTH_REDIRECT_URI=https://api.cinebase.it/auth/external/microsoft/callback" `
  "MICROSOFT_AUTHORITY=https://login.microsoftonline.com/common"
```

### 6.8 Configurazione Stripe

**Stripe Dashboard** (da configurare manualmente):
- Webhook endpoint: `https://api.cinebase.it/payments/stripe/webhook`
- Eventi da selezionare:
  - `payment_intent.succeeded`
  - `payment_intent.payment_failed`
  - `payment_intent.canceled`
  - `checkout.session.completed`
  - `checkout.session.expired`
- Versione API: default (il codice usa `throwOnApiVersionMismatch: false`)

```powershell
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets `
  "stripe-secret-api-key=<stripe_secret_key>" `
  "stripe-webhook-secret=<stripe_webhook_secret>"

az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars `
  "STRIPE_PUBLISHABLE_API_KEY=<stripe_publishable_key>"
```

### 6.9 Commit

```
FASE 12 completata: domini personalizzati (www.cinebase.it + api.cinebase.it) TLS, SMTP Aruba, Google/Microsoft OAuth, Stripe test mode
```

---

## 7. Fase 12.1 — Container redirect apex `cinebase.it`

### Problema

Il dominio apex `cinebase.it` (senza www) non reindirizza a `www.cinebase.it`.

### Causa

Nel pannello DNS Aruba è rimasto bloccato un record A `@ → 62.149.189.55` residuo di un redirect precedentemente attivato e poi disattivato. Il record mostra "Nessuna operazione. Redirect attivo" e non può essere eliminato.

### Tentativi falliti

1. **Redirect Aruba → FQDN Azure**: funziona ma causa errori CORS (origin errato) e mostra l'URL Azure nel browser
2. **Certificato TLS TXT**: record TXT propagato ma Azure non completa la validazione (il DNS risolve alternativamente due IP)
3. **Certificato TLS HTTP**: stesso problema, validazione intermittente
4. **Toggle redirect on/off su Aruba**: non rimuove il record bloccato

### Soluzione adottata

Container app `cinebase-redirect` (nginx:alpine) che risponde solo all'hostname `cinebase.it` con `301 → https://www.cinebase.it`.

```powershell
# Build e push immagine
cd infra\azure\aca\redirect
docker build -t crcinebaseaca.azurecr.io/cinebase-redirect:latest .
docker push crcinebaseaca.azurecr.io/cinebase-redirect:latest

# Creazione container app
.\infra\azure\aca\51-deploy-redirect.ps1 -SkipConfirmation
```

**nginx.conf:**
```nginx
server {
    listen 8080;
    location = /healthz {
        default_type application/json;
        return 200 '{"status":"ok"}';
    }
    location / {
        return 301 https://www.cinebase.it$request_uri;
    }
}
```

### Stato attuale

Il redirect funziona quando il resolver DNS sceglie `9.235.139.40` (ACA). Quando sceglie `62.149.189.55` (Aruba bloccato), fallisce.

**Azione pendente:** contattare assistenza Aruba per rimuovere il record bloccato. Vedi `FixRedirectApexCinebaseIt.md` per la procedura completa.

### Commit

```
Fix FASE 12: Microsoft OAuth authority, Stripe secret, CORS on 500, apex redirect container
```

---

## 8. Fase 12.2 — Fix Microsoft OAuth

### Problema

Il login Microsoft produceva un URL duplicato:
```
https://login.microsoftonline.com/https://login.microsoftonline.com/common/oauth2/v2.0/authorize?...
```

### Causa

Il codice in `MicrosoftExternalAuthProvider.cs:42` antepone già `https://login.microsoftonline.com/` al valore di `_authority`. Ma su ACA avevamo impostato `MICROSOFT_AUTHORITY=https://login.microsoftonline.com/common` (URL completo), causando la duplicazione.

### Soluzione

**Fix immediato (ACA):**
```powershell
az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars "MICROSOFT_AUTHORITY=common"
```

**Fix permanente (codice):** aggiunto metodo `NormalizeAuthority()` che gestisce entrambi i formati:

```csharp
private static string NormalizeAuthority(string authority)
{
    if (string.IsNullOrWhiteSpace(authority))
        return "https://login.microsoftonline.com/common";
    if (authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        return authority.TrimEnd('/');
    return $"https://login.microsoftonline.com/{authority.TrimEnd('/')}";
}
```

Modificate tutte le occorrenze di `$"https://login.microsoftonline.com/{_authority}/..."` in `$"{NormalizeAuthority(_authority)}/..."`.

Backend ricostruito e ridistribuito.

---

## 9. Fase 12.3 — Fix Stripe checkout

### Problema

Il checkout Stripe restituiva errore `500 Internal Server Error` e il browser mostrava "Impossibile connettersi al server".

Errore nei log:
```
Stripe.StripeException: Invalid API Key provided: placeholder
```

### Causa

C'erano **due** secret Stripe sul container app:

| Secret | Valore | Usato da |
|--------|--------|----------|
| `stripe-secret` | `placeholder` (dal YAML template originale) | `STRIPE_SECRET_API_KEY` env var |
| `stripe-secret-api-key` | `sk_test_...` (valore reale) | non referenziato da nessuna env var |

L'env var `STRIPE_SECRET_API_KEY` aveva `secretRef: stripe-secret`, che conteneva ancora `placeholder`.

### Soluzione

```powershell
# Aggiornare il secret corretto con il valore reale
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets "stripe-secret=<stripe_secret_key>"

# Riavviare la revisione attiva per caricare il nuovo secret
az containerapp revision restart --name filmapi --resource-group rg-cinebase-aca --revision filmapi--0000008
```

### Problema collaterale: CORS mancante su errori 500

Quando Stripe lanciava eccezione, il backend rispondeva 500 senza header CORS (l'eccezione non veniva catturata dall'endpoint). Il browser bloccava la risposta.

**Soluzione:** aggiunto `catch (Exception)` nell'endpoint di checkout:

```csharp
catch (Exception ex)
{
    return Results.Problem(ex.Message, statusCode: 500);
}
```

Backend ricostruito e ridistribuito.

---

## 10. Fase 12.4 — Cleanup ordini Pending orfani

### Problema

Ordini creati prima del fix Stripe erano rimasti in stato `Pending`. Il `ExpiredHoldCleanupService` puliva solo gli ordini in `CheckoutInProgress`, non quelli in `Pending`.

### Soluzione

Aggiunta logica al `ExpiredHoldCleanupService` per pulire anche ordini `Pending` senza sessione Stripe, più vecchi di `PENDING_ORDER_MAX_AGE_MINUTES` (default 30 minuti).

**Nuova env var:** `PENDING_ORDER_MAX_AGE_MINUTES=30`

Aggiunta a tutti i file di configurazione:
- `backend/.env` e `backend/.env.example`
- `.env.docker.example`
- `docker-compose.yml` (propagata a `filmapi`)
- `00-variables.ps1` e `00-variables.example.ps1`
- Env var su ACA `filmapi`

Backend ricostruito e ridistribuito.

### Commit

```
Aggiunto cleanup ordini Pending orfani (configurabile via PENDING_ORDER_MAX_AGE_MINUTES, default 30min)
Aggiunto PENDING_ORDER_MAX_AGE_MINUTES a tutti i file di configurazione
```

---

## 11. Riepilogo stato finale

### Stack ACA

| Risorsa | Nome | Tipo | URL |
|---------|------|------|-----|
| Frontend | `cinebase-web` | Container App pubblica | `https://www.cinebase.it` |
| Backend | `filmapi` | Container App pubblica | `https://api.cinebase.it` |
| Redirect | `cinebase-redirect` | Container App pubblica | `cinebase.it` → `www.cinebase.it` |
| Database | `mariadb` | Container App interna | TCP 3306 |
| Seeder | `filmapi-seeder` | Job Manuale | — |
| ACR | `crcinebaseaca` | Container Registry | 4 immagini |

### Integrazioni

| Servizio | Stato | Dettaglio |
|----------|-------|-----------|
| SMTP | Attivo | Aruba `smtps.aruba.it:465`, `noreply@cinebase.it` |
| Google OAuth | Attivo | Login funzionante |
| Microsoft OAuth | Attivo | Login funzionante (fix authority) |
| Stripe | Attivo | Test mode, checkout funzionante, webhook configurato |
| TMDB | — | Non necessario (seed snapshot) |

### Dominio

| Dominio | TLS | Stato |
|---------|-----|-------|
| `www.cinebase.it` | Certificato gestito Azure | Funzionante |
| `api.cinebase.it` | Certificato gestito Azure | Funzionante |
| `cinebase.it` | HTTP only | Parzialmente funzionante (in attesa fix Aruba) |

### Credenziali

| Risorsa | Valore |
|---------|--------|
| Admin email | `admin@cinebase.it` |
| Admin password | Salvata in `00-variables.ps1` (`ADMIN_SEED_PASSWORD`) |
| DB user | `cinebase` |
| DB password | Salvata in `00-variables.ps1` (`MARIADB_USER_PASSWORD`) |

### Comandi rapidi

```powershell
$RG = "rg-cinebase-aca"

# Riepilogo stack
az resource list --resource-group $RG --query "[].{Name:name, Type:type}" -o table

# Stato container app
az containerapp list --resource-group $RG --query "[].{Name:name, State:properties.runningStatus}" -o table

# Log
az containerapp logs show --name filmapi --resource-group $RG --follow

# Rebuild e deploy backend
docker build -t crcinebaseaca.azurecr.io/filmapi:latest -f backend/FilmAPI/Dockerfile .
docker push crcinebaseaca.azurecr.io/filmapi:latest
az containerapp update --name filmapi --resource-group $RG --image crcinebaseaca.azurecr.io/filmapi:latest
```

### Pending

- [ ] Contattare Aruba per rimuovere record A bloccato `62.149.189.55`
- [ ] Dopo fix Aruba: provisionare TLS per `cinebase.it`, disabilitare `allowInsecure`
- [ ] FASE 13: Test e verifica finale ACA
