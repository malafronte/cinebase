# CineBase - FASE 10 - Deploy FilmAPI e Seeder su ACA
#
# UTILIZZO:
#   .\infra\azure\aca\20-deploy-filmapi.ps1
#   .\infra\azure\aca\20-deploy-filmapi.ps1 -SkipConfirmation
#   .\infra\azure\aca\20-deploy-filmapi.ps1 -DryRun
#   .\infra\azure\aca\20-deploy-filmapi.ps1 -SkipImageBuild
#   .\infra\azure\aca\20-deploy-filmapi.ps1 -SkipSeeder
#
# NOTA: eseguire dalla root del repository.

param(
    [switch]$DryRun,
    [switch]$SkipConfirmation,
    [switch]$SkipImageBuild,
    [switch]$SkipSeeder
)

$ErrorActionPreference = "Stop"

# =============================================================================
# HELPER
# =============================================================================
function Write-Info($msg)    { Write-Host "[INFO]    $msg" -ForegroundColor Cyan }
function Write-Success($msg) { Write-Host "[SUCCESS] $msg" -ForegroundColor Green }
function Write-WarningMsg($msg) { Write-Host "[WARNING] $msg" -ForegroundColor Yellow }
function Write-DryRun($msg)  { Write-Host "[DRY-RUN] $msg" -ForegroundColor DarkGray }

# =============================================================================
# CONFERMA
# =============================================================================
if (-not $SkipConfirmation -and -not $DryRun) {
    Write-Host ""
    Write-WarningMsg "=============================="
    Write-WarningMsg "  DEPLOY FASE 10 - FILMAPI + SEEDER"
    Write-WarningMsg "=============================="
    Write-WarningMsg "Questo script:"
    Write-WarningMsg "  1. Ricostruisce/pusha le immagini Docker su ACR"
    Write-WarningMsg "  2. Crea/aggiorna la container app 'filmapi' (ingress pubblico)"
    Write-WarningMsg "  3. Crea/aggiorna il job 'filmapi-seeder' (trigger manuale)"
    Write-WarningMsg ""
    Write-WarningMsg "Resource Group: $RESOURCE_GROUP"
    Write-WarningMsg "Location:       $LOCATION"
    Write-WarningMsg ""
    $confirm = Read-Host "Confermi? (s/n)"
    if ($confirm -ne "s") {
        Write-Info "Operazione annullata."
        exit 0
    }
}

# =============================================================================
# CARICA VARIABILI
# =============================================================================
$VARS_FILE = Join-Path $PSScriptRoot "00-variables.ps1"
$VARS_EXAMPLE = Join-Path $PSScriptRoot "00-variables.example.ps1"

if (Test-Path $VARS_FILE) {
    Write-Info "Carico variabili da 00-variables.ps1..."
    . $VARS_FILE
} else {
    Write-Info "00-variables.ps1 non trovato, carico i default da 00-variables.example.ps1..."
    . $VARS_EXAMPLE
}

# =============================================================================
# VALIDAZIONE
# =============================================================================
if (-not $RESOURCE_GROUP -or -not $ACA_ENV_NAME -or -not $ACR_NAME) {
    Write-Error "Variabili obbligatorie mancanti (RESOURCE_GROUP, ACA_ENV_NAME, ACR_NAME). Verifica 00-variables.ps1"
    exit 1
}

# Derived variables
$ACR_LOGIN_SERVER = "$ACR_NAME.azurecr.io"
$FILMAPI_CONTAINER_APP = "filmapi"
$SEEDER_JOB_NAME = "filmapi-seeder"

Write-Info "Resource Group:       $RESOURCE_GROUP"
Write-Info "Location:             $LOCATION"
Write-Info "ACR:                  $ACR_LOGIN_SERVER"
Write-Info "ACA Environment:      $ACA_ENV_NAME"

# =============================================================================
# PREREQUISITI
# =============================================================================
Write-Info "Verifica prerequisiti..."

$azVersion = az version 2>&1 | ConvertFrom-Json
if (-not $azVersion -or $LASTEXITCODE -ne 0) {
    Write-Error "Azure CLI non disponibile. Installa: https://aka.ms/azcli"
    exit 1
}
Write-Info "Az CLI versione: $($azVersion.'azure-cli')"

$account = az account show 2>&1 | ConvertFrom-Json
if (-not $account) {
    Write-Error "Non autenticato su Azure. Esegui: az login"
    exit 1
}
Write-Info "Sottoscrizione: $($account.name) ($($account.id))"

$caCheck = az containerapp --help 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Error "Comando 'containerapp' non disponibile. Esegui: az extension add --name containerapp --yes"
    exit 1
}
Write-Info "Comando containerapp disponibile."

if (-not $SkipImageBuild) {
    $dockerVersion = docker --version 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Docker non disponibile. Installa Docker Desktop."
        exit 1
    }
    Write-Info "Docker: $dockerVersion"
}

# =============================================================================
# OTTIENI INFO AMBIENTE
# =============================================================================
Write-Info "Recupero info ACA environment..."

$envInfo = az containerapp env show --name $ACA_ENV_NAME --resource-group $RESOURCE_GROUP 2>&1 | ConvertFrom-Json
if (-not $envInfo) {
    Write-Error "ACA Environment '$ACA_ENV_NAME' non trovato nel RG '$RESOURCE_GROUP'. Esegui prima FASE 8."
    exit 1
}
$ENVIRONMENT_ID = $envInfo.id
$ACA_DEFAULT_DOMAIN = $envInfo.properties.defaultDomain

Write-Info "Environment ID:       $ENVIRONMENT_ID"
Write-Info "Default domain:       $ACA_DEFAULT_DOMAIN"

# Managed Identity
if (-not $MANAGED_IDENTITY_NAME) {
    $MANAGED_IDENTITY_NAME = "id-cinebase-aca"
}
$managedIdentity = az identity show --name $MANAGED_IDENTITY_NAME --resource-group $RESOURCE_GROUP 2>&1 | ConvertFrom-Json
if (-not $managedIdentity) {
    Write-Error "Managed Identity '$MANAGED_IDENTITY_NAME' non trovata. Esegui prima FASE 8."
    exit 1
}
$MANAGED_IDENTITY_ID = $managedIdentity.id
$MANAGED_IDENTITY_CLIENT_ID = $managedIdentity.clientId
Write-Info "Managed Identity:     $MANAGED_IDENTITY_NAME ($MANAGED_IDENTITY_CLIENT_ID)"

# =============================================================================
# VERIFICA ASSOCIAZIONE STORAGE MEDIA-UPLOADS
# =============================================================================
Write-Info "Verifica associazione storage media-uploads..."

$mediaStorageName = "mediauploads"
$storageList = az containerapp env storage list --name $ACA_ENV_NAME --resource-group $RESOURCE_GROUP 2>&1 | ConvertFrom-Json
$mediaStorage = $storageList | Where-Object { $_.name -eq $mediaStorageName }
if (-not $mediaStorage) {
    Write-WarningMsg "Storage '$mediaStorageName' non associato all'ambiente ACA. Associazione in corso..."
    if (-not $DryRun) {
        $storageKey = az storage account keys list --resource-group $RESOURCE_GROUP --account-name $STORAGE_ACCOUNT_NAME --query "[0].value" -o tsv 2>&1
        az containerapp env storage set `
            --name $ACA_ENV_NAME `
            --resource-group $RESOURCE_GROUP `
            --storage-name $mediaStorageName `
            --azure-file-account-name $STORAGE_ACCOUNT_NAME `
            --azure-file-account-key $storageKey `
            --azure-file-share-name "media-uploads" `
            --access-mode ReadWrite `
            --output none 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Associazione storage media-uploads fallita."
            exit 1
        }
        Write-Success "Storage '$mediaStorageName' associato."
    } else {
        Write-DryRun "az containerapp env storage set --storage-name $mediaStorageName ..."
    }
} else {
    Write-Info "Storage '$mediaStorageName' già associato all'ambiente ACA."
}

# =============================================================================
# VARIABILI FASE 10
# =============================================================================

# JWT Secret
if (-not $JWT_SECRET) {
    $JWT_SECRET = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 64 | ForEach-Object { [char]$_ })
    Write-Info "JWT_SECRET generato (64 byte): $JWT_SECRET"
} else {
    Write-Info "JWT_SECRET (da variabili): $JWT_SECRET"
}

# Admin seed password
if (-not $ADMIN_SEED_PASSWORD) {
    $ADMIN_SEED_PASSWORD = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 20 | ForEach-Object { [char]$_ })
    Write-Info "ADMIN_SEED_PASSWORD generata: $ADMIN_SEED_PASSWORD"
} else {
    Write-Info "ADMIN_SEED_PASSWORD (da variabili): $ADMIN_SEED_PASSWORD"
}

# SMTP - placeholder values, real config in FASE 12
if (-not $SMTP_HOST) { $SMTP_HOST = "placeholder" }
if (-not $SMTP_PORT) { $SMTP_PORT = "587" }
if (-not $SMTP_USER) { $SMTP_USER = "placeholder" }
if (-not $SMTP_PASSWORD_SECRET) { $SMTP_PASSWORD_SECRET = "placeholder" }
if (-not $SMTP_FROM_EMAIL) { $SMTP_FROM_EMAIL = "noreply@cinebase.it" }
if (-not $SMTP_REQUIRE_AUTH) { $SMTP_REQUIRE_AUTH = "true" }
if (-not $SMTP_SECURE_SOCKET_OPTIONS) { $SMTP_SECURE_SOCKET_OPTIONS = "StartTls" }

# Stripe - placeholder (non-empty dummy per ACA; il backend gestisce valori vuoti/mancanti)
if (-not $STRIPE_SECRET_API_KEY) { $STRIPE_SECRET_API_KEY = "placeholder" }
if (-not $STRIPE_PUBLISHABLE_API_KEY) { $STRIPE_PUBLISHABLE_API_KEY = "placeholder" }
if (-not $STRIPE_WEBHOOK_SECRET) { $STRIPE_WEBHOOK_SECRET = "placeholder" }

# OAuth - placeholder (env vuoti = provider non esposti; secret "placeholder" per ACA)
if (-not $GOOGLE_OAUTH_CLIENT_ID) { $GOOGLE_OAUTH_CLIENT_ID = "" }
if (-not $GOOGLE_OAUTH_SECRET) { $GOOGLE_OAUTH_SECRET = "placeholder" }
if (-not $GOOGLE_OAUTH_REDIRECT_URI) { $GOOGLE_OAUTH_REDIRECT_URI = "" }
if (-not $MICROSOFT_OAUTH_CLIENT_ID) { $MICROSOFT_OAUTH_CLIENT_ID = "" }
if (-not $MICROSOFT_OAUTH_SECRET) { $MICROSOFT_OAUTH_SECRET = "placeholder" }
if (-not $MICROSOFT_OAUTH_REDIRECT_URI) { $MICROSOFT_OAUTH_REDIRECT_URI = "" }
if (-not $MICROSOFT_AUTHORITY) { $MICROSOFT_AUTHORITY = "" }

# TMDB - placeholder
if (-not $TMDB_BEARER_TOKEN) { $TMDB_BEARER_TOKEN = "placeholder" }

# Seed
if (-not $SEED_SOURCE_MODE) { $SEED_SOURCE_MODE = "snapshot" }

# Image tag (if "latest" or empty, auto-generate a unique timestamp tag to force ACA re-pull)
if (-not $IMAGE_TAG -or $IMAGE_TAG -eq "latest") {
    $IMAGE_TAG = (Get-Date -Format "yyyyMMddHHmmss")
    Write-Info "IMAGE_TAG auto-generato (timestamp univoco): $IMAGE_TAG"
}
$FILMAPI_IMAGE = "$ACR_LOGIN_SERVER/filmapi:$IMAGE_TAG"
$SEEDER_IMAGE = "$ACR_LOGIN_SERVER/cinebase-seeder:$IMAGE_TAG"

# =============================================================================
# SALVA VARIABILI IN 00-variables.ps1
# =============================================================================
if (-not $DryRun) {
    $varsPath = Join-Path $PSScriptRoot "00-variables.ps1"
    if (-not (Test-Path $varsPath)) {
        Copy-Item (Join-Path $PSScriptRoot "00-variables.example.ps1") $varsPath
    }

    $varsContent = Get-Content -Raw -LiteralPath $varsPath
    $needsUpdate = $false

    $varsToUpdate = @{
        'JWT_SECRET'              = $JWT_SECRET
        'ADMIN_SEED_PASSWORD'     = $ADMIN_SEED_PASSWORD
        'SMTP_HOST'               = $SMTP_HOST
        'SMTP_PORT'               = $SMTP_PORT
        'SMTP_USER'               = $SMTP_USER
        'SMTP_PASSWORD_SECRET'    = $SMTP_PASSWORD_SECRET
        'SMTP_FROM_EMAIL'         = $SMTP_FROM_EMAIL
        'SMTP_REQUIRE_AUTH'       = $SMTP_REQUIRE_AUTH
        'SMTP_SECURE_SOCKET_OPTIONS' = $SMTP_SECURE_SOCKET_OPTIONS
        'SEED_SOURCE_MODE'        = $SEED_SOURCE_MODE
    }

    foreach ($varName in $varsToUpdate.Keys) {
        $varValue = $varsToUpdate[$varName]
        $pattern = '(?m)^\$' + $varName + '\s*=.*$'
        if ($varsContent -match $pattern) {
            $varsContent = $varsContent -replace $pattern, ('$' + $varName + ' = "' + $varValue + '"')
            $needsUpdate = $true
        } else {
            $varsContent += "`n`$$varName = `"$varValue`"`n"
            $needsUpdate = $true
        }
    }

    if ($needsUpdate) {
        $varsContent | Set-Content -LiteralPath $varsPath -Encoding utf8 -NoNewline
        Write-Success "Nuove variabili salvate in 00-variables.ps1"
    }
}

# =============================================================================
# PRECALCOLO FRONTEND/CORS URL
# =============================================================================
if (-not $FRONTEND_PUBLIC_BASE_URL) {
    $filmapiFqdn = "$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN"
    $FRONTEND_PUBLIC_BASE_URL = "https://$filmapiFqdn"
}
if (-not $CORS_ALLOWED_ORIGINS) {
    $filmapiFqdn = "$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN"
    $CORS_ALLOWED_ORIGINS = "https://$filmapiFqdn"
}

Write-Info "FRONTEND_PUBLIC_BASE_URL: $FRONTEND_PUBLIC_BASE_URL"
Write-Info "CORS_ALLOWED_ORIGINS:    $CORS_ALLOWED_ORIGINS"

# =============================================================================
# REBUILD E PUSH IMMAGINI DOCKER
# =============================================================================
if (-not $SkipImageBuild) {
    Write-Info "=============================="
    Write-Info "  REBUILD E PUSH IMMAGINI DOCKER"
    Write-Info "=============================="

    # Login ACR
    Write-Info "Login ACR: $ACR_LOGIN_SERVER..."
    if (-not $DryRun) {
        az acr login --name $ACR_NAME 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Login ACR fallito."
            exit 1
        }
    } else {
        Write-DryRun "az acr login --name $ACR_NAME"
    }

    # Build e push filmapi
    Write-Info "Build immagine filmapi..."
    if (-not $DryRun) {
        docker build -t filmapi:$IMAGE_TAG -f backend/FilmAPI/Dockerfile . 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Build filmapi fallita."
            exit 1
        }

        docker tag filmapi:$IMAGE_TAG $FILMAPI_IMAGE 2>&1
        docker push $FILMAPI_IMAGE 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Push filmapi fallito."
            exit 1
        }
        Write-Success "filmapi pushata su ACR: $FILMAPI_IMAGE"
    } else {
        Write-DryRun "docker build -t filmapi:$IMAGE_TAG -f backend/FilmAPI/Dockerfile ."
        Write-DryRun "docker push $FILMAPI_IMAGE"
    }

    # Build e push seeder
    Write-Info "Build immagine seeder..."
    if (-not $DryRun) {
        docker build -t cinebase-seeder:$IMAGE_TAG -f backend/scripts/FilmApiSeeder/Dockerfile . 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Build seeder fallita."
            exit 1
        }

        docker tag cinebase-seeder:$IMAGE_TAG $SEEDER_IMAGE 2>&1
        docker push $SEEDER_IMAGE 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Push seeder fallito."
            exit 1
        }
        Write-Success "seeder pushato su ACR: $SEEDER_IMAGE"
    } else {
        Write-DryRun "docker build -t cinebase-seeder:$IMAGE_TAG -f backend/scripts/FilmApiSeeder/Dockerfile ."
        Write-DryRun "docker push $SEEDER_IMAGE"
    }
}

# =============================================================================
# ACR ADMIN CREDENTIALS (per pull immagini da ACR)
# =============================================================================
Write-Info "Recupero credenziali ACR admin..."
if (-not $DryRun) {
    $acrCreds = az acr credential show --name $ACR_NAME --resource-group $RESOURCE_GROUP 2>&1 | ConvertFrom-Json
    $ACR_USERNAME = $acrCreds.username
    $ACR_PASSWORD = $acrCreds.passwords[0].value
    Write-Info "ACR username: $ACR_USERNAME"
} else {
    $ACR_USERNAME = $ACR_NAME
    $ACR_PASSWORD = "placeholder-acr-password"
}

# =============================================================================
# GENERA YAML - FILMAPI
# =============================================================================
$YAML_FILMAPI_TEMPLATE = Join-Path $PSScriptRoot "20-filmapi.containerapp.yaml"
$YAML_FILMAPI_GENERATED = Join-Path $env:TEMP "20-filmapi.generated.yaml"

Write-Info "Genero YAML filmapi da template..."

$yamlContent = Get-Content -Raw -LiteralPath $YAML_FILMAPI_TEMPLATE
$yamlContent = $yamlContent.Replace('${LOCATION}', $LOCATION)
$yamlContent = $yamlContent.Replace('${ENVIRONMENT_ID}', $ENVIRONMENT_ID)
$yamlContent = $yamlContent.Replace('${ACR_LOGIN_SERVER}', $ACR_LOGIN_SERVER)
$yamlContent = $yamlContent.Replace('${ACR_USERNAME}', $ACR_USERNAME)
$yamlContent = $yamlContent.Replace('${ACR_PASSWORD}', $ACR_PASSWORD)
$yamlContent = $yamlContent.Replace('${FILMAPI_IMAGE}', $FILMAPI_IMAGE)
$yamlContent = $yamlContent.Replace('${JWT_SECRET}', $JWT_SECRET)
$yamlContent = $yamlContent.Replace('${ADMIN_SEED_PASSWORD}', $ADMIN_SEED_PASSWORD)
$yamlContent = $yamlContent.Replace('${DB_USER_PASSWORD}', $MARIADB_USER_PASSWORD)
$yamlContent = $yamlContent.Replace('${FRONTEND_PUBLIC_BASE_URL}', $FRONTEND_PUBLIC_BASE_URL)
$yamlContent = $yamlContent.Replace('${CORS_ALLOWED_ORIGINS}', $CORS_ALLOWED_ORIGINS)
$yamlContent = $yamlContent.Replace('${SMTP_HOST}', $SMTP_HOST)
$yamlContent = $yamlContent.Replace('${SMTP_PORT}', $SMTP_PORT)
$yamlContent = $yamlContent.Replace('${SMTP_USER}', $SMTP_USER)
$yamlContent = $yamlContent.Replace('${SMTP_PASSWORD_SECRET}', $SMTP_PASSWORD_SECRET)
$yamlContent = $yamlContent.Replace('${SMTP_FROM_EMAIL}', $SMTP_FROM_EMAIL)
$yamlContent = $yamlContent.Replace('${SMTP_REQUIRE_AUTH}', $SMTP_REQUIRE_AUTH)
$yamlContent = $yamlContent.Replace('${SMTP_SECURE_SOCKET_OPTIONS}', $SMTP_SECURE_SOCKET_OPTIONS)
$yamlContent = $yamlContent.Replace('${TMDB_BEARER_TOKEN}', $TMDB_BEARER_TOKEN)
$yamlContent = $yamlContent.Replace('${STRIPE_SECRET_API_KEY}', $STRIPE_SECRET_API_KEY)
$yamlContent = $yamlContent.Replace('${STRIPE_PUBLISHABLE_API_KEY}', $STRIPE_PUBLISHABLE_API_KEY)
$yamlContent = $yamlContent.Replace('${STRIPE_WEBHOOK_SECRET}', $STRIPE_WEBHOOK_SECRET)
$yamlContent = $yamlContent.Replace('${GOOGLE_OAUTH_CLIENT_ID}', $GOOGLE_OAUTH_CLIENT_ID)
$yamlContent = $yamlContent.Replace('${GOOGLE_OAUTH_SECRET}', $GOOGLE_OAUTH_SECRET)
$yamlContent = $yamlContent.Replace('${GOOGLE_OAUTH_REDIRECT_URI}', $GOOGLE_OAUTH_REDIRECT_URI)
$yamlContent = $yamlContent.Replace('${MICROSOFT_OAUTH_CLIENT_ID}', $MICROSOFT_OAUTH_CLIENT_ID)
$yamlContent = $yamlContent.Replace('${MICROSOFT_OAUTH_SECRET}', $MICROSOFT_OAUTH_SECRET)
$yamlContent = $yamlContent.Replace('${MICROSOFT_OAUTH_REDIRECT_URI}', $MICROSOFT_OAUTH_REDIRECT_URI)
$yamlContent = $yamlContent.Replace('${MICROSOFT_AUTHORITY}', $MICROSOFT_AUTHORITY)
$yamlContent = $yamlContent.Replace('${PENDING_ORDER_MAX_AGE_MINUTES}', $PENDING_ORDER_MAX_AGE_MINUTES)

[System.IO.File]::WriteAllText($YAML_FILMAPI_GENERATED, $yamlContent, [System.Text.UTF8Encoding]::new($false))
Write-Info "YAML filmapi generato: $YAML_FILMAPI_GENERATED"

# =============================================================================
# GENERA YAML - SEEDER JOB
# =============================================================================
$YAML_SEEDER_TEMPLATE = Join-Path $PSScriptRoot "30-filmapi-seeder.job.yaml"
$YAML_SEEDER_GENERATED = Join-Path $env:TEMP "30-filmapi-seeder.generated.yaml"

Write-Info "Genero YAML seeder job da template..."

$yamlSeederContent = Get-Content -Raw -LiteralPath $YAML_SEEDER_TEMPLATE
$yamlSeederContent = $yamlSeederContent.Replace('${LOCATION}', $LOCATION)
$yamlSeederContent = $yamlSeederContent.Replace('${ENVIRONMENT_ID}', $ENVIRONMENT_ID)
$yamlSeederContent = $yamlSeederContent.Replace('${ACR_LOGIN_SERVER}', $ACR_LOGIN_SERVER)
$yamlSeederContent = $yamlSeederContent.Replace('${ACR_USERNAME}', $ACR_USERNAME)
$yamlSeederContent = $yamlSeederContent.Replace('${ACR_PASSWORD}', $ACR_PASSWORD)
$yamlSeederContent = $yamlSeederContent.Replace('${SEEDER_IMAGE}', $SEEDER_IMAGE)
$yamlSeederContent = $yamlSeederContent.Replace('${DB_USER_PASSWORD}', $MARIADB_USER_PASSWORD)
$yamlSeederContent = $yamlSeederContent.Replace('${SEED_SOURCE_MODE}', $SEED_SOURCE_MODE)
$yamlSeederContent = $yamlSeederContent.Replace('${TMDB_BEARER_TOKEN}', $TMDB_BEARER_TOKEN)
$yamlSeederContent = $yamlSeederContent.Replace('${SHOW_PRESHOW_MINUTES}', $SHOW_PRESHOW_MINUTES)
$yamlSeederContent = $yamlSeederContent.Replace('${SHOW_INTERVAL_MINUTES}', $SHOW_INTERVAL_MINUTES)
$yamlSeederContent = $yamlSeederContent.Replace('${SHOW_TURNAROUND_MINUTES}', $SHOW_TURNAROUND_MINUTES)

[System.IO.File]::WriteAllText($YAML_SEEDER_GENERATED, $yamlSeederContent, [System.Text.UTF8Encoding]::new($false))
Write-Info "YAML seeder generato: $YAML_SEEDER_GENERATED"

# =============================================================================
# DEPLOY FILMAPI CONTAINER APP
# =============================================================================
Write-Info "=============================="
Write-Info "  DEPLOY FILMAPI CONTAINER APP"
Write-Info "=============================="

$existingAppJson = az containerapp show --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP 2>&1
$appExists = ($LASTEXITCODE -eq 0)
$existingApp = $null
if ($appExists) {
    try { $existingApp = $existingAppJson | ConvertFrom-Json } catch { $appExists = $false }
}

if (-not $appExists) {
    Write-Info "La container app '$FILMAPI_CONTAINER_APP' non esiste. Creazione..."

    if ($DryRun) {
        Write-DryRun "az containerapp create --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP --yaml $YAML_FILMAPI_GENERATED"
    } else {
        az containerapp create `
            --name $FILMAPI_CONTAINER_APP `
            --resource-group $RESOURCE_GROUP `
            --yaml $YAML_FILMAPI_GENERATED `
            --output json 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-Error "Creazione container app filmapi fallita."
            exit 1
        }
        Write-Success "Container app '$FILMAPI_CONTAINER_APP' creata."
    }
} else {
    Write-Info "La container app '$FILMAPI_CONTAINER_APP' esiste già. Aggiornamento..."

    if ($DryRun) {
        Write-DryRun "az containerapp update --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP --yaml $YAML_FILMAPI_GENERATED"
    } else {
        az containerapp update `
            --name $FILMAPI_CONTAINER_APP `
            --resource-group $RESOURCE_GROUP `
            --yaml $YAML_FILMAPI_GENERATED `
            --output json 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-Error "Aggiornamento container app filmapi fallito."
            exit 1
        }
        Write-Success "Container app '$FILMAPI_CONTAINER_APP' aggiornata."
    }
}

# =============================================================================
# DEPLOY SEEDER JOB
# =============================================================================
if (-not $SkipSeeder) {
    Write-Info "=============================="
    Write-Info "  DEPLOY SEEDER JOB"
    Write-Info "=============================="

    $existingJobJson = az containerapp job show --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP 2>&1
    $jobExists = ($LASTEXITCODE -eq 0)
    $existingJob = $null
    if ($jobExists) {
        try { $existingJob = $existingJobJson | ConvertFrom-Json } catch { $jobExists = $false }
    }

    if (-not $jobExists) {
        Write-Info "Il job '$SEEDER_JOB_NAME' non esiste. Creazione..."

        if ($DryRun) {
            Write-DryRun "az containerapp job create --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP --yaml $YAML_SEEDER_GENERATED"
        } else {
            az containerapp job create `
                --name $SEEDER_JOB_NAME `
                --resource-group $RESOURCE_GROUP `
                --yaml $YAML_SEEDER_GENERATED `
                --output json 2>&1

            if ($LASTEXITCODE -ne 0) {
                Write-Error "Creazione job seeder fallita."
                exit 1
            }
            Write-Success "Job '$SEEDER_JOB_NAME' creato."
        }
    } else {
        Write-Info "Il job '$SEEDER_JOB_NAME' esiste già. Aggiornamento..."

        if ($DryRun) {
            Write-DryRun "az containerapp job update --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP --yaml $YAML_SEEDER_GENERATED"
        } else {
            az containerapp job update `
                --name $SEEDER_JOB_NAME `
                --resource-group $RESOURCE_GROUP `
                --yaml $YAML_SEEDER_GENERATED `
                --output json 2>&1

            if ($LASTEXITCODE -ne 0) {
                Write-Error "Aggiornamento job seeder fallito."
                exit 1
            }
            Write-Success "Job '$SEEDER_JOB_NAME' aggiornato."
        }
    }
}

# =============================================================================
# VERIFICA FILMAPI
# =============================================================================
if ($DryRun) {
    Write-DryRun "Dry-run completato. Nessuna risorsa creata."
} else {
    Write-Info "Attendo che filmapi sia running..."

    $maxWait = 40
    $wait = 0
    do {
        Start-Sleep -Seconds 15
        $status = az containerapp show --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP --query "properties.runningStatus" -o tsv 2>&1
        Write-Info "Stato filmapi: $status"
        $wait++
    } while ($status -ne "Running" -and $status -ne "Failed" -and $wait -lt $maxWait)

    if ($status -eq "Running") {
        Write-Success "FilmAPI è in esecuzione."
    } else {
        Write-WarningMsg "Stato rilevato: $status. Controlla i log:"
        Write-Info "  az containerapp logs show --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP --follow"
    }
}

# =============================================================================
# RIEPILOGO
# =============================================================================
Write-Info "=============================="
Write-Info "  RIEPILOGO DEPLOY FASE 10"
Write-Info "=============================="
Write-Info "Container App:     $FILMAPI_CONTAINER_APP"
Write-Info "Seeder Job:        $SEEDER_JOB_NAME"
Write-Info "Resource Group:    $RESOURCE_GROUP"
Write-Info "Image filmapi:     $FILMAPI_IMAGE"
Write-Info "Image seeder:      $SEEDER_IMAGE"
Write-Info "JWT_SECRET:        $JWT_SECRET"
Write-Info "Admin password:    $ADMIN_SEED_PASSWORD"
Write-Info "DB User:           cinebase"
Write-Info "DB Password:       $MARIADB_USER_PASSWORD"
Write-Info "Seeder mode:       $SEED_SOURCE_MODE"
Write-Info "Storage mount:     media-uploads -> /app/wwwroot/media/covers"
Write-Info ""

Write-Info "Comandi utili:"
Write-Info "  Health:     curl https://$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN/api/health/ready"
Write-Info "  Live:       curl https://$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN/api/health/live"
Write-Info "  Films:      curl https://$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN/api/films"
Write-Info "  Providers:  curl https://$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN/api/auth/external/providers"
Write-Info "  Log:        az containerapp logs show --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP --follow"
Write-Info "  Seeder start:  az containerapp job start --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP"
Write-Info "  Seeder log:    az containerapp logs show --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP --container filmapi-seeder"
Write-Info "  Seeder list:   az containerapp job execution list --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP"
Write-Info "  Restart:    az containerapp revision restart --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP"
Write-Info ""
Write-WarningMsg "NOTA: il frontend non è ancora deployato (FASE 11)."
Write-WarningMsg "FRONTEND_PUBLIC_BASE_URL e CORS_ALLOWED_ORIGINS puntano al backend stesso per ora."
Write-WarningMsg "Per avviare il seeder (dopo che filmapi è running):"
Write-WarningMsg "  az containerapp job start --name $SEEDER_JOB_NAME --resource-group $RESOURCE_GROUP"
