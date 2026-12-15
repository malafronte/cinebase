#!/usr/bin/env bash
# Test isolato. Usa Compose solo per interpretare il file, senza pull o avvio.
set -euo pipefail
deploy=$(cd "$(dirname "$0")" && pwd)/deploy.sh
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
export HOME=$tmp
mkdir -p "$HOME/docker/cinebase"
cd "$HOME/docker/cinebase"
cat > docker-compose.yml <<'COMPOSE'
services:
  mariadb:
    image: mariadb:10.11
  filmapi:
    image: registry.malafronte.eu/cinebase/filmapi:latest
  seeder:
    image: registry.malafronte.eu/cinebase/seeder:latest
  cinebase-web:
    image: registry.malafronte.eu/cinebase/web:latest
COMPOSE
echo 'STRIPE_WEBHOOK_SECRET=whsec_demo' > .env
cp .env before
cp docker-compose.yml legacy
flock() { return 0; }
docker() {
  case "$1 $2" in
    "compose -p")
      if [[ "$*" == *" config --images" ]]; then command docker "$@"; else [[ "${*: -1}" == mariadb ]]; fi ;;
    "compose up") echo up >> result ;;
    "pull "*) return 0 ;;
    "image inspect") echo "$ARCH $SHA" ;;
    "run "*) printf 'Microsoft.NETCore.App %s [path]\nMicrosoft.AspNetCore.App %s [path]\n' "$RUNTIME" "$RUNTIME" ;;
    *) echo "Comando inatteso: $*" >&2; return 1 ;;
  esac
}
export -f docker flock
export SHA=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa RUNTIME=10.0.16 ARCH=arm64
reject() {
  if bash "$deploy" "$1"; then echo "Deploy non valido accettato" >&2; exit 1; fi
  cmp docker-compose.yml legacy
  [[ ! -f result ]]
}
RUNTIME=10.0.9 reject "$SHA"
ARCH=amd64 reject "$SHA"
reject bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb
reject latest
bash "$deploy" "$SHA"
cmp legacy docker-compose.yml.previous
cmp before .env
[[ $(grep -c "$SHA" docker-compose.yml) == 3 && $(wc -l < result) == 1 ]]
grep -q 'image: mariadb:10.11.20$' docker-compose.yml
echo "Verifiche di deploy superate"
