#!/usr/bin/env bash
# Invocato via SSH da Forgejo con il commit esatto appena pubblicato.
set -euo pipefail
revision=${1:?Indicare lo SHA completo}
[[ $revision =~ ^[0-9a-f]{40}$ ]] || exit 2
cd "$HOME/docker/cinebase"
exec 9>.deploy.lock
flock -n 9 || { echo "Deploy già in corso" >&2; exit 1; }
umask 077
candidate=$(mktemp .compose.XXXXXXXX)
trap 'rm -f "$candidate"' EXIT

# Migra anche lo stack storico con tag latest. Non tocca .env o i volumi.
sed -E "s|^( *image: registry[.]malafronte[.]eu/cinebase/[a-z]+:)[^ ]+$|\\1$revision|; s|^    image: mariadb:10[.]11$|    image: mariadb:10.11.20|" docker-compose.yml > "$candidate"
compose=(docker compose -p cinebase -f "$candidate")
images=$("${compose[@]}" config --images)
grep -Fxq 'mariadb:10.11.20' <<< "$images" || { echo "Verificare la versione MariaDB nel Compose" >&2; exit 1; }
for service in filmapi seeder web; do
  image="registry.malafronte.eu/cinebase/$service:$revision"
  grep -Fxq "$image" <<< "$images" || { echo "Immagine mancante nel Compose per $service" >&2; exit 1; }
  docker pull "$image"
  [[ $(docker image inspect -f '{{.Architecture}} {{index .Config.Labels "org.opencontainers.image.revision"}}' "$image") == "arm64 $revision" ]] || {
    echo "Architettura o revisione errata per $service" >&2
    exit 1
  }
  runtimes=$(docker run --rm --network none --entrypoint dotnet "$image" --list-runtimes)
  for framework in Microsoft.NETCore.App Microsoft.AspNetCore.App; do
    grep -Fq "$framework 10.0.16 [" <<< "$runtimes" || { echo "Runtime inatteso per $service" >&2; exit 1; }
  done
done
"${compose[@]}" pull mariadb
cp -p docker-compose.yml docker-compose.yml.previous
mv "$candidate" docker-compose.yml
docker compose up -d --pull never --wait --wait-timeout 300
