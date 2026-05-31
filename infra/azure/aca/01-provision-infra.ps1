# CineBase - Provisioning infrastruttura Azure (FASE 8)
# =============================================================================
# Crea le risorse Azure di base per il deployment ACA:
#   - Resource Group
#   - Azure Container Registry (ACR)
#   - Log Analytics Workspace
#   - ACA Environment
#   - Storage Account + File Shares (mariadb-data, media-uploads)
#   - Managed Identity con ruolo AcrPull
#   - Build e push immagini Docker su ACR
#
# UTILIZZO:
#   .\infra\azure\aca\01-provision-infra.ps1
#   .\infra\azure\aca\01-provision-infra.ps1 -DryRun
#   .\infra\azure\aca\01-provision-infra.ps1 -SkipImageBuild
#
# PREREQUISITI:
#   - Az CLI autenticata (az login)
#   - Docker Desktop running
#   - File 00-variables.ps1 configurato (copia da 00-variables.example.ps1)

param(
    [string]$VariablesFile = "$PSScriptRoot/00-variables.ps1",
    [switch]$DryRun,
    [switch]$SkipImageBuild,
    [switch]$SkipConfirmation
)

$ErrorActionPreference = "Stop"
$script:ProvisionedResources = @()
$script:StepNumber = 0

# =============================================================================
# FUNZIONI DI UTILITÀ
# =============================================================================

function Write-Step {
    param([string]$Message)
    $script:StepNumber++
    Write-Host "`n============================================================" -ForegroundColor Cyan
    Write-Host " STEP $($script:StepNumber): $Message" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan
}

function Write-Success {
    param([string]$Message)
    Write-Host "  [OK] $Message" -ForegroundColor Green
}

function Write-WarningMsg {
    param([string]$Message)
    Write-Host "  [WARN] $Message" -ForegroundColor Yellow
}

function Write-Info {
    param([string]$Message)
    Write-Host "  [INFO] $Message" -ForegroundColor Gray
}

function Write-DryRun {
    param([string]$Message)
    Write-Host "  [DRY-RUN] $Message" -ForegroundColor Magenta
}

function Get-Confirmation {
    param([string]$Message)
    if ($SkipConfirmation) { return $true }
    $response = Read-Host "`n  $Message [s/N]"
    return $response -match '^[sS]'
}

function Assert-LastExitCode {
    param([string]$OperationName)
    if ($LASTEXITCODE -ne 0) {
        throw "ERRORE: '$OperationName' ha restituito codice $LASTEXITCODE."
    }
}

function Get-UniqueResourceName {
    param(
        [string]$BaseName,
        [string]$ResourceType
    )
    # Tronca a lunghezza valida per Storage Account (max 24 caratteri)
    if ($ResourceType -eq "StorageAccount" -and $BaseName.Length -gt 20) {
        $BaseName = $BaseName.Substring(0, 20)
    }

    $Name = $BaseName
    $MaxAttempts = 20

    for ($attempt = 0; $attempt -lt $MaxAttempts; $attempt++) {
        $exists = $false
        try {
            if ($ResourceType -eq "ACR") {
                $result = az acr check-name --name $Name --query "nameAvailable" -o tsv 2>$null
                if ($result -eq "false") { $exists = $true }
            } elseif ($ResourceType -eq "StorageAccount") {
                $result = az storage account check-name --name $Name --query "nameAvailable" -o tsv 2>$null
                if ($result -eq "false") { $exists = $true }
            }
        } catch {
            Write-WarningMsg "Impossibile verificare disponibilità nome '$Name', procedo comunque."
            return $Name
        }

        if (-not $exists) {
            return $Name
        }

        $suffix = Get-Random -Minimum 1000 -Maximum 9999
        $Name = "${BaseName}${suffix}"
        if ($ResourceType -eq "StorageAccount" -and $Name.Length -gt 24) {
            $Name = $Name.Substring(0, 24)
        }
    }

    throw "Impossibile trovare un nome disponibile per '$BaseName' dopo $MaxAttempts tentativi."
}

# =============================================================================
# CARICAMENTO VARIABILI
# =============================================================================

Write-Host "`n============================================================" -ForegroundColor Cyan
Write-Host " CineBase - Provisioning Infrastruttura Azure (FASE 8)" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

if (Test-Path $VariablesFile) {
    Write-Info "Carico variabili da: $VariablesFile"
    . $VariablesFile
} else {
    Write-WarningMsg "File variabili non trovato: $VariablesFile"
    Write-Info "Creane una copia da 00-variables.example.ps1 e personalizzala."
    Write-Info "  Copy-Item $PSScriptRoot/00-variables.example.ps1 $PSScriptRoot/00-variables.ps1"

    if (-not $DryRun) {
        $response = Read-Host "Vuoi continuare con i valori di default? [s/N]"
        if ($response -notmatch '^[sS]') {
            Write-Host "Operazione annullata." -ForegroundColor Yellow
            exit 0
        }
    }

    $RESOURCE_GROUP                = "rg-cinebase-aca"
    $LOCATION                      = "italynorth"
    $ACR_NAME                      = "crcinebaseaca"
    $ACR_SKU                       = "Basic"
    $LOG_ANALYTICS_WORKSPACE_NAME  = "log-cinebase-aca"
    $ACA_ENV_NAME                  = "cae-cinebase"
    $ACA_ENV_DEDICATED             = $false
    $STORAGE_ACCOUNT_NAME          = "stcinebaseaca"
    $STORAGE_SKU                   = "Standard_LRS"
    $SHARE_MARIADB_DATA_QUOTA      = 5
    $SHARE_MEDIA_UPLOADS_QUOTA     = 5
    $MANAGED_IDENTITY_NAME         = "id-cinebase-aca"
    $IMAGE_TAG                     = "latest"
}

if ($DryRun) {
    Write-Host "`n  MODALITÀ DRY-RUN ATTIVA - nessuna risorsa verrà creata.`n" -ForegroundColor Yellow
}

# =============================================================================
# CHECK PREREQUISITI
# =============================================================================

Write-Step "Verifica prerequisiti"

# Az CLI
$azVersionJson = az version -o json 2>$null | ConvertFrom-Json
if (-not $azVersionJson) {
    throw "Azure CLI non trovata. Installa da: https://docs.microsoft.com/cli/azure/install-azure-cli"
}
Write-Success "Azure CLI versione: $($azVersionJson.'azure-cli')"

# Az login check
$azAccount = az account show --query "{name:name, subscriptionId:id}" -o json 2>$null | ConvertFrom-Json
if (-not $azAccount) {
    throw "Nessuna sessione Azure CLI attiva. Esegui 'az login'."
}
Write-Success "Sottoscrizione: $($azAccount.name) ($($azAccount.subscriptionId))"

# Docker
$dockerVersion = docker --version 2>$null
if (-not $dockerVersion) {
    throw "Docker non trovato. Installa Docker Desktop e assicurati che sia running."
}
Write-Success "Docker: $dockerVersion"

# Verifica che la root repository sia corretta (deve esistere docker-compose.yml)
$RepoRoot = (Get-Item "$PSScriptRoot\..\..\..").FullName
if (-not (Test-Path "$RepoRoot\docker-compose.yml")) {
    throw "Root repository non trovata. Esegui lo script dalla cartella infra/azure/aca/."
}
Write-Success "Repository root: $RepoRoot"

# =============================================================================
# 1. RESOURCE GROUP
# =============================================================================

Write-Step "Resource Group: $RESOURCE_GROUP in $LOCATION"

$rgExists = az group exists --name $RESOURCE_GROUP -o tsv 2>$null
if ($rgExists -eq "true") {
    Write-WarningMsg "Resource Group '$RESOURCE_GROUP' già esistente, lo riutilizzo."
} else {
    if ($DryRun) {
        Write-DryRun "az group create --name $RESOURCE_GROUP --location $LOCATION"
    } elseif (Get-Confirmation "Creare il Resource Group '$RESOURCE_GROUP' in '$LOCATION'?") {
        az group create --name $RESOURCE_GROUP --location $LOCATION --output none
        Assert-LastExitCode "Creazione Resource Group"
        Write-Success "Resource Group '$RESOURCE_GROUP' creato."
    } else {
        Write-Host "Operazione annullata." -ForegroundColor Yellow
        exit 0
    }
}

$script:ProvisionedResources += "[RG] $RESOURCE_GROUP ($LOCATION)"

# =============================================================================
# 2. AZURE CONTAINER REGISTRY (ACR)
# =============================================================================

Write-Step "Azure Container Registry"

# Controlla se l'ACR esiste già nel resource group prima di verificare disponibilità globale
$acrExists = $null
try { $acrExists = az acr show --name $ACR_NAME --resource-group $RESOURCE_GROUP -o json 2>$null | ConvertFrom-Json } catch {}

if ($acrExists) {
    Write-WarningMsg "ACR '$ACR_NAME' già esistente, lo riutilizzo."
    $ACR_LOGIN_SERVER = $acrExists.loginServer
} else {
    $ACR_NAME = Get-UniqueResourceName -BaseName $ACR_NAME -ResourceType "ACR"
    Write-Info "Nome ACR: $ACR_NAME"
    if ($DryRun) {
        Write-DryRun "az acr create --resource-group $RESOURCE_GROUP --name $ACR_NAME --sku $ACR_SKU --admin-enabled true"
        $ACR_LOGIN_SERVER = "$ACR_NAME.azurecr.io"
    } elseif (Get-Confirmation "Creare l'ACR '$ACR_NAME' (SKU $ACR_SKU)?") {
        az acr create --resource-group $RESOURCE_GROUP --name $ACR_NAME --sku $ACR_SKU --admin-enabled true --output none
        Assert-LastExitCode "Creazione ACR"
        Write-Success "ACR '$ACR_NAME' creato (SKU $ACR_SKU)."
        $ACR_LOGIN_SERVER = az acr show --name $ACR_NAME --resource-group $RESOURCE_GROUP --query loginServer -o tsv
    } else {
        Write-Host "Operazione annullata." -ForegroundColor Yellow
        exit 0
    }
}

$script:ProvisionedResources += "[ACR] $ACR_LOGIN_SERVER (SKU: $ACR_SKU)"

# =============================================================================
# 3. BUILD E PUSH IMMAGINI DOCKER SU ACR
# =============================================================================

if (-not $SkipImageBuild) {
    Write-Step "Build e push immagini Docker su ACR"

    $images = @(
        @{Name="filmapi"; Dockerfile="backend/FilmAPI/Dockerfile"},
        @{Name="cinebase-web"; Dockerfile="frontend/CineBase.Web/Dockerfile"},
        @{Name="cinebase-seeder"; Dockerfile="backend/scripts/FilmApiSeeder/Dockerfile"}
    )

    if ($DryRun) {
        Write-DryRun "az acr login --name $ACR_NAME"
        foreach ($img in $images) {
            Write-DryRun "docker build -t $($img.Name):$IMAGE_TAG -f $($img.Dockerfile) ."
            Write-DryRun "docker tag $($img.Name):$IMAGE_TAG $ACR_LOGIN_SERVER/$($img.Name):$IMAGE_TAG"
            Write-DryRun "docker push $ACR_LOGIN_SERVER/$($img.Name):$IMAGE_TAG"
        }
    } elseif (Get-Confirmation "Buildare e pushare le 3 immagini Docker su ACR?") {
        Write-Info "Login ACR..."
        az acr login --name $ACR_NAME
        Assert-LastExitCode "ACR login"

        Push-Location $RepoRoot
        try {
            foreach ($img in $images) {
                Write-Info "Build $($img.Name) da $($img.Dockerfile)..."
                docker build -t "$($img.Name):$IMAGE_TAG" -f $img.Dockerfile .
                Assert-LastExitCode "Build $($img.Name)"

                Write-Info "Tag e push $($img.Name)..."
                docker tag "$($img.Name):$IMAGE_TAG" "$ACR_LOGIN_SERVER/$($img.Name):$IMAGE_TAG"
                docker push "$ACR_LOGIN_SERVER/$($img.Name):$IMAGE_TAG"
                Assert-LastExitCode "Push $($img.Name)"

                Write-Success "$($img.Name):$IMAGE_TAG -> $ACR_LOGIN_SERVER/$($img.Name):$IMAGE_TAG"
            }
        } finally {
            Pop-Location
        }
    } else {
        Write-WarningMsg "Build immagini saltata. Usa --SkipImageBuild per saltare senza prompt."
    }
} else {
    Write-Step "Build e push immagini Docker su ACR [SALTATO]"
    Write-Info "Usa i seguenti comandi per buildare e pushare manualmente:"
    Write-Info "  az acr login --name $ACR_NAME"
    Write-Info "  docker build -t filmapi:$IMAGE_TAG -f backend/FilmAPI/Dockerfile ."
    Write-Info "  docker tag filmapi:$IMAGE_TAG $ACR_LOGIN_SERVER/filmapi:$IMAGE_TAG"
    Write-Info "  docker push $ACR_LOGIN_SERVER/filmapi:$IMAGE_TAG"
    Write-Info "  ... (ripeti per cinebase-web e cinebase-seeder)"
}

# =============================================================================
# 4. LOG ANALYTICS WORKSPACE
# =============================================================================

Write-Step "Log Analytics Workspace: $LOG_ANALYTICS_WORKSPACE_NAME"

$lawExists = az monitor log-analytics workspace show `
    --resource-group $RESOURCE_GROUP `
    --workspace-name $LOG_ANALYTICS_WORKSPACE_NAME -o json 2>$null | ConvertFrom-Json

if ($lawExists) {
    Write-WarningMsg "Workspace '$LOG_ANALYTICS_WORKSPACE_NAME' già esistente, lo riutilizzo."
    $LOG_ANALYTICS_CLIENT_ID = $lawExists.customerId
    $LOG_ANALYTICS_CLIENT_SECRET = az monitor log-analytics workspace get-shared-keys `
        --resource-group $RESOURCE_GROUP `
        --workspace-name $LOG_ANALYTICS_WORKSPACE_NAME `
        --query primarySharedKey -o tsv
} else {
    if ($DryRun) {
        Write-DryRun "az monitor log-analytics workspace create --resource-group $RESOURCE_GROUP --workspace-name $LOG_ANALYTICS_WORKSPACE_NAME --location $LOCATION"
        $LOG_ANALYTICS_CLIENT_ID = "(da creare)"
        $LOG_ANALYTICS_CLIENT_SECRET = "(da creare)"
    } elseif (Get-Confirmation "Creare il Log Analytics Workspace '$LOG_ANALYTICS_WORKSPACE_NAME'?") {
        az monitor log-analytics workspace create `
            --resource-group $RESOURCE_GROUP `
            --workspace-name $LOG_ANALYTICS_WORKSPACE_NAME `
            --location $LOCATION `
            --output none
        Assert-LastExitCode "Creazione Log Analytics Workspace"

        $LOG_ANALYTICS_CLIENT_ID = az monitor log-analytics workspace show `
            --resource-group $RESOURCE_GROUP `
            --workspace-name $LOG_ANALYTICS_WORKSPACE_NAME `
            --query customerId -o tsv

        $LOG_ANALYTICS_CLIENT_SECRET = az monitor log-analytics workspace get-shared-keys `
            --resource-group $RESOURCE_GROUP `
            --workspace-name $LOG_ANALYTICS_WORKSPACE_NAME `
            --query primarySharedKey -o tsv

        Write-Success "Log Analytics Workspace '$LOG_ANALYTICS_WORKSPACE_NAME' creato."
    } else {
        Write-Host "Operazione annullata." -ForegroundColor Yellow
        exit 0
    }
}

$script:ProvisionedResources += "[Log Analytics] $LOG_ANALYTICS_WORKSPACE_NAME"

# =============================================================================
# 5. ACA ENVIRONMENT
# =============================================================================

Write-Step "ACA Environment: $ACA_ENV_NAME"

$acaEnvExists = az containerapp env show `
    --name $ACA_ENV_NAME `
    --resource-group $RESOURCE_GROUP -o json 2>$null | ConvertFrom-Json

if ($acaEnvExists) {
    Write-WarningMsg "ACA Environment '$ACA_ENV_NAME' già esistente, lo riutilizzo."
} else {
    if ($DryRun) {
        $dedicatedFlag = if ($ACA_ENV_DEDICATED) { "--enable-dedicated" } else { "" }
        Write-DryRun "az containerapp env create --name $ACA_ENV_NAME --resource-group $RESOURCE_GROUP --location $LOCATION --logs-workspace-id <ID> --logs-workspace-key <KEY> $dedicatedFlag"
    } elseif (Get-Confirmation "Creare l'ACA Environment '$ACA_ENV_NAME'?") {
        $dedicatedArgs = if ($ACA_ENV_DEDICATED) { @("--enable-dedicated") } else { @() }

        az containerapp env create `
            --name $ACA_ENV_NAME `
            --resource-group $RESOURCE_GROUP `
            --location $LOCATION `
            --logs-workspace-id $LOG_ANALYTICS_CLIENT_ID `
            --logs-workspace-key $LOG_ANALYTICS_CLIENT_SECRET `
            @dedicatedArgs `
            --output none
        Assert-LastExitCode "Creazione ACA Environment"
        Write-Success "ACA Environment '$ACA_ENV_NAME' creato."
    } else {
        Write-Host "Operazione annullata." -ForegroundColor Yellow
        exit 0
    }
}

$script:ProvisionedResources += "[ACA Environment] $ACA_ENV_NAME"

# =============================================================================
# 6. STORAGE ACCOUNT E FILE SHARES
# =============================================================================

Write-Step "Storage Account e File Shares"

$STORAGE_ACCOUNT_NAME = Get-UniqueResourceName -BaseName $STORAGE_ACCOUNT_NAME -ResourceType "StorageAccount"
Write-Info "Nome Storage Account: $STORAGE_ACCOUNT_NAME"

$stExists = az storage account show `
    --name $STORAGE_ACCOUNT_NAME `
    --resource-group $RESOURCE_GROUP -o json 2>$null | ConvertFrom-Json

if ($stExists) {
    Write-WarningMsg "Storage Account '$STORAGE_ACCOUNT_NAME' già esistente, lo riutilizzo."
} else {
    if ($DryRun) {
        Write-DryRun "az storage account create --name $STORAGE_ACCOUNT_NAME --resource-group $RESOURCE_GROUP --location $LOCATION --sku $STORAGE_SKU"
    } elseif (Get-Confirmation "Creare lo Storage Account '$STORAGE_ACCOUNT_NAME' (SKU $STORAGE_SKU)?") {
        az storage account create `
            --name $STORAGE_ACCOUNT_NAME `
            --resource-group $RESOURCE_GROUP `
            --location $LOCATION `
            --sku $STORAGE_SKU `
            --allow-blob-public-access false `
            --output none
        Assert-LastExitCode "Creazione Storage Account"
        Write-Success "Storage Account '$STORAGE_ACCOUNT_NAME' creato (SKU $STORAGE_SKU)."
    } else {
        Write-Host "Operazione annullata." -ForegroundColor Yellow
        exit 0
    }
}

# Recupera chiave storage
$STORAGE_KEY = az storage account keys list `
    --resource-group $RESOURCE_GROUP `
    --account-name $STORAGE_ACCOUNT_NAME `
    --query "[0].value" -o tsv

# Crea file shares
$shares = @(
    @{Name="mariadb-data"; Quota=$SHARE_MARIADB_DATA_QUOTA; Description="Persistenza database MariaDB"},
    @{Name="media-uploads"; Quota=$SHARE_MEDIA_UPLOADS_QUOTA; Description="Upload copertine e media"}
)

foreach ($share in $shares) {
    $shareExists = az storage share exists `
        --name $share.Name `
        --account-name $STORAGE_ACCOUNT_NAME `
        --account-key $STORAGE_KEY `
        --query "exists" -o tsv 2>$null

    if ($shareExists -eq "true") {
        Write-WarningMsg "File share '$($share.Name)' già esistente, la riutilizzo."
    } else {
        if ($DryRun) {
            Write-DryRun "az storage share create --name $($share.Name) --account-name $STORAGE_ACCOUNT_NAME --quota $($share.Quota)"
        } else {
            az storage share create `
                --name $share.Name `
                --account-name $STORAGE_ACCOUNT_NAME `
                --account-key $STORAGE_KEY `
                --quota $share.Quota `
                --output none
            Assert-LastExitCode "Creazione file share $($share.Name)"
            Write-Success "File share '$($share.Name)' creata (quota: $($share.Quota) GB) - $($share.Description)."
        }
    }
}

$script:ProvisionedResources += "[Storage Account] $STORAGE_ACCOUNT_NAME"
$script:ProvisionedResources += "[File Share] mariadb-data ($($SHARE_MARIADB_DATA_QUOTA) GB)"
$script:ProvisionedResources += "[File Share] media-uploads ($($SHARE_MEDIA_UPLOADS_QUOTA) GB)"

# =============================================================================
# 7. ASSOCIAZIONE FILE SHARES ALL'AMBIENTE ACA
# =============================================================================

Write-Step "Associazione File Shares all'ACA Environment"

foreach ($share in $shares) {
    Write-Info "Associo '$($share.Name)' all'ambiente ACA..."

    $storageName = $share.Name -replace '-', ''
    if ($storageName.Length -gt 20) { $storageName = $storageName.Substring(0, 20) }

    if ($DryRun) {
        Write-DryRun "az containerapp env storage set --name $ACA_ENV_NAME --resource-group $RESOURCE_GROUP --storage-name $storageName --azure-file-account-name $STORAGE_ACCOUNT_NAME --azure-file-account-key <KEY> --azure-file-share-name $($share.Name) --access-mode ReadWrite"
    } else {
        az containerapp env storage set `
            --name $ACA_ENV_NAME `
            --resource-group $RESOURCE_GROUP `
            --storage-name $storageName `
            --azure-file-account-name $STORAGE_ACCOUNT_NAME `
            --azure-file-account-key $STORAGE_KEY `
            --azure-file-share-name $share.Name `
            --access-mode ReadWrite `
            --output none 2>&1

        if ($LASTEXITCODE -ne 0) {
            Write-WarningMsg "Associazione '$($share.Name)' potrebbe essere già esistente o non supportata. Verifica manualmente."
        } else {
            Write-Success "File share '$($share.Name)' associata all'ambiente ACA."
        }
    }
}

# =============================================================================
# 8. MANAGED IDENTITY E RUOLO AcrPull
# =============================================================================

Write-Step "Managed Identity e ruolo AcrPull"

$identityExists = az identity show `
    --name $MANAGED_IDENTITY_NAME `
    --resource-group $RESOURCE_GROUP -o json 2>$null | ConvertFrom-Json

if ($identityExists) {
    Write-WarningMsg "Managed Identity '$MANAGED_IDENTITY_NAME' già esistente, la riutilizzo."
    $IDENTITY_PRINCIPAL_ID = $identityExists.principalId
    $IDENTITY_CLIENT_ID = $identityExists.clientId
} else {
    if ($DryRun) {
        Write-DryRun "az identity create --name $MANAGED_IDENTITY_NAME --resource-group $RESOURCE_GROUP --location $LOCATION"
        $IDENTITY_PRINCIPAL_ID = "(da creare)"
        $IDENTITY_CLIENT_ID = "(da creare)"
    } elseif (Get-Confirmation "Creare la Managed Identity '$MANAGED_IDENTITY_NAME'?") {
        $identityResult = az identity create `
            --name $MANAGED_IDENTITY_NAME `
            --resource-group $RESOURCE_GROUP `
            --location $LOCATION `
            --output json | ConvertFrom-Json

        $IDENTITY_PRINCIPAL_ID = $identityResult.principalId
        $IDENTITY_CLIENT_ID = $identityResult.clientId
        Write-Success "Managed Identity '$MANAGED_IDENTITY_NAME' creata."
    } else {
        Write-Host "Operazione annullata." -ForegroundColor Yellow
        exit 0
    }
}

# Assegna AcrPull
$acrResourceId = az acr show --name $ACR_NAME --resource-group $RESOURCE_GROUP --query id -o tsv

if ($DryRun) {
    Write-DryRun "az role assignment create --assignee $IDENTITY_PRINCIPAL_ID --role AcrPull --scope $acrResourceId"
} else {
    Write-Info "Assegno ruolo 'AcrPull' alla Managed Identity su ACR..."
    az role assignment create `
        --assignee $IDENTITY_PRINCIPAL_ID `
        --role "AcrPull" `
        --scope $acrResourceId `
        --output none 2>&1

    if ($LASTEXITCODE -ne 0) {
        Write-WarningMsg "Ruolo AcrPull potrebbe essere già assegnato. Verifica manualmente."
    } else {
        Write-Success "Ruolo 'AcrPull' assegnato a '$MANAGED_IDENTITY_NAME' su '$ACR_NAME'."
    }
}

$script:ProvisionedResources += "[Managed Identity] $MANAGED_IDENTITY_NAME (AcrPull su $ACR_NAME)"

# =============================================================================
# 9. RIEPILOGO FINALE
# =============================================================================

Write-Host "`n`n============================================================" -ForegroundColor Green
Write-Host " PROVISIONING COMPLETATO" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green

Write-Host "`nRisorse create/configurate:" -ForegroundColor White
foreach ($res in $script:ProvisionedResources) {
    Write-Host "  $res"
}

Write-Host "`nValori da annotare per le fasi successive:" -ForegroundColor Yellow
Write-Host "  RESOURCE_GROUP:             $RESOURCE_GROUP" -ForegroundColor White
Write-Host "  LOCATION:                   $LOCATION" -ForegroundColor White
Write-Host "  ACR_NAME:                   $ACR_NAME" -ForegroundColor White
Write-Host "  ACR_LOGIN_SERVER:           $ACR_LOGIN_SERVER" -ForegroundColor White
Write-Host "  LOG_ANALYTICS_WORKSPACE:    $LOG_ANALYTICS_WORKSPACE_NAME" -ForegroundColor White
Write-Host "  ACA_ENV_NAME:               $ACA_ENV_NAME" -ForegroundColor White
Write-Host "  STORAGE_ACCOUNT_NAME:       $STORAGE_ACCOUNT_NAME" -ForegroundColor White
Write-Host "  MANAGED_IDENTITY_NAME:      $MANAGED_IDENTITY_NAME" -ForegroundColor White
Write-Host "  MANAGED_IDENTITY_CLIENT_ID: $IDENTITY_CLIENT_ID" -ForegroundColor White
Write-Host "  IMAGE_TAG:                  $IMAGE_TAG" -ForegroundColor White

Write-Host "`nProssimi passi:" -ForegroundColor Cyan
Write-Host "  FASE 9:  Deploy MariaDB    -> infra/azure/aca/10-mariadb.containerapp.yaml" -ForegroundColor Gray
Write-Host "  FASE 10: Deploy FilmAPI    -> infra/azure/aca/20-filmapi.containerapp.yaml" -ForegroundColor Gray
Write-Host "  FASE 10: Deploy Seeder     -> infra/azure/aca/30-filmapi-seeder.job.yaml" -ForegroundColor Gray
Write-Host "  FASE 11: Deploy Frontend   -> infra/azure/aca/40-cinebase-web.containerapp.yaml" -ForegroundColor Gray
Write-Host "  Guida completa:            -> docs/project/dev_iteration/6/GuidaDeploymentACA.md" -ForegroundColor Gray

Write-Host ""
