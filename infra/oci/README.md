# Deploy CineBase su OCI con Traefik

Questa guida spiega come deployare CineBase su un server OCI ARM64 (Ampere A1) dietro reverse proxy Traefik con certificati Let's Encrypt automatici.

## Prerequisiti

- Server OCI ARM64 con Ubuntu 24.04 e Docker installato
- Traefik configurato come reverse proxy con Let's Encrypt
- Registry Docker privato per le immagini
- Dominio DNS configurato (es. `www.cinebase.it`, `api.cinebase.it`)
- Forgejo (o altro Git server) con runner CI/CD ARM64

## Architettura

```
                      Internet
                         │
                         ▼
                  Traefik (reverse proxy)
                  porte 80 e 443
                         │
        ┌────────────────┼────────────────┐
        ▼                ▼                ▼
  cinebase.it      www.cinebase.it   api.cinebase.it
  (redirect 301)   (frontend)        (backend API)
                   cinebase-web      filmapi:8080
                       :8080              │
                                      ┌───┴───┐
                                      │MariaDB │
                                      │ :3306  │
                                      └───────┘
```

## Configurazione DNS

Tutti i record devono puntare all'IP del server:

```
www.cinebase.it   A   <IP_SERVER>
api.cinebase.it   A   <IP_SERVER>
cinebase.it       A   <IP_SERVER>
```

## Servizi dello stack

| Servizio | Immagine | Porta | Note |
|---|---|---|---|
| `mariadb` | `mariadb:10.11` | 3306 (interna) | Database, volume persistente |
| `filmapi` | `registry.tuodominio.it/cinebase/filmapi:latest` | 8080 | Backend .NET 10 ASP.NET Core |
| `seeder` | `registry.tuodominio.it/cinebase/seeder:latest` | - | Job one-shot, popola DB |
| `cinebase-web` | `registry.tuodominio.it/cinebase/web:latest` | 8080 | Frontend .NET 10 + Tailwind |

## Variabili d'ambiente essenziali

| Variabile | Valore produzione |
|---|---|
| `FRONTEND_PUBLIC_BASE_URL` | `https://www.cinebase.it` |
| `CORS_ALLOWED_ORIGINS` | `https://www.cinebase.it` |
| `API_BASE_URL` | `https://api.cinebase.it/api` |
| `MEDIA_BASE_URL` | `https://api.cinebase.it/media` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `JWT_SECRET` | (generare stringa forte) |
| `ADMIN_SEED_PASSWORD` | (password admin iniziale) |
| `SMTP_*` | (configurazione server email reale) |
| `GOOGLE_OAUTH_REDIRECT_URI` | `https://api.cinebase.it/auth/external/google/callback` |
| `MICROSOFT_OAUTH_REDIRECT_URI` | `https://api.cinebase.it/auth/external/microsoft/callback` |

Le integrazioni Stripe/Google/Microsoft sono opzionali — se lasciate vuote, sono disabilitate senza errori.

## Primo deploy

1. Configura DNS (record A verso IP server)
2. Builda le immagini per ARM64 e push su registry:
   ```bash
   docker build -t registry.tuodominio.it/cinebase/filmapi:latest -f backend/FilmAPI/Dockerfile .
   docker build -t registry.tuodominio.it/cinebase/seeder:latest -f backend/scripts/FilmApiSeeder/Dockerfile .
   docker build -t registry.tuodominio.it/cinebase/web:latest -f frontend/CineBase.Web/Dockerfile .
   docker push registry.tuodominio.it/cinebase/filmapi:latest
   docker push registry.tuodominio.it/cinebase/seeder:latest
   docker push registry.tuodominio.it/cinebase/web:latest
   ```
3. Copia `.env.example` in `.env` e compila con i valori reali
4. Avvia lo stack: `docker compose up -d`
5. Attendi il seeding (qualche minuto) — il frontend si avvia solo dopo

## CI/CD con Forgejo Actions

Il workflow `.forgejo/workflows/deploy.yml` fa build e deploy automatico a ogni push su `main`. Esegue 3 build .NET 10 (backend, seeder, frontend), push su registry privato e deploy via SSH sul server.

### Workflow completo (`.forgejo/workflows/deploy.yml`)

```yaml
name: Build and Deploy CineBase

on:
  push:
    branches: [main]

jobs:
  build-and-deploy:
    runs-on: ubuntu-latest
    timeout-minutes: 30

    steps:
      - name: Checkout
        uses: actions/checkout@v4

      - name: Install Docker CLI and SSH client
        run: apt-get update && apt-get install -y --no-install-recommends docker.io openssh-client

      - name: Login to private registry
        run: |
          echo "${{ secrets.REGISTRY_PASSWORD }}" | docker login registry.malafronte.eu --username "${{ secrets.REGISTRY_USER }}" --password-stdin

      - name: Build backend (FilmAPI)
        run: |
          docker build \
            -t registry.malafronte.eu/cinebase/filmapi:latest \
            -f backend/FilmAPI/Dockerfile .
      - name: Build seeder (FilmApiSeeder)
        run: |
          docker build \
            -t registry.malafronte.eu/cinebase/seeder:latest \
            -f backend/scripts/FilmApiSeeder/Dockerfile .
      - name: Build frontend (CineBase.Web)
        run: |
          docker build \
            -t registry.malafronte.eu/cinebase/web:latest \
            -f frontend/CineBase.Web/Dockerfile .

      - name: Push images to registry
        run: |
          docker push registry.malafronte.eu/cinebase/filmapi:latest
          docker push registry.malafronte.eu/cinebase/seeder:latest
          docker push registry.malafronte.eu/cinebase/web:latest

      - name: Deploy stack via SSH
        env:
          SSH_KEY: ${{ secrets.S1_SSH_KEY }}
        run: |
          mkdir -p ~/.ssh
          echo "$SSH_KEY" > ~/.ssh/id_ed25519
          chmod 600 ~/.ssh/id_ed25519
          ssh -o StrictHostKeyChecking=no -o UserKnownHostsFile=/dev/null \
            ${{ secrets.S1_SSH_USER }}@${{ secrets.S1_SSH_HOST }} \
            "cd ~/docker/cinebase && docker compose pull && docker compose up -d --remove-orphans"
```

### Secrets su Forgejo

Vanno impostati su `https://git.malafronte.eu/malafronte/cinebase/settings/actions/secrets`:

| Secret | Descrizione |
|---|---|
| `REGISTRY_USER` | Utente del registry privato |
| `REGISTRY_PASSWORD` | Password del registry (usare `--password-stdin` per password con caratteri speciali) |
| `S1_SSH_HOST` | IP del server (es. `129.152.30.86`) |
| `S1_SSH_USER` | Utente SSH (es. `ubuntu`) |
| `S1_SSH_KEY` | Chiave privata ed25519 **senza passphrase** (vedi sotto) |

### Chiave SSH deploy

La chiave usata per i workflow **non deve avere passphrase**. Si genera una chiave **aggiuntiva** dedicata al deploy:

```bash
ssh-keygen -t ed25519 -C "forgejo-deploy@server" -f ~/.ssh/oci-deploy-ed25519
# Premi Enter due volte (no passphrase)
```

La chiave pubblica va aggiunta al server:
```bash
cat ~/.ssh/oci-deploy-ed25519.pub | ssh ubuntu@server "cat >> ~/.ssh/authorized_keys"
```

La chiave personale con passphrase resta funzionante per l'accesso interattivo. Entrambe coesistono in `authorized_keys`.

### Configurazione runner

Il runner Forgejo deve usare label `ubuntu-latest:docker://node:22-bookworm` con `container.docker_host: "automount"`:

```yaml
runner:
  labels:
    - ubuntu-latest:docker://node:22-bookworm
container:
  docker_host: "automount"
```

Perché questa configurazione:
- **`docker://node:22-bookworm`**: Debian con Node.js 22 preinstallato (serve per actions JavaScript)
- **`automount`**: mappa automaticamente `/var/run/docker.sock` dell'host nel container job
- **Non `:host`**: l'host mode esegue i job nel container runner (Alpine) che non ha Node.js, apt-get, docker CLI

### Errori comuni

| Errore | Causa | Fix |
|---|---|---|
| `no matching online runner` | Label runner != runs-on nel workflow | Usare `runs-on: ubuntu-latest` |
| `docker: command not found` | Container job non ha Docker CLI | Step `apt-get install docker.io` |
| `401 Unauthorized` al registry | Password con caratteri speciali via `-p` | Usare `--password-stdin` con pipe |
| `cd: /root/docker/...: No such file` | Il container non accede al filesystem host | Deploy via SSH, non `docker compose` diretto |
| `Permission denied (publickey)` | Chiave SSH ha passphrase | Generare chiave dedicata senza passphrase |
| `Cannot find: node in PATH` | Runner in modalità `:host` su Alpine | Usare `:docker://node:22-bookworm` |
| `Push to create is not enabled` | Repo non esiste su Forgejo | Creare repo vuoto via UI prima del push |

Per una guida esaustiva su tutto il setup CI/CD (runner, workflow, secrets, chiavi, errori con i fix dettagliati), vedi la **[Guida CI/CD Forgejo Actions](../../../oracle-servers/tenant/docs/guida-cicd-forgejo-actions.md)** nel repository `oracle-servers`.

## Rete

Tutti i servizi CineBase comunicano su una rete interna `cinebase-net`. Solo `filmapi` e `cinebase-web` si collegano anche a `traefik-net` (esterna, condivisa con Traefik).

Nessuna porta è esposta sull'host — tutto il traffico passa da Traefik.

## Redirect www

Il container `cinebase-web` gestisce anche il redirect:
- `cinebase.it` → `https://www.cinebase.it` (301 permanente)

Questo è implementato via label Docker Compose con middleware `redirectregex` di Traefik.

## Volume

- `mariadb-data`: dati MariaDB (persistente tra restart)
- `media-uploads`: copertine film caricate dagli admin

## Note su ARM64

Tutte le immagini base usate sono multi-arch (AMD64 + ARM64):
- `mariadb:10.11` ✅
- `mcr.microsoft.com/dotnet/aspnet:10.0` ✅
- `mcr.microsoft.com/dotnet/sdk:10.0` ✅
- `node:20-bookworm-slim` ✅

Il Playwright E2E test runner (`mcr.microsoft.com/playwright:v1.60.0-noble`) è **solo AMD64** — non usato in produzione, saltabile.
