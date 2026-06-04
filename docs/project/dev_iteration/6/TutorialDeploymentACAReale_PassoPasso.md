# Tutorial: Deployment reale CineBase su Azure Container Apps

Guida cronologica che ripercorre passo dopo passo il deployment effettivo di CineBase su ACA, inclusi tutti i problemi incontrati e le soluzioni applicate.

> **Data esecuzione:** 2026-05-31 / 2026-06-02
> **Dominio:** `cinebase.it` (Aruba)
> **Ambiente:** Azure Container Apps, sottoscrizione Azure for Students
> **Region:** `italynorth`
> 
> **Nota sui tag immagine:** Questo documento storico riporta i comandi eseguiti con `:latest` perché è il tag usato durante i deploy iniziali (FASE 8-12). A partire da giugno 2026 il workflow usa sempre **tag timestamp** (`yyyyMMddHHmmss`). Per il workflow aggiornato, vedi `TutorialCicloSviluppoDeployACASenzaCICD.md` e `TutorialGestioneImmaginiACR.md`.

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
11. [Fase 12.4 (PianoDiLavoro) — Fix regressioni e redeploy su ACA](#11-fase-124-pianodilavoro--fix-regressioni-e-redeploy-su-aca)
12. [Fase 12.5 — Fix script IaC, redeploy e verifica completa](#12-fase-125--fix-script-iac-redeploy-e-verifica-completa)
13. [Riepilogo stato finale](#13-riepilogo-stato-finale)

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

## 11. Fase 12.4 (PianoDiLavoro) — Fix regressioni e redeploy su ACA

### Background

Dopo le FASI 12.2 (Open Graph) e 12.3 (Disclaimer banner), la suite di test ha rivelato 3 regressioni che richiedevano una ricostruzione delle immagini Docker e un redeploy su ACA.

### Regressioni scoperte e corrette

1. **`innerHTML` in `disclaimer-banner.js`**: l'icona Font Awesome veniva creata con `innerHTML =`, violando la guardrail anti-XSS (test `FE17`). Sostituito con `document.createElement('i')` + `className`.

2. **`landing-hero-frame` perso in `index.html`**: il commit FASE 12.2 (`1407413`) per aggiungere i tag OG aveva accidentalmente ripristinato la versione pre-hero-animata del file. Ripristinato il blocco `landing-hero-frame` con backdrop, media e vignette.

### Ricostruzione immagini Docker

```powershell
# Backend (include fix FE28 + FE17)
docker build -t crcinebaseaca.azurecr.io/filmapi:latest -f backend/FilmAPI/Dockerfile .
docker push crcinebaseaca.azurecr.io/filmapi:latest

# Frontend (include tutti i fix cumulativi 12.2 + 12.3 + 12.4)
docker build -t crcinebaseaca.azurecr.io/cinebase-web:latest -f frontend/CineBase.Web/Dockerfile .
docker push crcinebaseaca.azurecr.io/cinebase-web:latest
```

### Aggiornamento container app ACA

```powershell
# Backend
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:latest
# → revision filmapi--0000009

# Frontend (con SHOW_DISCLAIMER)
az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:latest --set-env-vars SHOW_DISCLAIMER=true
# → revision cinebase-web--0000003
```

### Aggiornamento IaC

- **`40-cinebase-web.containerapp.yaml`**: aggiunta env var `SHOW_DISCLAIMER` con placeholder `${SHOW_DISCLAIMER}`.
- **`40-deploy-frontend.ps1`**: aggiunta sostituzione `${SHOW_DISCLAIMER}` nella generazione YAML.

### Verifica

```powershell
# Suite backend: 596/596 PASS
dotnet test tests/backend/FilmAPI.Tests.csproj

# Suite frontend: 52/52 PASS
npm --prefix tests/frontend run test:browser

# Health ACA
az containerapp show --name filmapi --resource-group rg-cinebase-aca --query properties.runningStatus
# → RunningAtMaxScale

az containerapp show --name cinebase-web --resource-group rg-cinebase-aca --query properties.runningStatus
# → RunningAtMaxScale
```

---

## 12. Fase 12.5 — Fix script IaC, redeploy e verifica completa

### Background

Dopo un refactor cosmetico di `Program.cs` (backend e frontend) per estrarre middleware, endpoint e policy in classi separate, è stato eseguito un redeploy completo su ACA. Il redeploy ha rivelato 4 bug critici negli script di deploy accumulati silenziosamente da FASE 10, che causavano:
- Secret Stripe ignorato ("Invalid API Key: placeholder")
- Domini custom sovrascritti dai FQDN Azure a ogni redeploy
- Duplicati accumulati in `00-variables.ps1`

### 12.1 Refactor cosmetico Program.cs

**Backend** (`05a1985`): `Program.cs` 516→336 righe. Estratte 5 classi:
- `FrontendRuntimeConfig.cs` — record configurazione runtime frontend
- `BackendBootstrapState.cs` — stato bootstrap backend
- `BackendStartupOptions.cs` — opzioni startup + `Load()`
- `DefaultCoverSvgBuilder.cs` — builder SVG copertina default
- `DatabaseBootstrap.cs` — bootstrap DB + helper `HasConfiguredValue`/`IsSqliteProvider`

**Frontend** (`f736816`): `Program.cs` 382→70 righe. Estratte 6 classi:
- `SecurityPolicyDefaults.cs` — CSP, PermissionsPolicy, percorsi legacy
- `RuntimeConfigService.cs` — `BuildRuntimeConfigScript` + 5 helper
- `PageMapper.cs` — `PageRoute` record + extension `MapPages`
- `OpenGraphUrlResolverMiddleware.cs` — middleware riscrittura URL OG
- `SecurityHeadersMiddleware.cs` — middleware security headers + runtime config + legacy
- `FilmDetailEndpoint.cs` — endpoint `/film/{idSlug}` + injection tag OG

Bugfix correlato: rimosso `Content-Security-Policy-Report-Only` senza `report-uri`/`report-to` (warning Firefox).

### 12.2 Ricostruzione immagini e redeploy

```powershell
# Build e push immagini con i refactor
docker build -t crcinebaseaca.azurecr.io/filmapi:latest -f backend/FilmAPI/Dockerfile .
docker push crcinebaseaca.azurecr.io/filmapi:latest

docker build -t crcinebaseaca.azurecr.io/cinebase-web:latest -f frontend/CineBase.Web/Dockerfile .
docker push crcinebaseaca.azurecr.io/cinebase-web:latest

# Aggiornamento container apps
az containerapp update --name filmapi --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/filmapi:latest
# → revision filmapi--0000012

az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --image crcinebaseaca.azurecr.io/cinebase-web:latest
# → revision cinebase-web--0000007
```

### 12.3 Bug 1: Domini custom sovrascritti (40-deploy-frontend.ps1)

**Problema**: lo script `40-deploy-frontend.ps1` sovrascriveva sempre `API_BASE_URL`/`MEDIA_BASE_URL` del frontend e `CORS_ALLOWED_ORIGINS`/`FRONTEND_PUBLIC_BASE_URL` del backend con i FQDN Azure (`proudbeach-dad26b48.italynorth.azurecontainerapps.io`), ignorando i domini custom `www.cinebase.it`/`api.cinebase.it`.

**Fix**:

1. **URL frontend**: aggiunto controllo `if (-not $API_BASE_URL)` e `if (-not $MEDIA_BASE_URL)` — le variabili vengono auto-rilevate solo se non già definite in `00-variables.ps1`.

2. **CORS e URL backend**: l'update automatico del backend viene eseguito solo al primo deploy (quando non ci sono ancora domini custom):
```powershell
# Solo se non ci sono già domini custom configurati
if ($FRONTEND_PUBLIC_BASE_URL -notmatch 'cinebase\.it') {
    az containerapp update --name filmapi ... --set-env-vars ...
}
```

3. **Salvataggio in `00-variables.ps1`**: le variabili URL vengono salvate solo se sono state auto-rilevate (primo deploy), non se provengono già da valori custom.

### 12.4 Bug 2: Regex save-to-variables con duplicati (entrambi gli script)

**Problema**: sia `20-deploy-filmapi.ps1` che `40-deploy-frontend.ps1` usavano regex in doppi apici PowerShell per rimuovere righe esistenti prima di aggiungere nuovi valori a `00-variables.ps1`:

```powershell
# VECCHIO (buggato): doppi apici, `\$` diventa `\$` (non matcha)
$pattern = "(?m)^\`$varName\s*=.*$"
$content = $content -replace $pattern, ''
```

Il backtick-escape dentro i doppi apici produceva `\$` nel regex invece di `\$`, quindi il pattern non matchava mai le righe esistenti. Risultato: duplicati accumulati in coda a `00-variables.ps1` a ogni redeploy.

**Fix**: sostituito con pattern costruito via concatenazione di apici singoli:

```powershell
# NUOVO: concatenazione di stringhe letterali (funziona)
$escapedVarName = '$' + $varName
$pattern = "(?m)^" + [regex]::Escape($escapedVarName) + "\s*=.*$"
$content = $content -replace $pattern, ''
```

18 duplicati rimossi manualmente da `00-variables.ps1`.

### 12.5 Bug 3: `STRIPE_SECRET_API_KEY` mismatch (20-deploy-filmapi.ps1 + YAML)

**Problema**: `00-variables.ps1` definiva `$STRIPE_SECRET_API_KEY` ma lo script `20-deploy-filmapi.ps1` usava `$STRIPE_SECRET` (senza suffisso `_API_KEY`). Il template YAML aveva placeholder `${STRIPE_SECRET}` che non matchava la variabile. Risultato: il secret Stripe su ACA conteneva `placeholder` e il checkout falliva con "Invalid API Key".

**Fix**:
- Script: `$STRIPE_SECRET` → `$STRIPE_SECRET_API_KEY` (2 occorrenze)
- YAML template: `${STRIPE_SECRET}` → `${STRIPE_SECRET_API_KEY}`

### 12.6 Fix live ACA

```powershell
# Aggiornare il secret Stripe con il valore reale
az containerapp secret set --name filmapi --resource-group rg-cinebase-aca --secrets "stripe-secret=sk_test_..."

# Ripristinare i domini custom (sovrascritti dall'ultimo redeploy)
az containerapp update --name filmapi --resource-group rg-cinebase-aca --set-env-vars `
  "CORS_ALLOWED_ORIGINS=https://www.cinebase.it" `
  "FRONTEND_PUBLIC_BASE_URL=https://www.cinebase.it"

az containerapp update --name cinebase-web --resource-group rg-cinebase-aca --set-env-vars `
  "API_BASE_URL=https://api.cinebase.it/api" `
  "MEDIA_BASE_URL=https://api.cinebase.it/media"

# Riavviare per caricare il nuovo secret Stripe
az containerapp revision restart --name filmapi --resource-group rg-cinebase-aca --revision filmapi--0000012
```

### 12.7 Verifica completa configurazione ACA

**9 secret verificati** contro `00-variables.ps1`:
```
db-password             ✓
jwt-secret              ✓ (generato, 64 byte)
admin-seed-password     ✓
smtp-password           ✓
stripe-secret           ✓ (sk_test_...)
stripe-webhook-secret   ✓ (whsec_...)
google-oauth-secret     ✓
microsoft-oauth-secret  ✓
acr-password            ✓
```

**62 env var verificate** (56 backend + 6 frontend):

```powershell
# Backend: conteggio env var
az containerapp show --name filmapi --resource-group rg-cinebase-aca --query "properties.template.containers[0].env | length(@)"
# → 56

# Frontend: conteggio env var  
az containerapp show --name cinebase-web --resource-group rg-cinebase-aca --query "properties.template.containers[0].env | length(@)"
# → 6
```

**Verifiche funzionali**:
- Stripe checkout su `www.cinebase.it` → funzionante (nessun errore "Invalid API Key")
- Login Google OAuth → funzionante
- Login Microsoft OAuth → funzionante
- Invio email SMTP Aruba (registrazione/reset password) → funzionante

### 12.8 `00-variables.ps1` clean

```powershell
# Rimosse 18 righe duplicate in coda al file
# Aggiunto $JWT_SECRET nella sezione FASE 10 (mancante)
# Aggiunto $SHOW_DISCLAIMER = "true"
# Aggiunto $PENDING_ORDER_MAX_AGE_MINUTES = "30"
```

### Commit

```
fix: correggi bug script IaC e riconfigurazione ACA
```

### Test suite

```
Backend:  596/596 PASS (nessuna regressione dopo refactor)
Frontend: 51/51 browser-audit PASS (compose smoke richiede Docker)
```

---

## 13. Riepilogo stato finale

### Stack ACA

| Risorsa | Nome | Tipo | URL | Revisione |
|---------|------|------|-----|-----------|
| Frontend | `cinebase-web` | Container App pubblica | `https://www.cinebase.it` | `--0000007` |
| Backend | `filmapi` | Container App pubblica | `https://api.cinebase.it` | `--0000012` |
| Redirect | `cinebase-redirect` | Container App pubblica | `cinebase.it` → `www.cinebase.it` | `--0000001` |
| Database | `mariadb` | Container App interna | TCP 3306 | `--0000001` |
| Seeder | `filmapi-seeder` | Job Manuale | — | — |
| ACR | `crcinebaseaca` | Container Registry | 4 immagini | — |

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

### Bug script IaC corretti

| Bug | Script | Causa | Fix |
|-----|--------|-------|-----|
| Domini custom sovrascritti | `40-deploy-frontend.ps1` | `API_BASE_URL`/`MEDIA_BASE_URL` auto-rilevati a ogni redeploy | `if (-not $VAR)` + skip CORS update se domini custom presenti |
| Duplicati in `00-variables.ps1` | `20-deploy-filmapi.ps1`, `40-deploy-frontend.ps1` | Regex `\`\$varName` in doppi apici non matchava | Concatenazione apici singoli: `'$' + $varName` |
| Stripe placeholder | `20-deploy-filmapi.ps1` + YAML | `$STRIPE_SECRET` vs `$STRIPE_SECRET_API_KEY` mismatch | Rinominato in script e template |
| `JWT_SECRET` mancante in `00-variables.ps1` | `00-variables.ps1` | Mai salvato durante FASE 10 | Aggiunto manualmente |
