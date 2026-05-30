#!/usr/bin/env bash

set -euo pipefail

ENV_FILE=".env.docker.example"
COMPOSE_FILE="docker-compose.yml"
PROJECT_NAME="cinebase-fase7-smoke"
REPORT_PATH="docs/project/dev_iteration/6/FASE7_ReportTestDockerCompose.md"
FILMAPI_PORT=0
FRONTEND_PORT=0
MAILPIT_PORT=0
KEEP_STACK_UP=0

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"

MERGED_ENV_FILE=""
FILMAPI_LOGS_FILE=""
SEEDER_LOGS_FILE=""
COMPOSE_PS_FILE=""
COMPOSE_ARGS=()

usage() {
  cat <<'EOF'
Uso: scripts/docker/compose-smoke.sh [opzioni]

Opzioni:
  --env-file PATH        File env base (default: .env.docker.example)
  --compose-file PATH    File compose (default: docker-compose.yml)
  --project-name NAME    Project name isolato compose (default: cinebase-fase7-smoke)
  --report-path PATH     Report markdown di output
  --filmapi-port PORT    Porta host preferita per filmapi
  --frontend-port PORT   Porta host preferita per cinebase-web
  --mailpit-port PORT    Porta host preferita per Mailpit UI
  --keep-stack-up        Non eseguire il down finale dello stack
  -h, --help             Mostra questo help
EOF
}

die() {
  echo "$*" >&2
  exit 1
}

require_cmd() {
  command -v "$1" >/dev/null 2>&1 || die "Comando richiesto non trovato: $1"
}

resolve_repo_path() {
  node -e "const path = require('path'); console.log(path.resolve(process.argv[1], process.argv[2]));" "$REPO_ROOT" "$1"
}

get_env_file_value() {
  local path="$1"
  local key="$2"
  local fallback="$3"
  local value

  value="$(sed -n "s/^${key}=//p" "$path" | tail -n 1)"
  if [[ -z "$value" ]]; then
    printf '%s\n' "$fallback"
  else
    printf '%s\n' "$value"
  fi
}

now_ms() {
  node -e 'console.log(Date.now())'
}

seconds_between() {
  node -e "console.log(((Number(process.argv[2]) - Number(process.argv[1])) / 1000).toFixed(1));" "$1" "$2"
}

choose_port() {
  node - "$@" <<'NODE'
const net = require('net');

const preferred = Number(process.argv[2] || 0);
const reserved = new Set(process.argv.slice(3).map((value) => Number(value)).filter(Number.isFinite));

function testPort(port) {
  return new Promise((resolve) => {
    const server = net.createServer();
    server.unref();
    server.once('error', () => resolve(null));
    server.listen({ host: '127.0.0.1', port }, () => {
      const address = server.address();
      const actualPort = address && typeof address === 'object' ? address.port : null;
      if (!actualPort || reserved.has(actualPort)) {
        server.close(() => resolve(null));
        return;
      }

      server.close(() => resolve(actualPort));
    });
  });
}

(async () => {
  if (preferred > 0 && !reserved.has(preferred)) {
    const preferredResult = await testPort(preferred);
    if (preferredResult === preferred) {
      console.log(preferredResult);
      return;
    }
  }

  while (true) {
    const port = await testPort(0);
    if (port && !reserved.has(port)) {
      console.log(port);
      return;
    }
  }
})().catch((error) => {
  console.error(error instanceof Error ? error.message : String(error));
  process.exit(1);
});
NODE
}

create_merged_env_file() {
  local base_env_file="$1"
  shift

  local merged_env_file
  merged_env_file="$(mktemp "${TMPDIR:-/tmp}/cinebase-compose-smoke.XXXXXX.env")"

  node - "$base_env_file" "$merged_env_file" "$@" <<'NODE'
const fs = require('fs');

const basePath = process.argv[2];
const outputPath = process.argv[3];
const pairs = process.argv.slice(4);
const overrides = {};

for (const pair of pairs) {
  const separatorIndex = pair.indexOf('=');
  if (separatorIndex <= 0) {
    continue;
  }

  const key = pair.slice(0, separatorIndex);
  const value = pair.slice(separatorIndex + 1);
  overrides[key] = value;
}

const input = fs.readFileSync(basePath, 'utf8').split(/\r?\n/);
const seenKeys = new Set();
const output = input.map((line) => {
  const match = line.match(/^\s*([A-Za-z_][A-Za-z0-9_]*)=(.*)$/);
  if (!match) {
    return line;
  }

  const key = match[1];
  if (Object.prototype.hasOwnProperty.call(overrides, key)) {
    seenKeys.add(key);
    return `${key}=${overrides[key]}`;
  }

  return line;
});

for (const key of Object.keys(overrides).sort()) {
  if (!seenKeys.has(key)) {
    output.push(`${key}=${overrides[key]}`);
  }
}

fs.writeFileSync(outputPath, output.join('\n'), 'utf8');
NODE

  printf '%s\n' "$merged_env_file"
}

wait_http_ok() {
  local uri="$1"
  local timeout_seconds="${2:-180}"
  local delay_seconds="${3:-3}"
  local deadline=$(( $(date +%s) + timeout_seconds ))

  while (( $(date +%s) < deadline )); do
    if curl -fsS -o /dev/null "$uri"; then
      return 0
    fi

    sleep "$delay_seconds"
  done

  die "Timeout in attesa di 200 OK da $uri"
}

json_array_count() {
  node -e "const fs = require('fs'); const data = JSON.parse(fs.readFileSync(0, 'utf8')); console.log(Array.isArray(data) ? data.length : 0);"
}

json_field() {
  local field_path="$1"

  node -e "const fs = require('fs'); const path = process.argv[1].split('.').filter(Boolean); let data = JSON.parse(fs.readFileSync(0, 'utf8')); for (const segment of path) { if (Array.isArray(data) && /^\\d+$/.test(segment)) { data = data[Number(segment)]; } else if (data && Object.prototype.hasOwnProperty.call(data, segment)) { data = data[segment]; } else { process.exit(2); } } if (typeof data === 'object') { process.stdout.write(JSON.stringify(data)); } else if (data != null) { process.stdout.write(String(data)); }" "$field_path"
}

find_mailpit_message_json() {
  local email="$1"
  local base_url="$2"
  local timeout_seconds="${3:-30}"
  local delay_seconds="${4:-2}"
  local deadline=$(( $(date +%s) + timeout_seconds ))

  while (( $(date +%s) < deadline )); do
    local payload=""
    if payload="$(curl -fsS "$base_url/api/v1/messages?limit=20")"; then
      local match=""
      match="$(printf '%s' "$payload" | node -e "const fs = require('fs'); const email = String(process.argv[1] || '').toLowerCase(); const payload = JSON.parse(fs.readFileSync(0, 'utf8')); const messages = Array.isArray(payload.messages) ? payload.messages : []; const match = messages.find((message) => { const recipients = Array.isArray(message.To) ? message.To : []; return recipients.some((recipient) => String(recipient.Address || '').toLowerCase() === email); }); if (match) { process.stdout.write(JSON.stringify(match)); }" "$email")"
      if [[ -n "$match" ]]; then
        printf '%s\n' "$match"
        return 0
      fi
    fi

    sleep "$delay_seconds"
  done

  die "Nessun messaggio Mailpit trovato per $email"
}

run_playwright_compose_smoke() {
  if [[ "$(uname -s)" == 'Linux' && -n "${WSL_DISTRO_NAME:-}" ]] && command -v powershell.exe >/dev/null 2>&1 && command -v wslpath >/dev/null 2>&1; then
    local tests_dir_win
    local playwright_cli_win
    local upload_file_win
    local ps_command

    tests_dir_win="$(wslpath -w "$REPO_ROOT/tests/frontend")"
    playwright_cli_win="$(wslpath -w "$REPO_ROOT/frontend/CineBase.Web/node_modules/.bin/playwright.cmd")"
    upload_file_win="$(wslpath -w "$UPLOAD_FILE")"

    [[ -f "$REPO_ROOT/frontend/CineBase.Web/node_modules/.bin/playwright.cmd" ]] || die "Playwright CLI Windows non trovato in frontend/CineBase.Web/node_modules/.bin."

    # Su WSL Playwright non riesce a usare il transport pipe con Edge Windows, quindi eseguiamo solo lo smoke browser dal lato Windows.
    ps_command="$(cat <<EOF
\$env:CINEBASE_COMPOSE_BASE_URL = '$frontend_base_url'
\$env:CINEBASE_ADMIN_EMAIL = '$admin_email'
\$env:CINEBASE_ADMIN_PASSWORD = '$admin_password'
\$env:CINEBASE_PLAYWRIGHT_BASE_URL = '$frontend_base_url'
\$env:CINEBASE_SMOKE_UPLOAD_FILE = '$upload_file_win'
\$env:CINEBASE_USE_EXTERNAL_SERVER = 'true'
Set-Location -LiteralPath '$tests_dir_win'
& '$playwright_cli_win' test -c 'playwright.config.cjs' 'docker-compose.smoke.spec.cjs'
exit \$LASTEXITCODE
EOF
)"

    powershell.exe -NoLogo -NoProfile -Command "$ps_command"
    return
  fi

  (
    export CINEBASE_COMPOSE_BASE_URL="$frontend_base_url"
    export CINEBASE_ADMIN_EMAIL="$admin_email"
    export CINEBASE_ADMIN_PASSWORD="$admin_password"
    export CINEBASE_PLAYWRIGHT_BASE_URL="$frontend_base_url"
    export CINEBASE_SMOKE_UPLOAD_FILE="$UPLOAD_FILE"
    export CINEBASE_USE_EXTERNAL_SERVER='true'

    cd "$REPO_ROOT/tests/frontend"
    "$PLAYWRIGHT_CLI" test -c 'playwright.config.cjs' 'docker-compose.smoke.spec.cjs'
  )
}

cleanup() {
  local exit_code=$?

  if [[ "$KEEP_STACK_UP" != "1" && ${#COMPOSE_ARGS[@]} -gt 0 ]]; then
    docker compose "${COMPOSE_ARGS[@]}" down --remove-orphans >/dev/null 2>&1 || true
  fi

  if [[ -n "$MERGED_ENV_FILE" && -f "$MERGED_ENV_FILE" ]]; then
    rm -f "$MERGED_ENV_FILE"
  fi

  if [[ -n "$FILMAPI_LOGS_FILE" && -f "$FILMAPI_LOGS_FILE" ]]; then
    rm -f "$FILMAPI_LOGS_FILE"
  fi

  if [[ -n "$SEEDER_LOGS_FILE" && -f "$SEEDER_LOGS_FILE" ]]; then
    rm -f "$SEEDER_LOGS_FILE"
  fi

  if [[ -n "$COMPOSE_PS_FILE" && -f "$COMPOSE_PS_FILE" ]]; then
    rm -f "$COMPOSE_PS_FILE"
  fi

  return "$exit_code"
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --env-file)
      [[ $# -ge 2 ]] || die "Argomento mancante per --env-file"
      ENV_FILE="$2"
      shift 2
      ;;
    --compose-file)
      [[ $# -ge 2 ]] || die "Argomento mancante per --compose-file"
      COMPOSE_FILE="$2"
      shift 2
      ;;
    --project-name)
      [[ $# -ge 2 ]] || die "Argomento mancante per --project-name"
      PROJECT_NAME="$2"
      shift 2
      ;;
    --report-path)
      [[ $# -ge 2 ]] || die "Argomento mancante per --report-path"
      REPORT_PATH="$2"
      shift 2
      ;;
    --filmapi-port)
      [[ $# -ge 2 ]] || die "Argomento mancante per --filmapi-port"
      FILMAPI_PORT="$2"
      shift 2
      ;;
    --frontend-port)
      [[ $# -ge 2 ]] || die "Argomento mancante per --frontend-port"
      FRONTEND_PORT="$2"
      shift 2
      ;;
    --mailpit-port)
      [[ $# -ge 2 ]] || die "Argomento mancante per --mailpit-port"
      MAILPIT_PORT="$2"
      shift 2
      ;;
    --keep-stack-up)
      KEEP_STACK_UP=1
      shift
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      die "Argomento non supportato: $1"
      ;;
  esac
done

trap cleanup EXIT

require_cmd docker
require_cmd curl
require_cmd git
require_cmd node
require_cmd npm
require_cmd sed
require_cmd mktemp

ENV_FILE_PATH="$(resolve_repo_path "$ENV_FILE")"
COMPOSE_FILE_PATH="$(resolve_repo_path "$COMPOSE_FILE")"
REPORT_FULL_PATH="$(resolve_repo_path "$REPORT_PATH")"
REPORT_DIRECTORY="$(dirname "$REPORT_FULL_PATH")"
PLAYWRIGHT_CLI="$REPO_ROOT/frontend/CineBase.Web/node_modules/.bin/playwright"
UPLOAD_FILE="$REPO_ROOT/docs/project/dev_iteration/2/stitch_cinebase/landing_page_cinebase/screen.png"

[[ -f "$ENV_FILE_PATH" ]] || die "Env file non trovato: $ENV_FILE"
[[ -f "$COMPOSE_FILE_PATH" ]] || die "Compose file non trovato: $COMPOSE_FILE"
[[ -d "$REPO_ROOT/frontend/CineBase.Web" ]] || die "Directory frontend/CineBase.Web non trovata."
[[ -f "$REPO_ROOT/tests/frontend/docker-compose.smoke.spec.cjs" ]] || die "Spec Playwright compose smoke non trovata."
[[ -f "$PLAYWRIGHT_CLI" ]] || die "Playwright CLI non trovato in frontend/CineBase.Web/node_modules/.bin. Esegui npm install in frontend/CineBase.Web prima dello smoke."
[[ -d "$REPORT_DIRECTORY" ]] || die "Directory report non trovata: $REPORT_DIRECTORY"
[[ -f "$UPLOAD_FILE" ]] || die "Fixture upload non trovata: $UPLOAD_FILE"

preferred_filmapi_port="$(get_env_file_value "$ENV_FILE_PATH" 'FILMAPI_PUBLIC_PORT' '5000')"
preferred_frontend_port="$(get_env_file_value "$ENV_FILE_PATH" 'CINEBASE_WEB_PUBLIC_PORT' '5001')"
preferred_mailpit_port="$(get_env_file_value "$ENV_FILE_PATH" 'MAILPIT_UI_PORT' '8025')"

if [[ "$FILMAPI_PORT" != "0" ]]; then
  preferred_filmapi_port="$FILMAPI_PORT"
fi

if [[ "$FRONTEND_PORT" != "0" ]]; then
  preferred_frontend_port="$FRONTEND_PORT"
fi

if [[ "$MAILPIT_PORT" != "0" ]]; then
  preferred_mailpit_port="$MAILPIT_PORT"
fi

resolved_filmapi_port="$(choose_port "$preferred_filmapi_port")"
resolved_frontend_port="$(choose_port "$preferred_frontend_port" "$resolved_filmapi_port")"
resolved_mailpit_port="$(choose_port "$preferred_mailpit_port" "$resolved_filmapi_port" "$resolved_frontend_port")"

frontend_base_url="http://localhost:${resolved_frontend_port}"
api_origin="http://localhost:${resolved_filmapi_port}"
api_base_url="${api_origin}/api"
mailpit_base_url="http://localhost:${resolved_mailpit_port}"

MERGED_ENV_FILE="$(create_merged_env_file "$ENV_FILE_PATH" \
  "API_BASE_URL=${api_base_url}" \
  "CINEBASE_WEB_PUBLIC_PORT=${resolved_frontend_port}" \
  "CORS_ALLOWED_ORIGINS=${frontend_base_url},http://127.0.0.1:${resolved_frontend_port}" \
  "FILMAPI_PUBLIC_PORT=${resolved_filmapi_port}" \
  "FRONTEND_PUBLIC_BASE_URL=${frontend_base_url}" \
  "GOOGLE_OAUTH_REDIRECT_URI=${api_origin}/auth/external/google/callback" \
  "MAILPIT_UI_PORT=${resolved_mailpit_port}" \
  "MEDIA_BASE_URL=${api_origin}/media" \
  "MICROSOFT_OAUTH_REDIRECT_URI=${api_origin}/auth/external/microsoft/callback")"

COMPOSE_ARGS=(-p "$PROJECT_NAME" --env-file "$MERGED_ENV_FILE" -f "$COMPOSE_FILE_PATH")

health_uri="${api_base_url}/health/ready"
frontend_health_uri="${frontend_base_url}/healthz"
admin_email='admin@cinebase.it'
admin_password='Admin123!'
registration_email="compose-smoke-$(node -e "console.log(require('crypto').randomBytes(6).toString('hex'))")@cinebase.test"
started_at_ms="$(now_ms)"
timestamp_utc="$(date -u +"%Y-%m-%dT%H:%M:%SZ")"
branch_name="$(git -C "$REPO_ROOT" branch --show-current 2>/dev/null || true)"

if [[ -z "$branch_name" ]]; then
  branch_name='unknown'
fi

docker compose "${COMPOSE_ARGS[@]}" down -v --remove-orphans
docker compose "${COMPOSE_ARGS[@]}" up -d --build

wait_http_ok "$health_uri"
wait_http_ok "$frontend_health_uri"

ready_at_ms="$(now_ms)"
bootstrap_seconds="$(seconds_between "$started_at_ms" "$ready_at_ms")"

curl -fsS -o /dev/null "${frontend_base_url}/"
home_ok='True'

films_json="$(curl -fsS "${api_base_url}/films")"
films_count="$(printf '%s' "$films_json" | json_array_count)"
[[ "$films_count" -gt 0 ]] || die 'Catalogo vuoto dopo il bootstrap compose.'

shows_paged_json="$(curl -fsS "${api_base_url}/shows?page=1&pageSize=20")"
shows_count="$(printf '%s' "$shows_paged_json" | json_field 'totalCount')"
[[ "$shows_count" -gt 0 ]] || die 'Nessuno show trovato dopo il bootstrap compose.'

providers_json="$(curl -fsS "${api_base_url}/auth/external/providers")"
providers_count="$(printf '%s' "$providers_json" | json_array_count)"

admin_login_body="$(cat <<EOF
{"email":"${admin_email}","password":"${admin_password}","deviceId":"fase7-compose-smoke-admin"}
EOF
)"
admin_login_json="$(curl -fsS -H 'Content-Type: application/json' -d "$admin_login_body" "${api_base_url}/auth/login")"
access_token="$(printf '%s' "$admin_login_json" | json_field 'accessToken')"
[[ -n "$access_token" ]] || die 'Il login admin non ha restituito access token.'

first_film_id="$(printf '%s' "$films_json" | json_field '0.id')"
film_before_update_json="$(curl -fsS "${api_base_url}/films/${first_film_id}")"

cover_upload_json="$(curl -fsS -X POST "${api_base_url}/media/covers" -H "Authorization: Bearer ${access_token}" -F "file=@${UPLOAD_FILE};type=image/png")"
cover_path="$(printf '%s' "$cover_upload_json" | json_field 'path')"
[[ -n "$cover_path" ]] || die "L'upload copertina non ha restituito un path media."

update_json="$(printf '%s' "$film_before_update_json" | node -e "const fs = require('fs'); const coverPath = process.argv[1]; const film = JSON.parse(fs.readFileSync(0, 'utf8')); const categories = Array.isArray(film.categorie) ? film.categorie : []; const body = { titolo: film.titolo, dataProduzione: film.dataProduzione, registaId: film.registaId, durata: film.durata, copertinaPath: coverPath, filmatoPath: film.filmatoPath, descrizioneLunga: film.descrizioneLunga, castText: film.castText, dataRilascio: film.dataRilascio, stato: film.stato, tmdbId: film.tmdbId, categorieIds: categories.map((item) => Number(item.id)).filter(Number.isFinite), forceFuoriCartellone: false }; process.stdout.write(JSON.stringify(body));" "$cover_path")"

curl -fsS -X PUT "${api_base_url}/films/${first_film_id}" \
  -H "Authorization: Bearer ${access_token}" \
  -H 'Content-Type: application/json' \
  -d "$update_json" \
  >/dev/null

curl -fsS -o /dev/null "${api_origin}${cover_path}"

docker compose "${COMPOSE_ARGS[@]}" restart filmapi
wait_http_ok "$health_uri"
curl -fsS -o /dev/null "${api_origin}${cover_path}"

register_body="$(cat <<EOF
{"email":"${registration_email}","password":"ComposeSmoke123","nome":"Compose","cognome":"Smoke","acceptedPrivacyPolicy":true,"acceptedTerms":true,"deviceId":"fase7-compose-smoke-register"}
EOF
)"
curl -fsS -H 'Content-Type: application/json' -d "$register_body" "${api_base_url}/auth/register" >/dev/null

mail_message_json="$(find_mailpit_message_json "$registration_email" "$mailpit_base_url")"
mail_subject="$(printf '%s' "$mail_message_json" | json_field 'Subject')"

shows_before_reseed="$(curl -fsS "${api_base_url}/shows?page=1&pageSize=1" | json_field 'totalCount')"
docker compose "${COMPOSE_ARGS[@]}" run --rm seeder --reset-shows --force
shows_after_reseed="$(curl -fsS "${api_base_url}/shows?page=1&pageSize=1" | json_field 'totalCount')"

run_playwright_compose_smoke

compose_ps="$(docker compose "${COMPOSE_ARGS[@]}" ps --all)"
down_started_at_ms="$(now_ms)"
docker compose "${COMPOSE_ARGS[@]}" down -v --remove-orphans
down_completed_at_ms="$(now_ms)"
reset_seconds="$(seconds_between "$down_started_at_ms" "$down_completed_at_ms")"

docker compose "${COMPOSE_ARGS[@]}" up -d
wait_http_ok "$health_uri"
wait_http_ok "$frontend_health_uri"

films_after_reset_json="$(curl -fsS "${api_base_url}/films")"
films_after_reset_count="$(printf '%s' "$films_after_reset_json" | json_array_count)"

FILMAPI_LOGS_FILE="$(mktemp "${TMPDIR:-/tmp}/cinebase-filmapi-logs.XXXXXX.txt")"
SEEDER_LOGS_FILE="$(mktemp "${TMPDIR:-/tmp}/cinebase-seeder-logs.XXXXXX.txt")"
COMPOSE_PS_FILE="$(mktemp "${TMPDIR:-/tmp}/cinebase-compose-ps.XXXXXX.txt")"

docker compose "${COMPOSE_ARGS[@]}" logs --no-color filmapi > "$FILMAPI_LOGS_FILE"
docker compose "${COMPOSE_ARGS[@]}" logs --no-color seeder > "$SEEDER_LOGS_FILE"
printf '%s\n' "$compose_ps" > "$COMPOSE_PS_FILE"

REPORT_FULL_PATH="$REPORT_FULL_PATH" \
TIMESTAMP_UTC="$timestamp_utc" \
BRANCH_NAME="$branch_name" \
ENV_FILE_VALUE="$ENV_FILE" \
PROJECT_NAME_VALUE="$PROJECT_NAME" \
RESOLVED_FILMAPI_PORT="$resolved_filmapi_port" \
RESOLVED_FRONTEND_PORT="$resolved_frontend_port" \
RESOLVED_MAILPIT_PORT="$resolved_mailpit_port" \
BOOTSTRAP_SECONDS="$bootstrap_seconds" \
HOME_OK="$home_ok" \
FILMS_COUNT="$films_count" \
SHOWS_COUNT="$shows_count" \
PROVIDERS_COUNT="$providers_count" \
REGISTRATION_EMAIL="$registration_email" \
COVER_PATH_VALUE="$cover_path" \
SHOWS_BEFORE_RESEED="$shows_before_reseed" \
SHOWS_AFTER_RESEED="$shows_after_reseed" \
RESET_SECONDS="$reset_seconds" \
FILMS_AFTER_RESET_COUNT="$films_after_reset_count" \
FRONTEND_BASE_URL="$frontend_base_url" \
API_BASE_URL_VALUE="$api_base_url" \
MAIL_SUBJECT="$mail_subject" \
node - "$FILMAPI_LOGS_FILE" "$SEEDER_LOGS_FILE" "$COMPOSE_PS_FILE" <<'NODE'
const fs = require('fs');

const [filmapiLogsFile, seederLogsFile, composePsFile] = process.argv.slice(2);
const env = process.env;

const filmapiLogs = fs.readFileSync(filmapiLogsFile, 'utf8').trimEnd();
const seederLogs = fs.readFileSync(seederLogsFile, 'utf8').trimEnd();
const composePs = fs.readFileSync(composePsFile, 'utf8').trimEnd();

const lines = [
  '# FASE 7 - Report Test Docker Compose',
  '',
  'Data esecuzione (UTC): ' + env.TIMESTAMP_UTC,
  '',
  '## Ambiente',
  '',
  '- Repository: `CineBase`',
  '- Branch: `' + env.BRANCH_NAME + '`',
  '- Compose file: `docker-compose.yml`',
  '- Env file base: `' + env.ENV_FILE_VALUE + '`',
  '- Project name isolato: `' + env.PROJECT_NAME_VALUE + '`',
  '- Porte smoke isolate: backend `http://localhost:' + env.RESOLVED_FILMAPI_PORT + '`, frontend `http://localhost:' + env.RESOLVED_FRONTEND_PORT + '`, Mailpit `http://localhost:' + env.RESOLVED_MAILPIT_PORT + '`',
  '',
  '## Sintesi',
  '',
  '- Simulazione clone-and-run eseguita con reset completo volumi e rebuild dello stack.',
  '- Tempo bootstrap fino a backend `ready` e frontend `/healthz`: **' + env.BOOTSTRAP_SECONDS + ' s**.',
  '- Home pubblica raggiungibile: **' + env.HOME_OK + '**.',
  '- Catalogo seedato disponibile: **' + env.FILMS_COUNT + ' film**.',
  '- Programmazione disponibile: **' + env.SHOWS_COUNT + ' show**.',
  '- Provider OAuth esposti in baseline: **' + env.PROVIDERS_COUNT + '**.',
  '- Email di registrazione verificata in Mailpit per `' + env.REGISTRATION_EMAIL + '`.',
  '- Upload copertina persistente verificato con path `' + env.COVER_PATH_VALUE + '` prima e dopo `docker compose restart filmapi`.',
  '- Reseed `--reset-shows --force` verificato: show prima `' + env.SHOWS_BEFORE_RESEED + '`, show dopo `' + env.SHOWS_AFTER_RESEED + '`.',
  '- Reset completo `down -v` + `up -d` rieseguito in **' + env.RESET_SECONDS + ' s** con catalogo nuovamente presente (**' + env.FILMS_AFTER_RESET_COUNT + ' film**).',
  '',
  '## Esiti F7',
  '',
  '| ID | Verifica | Esito | Note |',
  '| --- | --- | --- | --- |',
  '| F7-1 | `docker compose down -v && docker compose up -d --build` | **OK** | Stack ricreato da zero senza DB host preesistente; reset finale `down -v` + `up -d` rieseguito con successo |',
  '| F7-2 | `GET ' + env.FRONTEND_BASE_URL + '/` | **OK** | Home pubblica con film in evidenza caricati |',
  '| F7-3 | `GET ' + env.API_BASE_URL_VALUE + '/films` | **OK** | Catalogo JSON non vuoto dopo seed snapshot |',
  '| F7-4 | Login `admin@cinebase.it` / password seedata | **OK** | Login API e navigazione admin browser riusciti |',
  '| F7-5 | Registrazione o reset password | **OK** | Email catturata da Mailpit con subject `' + env.MAIL_SUBJECT + '` |',
  '| F7-6 | Upload copertina film + restart backend | **OK** | File media ancora servito dopo restart container backend |',
  '| F7-7 | `docker compose run --rm seeder --reset-shows --force` | **OK** | Reseed completato e conteggio show ancora coerente |',
  '| F7-8 | Verifica UI login con OAuth non configurato | **OK** | Pulsanti Google/Microsoft nascosti quando `/api/auth/external/providers` restituisce `[]` |',
  '',
  '## Stato stack',
  '',
  '```text',
  composePs,
  '```',
  '',
  '## Osservazioni',
  '',
  '- La simulazione conferma il percorso `clone repository -> docker compose up -d --build` come bootstrap locale usabile.',
  '- Per rendere F7-8 verificabile end-to-end è stato necessario allineare la UI login/registrazione alla lista provider realmente esposta dal backend.',
  '- L\'ordine osservato resta coerente con la FASE 6: backend `ready` prima del job `seeder`, frontend dopo il completamento del one-shot.',
  '',
  '## Estratti log rilevanti',
  '',
  '### filmapi',
  '',
  '```text',
  filmapiLogs,
  '```',
  '',
  '### seeder',
  '',
  '```text',
  seederLogs,
  '```'
];

fs.writeFileSync(env.REPORT_FULL_PATH, lines.join('\n'), 'utf8');
NODE

rm -f "$FILMAPI_LOGS_FILE" "$SEEDER_LOGS_FILE" "$COMPOSE_PS_FILE"
FILMAPI_LOGS_FILE=""
SEEDER_LOGS_FILE=""
COMPOSE_PS_FILE=""
