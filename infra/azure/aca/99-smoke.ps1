param(
    [string]$VariablesFile = (Join-Path $PSScriptRoot "00-variables.ps1"),
    [string]$FrontendUrl,
    [string]$BackendUrl
)

$ErrorActionPreference = 'Stop'

function Write-Step($message) {
    Write-Host ">> $message" -ForegroundColor Cyan
}

function Write-Ok($message) {
    Write-Host "   OK  $message" -ForegroundColor Green
}

function Write-Fail($message) {
    Write-Host "   KO  $message" -ForegroundColor Red
}

function Get-ResolvedValue($value, $fallback) {
    if ([string]::IsNullOrWhiteSpace($value)) {
        return $fallback
    }

    return $value.TrimEnd('/')
}

function Assert-StatusCode($url, $expectedStatusCode, $label, $headers = $null) {
    try {
        $params = @{
            Uri = $url
            Method = 'GET'
            MaximumRedirection = 0
            SkipHttpErrorCheck = $true
        }

        if ($headers) {
            $params.Headers = $headers
        }

        $response = Invoke-WebRequest @params
        if ($response.StatusCode -ne $expectedStatusCode) {
            throw "atteso HTTP $expectedStatusCode, ottenuto HTTP $($response.StatusCode)"
        }

        Write-Ok "$label -> HTTP $expectedStatusCode"
    }
    catch {
        Write-Fail "$label -> $($_.Exception.Message)"
        throw
    }
}

function Assert-ContentContains($url, $needle, $label) {
    try {
        $response = Invoke-WebRequest -Uri $url -Method GET
        if (-not $response.Content.Contains($needle, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw "contenuto atteso non trovato: $needle"
        }

        Write-Ok $label
    }
    catch {
        Write-Fail "$label -> $($_.Exception.Message)"
        throw
    }
}

if (Test-Path -LiteralPath $VariablesFile) {
    . $VariablesFile
    Write-Step "Variabili ACA caricate da $VariablesFile"
}
else {
    Write-Step "File variabili non trovato, uso fallback pubblici"
}

$FrontendUrl = Get-ResolvedValue $FrontendUrl (Get-ResolvedValue $FRONTEND_PUBLIC_BASE_URL 'https://www.cinebase.it')

$resolvedBackendUrl = Get-ResolvedValue $BackendUrl (Get-ResolvedValue $API_BASE_URL 'https://api.cinebase.it/api')
if ($resolvedBackendUrl -match '/api$') {
    $ApiBaseUrl = $resolvedBackendUrl
}
else {
    $ApiBaseUrl = "$resolvedBackendUrl/api"
}

$ApiRootUrl = $ApiBaseUrl -replace '/api$',''

Write-Step "Frontend URL: $FrontendUrl"
Write-Step "API URL:      $ApiBaseUrl"

Assert-StatusCode "$FrontendUrl/healthz" 200 'Frontend healthz'
Assert-StatusCode "$FrontendUrl/" 200 'Frontend home'
Assert-StatusCode "$FrontendUrl/programmazione" 200 'Frontend programmazione'
Assert-StatusCode "$ApiBaseUrl/health/ready" 200 'Backend readiness'
Assert-StatusCode "$ApiBaseUrl/auth/external/providers" 200 'Auth providers endpoint'

Assert-ContentContains "$FrontendUrl/js/runtime-config.js" $ApiBaseUrl 'runtime-config.js contiene API_BASE_URL'

if (-not [string]::IsNullOrWhiteSpace($MEDIA_BASE_URL)) {
    Assert-ContentContains "$FrontendUrl/js/runtime-config.js" $MEDIA_BASE_URL 'runtime-config.js contiene MEDIA_BASE_URL'
}

if (-not [string]::IsNullOrWhiteSpace($ADMIN_SEED_PASSWORD)) {
    Write-Step 'Login admin API'

    $loginBody = @{
        email = 'admin@cinebase.it'
        password = $ADMIN_SEED_PASSWORD
        deviceId = 'fase13-smoke'
    } | ConvertTo-Json

    $auth = Invoke-RestMethod -Method Post -Uri "$ApiBaseUrl/auth/login" -ContentType 'application/json' -Body $loginBody
    if ([string]::IsNullOrWhiteSpace($auth.AccessToken)) {
        throw 'Login admin riuscito ma AccessToken assente.'
    }

    Write-Ok 'Login admin riuscito'

    $authHeaders = @{ Authorization = "Bearer $($auth.AccessToken)" }
    Assert-StatusCode "$ApiBaseUrl/auth/me" 200 'Auth me admin' $authHeaders
    Assert-StatusCode "$ApiBaseUrl/shows?includeHidden=true&page=1&pageSize=5" 200 'Shows backoffice includeHidden' $authHeaders
}
else {
    Write-Step 'ADMIN_SEED_PASSWORD non disponibile: salto smoke autenticato admin'
}

Write-Host ''
Write-Host 'Smoke ACA completato con successo.' -ForegroundColor Green
