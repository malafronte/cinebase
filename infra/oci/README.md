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
| `mariadb` | `mariadb:10.11.20` | 3306 (interna) | Database, volume persistente |
| `filmapi` | `registry.tuodominio.it/cinebase/filmapi:<sha>` | 8080 | Backend .NET 10 ASP.NET Core |
| `seeder` | `registry.tuodominio.it/cinebase/seeder:<sha>` | - | Job one-shot, popola DB |
| `cinebase-web` | `registry.tuodominio.it/cinebase/web:<sha>` | 8080 | Frontend .NET 10 + Tailwind |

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

Dalla radice del checkout pulito su ARM64, dopo il login al registry, eseguire `bash infra/oci/build.sh --push`. Senza `--push` la build resta locale. Per una verifica su PC x86 usare `PLATFORM=linux/amd64 REGISTRY=cinebase-check bash infra/oci/build.sh`.

Passare lo SHA completo stampato dalla build a `bash ~/scripts/09-setup-cinebase.sh <sha>` su S1. Preparare prima il file `~/docker/cinebase/.env` come descritto nella guida di oracle-servers. Configurare il segreto del webhook Stripe dalla Dashboard della destinazione sul server.

## CI/CD con Forgejo Actions

Il [workflow](../../.forgejo/workflows/deploy.yml) richiama [build.sh](build.sh) e invia [deploy.sh](deploy.sh) via SSH. Usa il commit come tag delle tre immagini. Il primo deploy automatico converte anche il Compose storico con tag mobili. Il server deve avere già effettuato il login al registry. Il file `.env` resta invariato.

Prima del cambio di versione vengono verificati architettura, revisione e runtime. La copia `docker-compose.yml.previous` conserva la configurazione precedente. Se contiene tag mobili, verificare gli ID delle immagini salvate prima di un ripristino. Le migrazioni dei dati richiedono un backup separato.

Per aggiornare .NET, modificare insieme i tre Dockerfile e i controlli in entrambi gli script, oltre allo script 09 in oracle-servers. SDK 10.0.405 e ASP.NET 10.0.16 hanno numerazioni distinte. Allineare anche la versione MariaDB quando cambia la base del database.

Per simulare il passaggio dal vecchio Compose eseguire `bash infra/oci/test-deploy.sh` con Bash e Docker Compose. Il test copre SHA errato, tag mobile, runtime obsoleto e architettura diversa da ARM64. Usa una cartella temporanea e non avvia servizi.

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

Il runner Forgejo deve usare label `ubuntu-latest:docker://node:22.23.5-bookworm` con `container.docker_host: "automount"`:

```yaml
runner:
  labels:
    - ubuntu-latest:docker://node:22.23.5-bookworm
container:
  docker_host: "automount"
```

Perché questa configurazione:
- **`docker://node:22.23.5-bookworm`**: Debian con Node.js 22 preinstallato (serve per actions JavaScript)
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
| `Cannot find: node in PATH` | Runner in modalità `:host` su Alpine | Usare `:docker://node:22.23.5-bookworm` |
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
- `mariadb:10.11.20` ✅
- `mcr.microsoft.com/dotnet/aspnet:10.0.16-noble` ✅
- `mcr.microsoft.com/dotnet/sdk:10.0.405-noble` ✅
- `node:22.23.5-bookworm-slim` ✅

Il Playwright E2E test runner (`mcr.microsoft.com/playwright:v1.60.0-noble`) è **solo AMD64** — non usato in produzione, saltabile.
