# CineBase - FASE 11 - Deploy CineBase.Web (Frontend) su ACA
#
# UTILIZZO:
#   .\infra\azure\aca\40-deploy-frontend.ps1
#   .\infra\azure\aca\40-deploy-frontend.ps1 -SkipConfirmation
#   .\infra\azure\aca\40-deploy-frontend.ps1 -DryRun
#   .\infra\azure\aca\40-deploy-frontend.ps1 -SkipImageBuild
#
# NOTA: eseguire dalla root del repository.

param(
    [switch]$DryRun,
    [switch]$SkipConfirmation,
    [switch]$SkipImageBuild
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
    Write-WarningMsg "  DEPLOY FASE 11 - CINEBASE-WEB (FRONTEND)"
    Write-WarningMsg "=============================="
    Write-WarningMsg "Questo script:"
    Write-WarningMsg "  1. Ricostruisce/pusha l'immagine Docker del frontend su ACR"
    Write-WarningMsg "  2. Crea/aggiorna la container app 'cinebase-web' (ingress pubblico)"
    Write-WarningMsg "  3. Aggiorna backend CORS_ALLOWED_ORIGINS e FRONTEND_PUBLIC_BASE_URL"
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

$ACR_LOGIN_SERVER = "$ACR_NAME.azurecr.io"
$FRONTEND_CONTAINER_APP = "cinebase-web"
$FILMAPI_CONTAINER_APP = "filmapi"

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

# =============================================================================
# RISOLVI API/MEDIA URL (rispetta valori esistenti da 00-variables.ps1)
# =============================================================================
$filmapiFqdn = "$FILMAPI_CONTAINER_APP.$ACA_DEFAULT_DOMAIN"
Write-Info "FilmAPI FQDN:         $filmapiFqdn"

if (-not $API_BASE_URL) {
    $API_BASE_URL = "https://$filmapiFqdn/api"
    Write-Info "API_BASE_URL (auto):  $API_BASE_URL"
} else {
    Write-Info "API_BASE_URL (vars):  $API_BASE_URL"
}
if (-not $MEDIA_BASE_URL) {
    $MEDIA_BASE_URL = "https://$filmapiFqdn/media"
    Write-Info "MEDIA_BASE_URL (auto):  $MEDIA_BASE_URL"
} else {
    Write-Info "MEDIA_BASE_URL (vars):  $MEDIA_BASE_URL"
}

# =============================================================================
# VARIABILI FRONTEND
# =============================================================================
# Image tag (if "latest" or empty, auto-generate a unique timestamp tag to force ACA re-pull)
if (-not $IMAGE_TAG -or $IMAGE_TAG -eq "latest") {
    $IMAGE_TAG = (Get-Date -Format "yyyyMMddHHmmss")
    Write-Info "IMAGE_TAG auto-generato (timestamp univoco): $IMAGE_TAG"
}
$CINEBASE_WEB_IMAGE = "$ACR_LOGIN_SERVER/cinebase-web:$IMAGE_TAG"

# =============================================================================
# REBUILD E PUSH IMMAGINE FRONTEND
# =============================================================================
if (-not $SkipImageBuild) {
    Write-Info "=============================="
    Write-Info "  REBUILD E PUSH CINEBASE-WEB"
    Write-Info "=============================="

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

    Write-Info "Build immagine cinebase-web..."
    if (-not $DryRun) {
        docker build -t cinebase-web:$IMAGE_TAG -f frontend/CineBase.Web/Dockerfile . 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Build cinebase-web fallita."
            exit 1
        }

        docker tag cinebase-web:$IMAGE_TAG $CINEBASE_WEB_IMAGE 2>&1
        docker push $CINEBASE_WEB_IMAGE 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Push cinebase-web fallito."
            exit 1
        }
        Write-Success "cinebase-web pushata su ACR: $CINEBASE_WEB_IMAGE"
    } else {
        Write-DryRun "docker build -t cinebase-web:$IMAGE_TAG -f frontend/CineBase.Web/Dockerfile ."
        Write-DryRun "docker push $CINEBASE_WEB_IMAGE"
    }
}

# =============================================================================
# ACR ADMIN CREDENTIALS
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
# GENERA YAML - CINEBASE-WEB
# =============================================================================
$YAML_TEMPLATE = Join-Path $PSScriptRoot "40-cinebase-web.containerapp.yaml"
$YAML_GENERATED = Join-Path $env:TEMP "40-cinebase-web.generated.yaml"

Write-Info "Genero YAML cinebase-web da template..."

$yamlContent = Get-Content -Raw -LiteralPath $YAML_TEMPLATE
$yamlContent = $yamlContent.Replace('${LOCATION}', $LOCATION)
$yamlContent = $yamlContent.Replace('${ENVIRONMENT_ID}', $ENVIRONMENT_ID)
$yamlContent = $yamlContent.Replace('${ACR_LOGIN_SERVER}', $ACR_LOGIN_SERVER)
$yamlContent = $yamlContent.Replace('${ACR_USERNAME}', $ACR_USERNAME)
$yamlContent = $yamlContent.Replace('${ACR_PASSWORD}', $ACR_PASSWORD)
$yamlContent = $yamlContent.Replace('${CINEBASE_WEB_IMAGE}', $CINEBASE_WEB_IMAGE)
$yamlContent = $yamlContent.Replace('${API_BASE_URL}', $API_BASE_URL)
$yamlContent = $yamlContent.Replace('${MEDIA_BASE_URL}', $MEDIA_BASE_URL)
$yamlContent = $yamlContent.Replace('${SHOW_DISCLAIMER}', $SHOW_DISCLAIMER)

[System.IO.File]::WriteAllText($YAML_GENERATED, $yamlContent, [System.Text.UTF8Encoding]::new($false))
Write-Info "YAML cinebase-web generato: $YAML_GENERATED"

# =============================================================================
# DEPLOY CINEBASE-WEB CONTAINER APP
# =============================================================================
Write-Info "=============================="
Write-Info "  DEPLOY CINEBASE-WEB CONTAINER APP"
Write-Info "=============================="

$existingAppJson = az containerapp show --name $FRONTEND_CONTAINER_APP --resource-group $RESOURCE_GROUP 2>&1
$appExists = ($LASTEXITCODE -eq 0)
$existingApp = $null
if ($appExists) {
    try { $existingApp = $existingAppJson | ConvertFrom-Json } catch { $appExists = $false }
}

if (-not $appExists) {
    Write-Info "La container app '$FRONTEND_CONTAINER_APP' non esiste. Creazione..."

    if ($DryRun) {
        Write-DryRun "az containerapp create --name $FRONTEND_CONTAINER_APP --resource-group $RESOURCE_GROUP --yaml $YAML_GENERATED"
    } else {
        az containerapp create `
            --name $FRONTEND_CONTAINER_APP `
            --resource-group $RESOURCE_GROUP `
            --yaml $YAML_GENERATED `
            --output json 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-Error "Creazione container app cinebase-web fallita."
            exit 1
        }
        Write-Success "Container app '$FRONTEND_CONTAINER_APP' creata."
    }
} else {
    Write-Info "La container app '$FRONTEND_CONTAINER_APP' esiste già. Aggiornamento..."

    if ($DryRun) {
        Write-DryRun "az containerapp update --name $FRONTEND_CONTAINER_APP --resource-group $RESOURCE_GROUP --yaml $YAML_GENERATED"
    } else {
        az containerapp update `
            --name $FRONTEND_CONTAINER_APP `
            --resource-group $RESOURCE_GROUP `
            --yaml $YAML_GENERATED `
            --output json 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-Error "Aggiornamento container app cinebase-web fallito."
            exit 1
        }
        Write-Success "Container app '$FRONTEND_CONTAINER_APP' aggiornata."
    }
}

# =============================================================================
# ATTESA FRONTEND READY
# =============================================================================
if (-not $DryRun) {
    Write-Info "Attendo che cinebase-web sia running..."

    $maxWait = 30
    $wait = 0
    do {
        Start-Sleep -Seconds 15
        $status = az containerapp show --name $FRONTEND_CONTAINER_APP --resource-group $RESOURCE_GROUP --query "properties.runningStatus" -o tsv 2>&1
        Write-Info "Stato cinebase-web: $status"
        $wait++
    } while ($status -ne "Running" -and $status -ne "Failed" -and $wait -lt $maxWait)

    if ($status -eq "Running") {
        Write-Success "CineBase.Web è in esecuzione."
    } else {
        Write-WarningMsg "Stato rilevato: $status. Controlla i log:"
        Write-Info "  az containerapp logs show --name $FRONTEND_CONTAINER_APP --resource-group $RESOURCE_GROUP --follow"
    }
}

# =============================================================================
# PREPARA URL FRONTEND (rispetta valore esistente da 00-variables.ps1)
# =============================================================================
$frontendFqdn = "$FRONTEND_CONTAINER_APP.$ACA_DEFAULT_DOMAIN"
Write-Info "Frontend FQDN:       $frontendFqdn"

$frontendUrlAutoDetected = $false
if (-not $FRONTEND_PUBLIC_BASE_URL) {
    $FRONTEND_PUBLIC_BASE_URL = "https://$frontendFqdn"
    $frontendUrlAutoDetected = $true
    Write-Info "FRONTEND_PUBLIC_BASE_URL (auto): $FRONTEND_PUBLIC_BASE_URL"
} else {
    Write-Info "FRONTEND_PUBLIC_BASE_URL (vars): $FRONTEND_PUBLIC_BASE_URL"
}

# =============================================================================
# AGGIORNA BACKEND CORS E FRONTEND_PUBLIC_BASE_URL
# =============================================================================
# Solo al primo deploy (nessun dominio custom già configurato) sincronizza
# automaticamente il backend. Con domini custom già presenti in 00-variables.ps1
# (es. www.cinebase.it), i valori del backend vanno gestiti con lo script
# 50-configure-custom-domains.ps1.
if ($frontendUrlAutoDetected) {
    Write-Info "Aggiorno backend CORS e FRONTEND_PUBLIC_BASE_URL con l'URL FQDN auto-rilevato..."

    if (-not $DryRun) {
        az containerapp update `
            --name $FILMAPI_CONTAINER_APP `
            --resource-group $RESOURCE_GROUP `
            --set-env-vars "FRONTEND_PUBLIC_BASE_URL=$FRONTEND_PUBLIC_BASE_URL" "CORS_ALLOWED_ORIGINS=$FRONTEND_PUBLIC_BASE_URL" `
            --output none 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Aggiornamento env var backend fallito."
            exit 1
        }
        Write-Success "Backend aggiornato con FRONTEND_PUBLIC_BASE_URL=$FRONTEND_PUBLIC_BASE_URL"
    } else {
        Write-DryRun "az containerapp update --name $FILMAPI_CONTAINER_APP --set-env-vars FRONTEND_PUBLIC_BASE_URL=$FRONTEND_PUBLIC_BASE_URL CORS_ALLOWED_ORIGINS=$FRONTEND_PUBLIC_BASE_URL"
    }
} else {
    Write-Info "FRONTEND_PUBLIC_BASE_URL già configurato (domini custom). Backend CORS non modificato."
}

# =============================================================================
# SALVA VARIABILI IN 00-variables.ps1 (solo quelle auto-generate)
# =============================================================================
# NOTA: API_BASE_URL, MEDIA_BASE_URL, FRONTEND_PUBLIC_BASE_URL e
# CORS_ALLOWED_ORIGINS vengono gestiti dallo script 50-configure-custom-domains.ps1
# (FASE 12). Questo script li salva solo al primo deploy, quando non c'è ancora
# un dominio custom configurato.
if (-not $DryRun) {
    $varsPath = Join-Path $PSScriptRoot "00-variables.ps1"
    if (-not (Test-Path $varsPath)) {
        Copy-Item (Join-Path $PSScriptRoot "00-variables.example.ps1") $varsPath
    }

    $varsContent = Get-Content -Raw -LiteralPath $varsPath

    $varsToUpdate = @{}
    if ($frontendUrlAutoDetected) {
        $varsToUpdate['FRONTEND_PUBLIC_BASE_URL'] = $FRONTEND_PUBLIC_BASE_URL
        $varsToUpdate['CORS_ALLOWED_ORIGINS']     = $FRONTEND_PUBLIC_BASE_URL
        $varsToUpdate['API_BASE_URL']             = $API_BASE_URL
        $varsToUpdate['MEDIA_BASE_URL']           = $MEDIA_BASE_URL
    }

    $needsUpdate = $false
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
    } else {
        Write-Info "00-variables.ps1 già aggiornato (URL già configurati da FASE 12)."
    }
}

# =============================================================================
# RIEPILOGO
# =============================================================================
Write-Info "=============================="
Write-Info "  RIEPILOGO DEPLOY FASE 11"
Write-Info "=============================="
Write-Info "Frontend App:       $FRONTEND_CONTAINER_APP"
Write-Info "Frontend FQDN:      https://$frontendFqdn"
Write-Info "Backend FQDN:       https://$filmapiFqdn"
Write-Info "Image:              $CINEBASE_WEB_IMAGE"
Write-Info "API_BASE_URL:       $API_BASE_URL"
Write-Info "MEDIA_BASE_URL:     $MEDIA_BASE_URL"
Write-Info ""

Write-Info "Comandi utili:"
Write-Info "  Frontend URL: https://$frontendFqdn"
Write-Info "  Health:       curl https://$frontendFqdn/healthz"
Write-Info "  Config JS:    curl https://$frontendFqdn/js/runtime-config.js"
Write-Info "  Backend:      curl https://$filmapiFqdn/api/health/ready"
Write-Info "  Log frontend: az containerapp logs show --name $FRONTEND_CONTAINER_APP --resource-group $RESOURCE_GROUP --follow"
Write-Info "  Log backend:  az containerapp logs show --name $FILMAPI_CONTAINER_APP --resource-group $RESOURCE_GROUP --follow"
