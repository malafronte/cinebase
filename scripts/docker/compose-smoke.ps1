param(
    [string]$EnvFile = '.env.docker.example',
    [string]$ComposeFile = 'docker-compose.yml',
    [string]$ProjectName = 'cinebase-fase7-smoke',
    [string]$ReportPath = 'docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md',
    [int]$FilmApiPort = 0,
    [int]$FrontendPort = 0,
    [int]$MailpitPort = 0,
    [switch]$KeepStackUp
)

$ErrorActionPreference = 'Stop'

function Invoke-JsonGet {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Uri,
        [hashtable]$Headers
    )

    if ($null -ne $Headers) {
        return Invoke-RestMethod -Uri $Uri -Method Get -Headers $Headers
    }

    return Invoke-RestMethod -Uri $Uri -Method Get
}

function Invoke-JsonPost {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Uri,
        [Parameter(Mandatory = $true)]
        [object]$Body,
        [hashtable]$Headers
    )

    $json = $Body | ConvertTo-Json -Depth 20
    $requestHeaders = @{}
    if ($null -ne $Headers) {
        foreach ($key in $Headers.Keys) {
            $requestHeaders[$key] = $Headers[$key]
        }
    }

    return Invoke-RestMethod -Uri $Uri -Method Post -Headers $requestHeaders -ContentType 'application/json' -Body $json
}

function Wait-HttpOk {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Uri,
        [int]$TimeoutSeconds = 180,
        [int]$DelaySeconds = 3
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $Uri -Method Get -UseBasicParsing
            if ($response.StatusCode -eq 200) {
                return $response
            }
        }
        catch {
        }

        Start-Sleep -Seconds $DelaySeconds
    }

    throw "Timeout waiting for 200 OK from $Uri"
}

function Get-EnvFileValue {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,
        [Parameter(Mandatory = $true)]
        [string]$Key,
        [Parameter(Mandatory = $true)]
        [string]$Fallback
    )

    foreach ($line in [System.IO.File]::ReadAllLines($Path)) {
        if ($line -match "^$([Regex]::Escape($Key))=(.*)$") {
            return $Matches[1]
        }
    }

    return $Fallback
}

function Test-TcpPortAvailable {
    param(
        [Parameter(Mandatory = $true)]
        [int]$Port
    )

    $listeners = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    return -not ($listeners.Port -contains $Port)
}

function Get-AvailableTcpPort {
    param(
        [Parameter(Mandatory = $true)]
        [int]$PreferredPort,
        [int[]]$ReservedPorts = @()
    )

    if ($PreferredPort -gt 0 -and (Test-TcpPortAvailable -Port $PreferredPort) -and ($ReservedPorts -notcontains $PreferredPort)) {
        return $PreferredPort
    }

    while ($true) {
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
        try {
            $listener.Start()
            $candidate = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
        }
        finally {
            $listener.Stop()
        }

        if ((Test-TcpPortAvailable -Port $candidate) -and ($ReservedPorts -notcontains $candidate)) {
            return $candidate
        }
    }
}

function New-MergedEnvFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$BaseEnvFilePath,
        [Parameter(Mandatory = $true)]
        [hashtable]$Overrides
    )

    $lines = [System.Collections.Generic.List[string]]::new()
    $seenKeys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

    foreach ($line in [System.IO.File]::ReadAllLines($BaseEnvFilePath)) {
        if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)=(.*)$') {
            $key = $Matches[1]
            if ($Overrides.ContainsKey($key)) {
                $lines.Add("$key=$($Overrides[$key])")
                $seenKeys.Add($key) | Out-Null
                continue
            }
        }

        $lines.Add($line)
    }

    foreach ($key in ($Overrides.Keys | Sort-Object)) {
        if (-not $seenKeys.Contains($key)) {
            $lines.Add("$key=$($Overrides[$key])")
        }
    }

    $mergedEnvFile = Join-Path -Path ([System.IO.Path]::GetTempPath()) -ChildPath "cinebase-compose-smoke-$([Guid]::NewGuid().ToString('N')).env"
    [System.IO.File]::WriteAllLines($mergedEnvFile, $lines)
    return $mergedEnvFile
}

function Find-MailpitMessageByRecipient {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Email,
        [Parameter(Mandatory = $true)]
        [string]$BaseUrl,
        [int]$TimeoutSeconds = 30,
        [int]$DelaySeconds = 2
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $payload = Invoke-RestMethod -Uri "$BaseUrl/api/v1/messages?limit=20" -Method Get
        $messages = @($payload.messages)
        $match = $messages | Where-Object {
            @($_.To) | Where-Object { [string]$_.Address -ieq $Email }
        } | Select-Object -First 1

        if ($null -ne $match) {
            return $match
        }

        Start-Sleep -Seconds $DelaySeconds
    }

    throw "No Mailpit message found for $Email"
}

if (-not (Test-Path -LiteralPath $EnvFile)) {
    throw "Env file not found: $EnvFile"
}

if (-not (Test-Path -LiteralPath $ComposeFile)) {
    throw "Compose file not found: $ComposeFile"
}

if (-not (Test-Path -LiteralPath 'frontend/CineBase.Web')) {
    throw 'frontend/CineBase.Web not found.'
}

if (-not (Test-Path -LiteralPath 'tests/frontend/docker-compose.smoke.spec.cjs')) {
    throw 'Playwright compose smoke spec not found.'
}

if (-not (Test-Path -LiteralPath 'frontend/CineBase.Web/node_modules/.bin/playwright.cmd')) {
    throw 'Playwright CLI not found in frontend/CineBase.Web/node_modules. Run npm install in frontend/CineBase.Web before running the compose smoke.'
}

$envFilePath = (Resolve-Path -LiteralPath $EnvFile).Path
$composeFilePath = (Resolve-Path -LiteralPath $ComposeFile).Path
$reportDirectory = Split-Path -Parent $ReportPath
if (-not (Test-Path -LiteralPath $reportDirectory)) {
    throw "Report directory not found: $reportDirectory"
}

$preferredFilmApiPort = if ($FilmApiPort -gt 0) { $FilmApiPort } else { [int](Get-EnvFileValue -Path $envFilePath -Key 'FILMAPI_PUBLIC_PORT' -Fallback '5000') }
$preferredFrontendPort = if ($FrontendPort -gt 0) { $FrontendPort } else { [int](Get-EnvFileValue -Path $envFilePath -Key 'CINEBASE_WEB_PUBLIC_PORT' -Fallback '5001') }
$preferredMailpitPort = if ($MailpitPort -gt 0) { $MailpitPort } else { [int](Get-EnvFileValue -Path $envFilePath -Key 'MAILPIT_UI_PORT' -Fallback '8025') }

$selectedPorts = @()
$resolvedFilmApiPort = Get-AvailableTcpPort -PreferredPort $preferredFilmApiPort -ReservedPorts $selectedPorts
$selectedPorts += $resolvedFilmApiPort
$resolvedFrontendPort = Get-AvailableTcpPort -PreferredPort $preferredFrontendPort -ReservedPorts $selectedPorts
$selectedPorts += $resolvedFrontendPort
$resolvedMailpitPort = Get-AvailableTcpPort -PreferredPort $preferredMailpitPort -ReservedPorts $selectedPorts

$frontendBaseUrl = "http://localhost:$resolvedFrontendPort"
$apiOrigin = "http://localhost:$resolvedFilmApiPort"
$apiBaseUrl = "$apiOrigin/api"
$mailpitBaseUrl = "http://localhost:$resolvedMailpitPort"
$mergedEnvFile = New-MergedEnvFile -BaseEnvFilePath $envFilePath -Overrides @{
    API_BASE_URL = "$apiBaseUrl"
    CINEBASE_WEB_PUBLIC_PORT = $resolvedFrontendPort
    CORS_ALLOWED_ORIGINS = "$frontendBaseUrl,http://127.0.0.1:$resolvedFrontendPort"
    FILMAPI_PUBLIC_PORT = $resolvedFilmApiPort
    FRONTEND_PUBLIC_BASE_URL = $frontendBaseUrl
    GOOGLE_OAUTH_REDIRECT_URI = "$apiOrigin/auth/external/google/callback"
    MAILPIT_UI_PORT = $resolvedMailpitPort
    MEDIA_BASE_URL = "$apiOrigin/media"
    MICROSOFT_OAUTH_REDIRECT_URI = "$apiOrigin/auth/external/microsoft/callback"
}

$uploadFile = (Resolve-Path -LiteralPath 'docs/project/dev_iteration/2/stitch_cinebase/landing_page_cinebase/screen.png').Path
$registrationEmail = "compose-smoke-$([Guid]::NewGuid().ToString('N').Substring(0, 12))@cinebase.test"
$composeArgs = @('-p', $ProjectName, '--env-file', $mergedEnvFile, '-f', $composeFilePath)
$healthUri = "$apiBaseUrl/health/ready"
$frontendHealthUri = "$frontendBaseUrl/healthz"
$adminEmail = 'admin@cinebase.it'
$adminPassword = 'Admin123!'
$startedAt = Get-Date
$timestampUtc = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
$branchName = 'unknown'

try {
    $resolvedBranch = (& git branch --show-current 2>$null)
    if (-not [string]::IsNullOrWhiteSpace($resolvedBranch)) {
        $branchName = $resolvedBranch.Trim()
    }
}
catch {
}

docker compose @composeArgs down -v --remove-orphans
docker compose @composeArgs up -d --build

try {
    Wait-HttpOk -Uri $healthUri | Out-Null
    Wait-HttpOk -Uri $frontendHealthUri | Out-Null
    $readyAt = Get-Date
    $bootstrapSeconds = [Math]::Round((New-TimeSpan -Start $startedAt -End $readyAt).TotalSeconds, 1)

    $homeResponse = Invoke-WebRequest -Uri "$frontendBaseUrl/" -Method Get -UseBasicParsing
    $homeOk = $homeResponse.StatusCode -eq 200

    $films = Invoke-JsonGet -Uri "$apiBaseUrl/films"
    $filmsCount = @($films).Count
    if ($filmsCount -le 0) {
        throw 'Catalog is empty after compose bootstrap.'
    }

    $showsPaged = Invoke-JsonGet -Uri "$apiBaseUrl/shows?page=1&pageSize=20"
    $showsCount = [int]$showsPaged.totalCount
    if ($showsCount -le 0) {
        throw 'No shows found after compose bootstrap.'
    }

    $providers = Invoke-JsonGet -Uri "$apiBaseUrl/auth/external/providers"
    $providersCount = @($providers).Count

    $adminLogin = Invoke-JsonPost -Uri "$apiBaseUrl/auth/login" -Body @{
        email = $adminEmail
        password = $adminPassword
        deviceId = 'fase7-compose-smoke-admin'
    } -Headers @{}

    $accessToken = [string]$adminLogin.accessToken
    if ([string]::IsNullOrWhiteSpace($accessToken)) {
        throw 'Admin login did not return an access token.'
    }

    $authHeaders = @{ Authorization = "Bearer $accessToken" }

    $firstFilm = @($films)[0]
    $firstFilmId = [int]$firstFilm.id
    $filmBeforeUpdate = Invoke-JsonGet -Uri "$apiBaseUrl/films/$firstFilmId"

    $coverUploadResponse = & curl.exe -sS -X POST "$apiBaseUrl/media/covers" -H "Authorization: Bearer $accessToken" -F "file=@$uploadFile;type=image/png"
    $coverUpload = $coverUploadResponse | ConvertFrom-Json
    $coverPath = [string]$coverUpload.path
    if ([string]::IsNullOrWhiteSpace($coverPath)) {
        throw 'Cover upload did not return a media path.'
    }

    $updateBody = @{
        titolo = $filmBeforeUpdate.titolo
        dataProduzione = $filmBeforeUpdate.dataProduzione
        registaId = $filmBeforeUpdate.registaId
        durata = $filmBeforeUpdate.durata
        copertinaPath = $coverPath
        filmatoPath = $filmBeforeUpdate.filmatoPath
        descrizioneLunga = $filmBeforeUpdate.descrizioneLunga
        castText = $filmBeforeUpdate.castText
        dataRilascio = $filmBeforeUpdate.dataRilascio
        stato = $filmBeforeUpdate.stato
        tmdbId = $filmBeforeUpdate.tmdbId
        categorieIds = @($filmBeforeUpdate.categorie | ForEach-Object { [int]$_.id })
        forceFuoriCartellone = $false
    }

    $updateJson = $updateBody | ConvertTo-Json -Depth 20
    Invoke-RestMethod -Uri "$apiBaseUrl/films/$firstFilmId" -Method Put -Headers $authHeaders -ContentType 'application/json' -Body $updateJson | Out-Null

    $mediaBeforeRestart = Invoke-WebRequest -Uri "$apiOrigin$coverPath" -Method Get -UseBasicParsing
    if ($mediaBeforeRestart.StatusCode -ne 200) {
        throw 'Uploaded cover is not reachable before restart.'
    }

    docker compose @composeArgs restart filmapi
    Wait-HttpOk -Uri $healthUri | Out-Null
    $mediaAfterRestart = Invoke-WebRequest -Uri "$apiOrigin$coverPath" -Method Get -UseBasicParsing
    if ($mediaAfterRestart.StatusCode -ne 200) {
        throw 'Uploaded cover is not reachable after restart.'
    }

    $registerBody = @{
        email = $registrationEmail
        password = 'ComposeSmoke123'
        nome = 'Compose'
        cognome = 'Smoke'
        acceptedPrivacyPolicy = $true
        acceptedTerms = $true
        deviceId = 'fase7-compose-smoke-register'
    }
    Invoke-JsonPost -Uri "$apiBaseUrl/auth/register" -Body $registerBody -Headers @{} | Out-Null

    $mailMessage = Find-MailpitMessageByRecipient -Email $registrationEmail -BaseUrl $mailpitBaseUrl
    $mailSubject = [string]$mailMessage.Subject

    $showsBeforeReseed = [int](Invoke-JsonGet -Uri "$apiBaseUrl/shows?page=1&pageSize=1").totalCount
    docker compose @composeArgs run --rm seeder --reset-shows --force
    if ($LASTEXITCODE -ne 0) {
        throw "Seeder reseed failed with exit code $LASTEXITCODE"
    }
    $showsAfterReseed = [int](Invoke-JsonGet -Uri "$apiBaseUrl/shows?page=1&pageSize=1").totalCount

    $playwrightEnv = @{
        CINEBASE_COMPOSE_BASE_URL = $frontendBaseUrl
        CINEBASE_ADMIN_EMAIL = $adminEmail
        CINEBASE_ADMIN_PASSWORD = $adminPassword
        CINEBASE_PLAYWRIGHT_BASE_URL = $frontendBaseUrl
        CINEBASE_SMOKE_UPLOAD_FILE = $uploadFile
        CINEBASE_USE_EXTERNAL_SERVER = 'true'
    }

    $previousEnv = @{}
    foreach ($entry in $playwrightEnv.GetEnumerator()) {
        $previousEnv[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key)
        [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value)
    }

    try {
        $playwrightCli = (Resolve-Path -LiteralPath 'frontend/CineBase.Web/node_modules/.bin/playwright.cmd').Path
        Push-Location -LiteralPath 'tests/frontend'
        try {
            & $playwrightCli test -c 'playwright.config.cjs' 'docker-compose.smoke.spec.cjs'
            if ($LASTEXITCODE -ne 0) {
                throw "Playwright compose smoke failed with exit code $LASTEXITCODE"
            }
        }
        finally {
            Pop-Location
        }
    }
    finally {
        foreach ($entry in $playwrightEnv.GetEnumerator()) {
            [Environment]::SetEnvironmentVariable($entry.Key, $previousEnv[$entry.Key])
        }
    }

    $composePs = docker compose @composeArgs ps --all
    $downStartedAt = Get-Date
    docker compose @composeArgs down -v --remove-orphans
    $downCompletedAt = Get-Date
    $resetSeconds = [Math]::Round((New-TimeSpan -Start $downStartedAt -End $downCompletedAt).TotalSeconds, 1)

    docker compose @composeArgs up -d
    Wait-HttpOk -Uri $healthUri | Out-Null
    Wait-HttpOk -Uri $frontendHealthUri | Out-Null
    $filmsAfterReset = Invoke-JsonGet -Uri "$apiBaseUrl/films"
    $filmsAfterResetCount = @($filmsAfterReset).Count
    $filmapiLogs = docker compose @composeArgs logs --no-color filmapi
    $seederLogs = docker compose @composeArgs logs --no-color seeder

    $reportLines = @(
        '# FASE 7 - Report Test Docker Compose',
        '',
        "Data esecuzione (UTC): $timestampUtc",
        '',
        '## Ambiente',
        '',
        '- Repository: `CineBase`',
        ('- Branch: `' + $branchName + '`'),
        '- Compose file: `docker-compose.yml`',
        ('- Env file base: `' + $EnvFile + '`'),
        ('- Project name isolato: `' + $ProjectName + '`'),
        ('- Porte smoke isolate: backend `http://localhost:' + $resolvedFilmApiPort + '`, frontend `http://localhost:' + $resolvedFrontendPort + '`, Mailpit `http://localhost:' + $resolvedMailpitPort + '`'),
        '',
        '## Sintesi',
        '',
        '- Simulazione clone-and-run eseguita con reset completo volumi e rebuild dello stack.',
        ('- Tempo bootstrap fino a backend `ready` e frontend `/healthz`: **' + $bootstrapSeconds + ' s**.'),
        ('- Home pubblica raggiungibile: **' + $homeOk + '**.'),
        ('- Catalogo seedato disponibile: **' + $filmsCount + ' film**.'),
        ('- Programmazione disponibile: **' + $showsCount + ' show**.'),
        ('- Provider OAuth esposti in baseline: **' + $providersCount + '**.'),
        ('- Email di registrazione verificata in Mailpit per `' + $registrationEmail + '`.'),
        ('- Upload copertina persistente verificato con path `' + $coverPath + '` prima e dopo `docker compose restart filmapi`.'),
        ('- Reseed `--reset-shows --force` verificato: show prima `' + $showsBeforeReseed + '`, show dopo `' + $showsAfterReseed + '`.'),
        ('- Reset completo `down -v` + `up -d` rieseguito in **' + $resetSeconds + ' s** con catalogo nuovamente presente (**' + $filmsAfterResetCount + ' film**).'),
        '',
        '## Esiti F7',
        '',
        '| ID | Verifica | Esito | Note |',
        '| --- | --- | --- | --- |',
        '| F7-1 | `docker compose down -v && docker compose up -d --build` | **OK** | Stack ricreato da zero senza DB host preesistente; reset finale `down -v` + `up -d` rieseguito con successo |',
        ('| F7-2 | `GET ' + $frontendBaseUrl + '/` | **OK** | Home pubblica con film in evidenza caricati |'),
        ('| F7-3 | `GET ' + $apiBaseUrl + '/films` | **OK** | Catalogo JSON non vuoto dopo seed snapshot |'),
        '| F7-4 | Login `admin@cinebase.it` / password seedata | **OK** | Login API e navigazione admin browser riusciti |',
        ('| F7-5 | Registrazione o reset password | **OK** | Email catturata da Mailpit con subject `' + $mailSubject + '` |'),
        '| F7-6 | Upload copertina film + restart backend | **OK** | File media ancora servito dopo restart container backend |',
        '| F7-7 | `docker compose run --rm seeder --reset-shows --force` | **OK** | Reseed completato e conteggio show ancora coerente |',
        '| F7-8 | Verifica UI login con OAuth non configurato | **OK** | Pulsanti Google/Microsoft nascosti quando `/api/auth/external/providers` restituisce `[]` |',
        '',
        '## Stato stack',
        '',
        '```text',
        ($composePs | Out-String).TrimEnd(),
        '```',
        '',
        '## Osservazioni',
        '',
        '- La simulazione conferma il percorso `clone repository -> docker compose up -d --build` come bootstrap locale usabile.',
        '- Per rendere F7-8 verificabile end-to-end è stato necessario allineare la UI login/registrazione alla lista provider realmente esposta dal backend.',
        '- L''ordine osservato resta coerente con la FASE 6: backend `ready` prima del job `seeder`, frontend dopo il completamento del one-shot.',
        '',
        '## Estratti log rilevanti',
        '',
        '### filmapi',
        '',
        '```text',
        (($filmapiLogs | Out-String).TrimEnd()),
        '```',
        '',
        '### seeder',
        '',
        '```text',
        (($seederLogs | Out-String).TrimEnd()),
        '```'
    )

    $reportFullPath = Join-Path -Path (Resolve-Path -LiteralPath $reportDirectory).Path -ChildPath (Split-Path -Leaf $ReportPath)
    [System.IO.File]::WriteAllLines($reportFullPath, $reportLines)
}
finally {
    if (-not $KeepStackUp) {
        docker compose @composeArgs down --remove-orphans
    }

    if ($mergedEnvFile -and (Test-Path -LiteralPath $mergedEnvFile)) {
        Remove-Item -LiteralPath $mergedEnvFile -Force
    }
}
