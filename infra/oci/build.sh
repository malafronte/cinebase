#!/usr/bin/env bash
# Eseguire dalla radice di CineBase. La pubblicazione richiede --push.
set -euo pipefail
case "${1:-}" in ""|--push) ;; *) echo "Uso: bash infra/oci/build.sh [--push]" >&2; exit 2 ;; esac
revision=$(git rev-parse HEAD)
registry=${REGISTRY:-registry.malafronte.eu}/cinebase
platform=${PLATFORM:-linux/arm64}
if [[ ${1:-} == --push ]]; then
  [[ $platform == linux/arm64 ]] || { echo "S1 richiede ARM64" >&2; exit 1; }
  [[ -z $(git status --porcelain --untracked-files=normal) ]] || { echo "Il checkout contiene modifiche locali" >&2; exit 1; }
fi

images=()
build() {
  local image="$registry/$1:$revision"
  docker build --pull --platform "$platform" --label "org.opencontainers.image.revision=$revision" -t "$image" -f "$2" .
  # Controlla il runtime nel filesystem finale senza avviare l'applicazione.
  local runtimes
  runtimes=$(docker run --rm --network none --platform "$platform" --entrypoint dotnet "$image" --list-runtimes)
  for framework in Microsoft.NETCore.App Microsoft.AspNetCore.App; do
    grep -Fq "$framework 10.0.16 [" <<< "$runtimes" || { echo "Runtime inatteso in $image" >&2; exit 1; }
  done
  images+=("$image")
}

build filmapi backend/FilmAPI/Dockerfile
build seeder backend/scripts/FilmApiSeeder/Dockerfile
build web frontend/CineBase.Web/Dockerfile

if [[ ${1:-} == --push ]]; then
  for image in "${images[@]}"; do docker push "$image"; done
fi
echo "Revisione verificata: $revision"
