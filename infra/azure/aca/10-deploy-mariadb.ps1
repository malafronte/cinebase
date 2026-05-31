# CineBase - FASE 9 - Deploy MariaDB su ACA
#
# UTILIZZO:
#   .\infra\azure\aca\10-deploy-mariadb.ps1
#   .\infra\azure\aca\10-deploy-mariadb.ps1 -SkipConfirmation
#   .\infra\azure\aca\10-deploy-mariadb.ps1 -DryRun
#
# NOTA: eseguire dalla root del repository.
#       Le password generate vengono mostrate a schermo; conservarle.

param(
    [switch]$DryRun,
    [switch]$SkipConfirmation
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
if (-not $RESOURCE_GROUP -or -not $ACA_ENV_NAME -or -not $STORAGE_ACCOUNT_NAME) {
    Write-Error "Variabili obbligatorie mancanti (RESOURCE_GROUP, ACA_ENV_NAME, STORAGE_ACCOUNT_NAME). Verifica 00-variables.ps1"
    exit 1
}

Write-Info "Resource Group:       $RESOURCE_GROUP"
Write-Info "ACA Environment:      $ACA_ENV_NAME"
Write-Info "Storage Account:      $STORAGE_ACCOUNT_NAME"
Write-Info "Location:             $LOCATION"

# =============================================================================
# PREREQUISITI
# =============================================================================
Write-Info "Verifica prerequisiti Az CLI..."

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

# Verifica comando containerapp (l'estensione potrebbe essere bundled nella CLI)
$caCheck = az containerapp --help 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Error "Comando 'containerapp' non disponibile. Esegui: az extension add --name containerapp --yes"
    exit 1
}
Write-Info "Comando containerapp disponibile."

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

# Verifica storage association
Write-Info "Verifica associazione storage..."
$storageAssocName = "mariadbdata"
$storageList = az containerapp env storage list --name $ACA_ENV_NAME --resource-group $RESOURCE_GROUP 2>&1 | ConvertFrom-Json
$mariadbStorage = $storageList | Where-Object { $_.name -eq $storageAssocName }
if (-not $mariadbStorage) {
    Write-WarningMsg "Storage '$storageAssocName' non associato all'ambiente ACA. Associazione in corso..."
    if (-not $DryRun) {
        $storageKey = az storage account keys list --resource-group $RESOURCE_GROUP --account-name $STORAGE_ACCOUNT_NAME --query "[0].value" -o tsv 2>&1
        az containerapp env storage set `
            --name $ACA_ENV_NAME `
            --resource-group $RESOURCE_GROUP `
            --storage-name $storageAssocName `
            --azure-file-account-name $STORAGE_ACCOUNT_NAME `
            --azure-file-account-key $storageKey `
            --azure-file-share-name "mariadb-data" `
            --access-mode ReadWrite `
            --output none 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Associazione storage fallita."
            exit 1
        }
        Write-Success "Storage '$storageAssocName' associato."
    } else {
        Write-DryRun "az containerapp env storage set --storage-name $storageAssocName ..."
    }
} else {
    Write-Info "Storage '$storageAssocName' già associato all'ambiente ACA."
}

# =============================================================================
# PASSWORD MARIADB
# =============================================================================
# Se le variabili esistono già nell'ambiente, riusale; altrimenti genera.
if (-not $MARIADB_ROOT_PASSWORD) {
    $MARIADB_ROOT_PASSWORD = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
}
if (-not $MARIADB_USER_PASSWORD) {
    $MARIADB_USER_PASSWORD = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
}

Write-Info "MYSQL_ROOT_PASSWORD: $MARIADB_ROOT_PASSWORD" 
Write-Info "MYSQL_USER:          cinebase"
Write-Info "MYSQL_USER_PASSWORD: $MARIADB_USER_PASSWORD"

Write-WarningMsg "Conserva le password! Non vengono salvate sul repository."

# Salva le password in 00-variables.ps1 per uso futuro (FASE 10-13)
if (-not $DryRun) {
    $varsPath = Join-Path $PSScriptRoot "00-variables.ps1"
    if (-not (Test-Path $varsPath)) {
        Copy-Item (Join-Path $PSScriptRoot "00-variables.example.ps1") $varsPath
    }

    $varsContent = Get-Content -Raw -LiteralPath $varsPath
    $needsUpdate = $false

    if ($varsContent -notmatch '^\$MARIADB_ROOT_PASSWORD\s*=') {
        $varsContent += "`n`$MARIADB_ROOT_PASSWORD = `"$MARIADB_ROOT_PASSWORD`"`n"
        $varsContent += "`$MARIADB_USER_PASSWORD = `"$MARIADB_USER_PASSWORD`"`n"
        $needsUpdate = $true
    } else {
        $varsContent = $varsContent -replace '(?m)^\$MARIADB_ROOT_PASSWORD\s*=.*$', "`$MARIADB_ROOT_PASSWORD = `"$MARIADB_ROOT_PASSWORD`""
        $varsContent = $varsContent -replace '(?m)^\$MARIADB_USER_PASSWORD\s*=.*$', "`$MARIADB_USER_PASSWORD = `"$MARIADB_USER_PASSWORD`""
        $needsUpdate = $true
    }

    if ($needsUpdate) {
        $varsContent | Set-Content -LiteralPath $varsPath -Encoding utf8 -NoNewline
        Write-Success "Password salvate in 00-variables.ps1"
    }
}

# =============================================================================
# GENERA YAML
# =============================================================================
$YAML_TEMPLATE = Join-Path $PSScriptRoot "10-mariadb.containerapp.yaml"
$YAML_GENERATED = Join-Path $env:TEMP "10-mariadb.generated.yaml"

Write-Info "Genero YAML da template..."
$yamlContent = Get-Content -Raw -LiteralPath $YAML_TEMPLATE
$yamlContent = $yamlContent.Replace('${LOCATION}', $LOCATION)
$yamlContent = $yamlContent.Replace('${ENVIRONMENT_ID}', $ENVIRONMENT_ID)
$yamlContent = $yamlContent.Replace('${MARIADB_ROOT_PASSWORD}', $MARIADB_ROOT_PASSWORD)
$yamlContent = $yamlContent.Replace('${MARIADB_USER_PASSWORD}', $MARIADB_USER_PASSWORD)

$yamlContent | Set-Content -LiteralPath $YAML_GENERATED -Encoding utf8
Write-Info "YAML generato: $YAML_GENERATED"

# =============================================================================
# DEPLOY
# =============================================================================
$CONTAINER_APP_NAME = "mariadb"

Write-Info "Deploy container app '$CONTAINER_APP_NAME'..."

$existingAppJson = az containerapp show --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP 2>&1
$appExists = ($LASTEXITCODE -eq 0)
$existingApp = $null
if ($appExists) {
    try { $existingApp = $existingAppJson | ConvertFrom-Json } catch { $appExists = $false }
}

if (-not $appExists) {
    # Creazione
    Write-Info "La container app non esiste. Creazione..."

    if ($DryRun) {
        Write-DryRun "az containerapp create --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --yaml $YAML_GENERATED"
    } else {
        az containerapp create `
            --name $CONTAINER_APP_NAME `
            --resource-group $RESOURCE_GROUP `
            --yaml $YAML_GENERATED `
            --output json 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-Error "Creazione container app fallita."
            exit 1
        }
        Write-Success "Container app '$CONTAINER_APP_NAME' creata."
    }
} else {
    # Aggiornamento
    Write-Info "La container app esiste già. Aggiornamento..."

    if ($DryRun) {
        Write-DryRun "az containerapp update --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --yaml $YAML_GENERATED"
    } else {
        az containerapp update `
            --name $CONTAINER_APP_NAME `
            --resource-group $RESOURCE_GROUP `
            --yaml $YAML_GENERATED `
            --output json 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-Error "Aggiornamento container app fallito."
            exit 1
        }
        Write-Success "Container app '$CONTAINER_APP_NAME' aggiornata."
    }
}

# =============================================================================
# VERIFICA
# =============================================================================
if ($DryRun) {
    Write-DryRun "Dry-run completato. Nessuna risorsa creata."
} else {
    Write-Info "Attendo che la container app sia running..."

    $maxWait = 20
    $wait = 0
    do {
        Start-Sleep -Seconds 15
        $status = az containerapp show --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --query "properties.runningStatus" -o tsv 2>&1
        Write-Info "Stato: $status"
        $wait++
    } while ($status -ne "Running" -and $status -ne "Failed" -and $wait -lt $maxWait)

    if ($status -eq "Running") {
        Write-Success "MariaDB è in esecuzione."
    } else {
        Write-WarningMsg "Stato rilevato: $status. Controlla i log:"
        Write-Info "  az containerapp logs show --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --follow"
    }
}

# =============================================================================
# RIEPILOGO
# =============================================================================
Write-Info "=============================="
Write-Info "  RIEPILOGO DEPLOY MARIADB"
Write-Info "=============================="
Write-Info "Container App:     $CONTAINER_APP_NAME"
Write-Info "Resource Group:    $RESOURCE_GROUP"
Write-Info "Hostname interno:  $CONTAINER_APP_NAME (accessibile solo dal mesh ACA)"
Write-Info "Porta:             3306 (TCP, solo interno)"
Write-Info "Image:             mariadb:10.11"
Write-Info "Database:          film-api-db"
Write-Info "User:              cinebase"
Write-Info "Root password:     $MARIADB_ROOT_PASSWORD"
Write-Info "User password:     $MARIADB_USER_PASSWORD"
Write-Info "Storage mount:     mariadb-data -> /var/lib/mysql"
Write-Info ""

Write-Info "Comandi utili:"
Write-Info "  Log:        az containerapp logs show --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --follow"
Write-Info "  Stato:      az containerapp show --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --query properties.runningStatus -o tsv"
Write-Info "  Ingress:    az containerapp ingress show --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP"
Write-Info "  Restart:    az containerapp revision restart --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP"
Write-Info "  Rimuovi:    az containerapp delete --name $CONTAINER_APP_NAME --resource-group $RESOURCE_GROUP --yes"
