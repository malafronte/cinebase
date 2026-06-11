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

Il workflow `.forgejo/workflows/deploy.yml` fa build e deploy automatico a ogni push su `main`.

**Configurazione secrets su Forgejo** (Settings → Secrets):

| Secret | Valore |
|---|---|
| `REGISTRY_USER` | Utente del registry privato |
| `REGISTRY_PASSWORD` | Password del registry privato |

Il runner deve essere sulla stessa macchina dello stack (Docker socket access).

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
