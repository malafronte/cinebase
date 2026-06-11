# CineBase - Distruzione risorse Azure (FASE 14)
# =============================================================================
# Elimina TUTTE le risorse Azure del deploy ACA per azzerare i costi.
# Gli script di deploy rimangono nel repo e permettono di ricreare tutto.
#
# UTILIZZO:
#   .\infra\azure\aca\90-destroy.ps1
#   .\infra\azure\aca\90-destroy.ps1 -SkipConfirmation
#   .\infra\azure\aca\90-destroy.ps1 -DryRun
#   .\infra\azure\aca\90-destroy.ps1 -SoftStop          (solo replica=0, senza distruggere)
#
# MODALITÀ:
#   Default          - Cancella il Resource Group e tutte le risorse (costo zero)
#   -SoftStop        - Ferma le Container App (replica=0) senza cancellare.
#                       L'ACR Basic (~$0.35/giorno) rimane attivo.
#
# COSTI ATTUALI (~$3.74/giorno, ~$22.46 in 6 giorni):
#   - Container Apps (vCPU+Mem active/idle):  ~$3.30/giorno  (principale)
#   - Container Registry Basic:               ~$0.35/giorno
#   - Storage operations:                     trascurabili senza attività
#   - Log Analytics ingestion:                trascurabili senza attività

param(
    [switch]$DryRun,
    [switch]$SkipConfirmation,
    [switch]$SoftStop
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

if (Test-Path $VARS_FILE) {
    Write-Info "Carico variabili da 00-variables.ps1..."
    . $VARS_FILE
} else {
    Write-WarningMsg "00-variables.ps1 non trovato. Uso i default da example."
    $VARS_EXAMPLE = Join-Path $PSScriptRoot "00-variables.example.ps1"
    if (Test-Path $VARS_EXAMPLE) { . $VARS_EXAMPLE }
}

if (-not $RESOURCE_GROUP) {
    Write-Error "RESOURCE_GROUP non definito. Verifica 00-variables.ps1"
    exit 1
}

# =============================================================================
# PREREQUISITI
# =============================================================================
Write-Info "Verifica prerequisiti Az CLI..."

$azVersion = az version 2>&1 | ConvertFrom-Json
if (-not $azVersion -or $LASTEXITCODE -ne 0) {
    Write-Error "Azure CLI non disponibile. Installa: https://aka.ms/azcli"
    exit 1
}

$account = az account show 2>&1 | ConvertFrom-Json
if (-not $account) {
    Write-Error "Non autenticato su Azure. Esegui: az login"
    exit 1
}
Write-Info "Sottoscrizione: $($account.name) ($($account.id))"

# =============================================================================
# VERIFICA ESISTENZA RESOURCE GROUP
# =============================================================================
$rgExists = az group exists --name $RESOURCE_GROUP -o tsv 2>$null
if ($rgExists -ne "true") {
    Write-WarningMsg "Il Resource Group '$RESOURCE_GROUP' non esiste. Niente da distruggere."
    exit 0
}

# =============================================================================
# ELENCA RISORSE
# =============================================================================
Write-Info "=============================="
Write-Info "  RISORSE NEL RESOURCE GROUP"
Write-Info "=============================="

$resources = az resource list --resource-group $RESOURCE_GROUP --query "[].{Name:name, Type:type}" -o table 2>&1
Write-Info $resources

if ($SoftStop) {
    Write-Info ""
    Write-Info "=============================="
    Write-Info "  MODALITÀ SOFT-STOP (stop container apps, nessuna cancellazione)"
    Write-Info "=============================="
    Write-WarningMsg "Attenzione: l'ACR Basic (~$0.35/giorno) rimane attivo e continua a consumare credito."
    Write-WarningMsg "Per azzerare completamente i costi, esegui senza -SoftStop."

    # Individua le container app e job nell'ACA environment
    $acaEnv = $env:ACA_ENV_NAME
    if (-not $acaEnv) { $acaEnv = "cae-cinebase" }

    Write-Info "Recupero container apps in '$acaEnv'..."

    $apps = az containerapp list --resource-group $RESOURCE_GROUP --query "[?properties.environmentId.contains(@, '$acaEnv')].name" -o tsv 2>&1
    $jobs = az containerapp job list --resource-group $RESOURCE_GROUP --query "[?properties.environmentId.contains(@, '$acaEnv')].name" -o tsv 2>&1

    if ($DryRun) {
        foreach ($app in $apps) {
            Write-DryRun "az containerapp update --name $app --resource-group $RESOURCE_GROUP --min-replicas 0 --max-replicas 0"
        }
        foreach ($job in $jobs) {
            Write-DryRun "(job: nessuna azione, i job non hanno repliche attive)"
        }
        exit 0
    }

    if (-not $SkipConfirmation) {
        $confirm = Read-Host "`nConfermi lo stop di TUTTE le container app? (s/n)"
        if ($confirm -ne "s") { Write-Info "Operazione annullata."; exit 0 }
    }

    foreach ($app in $apps) {
        if ([string]::IsNullOrWhiteSpace($app)) { continue }
        Write-Info "Stop container app '$app' (repliche -> 0)..."
        az containerapp update `
            --name $app `
            --resource-group $RESOURCE_GROUP `
            --min-replicas 0 `
            --max-replicas 0 `
            --output none 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-WarningMsg "Stop '$app' fallito (potrebbe già essere ferma)."
        } else {
            Write-Success "'$app' fermata (0 repliche)."
        }
    }

    foreach ($job in $jobs) {
        if ([string]::IsNullOrWhiteSpace($job)) { continue }
        Write-Info "Job '$job': nessuna azione necessaria (i job non hanno repliche attive)."
    }

    Write-Info ""
    Write-Success "Soft-stop completato. Le container app sono ferme (0 repliche)."
    Write-WarningMsg "RICORDA: ACR Basic continua a consumare ~$0.35/giorno."
    Write-WarningMsg "Per azzerare i costi: .\infra\azure\aca\90-destroy.ps1 (senza -SoftStop)"
    Write-Info "Per riattivare: esegui nuovamente gli script di deploy (10-, 20-, 40-)."
    exit 0
}

# =============================================================================
# MODALITÀ DEFAULT: DISTRUZIONE COMPLETA
# =============================================================================

Write-Host ""
Write-Host "============================================================" -ForegroundColor Red
Write-Host "  ATTENZIONE: DISTRUZIONE COMPLETA" -ForegroundColor Red
Write-Host "============================================================" -ForegroundColor Red
Write-Host ""
Write-WarningMsg "Questa operazione ELIMINA PERMANENTEMENTE il Resource Group"
Write-WarningMsg "'$RESOURCE_GROUP' e TUTTE le risorse al suo interno:"
Write-WarningMsg ""
Write-WarningMsg "  - Azure Container Apps (mariadb, filmapi, cinebase-web, redirect)"
Write-WarningMsg "  - ACA Jobs (filmapi-seeder)"
Write-WarningMsg "  - ACA Environment (cae-cinebase)"
Write-WarningMsg "  - Azure Container Registry ($ACR_NAME)"
Write-WarningMsg "  - Log Analytics Workspace"
Write-WarningMsg "  - Storage Account + File Shares (mariadb-data, media-uploads)"
Write-WarningMsg "  - Managed Identity"
Write-WarningMsg ""
Write-WarningMsg "I DATI DEL DATABASE E GLI UPLOAD MEDIA VERRANNO PERSI."
Write-WarningMsg ""
Write-Success "Risparmio stimato: ~$3.74/giorno (~$112/mese)"
Write-Host ""

if ($DryRun) {
    Write-DryRun "az group delete --name $RESOURCE_GROUP --yes --no-wait"
    Write-Info "Dry-run completato. Nessuna risorsa cancellata."
    exit 0
}

if (-not $SkipConfirmation) {
    Write-WarningMsg "Per confermare, digita il nome esatto del Resource Group: $RESOURCE_GROUP"
    $confirm = Read-Host "Nome Resource Group"
    if ($confirm -ne $RESOURCE_GROUP) {
        Write-Info "Operazione annullata (nome non corrispondente)."
        exit 0
    }
}

# =============================================================================
# CANCELLAZIONE
# =============================================================================
Write-Info "Cancellazione Resource Group '$RESOURCE_GROUP' in corso..."
Write-Info "(Questa operazione può richiedere alcuni minuti)"

az group delete --name $RESOURCE_GROUP --yes --no-wait 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Error "Cancellazione Resource Group fallita."
    exit 1
}

Write-Success "Resource Group '$RESOURCE_GROUP' in cancellazione (--no-wait)."
Write-Info "La cancellazione asincrona è stata avviata. Verifica con:"
Write-Info "  az group exists --name $RESOURCE_GROUP -o tsv"
Write-Info ""
Write-Info "=============================="
Write-Info "  RIPRISTINO FUTURO"
Write-Info "=============================="
Write-Info "Quando vorrai riattivare la demo (es. su Oracle Cloud VPS):"
Write-Info "  - Le immagini Docker vanno rebuildate da Dockerfile"
Write-Info "  - Il database va riseedato con lo snapshot"
Write-Info "  - I domini custom vanno riconfigurati con i nuovi IP"
Write-Info ""
Write-Info "Script di deploy ancora disponibili nel repo:"
Write-Info "  .\infra\azure\aca\01-provision-infra.ps1"
Write-Info "  .\infra\azure\aca\10-deploy-mariadb.ps1"
Write-Info "  .\infra\azure\aca\20-deploy-filmapi.ps1"
Write-Info "  .\infra\azure\aca\40-deploy-frontend.ps1"
Write-Info "  .\infra\azure\aca\50-configure-custom-domains.ps1"
Write-Info "  .\infra\azure\aca\51-deploy-redirect.ps1"
