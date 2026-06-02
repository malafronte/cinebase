# FASE 13 - Report Test ACA

Autore: OpenCode con ChatGPT-5.4 xHigh

Stato: Checklist preparata, esecuzione ACA da svolgere

## Obiettivo

Validare su Azure Container Apps il rollout delle `FASE 12.7`, `12.8` e `12.9`, confermando in ambiente cloud:

- hardening UTC end-to-end;
- hotfix lifecycle film Step A;
- lifecycle completo film/show con publish differito;
- assenza di regressioni sui flussi pubblici, backoffice e checkout.

## Ambito del rollout

- backend `filmapi`
- frontend `cinebase-web`
- migration EF Core `AddShowPublicationFields`
- lifecycle automatico `CatalogLifecycleHostedService`
- backoffice show/dashboard riallineato a `includeHidden`

## Dati esecuzione

| Campo | Valore |
| --- | --- |
| Data esecuzione | |
| Operatore | |
| Subscription Azure | |
| Resource Group | `rg-cinebase-aca` |
| ACA Environment | `cae-cinebase` |
| Frontend URL | |
| Backend API URL | |
| Revisione `filmapi` pre-deploy | |
| Revisione `cinebase-web` pre-deploy | |
| Revisione `filmapi` post-deploy | |
| Revisione `cinebase-web` post-deploy | |

## Prerequisiti

- [ ] `az login` eseguito con sottoscrizione corretta
- [ ] file `infra/azure/aca/00-variables.ps1` presente e aggiornato
- [ ] build e test locali già verdi
- [ ] credenziali admin note: `admin@cinebase.it` + `$ADMIN_SEED_PASSWORD`
- [ ] nessun intervento concorrente in corso su ACA durante il rollout

## Gate Locale Pre-ACA

Prima di distribuire su ACA, eseguire almeno un giro locale containerizzato sulle ultime modifiche.

### 1. Stack standard con override locale opzionale

Se `.env.docker` esiste e contiene override reali, usare:

```powershell
docker compose --env-file ".env.docker.example" --env-file ".env.docker" down -v --remove-orphans
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
docker compose --env-file ".env.docker.example" --env-file ".env.docker" ps --all
```

Se `.env.docker` non esiste o non serve, usare la baseline committata:

```powershell
docker compose --env-file ".env.docker.example" down -v --remove-orphans
docker compose --env-file ".env.docker.example" up -d --build
docker compose --env-file ".env.docker.example" ps --all
```

Verifiche minime manuali locali:

- [ ] `http://localhost:5000/api/health/ready` -> `200`
- [ ] `http://localhost:5001/healthz` -> `200`
- [ ] home e programmazione raggiungibili nel browser host
- [ ] login admin locale riuscito
- [ ] backoffice show: visibilità publish/hidden coerente

### 2. Smoke browser containerizzato

Percorso compatibile con il tutorial operativo §10.1:

```powershell
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" up -d --build
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" --profile e2e run --rm --build playwright
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file ".env.docker.example" down --remove-orphans
```

In alternativa, se si vuole uno smoke end-to-end più completo già versionato:

```bash
bash scripts/docker/compose-smoke.sh
```

Esito gate locale:

- [ ] stack standard containerizzato verde
- [ ] smoke manuale locale verde
- [ ] smoke browser containerizzato verde
- [ ] nessuna regressione locale aperta prima del rollout ACA

## Preparazione ambiente

```powershell
. .\infra\azure\aca\00-variables.ps1

$FrontendUrl = if ($FRONTEND_PUBLIC_BASE_URL) { $FRONTEND_PUBLIC_BASE_URL.TrimEnd('/') } else { 'https://www.cinebase.it' }
$ApiBaseUrl  = if ($API_BASE_URL) { $API_BASE_URL.TrimEnd('/') } else { 'https://api.cinebase.it/api' }

az account show --query "{subscription:id,name:name}" -o table
az containerapp revision list --name filmapi --resource-group $RESOURCE_GROUP -o table
az containerapp revision list --name cinebase-web --resource-group $RESOURCE_GROUP -o table
```

## Checklist Pre-Deploy

- [ ] salvate le revision attive di `filmapi` e `cinebase-web`
- [ ] verificati `FRONTEND_PUBLIC_BASE_URL`, `API_BASE_URL`, `MEDIA_BASE_URL` in `00-variables.ps1`
- [ ] verificato che `IMAGE_TAG` punti all'immagine da distribuire
- [ ] deciso se il seeder ACA deve restare fermo durante il rollout
- [ ] confermato che non serve rieseguire `50-configure-custom-domains.ps1`

## Deploy Operativo

### Sequenza raccomandata

1. Deploy backend `filmapi`
2. Verifica migration e readiness
3. Deploy frontend `cinebase-web`
4. Smoke automatico di base
5. Verifiche funzionali UTC/lifecycle

### Comandi

```powershell
.\infra\azure\aca\20-deploy-filmapi.ps1 -VariablesFile .\infra\azure\aca\00-variables.ps1 -SkipConfirmation
.\infra\azure\aca\40-deploy-frontend.ps1 -VariablesFile .\infra\azure\aca\00-variables.ps1 -SkipConfirmation
```

### Check immediati post-deploy

- [ ] `filmapi` in stato `Running`
- [ ] `cinebase-web` in stato `Running`
- [ ] readiness backend `200 OK`
- [ ] health frontend `200 OK`
- [ ] nessuna regression evidente su home e programmazione

## Smoke ACA di base

Eseguire:

```powershell
.\infra\azure\aca\99-smoke.ps1 -VariablesFile .\infra\azure\aca\00-variables.ps1
```

Esito:

- [ ] smoke script completato con exit code `0`
- [ ] `runtime-config.js` coerente con gli URL pubblici
- [ ] login admin API riuscito

## Validazione FASE 12.7 - UTC

### Verifiche API

```powershell
$loginBody = @{
  email = 'admin@cinebase.it'
  password = $ADMIN_SEED_PASSWORD
  deviceId = 'fase13-aca'
} | ConvertTo-Json

$auth = Invoke-RestMethod -Method Post -Uri "$ApiBaseUrl/auth/login" -ContentType 'application/json' -Body $loginBody
$headers = @{ Authorization = "Bearer $($auth.accessToken)" }

$showsRaw = (Invoke-WebRequest -Uri "$ApiBaseUrl/shows?page=1&pageSize=5").Content
$settingsRaw = (Invoke-WebRequest -Uri "$ApiBaseUrl/admin/settings" -Headers $headers).Content
```

- [ ] `startAtUtc` nei payload pubblici risulta serializzato come UTC con suffisso `Z`
- [ ] `updatedAtUtc` delle settings risulta serializzato come UTC con suffisso `Z`
- [ ] dashboard e settings mostrano orari coerenti in visualizzazione locale
- [ ] nessun drift temporale evidente su programmazione e show list

Note/evidenze:

```

```

## Validazione FASE 12.8 - Hotfix lifecycle film Step A

### Test controllato

1. creare da backoffice un film di test dedicato, ad esempio `F13-STEPA-<data>`
2. impostare:
   - `Stato = InArrivo`
   - `DataRilascio = ieri` oppure `oggi`
3. forzare un ciclo lifecycle con una delle due opzioni:
   - attendere il tick periodico del servizio;
   - oppure riavviare la revision attiva di `filmapi`
4. verificare che il film passi a `InCartellone`
5. verificare che `DataRilascio` resti invariata

Comando opzionale per riavvio controllato della revision attiva backend:

```powershell
$filmApiRevision = az containerapp revision list --name filmapi --resource-group $RESOURCE_GROUP --query "[?properties.active].name | [0]" -o tsv
az containerapp revision restart --name filmapi --resource-group $RESOURCE_GROUP --revision $filmApiRevision
```

- [ ] film `InArrivo` con release scaduta promosso a `InCartellone`
- [ ] `DataRilascio` preservata
- [ ] nessuna migration o side effect ulteriore richiesto

Note/evidenze:

```

```

## Validazione FASE 12.9 - Lifecycle completo film/show

### Test controllato su show non pubblico

1. creare da backoffice un film di test dedicato, ad esempio `F13-STEPB-<data>`
2. impostare:
   - `Stato = InArrivo`
   - `DataRilascio = +2 giorni`
3. creare uno show dal backoffice con:
   - `Pubblica subito` non selezionato
   - `Pubblica dal` vuoto
4. annotare `showId`, `filmId`, `salaId`

### Verifiche previste

- [ ] in `/admin/shows` lo show risulta `Non pubblico`
- [ ] in `/admin/shows` è visibile `PublishAtUtc` coerente con la `DataRilascio`
- [ ] `GET /shows` anonimo non restituisce lo show
- [ ] `GET /shows?includeHidden=true` con bearer admin restituisce lo show
- [ ] `GET /shows/occupancy` anonimo rifiutato
- [ ] `GET /shows/occupancy` con bearer admin restituisce lo show anche se non pubblico
- [ ] `GET /checkout/shows/{showId}/seat-map` con utente autenticato rifiutato/bloccato
- [ ] tentativo di ordine/pagamento su quello show rifiutato/bloccato

### Snippet API utili

Verifica visibilità admin/anonimo:

```powershell
Invoke-WebRequest -Uri "$ApiBaseUrl/shows?filmId=<FILM_ID>"
Invoke-WebRequest -Uri "$ApiBaseUrl/shows?filmId=<FILM_ID>&includeHidden=true" -Headers $headers
```

Verifica occupancy:

```powershell
$from = [DateTime]::UtcNow.Date
$to = $from.AddDays(3)

Invoke-WebRequest -Uri ("$ApiBaseUrl/shows/occupancy?salaId=<SALA_ID>&from={0:o}&to={1:o}" -f $from, $to)
Invoke-WebRequest -Uri ("$ApiBaseUrl/shows/occupancy?salaId=<SALA_ID>&from={0:o}&to={1:o}" -f $from, $to) -Headers $headers
```

### Verifica auto-publish

Per validare l'auto-publish senza attendere giorni reali, usare uno show di test con `Pubblica dal` a pochi minuti nel futuro.

- [ ] allo scadere di `PublishAtUtc`, lo show diventa pubblico
- [ ] il film passa a `InCartellone` se ancora `InArrivo`
- [ ] il pubblico vede lo show senza `includeHidden`

Note/evidenze:

```

```

## Resilienza e persistenza

- [ ] restart controllato `filmapi` senza perdita di stato
- [ ] restart controllato `mariadb` con persistenza confermata
- [ ] `media-uploads` e dati DB persistono dopo restart
- [ ] nuova esecuzione del job seeder non corrompe dati esistenti

Comandi utili:

```powershell
az containerapp revision list --name filmapi --resource-group $RESOURCE_GROUP -o table
az containerapp revision list --name mariadb --resource-group $RESOURCE_GROUP -o table
az containerapp job execution list --name filmapi-seeder --resource-group $RESOURCE_GROUP -o table
```

## Osservabilità

- [ ] log stream backend senza eccezioni inattese post-deploy
- [ ] log stream frontend senza errori di startup
- [ ] evidenze di health probe corrette
- [ ] Log Analytics consultabile per troubleshooting

Comandi utili:

```powershell
az containerapp logs show --name filmapi --resource-group $RESOURCE_GROUP --follow false
az containerapp logs show --name cinebase-web --resource-group $RESOURCE_GROUP --follow false
az monitor log-analytics workspace list --resource-group $RESOURCE_GROUP -o table
```

## Esito finale

| Controllo | Esito | Note |
| --- | --- | --- |
| F12.7 UTC | | |
| F12.8 Step A | | |
| F12.9 Step B | | |
| Resilienza | | |
| Osservabilità | | |
| Go/No-Go finale | | |

## Limiti o follow-up residui

```

```
