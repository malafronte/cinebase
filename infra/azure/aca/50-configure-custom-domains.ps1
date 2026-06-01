# CineBase - FASE 12 - Configurazione domini personalizzati, SMTP, OAuth e Stripe su ACA
#
# UTILIZZO:
#   .\infra\azure\aca\50-configure-custom-domains.ps1
#   .\infra\azure\aca\50-configure-custom-domains.ps1 -SkipConfirmation
#   .\infra\azure\aca\50-configure-custom-domains.ps1 -SkipDnsWait
#   .\infra\azure\aca\50-configure-custom-domains.ps1 -SkipDomains   (solo SMTP/OAuth/Stripe)
#   .\infra\azure\aca\50-configure-custom-domains.ps1 -SkipIntegrations (solo domini)
#
# NOTA: eseguire dalla root del repository.

param(
    [switch]$SkipConfirmation,
    [switch]$SkipDnsWait,
    [switch]$SkipDomains,
    [switch]$SkipIntegrations
)

$ErrorActionPreference = "Stop"

function Write-Info($msg)    { Write-Host "[INFO]    $msg" -ForegroundColor Cyan }
function Write-Success($msg) { Write-Host "[SUCCESS] $msg" -ForegroundColor Green }
function Write-WarningMsg($msg) { Write-Host "[WARNING] $msg" -ForegroundColor Yellow }
function Write-Step($msg)    { Write-Host "`n=======================================" -ForegroundColor Magenta; Write-Host "  $msg" -ForegroundColor Magenta; Write-Host "=======================================" -ForegroundColor Magenta }

# =============================================================================
# CONFERMA
# =============================================================================
if (-not $SkipConfirmation) {
    Write-Host ""
    Write-WarningMsg "=============================="
    Write-WarningMsg "  FASE 12 - DOMINI, SMTP, OAUTH, STRIPE"
    Write-WarningMsg "=============================="
    Write-WarningMsg "Questo script:"
    Write-WarningMsg "  1. Aggiunge www.cinebase.it e api.cinebase.it su ACA"
    Write-WarningMsg "  2. Configura SMTP reale (Aruba noreply@cinebase.it)"
    Write-WarningMsg "  3. Configura OAuth Google e Microsoft"
    Write-WarningMsg "  4. Configura Stripe"
    Write-WarningMsg "  5. Aggiorna env var backend e frontend"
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
    Write-Error "00-variables.ps1 non trovato. Esegui prima le FASI 8-11 o copia 00-variables.example.ps1."
    exit 1
}

if (-not $RESOURCE_GROUP -or -not $ACA_ENV_NAME -or -not $ACR_NAME) {
    Write-Error "Variabili obbligatorie mancanti (RESOURCE_GROUP, ACA_ENV_NAME, ACR_NAME)."
    exit 1
}

$BACKEND_APP = "filmapi"
$FRONTEND_APP = "cinebase-web"

$envInfo = az containerapp env show --name $ACA_ENV_NAME --resource-group $RESOURCE_GROUP 2>&1 | ConvertFrom-Json
$ENVIRONMENT_ID = $envInfo.id

# =============================================================================
# SEZIONE 1: DOMINI PERSONALIZZATI
# =============================================================================
if (-not $SkipDomains) {
    Write-Step "CONFIGURAZIONE DOMINI PERSONALIZZATI"

    $WwwDomain = "www.cinebase.it"
    $ApiDomain = "api.cinebase.it"

    # --- Aggiunta hostname a cinebase-web (www) ---
    Write-Info "Aggiungo hostname $WwwDomain a $FRONTEND_APP..."
    $wwwAddResult = az containerapp hostname add `
        --name $FRONTEND_APP `
        --resource-group $RESOURCE_GROUP `
        --hostname $WwwDomain `
        --output json 2>&1

    Write-Info "Risultato www: $wwwAddResult"

    # --- Aggiunta hostname a filmapi (api) ---
    Write-Info "Aggiungo hostname $ApiDomain a $BACKEND_APP..."
    $apiAddResult = az containerapp hostname add `
        --name $BACKEND_APP `
        --resource-group $RESOURCE_GROUP `
        --hostname $ApiDomain `
        --output json 2>&1

    Write-Info "Risultato api: $apiAddResult"

    # --- Bind certificati gestiti ---
    Write-Info "Bind certificato gestito per $WwwDomain su $FRONTEND_APP..."
    az containerapp hostname bind `
        --name $FRONTEND_APP `
        --resource-group $RESOURCE_GROUP `
        --hostname $WwwDomain `
        --environment $ENVIRONMENT_ID `
        --validation-method CNAME `
        --output json 2>&1

    if ($LASTEXITCODE -ne 0) {
        Write-WarningMsg "Bind $WwwDomain potrebbe richiedere propagazione DNS. Riprova dopo aver configurato i DNS."
    }

    Write-Info "Bind certificato gestito per $ApiDomain su $BACKEND_APP..."
    az containerapp hostname bind `
        --name $BACKEND_APP `
        --resource-group $RESOURCE_GROUP `
        --hostname $ApiDomain `
        --environment $ENVIRONMENT_ID `
        --validation-method CNAME `
        --output json 2>&1

    if ($LASTEXITCODE -ne 0) {
        Write-WarningMsg "Bind $ApiDomain potrebbe richiedere propagazione DNS. Riprova dopo aver configurato i DNS."
    }

    # --- Attesa e verifica binding ---
    if (-not $SkipDnsWait) {
        Write-Info "Attendo propagazione DNS e provisioning certificati (max 10 min)..."
        $maxAttempts = 20
        $attempt = 0

        do {
            Start-Sleep -Seconds 30
            $wwwStatus = az containerapp hostname list `
                --name $FRONTEND_APP `
                --resource-group $RESOURCE_GROUP `
                --query "[?hostname=='$WwwDomain'].{hostname:hostname, status:bindingType}" `
                --output json 2>&1 | ConvertFrom-Json
            $apiStatus = az containerapp hostname list `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --query "[?hostname=='$ApiDomain'].{hostname:hostname, status:bindingType}" `
                --output json 2>&1 | ConvertFrom-Json
            Write-Info "www: $($wwwStatus | ConvertTo-Json -Compress)"
            Write-Info "api: $($apiStatus | ConvertTo-Json -Compress)"
            $attempt++
        } while ($attempt -lt $maxAttempts -and (-not $wwwStatus -or -not $apiStatus))

        if ($wwwStatus) {
            Write-Success "$WwwDomain verificato su $FRONTEND_APP"
        } else {
            Write-WarningMsg "$WwwDomain non ancora verificato. Verifica i DNS e riprova."
        }

        if ($apiStatus) {
            Write-Success "$ApiDomain verificato su $BACKEND_APP"
        } else {
            Write-WarningMsg "$ApiDomain non ancora verificato. Verifica i DNS e riprova."
        }
    }
}

# =============================================================================
# SEZIONE 2: AGGIORNAMENTO ENV VAR POST-DOMINI
# =============================================================================
if (-not $SkipDomains) {
    Write-Step "AGGIORNAMENTO ENV VAR CON NUOVI DOMINI"

    $FRONTEND_PUBLIC_BASE_URL = "https://www.cinebase.it"
    $CORS_ALLOWED_ORIGINS = "https://www.cinebase.it"
    $API_BASE_URL = "https://api.cinebase.it/api"
    $MEDIA_BASE_URL = "https://api.cinebase.it/media"

    Write-Info "Aggiorno backend con FRONTEND_PUBLIC_BASE_URL=$FRONTEND_PUBLIC_BASE_URL e CORS..."
    az containerapp update `
        --name $BACKEND_APP `
        --resource-group $RESOURCE_GROUP `
        --set-env-vars "FRONTEND_PUBLIC_BASE_URL=$FRONTEND_PUBLIC_BASE_URL" "CORS_ALLOWED_ORIGINS=$CORS_ALLOWED_ORIGINS" `
        --output none 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Aggiornamento CORS backend fallito."
        exit 1
    }
    Write-Success "Backend CORS/URL aggiornati."

    Write-Info "Aggiorno frontend con API_BASE_URL=$API_BASE_URL e MEDIA_BASE_URL=$MEDIA_BASE_URL..."
    az containerapp update `
        --name $FRONTEND_APP `
        --resource-group $RESOURCE_GROUP `
        --set-env-vars "API_BASE_URL=$API_BASE_URL" "MEDIA_BASE_URL=$MEDIA_BASE_URL" `
        --output none 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Aggiornamento frontend fallito."
        exit 1
    }
    Write-Success "Frontend API/MEDIA URL aggiornati."

    # Salva variabili in 00-variables.ps1
    $varsPath = Join-Path $PSScriptRoot "00-variables.ps1"
    $varsContent = Get-Content -Raw -LiteralPath $varsPath

    $varsToUpdate = @{
        'FRONTEND_PUBLIC_BASE_URL' = $FRONTEND_PUBLIC_BASE_URL
        'CORS_ALLOWED_ORIGINS'     = $CORS_ALLOWED_ORIGINS
        'API_BASE_URL'             = $API_BASE_URL
        'MEDIA_BASE_URL'           = $MEDIA_BASE_URL
    }

    foreach ($varName in $varsToUpdate.Keys) {
        $varValue = $varsToUpdate[$varName]
        if ($varsContent -match "(?m)^\`\$$varName\s*=") {
            $varsContent = $varsContent -replace "(?m)^\`\$$varName\s*=.*$", "`$$varName = `"$varValue`""
        } else {
            $varsContent += "`n`$$varName = `"$varValue`"`n"
        }
    }

    $varsContent | Set-Content -LiteralPath $varsPath -Encoding utf8 -NoNewline
    Write-Success "Variabili domini salvate in 00-variables.ps1"
}

# =============================================================================
# SEZIONE 3: INTEGRAZIONI (SMTP, OAUTH, STRIPE)
# =============================================================================
if (-not $SkipIntegrations) {
    Write-Step "CONFIGURAZIONE INTEGRAZIONI"

    # =========================================================================
    # SMTP - Aruba
    # =========================================================================
    Write-Info "--- SMTP Aruba (noreply@cinebase.it) ---"

    $smtpPasswordPlain = $null
    if ($SMTP_PASSWORD_SECRET -and $SMTP_PASSWORD_SECRET -ne "placeholder" -and $SMTP_PASSWORD_SECRET -ne "") {
        Write-Info "SMTP_PASSWORD_SECRET gia configurato in 00-variables.ps1, lo uso direttamente."
        $smtpPasswordPlain = $SMTP_PASSWORD_SECRET
    } else {
        $smtpPassword = Read-Host "Password SMTP noreply@cinebase.it?" -AsSecureString
        if ($smtpPassword.Length -gt 0) {
            $smtpPasswordPlain = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
                [Runtime.InteropServices.Marshal]::SecureStringToBSTR($smtpPassword))
        }
    }

    if ($smtpPasswordPlain) {
        Write-Info "Aggiorno/Creo secret smtp-password su filmapi..."
        $existingSecrets = az containerapp secret list --name $BACKEND_APP --resource-group $RESOURCE_GROUP --query "[].name" -o tsv 2>&1
        if ($existingSecrets -match "smtp-password") {
            az containerapp secret set `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --secrets "smtp-password=$smtpPasswordPlain" `
                --output none 2>&1
        } else {
            az containerapp secret set `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --secrets "smtp-password=$smtpPasswordPlain" `
                --output none 2>&1
        }
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Creazione secret smtp-password fallita."
            exit 1
        }
        Write-Success "Secret SMTP aggiornato."

        Write-Info "Aggiorno env SMTP su filmapi..."
        az containerapp update `
            --name $BACKEND_APP `
            --resource-group $RESOURCE_GROUP `
            --set-env-vars `
                "SMTP_HOST=smtps.aruba.it" `
                "SMTP_PORT=465" `
                "SMTP_USER=noreply@cinebase.it" `
                "SMTP_FROM_EMAIL=noreply@cinebase.it" `
                "SMTP_REQUIRE_AUTH=true" `
                "SMTP_SECURE_SOCKET_OPTIONS=SslOnConnect" `
            --output none 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Aggiornamento env SMTP fallito."
            exit 1
        }
        Write-Success "Env SMTP aggiornate su filmapi."
    } else {
        Write-WarningMsg "SMTP saltato (password vuota)."
    }

    # =========================================================================
    # OAUTH - Google
    # =========================================================================
    Write-Info "`n--- OAuth Google ---"
    Write-Info "Redirect URI da configurare su Google Cloud Console:"
    Write-Info "  https://api.cinebase.it/auth/external/google/callback"
    Write-Info "  (per sviluppo locale: http://localhost:5000/auth/external/google/callback)"

    $googleClientId = $null
    $googleSecretPlain = $null
    if ($GOOGLE_OAUTH_CLIENT_ID -and $GOOGLE_OAUTH_CLIENT_ID -ne "" -and $GOOGLE_OAUTH_CLIENT_ID -ne "placeholder") {
        Write-Info "GOOGLE_OAUTH_CLIENT_ID gia configurato in 00-variables.ps1, lo uso."
        $googleClientId = $GOOGLE_OAUTH_CLIENT_ID
        if ($GOOGLE_OAUTH_SECRET -and $GOOGLE_OAUTH_SECRET -ne "placeholder" -and $GOOGLE_OAUTH_SECRET -ne "") {
            $googleSecretPlain = $GOOGLE_OAUTH_SECRET
        }
    } else {
        $googleClientId = Read-Host "Google Client ID? (invio per saltare)"
    }
    if ($googleClientId) {
        if (-not $googleSecretPlain) {
            $googleSecret = Read-Host "Google Client Secret?" -AsSecureString
            if ($googleSecret.Length -gt 0) {
                $googleSecretPlain = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
                    [Runtime.InteropServices.Marshal]::SecureStringToBSTR($googleSecret))
            }
        }
        if ($googleSecretPlain) {

            az containerapp secret set `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --secrets "google-oauth-secret=$googleSecretPlain" `
                --output none 2>&1

            az containerapp update `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --set-env-vars `
                    "GOOGLE_OAUTH_CLIENT_ID=$googleClientId" `
                    "GOOGLE_OAUTH_REDIRECT_URI=https://api.cinebase.it/auth/external/google/callback" `
                --output none 2>&1
            Write-Success "Google OAuth configurato."
        }
    } else {
        Write-WarningMsg "Google OAuth saltato."
    }

    # =========================================================================
    # OAUTH - Microsoft
    # =========================================================================
    Write-Info "`n--- OAuth Microsoft ---"
    Write-Info "Redirect URI da configurare su Microsoft Entra ID:"
    Write-Info "  https://api.cinebase.it/auth/external/microsoft/callback"
    Write-Info "  (per sviluppo locale: http://localhost:5000/auth/external/microsoft/callback)"

    $msClientId = $null
    $msSecretPlain = $null
    if ($MICROSOFT_OAUTH_CLIENT_ID -and $MICROSOFT_OAUTH_CLIENT_ID -ne "" -and $MICROSOFT_OAUTH_CLIENT_ID -ne "placeholder") {
        Write-Info "MICROSOFT_OAUTH_CLIENT_ID gia configurato in 00-variables.ps1, lo uso."
        $msClientId = $MICROSOFT_OAUTH_CLIENT_ID
        if ($MICROSOFT_OAUTH_SECRET -and $MICROSOFT_OAUTH_SECRET -ne "placeholder" -and $MICROSOFT_OAUTH_SECRET -ne "") {
            $msSecretPlain = $MICROSOFT_OAUTH_SECRET
        }
    } else {
        $msClientId = Read-Host "Microsoft Client ID? (invio per saltare)"
    }
    if ($msClientId) {
        if (-not $msSecretPlain) {
            $msSecret = Read-Host "Microsoft Client Secret?" -AsSecureString
            if ($msSecret.Length -gt 0) {
                $msSecretPlain = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
                    [Runtime.InteropServices.Marshal]::SecureStringToBSTR($msSecret))
            }
        }
        if ($msSecretPlain) {

            az containerapp secret set `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --secrets "microsoft-oauth-secret=$msSecretPlain" `
                --output none 2>&1

            az containerapp update `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --set-env-vars `
                    "MICROSOFT_OAUTH_CLIENT_ID=$msClientId" `
                    "MICROSOFT_OAUTH_REDIRECT_URI=https://api.cinebase.it/auth/external/microsoft/callback" `
                    "MICROSOFT_AUTHORITY=https://login.microsoftonline.com/common" `
                --output none 2>&1
            Write-Success "Microsoft OAuth configurato."
        }
    } else {
        Write-WarningMsg "Microsoft OAuth saltato."
    }

    # =========================================================================
    # STRIPE
    # =========================================================================
    Write-Info "`n--- Stripe ---"
    Write-Info "Webhook endpoint da configurare su Stripe Dashboard:"
    Write-Info "  https://api.cinebase.it/payments/stripe/webhook"
    Write-Info "  (per sviluppo locale, usa Stripe CLI: stripe listen --forward-to http://localhost:5000/payments/stripe/webhook)"
    Write-Info ""
    Write-Info "Eventi da selezionare:"
    Write-Info "  - payment_intent.succeeded"
    Write-Info "  - payment_intent.payment_failed"
    Write-Info "  - payment_intent.canceled"
    Write-Info "  - checkout.session.completed"
    Write-Info "  - checkout.session.expired"
    Write-Info "  (i refund sono gestiti via API diretta, non servono eventi webhook aggiuntivi)"

    $stripePk = $null
    $stripeSkPlain = $null
    if ($STRIPE_PUBLISHABLE_API_KEY -and $STRIPE_PUBLISHABLE_API_KEY -ne "placeholder" -and $STRIPE_PUBLISHABLE_API_KEY -ne "") {
        Write-Info "STRIPE_PUBLISHABLE_API_KEY gia configurato in 00-variables.ps1, lo uso."
        $stripePk = $STRIPE_PUBLISHABLE_API_KEY
    } else {
        $stripePk = Read-Host "Stripe Publishable Key? (es. pk_test_..., invio per saltare)"
    }
    if ($stripePk) {
        if ($STRIPE_SECRET_API_KEY -and $STRIPE_SECRET_API_KEY -ne "placeholder" -and $STRIPE_SECRET_API_KEY -ne "") {
            Write-Info "STRIPE_SECRET_API_KEY gia configurato in 00-variables.ps1, lo uso."
            $stripeSkPlain = $STRIPE_SECRET_API_KEY
        } else {
            $stripeSk = Read-Host "Stripe Secret Key? (es. sk_test_...)" -AsSecureString
            if ($stripeSk.Length -gt 0) {
                $stripeSkPlain = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
                    [Runtime.InteropServices.Marshal]::SecureStringToBSTR($stripeSk))
            }
        }

            if ($STRIPE_WEBHOOK_SECRET -and $STRIPE_WEBHOOK_SECRET -ne "placeholder" -and $STRIPE_WEBHOOK_SECRET -ne "") {
                Write-Info "STRIPE_WEBHOOK_SECRET gia configurato in 00-variables.ps1, lo uso direttamente."
                $stripeWsPlain = $STRIPE_WEBHOOK_SECRET
            } else {
                $stripeWs = Read-Host "Stripe Webhook Secret? (es. whsec_...)" -AsSecureString
                if ($stripeWs.Length -gt 0) {
                    $stripeWsPlain = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
                        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($stripeWs))
                } else {
                    $stripeWsPlain = ""
                }
            }

            if ($stripeWsPlain) {
                az containerapp secret set `
                    --name $BACKEND_APP `
                    --resource-group $RESOURCE_GROUP `
                    --secrets "stripe-secret-api-key=$stripeSkPlain" "stripe-webhook-secret=$stripeWsPlain" `
                    --output none 2>&1
            } else {
                az containerapp secret set `
                    --name $BACKEND_APP `
                    --resource-group $RESOURCE_GROUP `
                    --secrets "stripe-secret-api-key=$stripeSkPlain" `
                    --output none 2>&1
            }

            az containerapp update `
                --name $BACKEND_APP `
                --resource-group $RESOURCE_GROUP `
                --set-env-vars `
                    "STRIPE_PUBLISHABLE_API_KEY=$stripePk" `
                --output none 2>&1
            Write-Success "Stripe configurato."
        }
    } else {
        Write-WarningMsg "Stripe saltato."
    }

    # Salva variabili integrazioni in 00-variables.ps1
    Write-Info "Aggiorno 00-variables.ps1 con le variabili integrazioni..."
    $varsPath = Join-Path $PSScriptRoot "00-variables.ps1"
    $varsContent = Get-Content -Raw -LiteralPath $varsPath

    $integrationVars = @{
        'SMTP_HOST'                  = "smtps.aruba.it"
        'SMTP_PORT'                  = "465"
        'SMTP_USER'                  = "noreply@cinebase.it"
        'SMTP_FROM_EMAIL'            = "noreply@cinebase.it"
        'SMTP_REQUIRE_AUTH'          = "true"
        'SMTP_SECURE_SOCKET_OPTIONS' = "SslOnConnect"
    }

    if ($googleClientId) {
        $integrationVars['GOOGLE_OAUTH_CLIENT_ID'] = $googleClientId
        $integrationVars['GOOGLE_OAUTH_REDIRECT_URI'] = "https://api.cinebase.it/auth/external/google/callback"
    }
    if ($msClientId) {
        $integrationVars['MICROSOFT_OAUTH_CLIENT_ID'] = $msClientId
        $integrationVars['MICROSOFT_OAUTH_REDIRECT_URI'] = "https://api.cinebase.it/auth/external/microsoft/callback"
        $integrationVars['MICROSOFT_AUTHORITY'] = "https://login.microsoftonline.com/common"
    }
        if ($stripePk) {
        $integrationVars['STRIPE_PUBLISHABLE_API_KEY'] = $stripePk
    }
    if ($smtpPasswordPlain) {
        $integrationVars['SMTP_PASSWORD_SECRET'] = $smtpPasswordPlain
    }

    foreach ($varName in $integrationVars.Keys) {
        $varValue = $integrationVars[$varName]
        if ($varsContent -match "(?m)^\`\$$varName\s*=") {
            $varsContent = $varsContent -replace "(?m)^\`\$$varName\s*=.*$", "`$$varName = `"$varValue`""
        } else {
            $varsContent += "`n`$$varName = `"$varValue`"`n"
        }
    }

    $varsContent | Set-Content -LiteralPath $varsPath -Encoding utf8 -NoNewline
    Write-Success "Variabili integrazioni salvate in 00-variables.ps1"
}

# =============================================================================
# RIEPILOGO
# =============================================================================
Write-Step "RIEPILOGO FASE 12"

if (-not $SkipDomains) {
    Write-Info "Domini configurati:"
    Write-Info "  Frontend: https://www.cinebase.it"
    Write-Info "  API:      https://api.cinebase.it"
    Write-Info ""
    Write-Info "=== RECORD DNS DA CONFIGURARE SU ARUBA ==="
    Write-Info ""
    Write-Info "DA ELIMINARE:"
    Write-Info "  A    @              62.149.128.40       (pagina parking)"
    Write-Info "  A    localhost       127.0.0.1          (inutile)"
    Write-Info ""
    Write-Info "DA AGGIUNGERE:"
    Write-Info "  CNAME  www           cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io"
    Write-Info "  CNAME  api           filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io"
    Write-Info ""
    Write-Info "DA MANTENERE (invariati):"
    Write-Info "  Tutti i record mail, mx, MX e i name server."
    Write-Info ""
    Write-Info "WEB REDIRECT (dal pannello Aruba):"
    Write-Info "  cinebase.it  ->  https://www.cinebase.it  (301)"
    Write-Info "=========================================="
}

Write-Info ""
Write-Info "Comandi di verifica:"
Write-Info "  curl https://www.cinebase.it/healthz"
Write-Info "  curl https://api.cinebase.it/api/health/ready"
Write-Info "  curl https://api.cinebase.it/api/auth/external/providers"
Write-Info "  curl https://www.cinebase.it/js/runtime-config.js"
Write-Info "  az containerapp hostname list --name $FRONTEND_APP --resource-group $RESOURCE_GROUP -o table"
Write-Info "  az containerapp hostname list --name $BACKEND_APP --resource-group $RESOURCE_GROUP -o table"
