# CineBase - FASE 12 - Deploy container redirect apexs cinebase.it -> www.cinebase.it
#
# UTILIZZO:
#   .\infra\azure\aca\51-deploy-redirect.ps1
#   .\infra\azure\aca\51-deploy-redirect.ps1 -SkipConfirmation

param(
    [switch]$SkipConfirmation
)

$ErrorActionPreference = "Stop"

function Write-Info($msg)    { Write-Host "[INFO]    $msg" -ForegroundColor Cyan }
function Write-Success($msg) { Write-Host "[SUCCESS] $msg" -ForegroundColor Green }
function Write-WarningMsg($msg) { Write-Host "[WARNING] $msg" -ForegroundColor Yellow }

$VARS_FILE = Join-Path $PSScriptRoot "00-variables.ps1"
if (Test-Path $VARS_FILE) {
    Write-Info "Carico variabili da 00-variables.ps1..."
    . $VARS_FILE
} else {
    Write-Error "00-variables.ps1 non trovato."
    exit 1
}

if (-not $SkipConfirmation) {
    Write-WarningMsg "Deploy container redirect apex: cinebase.it -> https://www.cinebase.it"
    $confirm = Read-Host "Confermi? (s/n)"
    if ($confirm -ne "s") { Write-Info "Annullato."; exit 0 }
}

$REDIRECT_APP = "cinebase-redirect"
$IMAGE_NAME = "$ACR_NAME.azurecr.io/cinebase-redirect:latest"

Write-Info "Resource Group: $RESOURCE_GROUP"
Write-Info "ACR:           $ACR_NAME.azurecr.io"
Write-Info "Redirect App:  $REDIRECT_APP"

# Build e push immagine
Write-Info "Build e push redirect container..."
az acr login --name $ACR_NAME 2>&1
$buildContext = Join-Path $PSScriptRoot "redirect"
docker build -t cinebase-redirect:latest -f "$buildContext\Dockerfile" $buildContext 2>&1
docker tag cinebase-redirect:latest $IMAGE_NAME 2>&1
docker push $IMAGE_NAME 2>&1
Write-Success "Immagine pushata: $IMAGE_NAME"

# Crea container app (se non esiste)
$exists = az containerapp show --name $REDIRECT_APP --resource-group $RESOURCE_GROUP --output none 2>&1
$appExists = ($LASTEXITCODE -eq 0)

if (-not $appExists) {
    Write-Info "Creazione container app $REDIRECT_APP..."
    az containerapp create `
        --name $REDIRECT_APP `
        --resource-group $RESOURCE_GROUP `
        --environment cae-cinebase `
        --image $IMAGE_NAME `
        --registry-server "$ACR_NAME.azurecr.io" `
        --registry-username $ACR_USERNAME `
        --registry-password $ACR_PASSWORD_SECRET `
        --target-port 8080 `
        --ingress external `
        --cpu 0.25 `
        --memory 0.5Gi `
        --min-replicas 1 `
        --max-replicas 1 `
        --output json 2>&1
    if ($LASTEXITCODE -ne 0) { Write-Error "Creazione fallita."; exit 1 }
    Write-Success "Container app creata."
} else {
    Write-Info "Container app esiste, aggiorno..."
    az containerapp update `
        --name $REDIRECT_APP `
        --resource-group $RESOURCE_GROUP `
        --image $IMAGE_NAME `
        --output json 2>&1
    Write-Success "Container app aggiornata."
}

# Aggiungi hostname cinebase.it
Write-Info "Aggiungo hostname cinebase.it..."
az containerapp hostname add `
    --name $REDIRECT_APP `
    --resource-group $RESOURCE_GROUP `
    --hostname cinebase.it `
    --output json 2>&1

# Bindo certificato gestito
Write-Info "Bindo certificato gestito per cinebase.it..."
az containerapp hostname bind `
    --name $REDIRECT_APP `
    --resource-group $RESOURCE_GROUP `
    --hostname cinebase.it `
    --environment cae-cinebase `
    --validation-method CNAME `
    --output json 2>&1

if ($LASTEXITCODE -eq 0) {
    Write-Success "Hostname cinebase.it bindato."
} else {
    Write-WarningMsg "Il binding potrebbe essere ancora in provisioning. Verifica tra qualche minuto."
}

Write-Info "=============================="
Write-Info "  RIEPILOGO"
Write-Info "=============================="
Write-Info "Ora imposta il record DNS su Aruba:"
Write-Info "  A   @   9.235.139.40"
Write-Info ""
Write-Info "Comandi di verifica:"
Write-Info "  curl -I https://cinebase.it"
Write-Info "  (dovresti ricevere HTTP 301 -> https://www.cinebase.it)"
