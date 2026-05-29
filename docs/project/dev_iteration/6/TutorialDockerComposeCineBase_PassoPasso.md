# Tutorial Docker Compose CineBase - FASE 4 passo passo

Data: 2026-05-29
Stato: documento di supporto al compose locale di CineBase, aggiornato dopo la **FASE 6**

---

## 1. Scopo

Spiegare in modo operativo e blocco per blocco il `docker-compose.yml` locale di CineBase, così da chiarire:

- perché lo stack usa 5 servizi distinti;
- perché MariaDB non viene esposto sull'host;
- perché l'ordine corrente è `mariadb` -> `filmapi` -> `seeder` -> `cinebase-web`;
- come funzionano volumi, porte, healthcheck, `runtime-config.js` dinamico e variabili di default;
- cosa è stato realmente verificato dopo la FASE 6 e cosa resta invece demandato alla FASE 7.

---

## 2. File coinvolti

- `docker-compose.yml`
- `docker-compose.no-seeder.yml`
- `backend/FilmAPI/Dockerfile`
- `frontend/CineBase.Web/Dockerfile`
- `backend/scripts/FilmApiSeeder/Dockerfile`
- `backend/FilmAPI/Program.cs`
- `docker-compose.yml`
- `.env.docker.example`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
- `backend/FilmAPI/Services/EmailService.cs`
- `backend/FilmAPI/Services/AccountEmailService.cs`

Il compose non vive da solo: orchestri i tre container applicativi già creati nelle FASI 1-3, ma il suo ordine di bootstrap dipende ora anche dal contratto introdotto in FASE 6 tra readiness backend, job `seeder` e bootstrap del frontend.

---

## 3. `docker-compose.yml` completo

```yaml
# FASE 6: il backend è ora self-bootstrapping (`MigrateAsync()` + `DataSeeder`) e diventa
# healthy solo quando il probe `/api/health/ready` conferma DB raggiungibile e bootstrap completato.
# Il seeder snapshot/live parte quindi dopo la readiness del backend e il frontend dopo il completamento
# del job one-shot, mantenendo lo stack realmente clone-and-run anche su volume DB pulito.

services:
  mariadb:
    image: mariadb:10.11
    environment:
      MYSQL_ROOT_PASSWORD: ${MYSQL_ROOT_PASSWORD:-root}
      MYSQL_DATABASE: ${DB_NAME:-film-api-db}
      MYSQL_USER: ${DB_USER:-cinebase}
      MYSQL_PASSWORD: ${DB_PASSWORD:-cinebase}
    volumes:
      - mariadb-data:/var/lib/mysql
    healthcheck:
      test: ["CMD-SHELL", "mariadb-admin ping -h 127.0.0.1 -uroot -p$$MYSQL_ROOT_PASSWORD --silent"]
      interval: 10s
      timeout: 5s
      retries: 12
      start_period: 25s

  mailpit:
    image: axllent/mailpit
    ports:
      - "${MAILPIT_UI_PORT:-8025}:8025"

  seeder:
    build:
      context: .
      dockerfile: backend/scripts/FilmApiSeeder/Dockerfile
    depends_on:
      mariadb:
        condition: service_healthy
      filmapi:
        condition: service_healthy
    environment:
      DB_HOST: ${DB_HOST:-mariadb}
      DB_PORT: "${DB_PORT:-3306}"
      DB_NAME: ${DB_NAME:-film-api-db}
      DB_USER: ${DB_USER:-cinebase}
      DB_PASSWORD: ${DB_PASSWORD:-cinebase}
      DB_USE_AUTODETECT: "${DB_USE_AUTODETECT:-false}"
      DB_SERVER_VERSION: ${DB_SERVER_VERSION:-10.11.0-mariadb}
      DB_STARTUP_MAX_RETRIES: "${DB_STARTUP_MAX_RETRIES:-10}"
      DB_STARTUP_RETRY_DELAY_SECONDS: "${DB_STARTUP_RETRY_DELAY_SECONDS:-3}"
      DEFAULT_TICKET_PRICE: ${DEFAULT_TICKET_PRICE:-8.50}
      SEED_SOURCE_MODE: ${SEED_SOURCE_MODE:-snapshot}
      SEED_SNAPSHOT_FILE: ${SEED_SNAPSHOT_FILE:-/app/data/catalog-snapshot.json}
      TMDB_BEARER_TOKEN: ${TMDB_BEARER_TOKEN:-}
    restart: "no"

  filmapi:
    build:
      context: .
      dockerfile: backend/FilmAPI/Dockerfile
    depends_on:
      mariadb:
        condition: service_healthy
      mailpit:
        condition: service_started
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ASPNETCORE_URLS: http://+:8080
      DB_HOST: ${DB_HOST:-mariadb}
      DB_PORT: "${DB_PORT:-3306}"
      DB_NAME: ${DB_NAME:-film-api-db}
      DB_USER: ${DB_USER:-cinebase}
      DB_PASSWORD: ${DB_PASSWORD:-cinebase}
      DB_USE_AUTODETECT: "${DB_USE_AUTODETECT:-false}"
      DB_SERVER_VERSION: ${DB_SERVER_VERSION:-10.11.0-mariadb}
      DB_STARTUP_MAX_RETRIES: "${DB_STARTUP_MAX_RETRIES:-10}"
      DB_STARTUP_RETRY_DELAY_SECONDS: "${DB_STARTUP_RETRY_DELAY_SECONDS:-3}"
      JWT_SECRET: ${JWT_SECRET:-CineBaseDockerLocalJwtSecret_2026_Minimum32Bytes!}
      JWT_ISSUER: ${JWT_ISSUER:-CineBaseAPI}
      JWT_AUDIENCE: ${JWT_AUDIENCE:-CineBaseWeb}
      ADMIN_SEED_EMAIL: ${ADMIN_SEED_EMAIL:-admin@cinebase.it}
      ADMIN_SEED_PASSWORD: ${ADMIN_SEED_PASSWORD:-Admin123!}
      DEFAULT_TICKET_PRICE: ${DEFAULT_TICKET_PRICE:-8.50}
      DEFAULT_COVER_IMAGE_PATH: ${DEFAULT_COVER_IMAGE_PATH:-/media/defaults/cover-default.jpg}
      FRONTEND_PUBLIC_BASE_URL: ${FRONTEND_PUBLIC_BASE_URL:-http://localhost:5001}
      CORS_ALLOWED_ORIGINS: ${CORS_ALLOWED_ORIGINS:-http://localhost:5001,http://127.0.0.1:5001}
      TICKET_VALIDATION_BASE_URL: ${TICKET_VALIDATION_BASE_URL:-/admin/biglietti/validazione}
      LOCAL_EMAIL_VERIFICATION_ENFORCED_SINCE_UTC: ${LOCAL_EMAIL_VERIFICATION_ENFORCED_SINCE_UTC:-2026-05-19T00:00:00Z}
      SMTP_HOST: ${SMTP_HOST:-mailpit}
      SMTP_PORT: ${SMTP_PORT:-1025}
      SMTP_USER: ${SMTP_USER:-mailpit}
      SMTP_PASSWORD: ${SMTP_PASSWORD:-mailpit}
      SMTP_FROM_EMAIL: ${SMTP_FROM_EMAIL:-noreply@cinebase.local}
      SMTP_FROM_NAME: ${SMTP_FROM_NAME:-CineBase}
      SMTP_REQUIRE_AUTH: ${SMTP_REQUIRE_AUTH:-false}
      SMTP_SECURE_SOCKET_OPTIONS: ${SMTP_SECURE_SOCKET_OPTIONS:-None}
      TMDB_BEARER_TOKEN: ${TMDB_BEARER_TOKEN:-}
    ports:
      - "${FILMAPI_PUBLIC_PORT:-5000}:8080"
    volumes:
      - media-uploads:/app/wwwroot/media/covers

  cinebase-web:
    build:
      context: .
      dockerfile: frontend/CineBase.Web/Dockerfile
    depends_on:
      filmapi:
        condition: service_healthy
      seeder:
        condition: service_completed_successfully
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ASPNETCORE_URLS: http://+:8080
      API_BASE_URL: ${API_BASE_URL:-http://localhost:5000/api}
      MEDIA_BASE_URL: ${MEDIA_BASE_URL:-http://localhost:5000/media}
      DEPLOYMENT_MODE: ${DEPLOYMENT_MODE:-direct-backend}
    ports:
      - "${CINEBASE_WEB_PUBLIC_PORT:-5001}:8080"

volumes:
  mariadb-data:
  media-uploads:
```

---

## 4. Vista d'insieme

Il file orchestra 5 servizi:

1. `mariadb`: database locale containerizzato e persistente.
2. `mailpit`: catcher SMTP/UI browser per email di sviluppo.
3. `filmapi`: backend pubblico locale su `http://localhost:5000`, auto-migrante e con readiness reale.
4. `seeder`: job one-shot che popola il catalogo snapshot/live dopo la readiness del backend.
5. `cinebase-web`: frontend pubblico locale su `http://localhost:5001`, con `runtime-config.js` generato dinamicamente.

In più definisce 2 volumi named:

- `mariadb-data`
- `media-uploads`

Il punto chiave del compose aggiornato non è solo “accendere 5 container”, ma farli partire nell'ordine giusto rispetto al codice reale oggi verificato dopo la FASE 6.

---

## 5. Perché il bootstrap reale parte ora da `filmapi`

Dopo la FASE 6 il backend fa davvero:

1. `Database.MigrateAsync()`
2. `DataSeeder.SeedAsync()`
3. readiness `200`

Questo significa che su un DB vuoto il primo servizio applicativo utile da accendere è proprio `filmapi`, non più il `seeder`.

Per questo il compose reale corrente usa quest'ordine:

1. `mariadb` diventa healthy
2. `filmapi` applica migrazioni + seed minimo (`DataSeeder`) e diventa healthy solo quando `/api/health/ready` risponde `200`
3. `seeder` parte dopo la readiness del backend e popola il catalogo snapshot/live
4. `cinebase-web` parte dopo il backend healthy e dopo il completamento del job one-shot

Questa non è una deviazione dal piano: è l'implementazione effettiva della strategia chiusa in FASE 0 e verificata in FASE 6.

---

## 6. Spiegazione passo passo

### 6.1 Commento iniziale del file

```yaml
# FASE 6: il backend è ora self-bootstrapping (`MigrateAsync()` + `DataSeeder`) e diventa
# healthy solo quando il probe `/api/health/ready` conferma DB raggiungibile e bootstrap completato.
```

Il commento in testa non è decorativo: documenta subito la decisione architetturale più importante del file dopo la FASE 6.

Serve a evitare che in futuro qualcuno interpreti l'ordine dei servizi come una scelta arbitraria.

---

### 6.2 Servizio `mariadb`

```yaml
  mariadb:
    image: mariadb:10.11
```

Qui viene scelto un container MariaDB dedicato allo stack locale.

- non usa il MariaDB host già presente sulla macchina;
- non richiede una porta `3306` libera sull'host;
- rende il bootstrap ripetibile con `docker compose down -v`.

La versione `10.11` è coerente con `DB_SERVER_VERSION=10.11.0-mariadb` usata dagli altri servizi.

---

### 6.3 Credenziali DB inline con fallback locali

```yaml
    environment:
      MYSQL_ROOT_PASSWORD: ${MYSQL_ROOT_PASSWORD:-root}
      MYSQL_DATABASE: ${DB_NAME:-film-api-db}
      MYSQL_USER: ${DB_USER:-cinebase}
      MYSQL_PASSWORD: ${DB_PASSWORD:-cinebase}
```

Qui il compose definisce già una baseline eseguibile senza `.env.docker`.

Il pattern `${VAR:-default}` significa:

- usa la variabile esterna se presente;
- altrimenti usa il valore locale di default.

Questo è utile in FASE 4 perché:

- la baseline è subito avviabile;
- dalla FASE 5 la `.env.docker.example` formalizza la stessa configurazione e `.env.docker` resta un override locale opzionale passato esplicitamente con `--env-file`;
- un override reale potrà essere introdotto dopo senza riscrivere il compose né creare divergenze tra interpolazione Compose e env runtime dei servizi.

---

### 6.4 Persistenza del database

```yaml
    volumes:
      - mariadb-data:/var/lib/mysql
```

Qui il DB non usa un bind mount locale ma un volume named Docker.

Questo soddisfa due obiettivi:

- simulare uno stack pulito e isolato dal filesystem di sviluppo;
- permettere persistenza tra restart ordinari dei container.

Quando si vuole davvero ripartire da zero, si usa invece:

```bash
docker compose down -v
```

---

### 6.5 Healthcheck di MariaDB

```yaml
    healthcheck:
      test: ["CMD-SHELL", "mariadb-admin ping -h 127.0.0.1 -uroot -p$$MYSQL_ROOT_PASSWORD --silent"]
```

Questo controllo serve a distinguere tra container “avviato” e database realmente pronto ad accettare connessioni.

Perché usare `$$MYSQL_ROOT_PASSWORD`?

- Compose deve lasciare il `$` al container;
- `$$` è l'escape corretto per evitare che la substitution avvenga troppo presto nel parsing YAML.

Gli altri parametri (`interval`, `timeout`, `retries`, `start_period`) danno al DB il tempo di inizializzarsi senza falsi negativi prematuri.

---

### 6.6 Servizio `mailpit`

```yaml
  mailpit:
    image: axllent/mailpit
    ports:
      - "${MAILPIT_UI_PORT:-8025}:8025"
```

`mailpit` entra già nella topologia locale per due motivi:

- rende visibile la UI browser delle email di sviluppo;
- fissa già il naming del servizio che il backend userà come host SMTP interno.

In FASE 4 viene esposta solo la UI HTTP su `8025`.

La porta SMTP `1025` resta interna alla rete Compose, perché il destinatario previsto è il backend containerizzato, non l'host locale.

---

### 6.7 Servizio `seeder`

```yaml
  seeder:
    build:
      context: .
      dockerfile: backend/scripts/FilmApiSeeder/Dockerfile
```

Qui il compose non usa un'immagine remota ma costruisce il seeder dal Dockerfile già creato in FASE 3.

Il `context: .` parte dalla root repository, in coerenza con il fatto che il progetto `FilmApiSeeder` ha una `ProjectReference` verso `FilmAPI`.

---

### 6.8 `depends_on` del seeder

```yaml
    depends_on:
      mariadb:
        condition: service_healthy
      filmapi:
        condition: service_healthy
```

Il seeder parte solo dopo che:

- il DB è davvero pronto;
- il backend ha completato migrazioni e seed minimo ed è `ready`.

Questo evita che il job catalogo lavori contro uno schema non ancora stabilizzato.

---

### 6.9 Env del seeder

```yaml
    environment:
      DB_HOST: mariadb
      DB_PORT: "3306"
      DB_USE_AUTODETECT: "false"
      DB_SERVER_VERSION: ${DB_SERVER_VERSION:-10.11.0-mariadb}
      SEED_SOURCE_MODE: ${SEED_SOURCE_MODE:-snapshot}
      SEED_SNAPSHOT_FILE: /app/data/catalog-snapshot.json
```

Questo blocco traduce nel compose le decisioni prese in FASE 0 e implementate in FASE 3.

Punti chiave:

- `DB_HOST=mariadb`: il seeder parla al servizio DB interno, non a `localhost`;
- `DB_USE_AUTODETECT=false`: niente autodetect prematuro del server DB dentro il container;
- `DB_STARTUP_MAX_RETRIES` e `DB_STARTUP_RETRY_DELAY_SECONDS`: gestiscono latenze iniziali del DB anche per il job one-shot;
- `SEED_SOURCE_MODE=snapshot`: default clone-and-run offline;
- `SEED_SNAPSHOT_FILE=/app/data/catalog-snapshot.json`: punta al file committato e incluso nell'immagine runtime.

`TMDB_BEARER_TOKEN` è presente ma opzionale: se assente, lo snapshot resta il default funzionante.

---

### 6.10 `restart: "no"`

```yaml
    restart: "no"
```

Questa istruzione rende il seeder un vero job one-shot.

- parte una volta;
- completa il lavoro;
- termina con `Exited (0)`;
- non viene rilanciato automaticamente all'infinito.

È il comportamento giusto per un seeding iniziale.

In più lascia aperta la possibilità di rilancio manuale, ad esempio:

```bash
docker compose run --rm seeder -- --reset-shows --force
```

---

### 6.11 Servizio `filmapi`

```yaml
  filmapi:
    build:
      context: .
      dockerfile: backend/FilmAPI/Dockerfile
```

Anche qui l'immagine viene costruita localmente dal Dockerfile di FASE 1.

L'obiettivo è avere nel compose lo stesso artefatto che si userà poi anche in scenari cloud, non un'esecuzione speciale fatta a parte per lo sviluppo.

---

### 6.12 `depends_on` del backend

```yaml
    depends_on:
      mariadb:
        condition: service_healthy
      seeder:
        condition: service_completed_successfully
      mailpit:
        condition: service_started
```

Questa è la parte più importante del file.

Il backend aspetta:

- DB healthy;
- mailpit almeno avviato.

Perché può partire prima del seeder?

- perché ora sa bootstrapparsi da solo su schema vuoto;
- perché l'healthcheck Docker usa `/api/health/ready`, non più la sola liveness;
- perché il `seeder` deve lavorare dopo che il backend ha già creato schema, admin, categorie e impostazioni minime.

---

### 6.13 Env del backend

```yaml
      ASPNETCORE_ENVIRONMENT: Development
      DB_HOST: mariadb
      DB_USE_AUTODETECT: "false"
      JWT_SECRET: ${JWT_SECRET:-CineBaseDockerLocalJwtSecret_2026_Minimum32Bytes!}
      FRONTEND_PUBLIC_BASE_URL: ${FRONTEND_PUBLIC_BASE_URL:-http://localhost:5001}
      CORS_ALLOWED_ORIGINS: ${CORS_ALLOWED_ORIGINS:-http://localhost:5001,http://127.0.0.1:5001}
```

Qui vengono fissate le env minime perché il backend parta davvero.

Le più importanti sono:

- `ASPNETCORE_ENVIRONMENT=Development`: necessario anche per il comportamento cookie locale su HTTP;
- `DB_*`: connessione al DB interno Compose;
- `DB_STARTUP_MAX_RETRIES` e `DB_STARTUP_RETRY_DELAY_SECONDS`: bootstrap backend robusto contro latenze DB;
- `JWT_SECRET`: obbligatoria per il fail-fast introdotto nelle iterazioni precedenti;
- `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS`: allineano i link generati dal backend e il CORS verso il frontend locale.

Le env SMTP puntano a `mailpit` e, dopo la FASE 6, sono realmente consumate dal backend con:

- `SMTP_REQUIRE_AUTH=false`;
- `SMTP_SECURE_SOCKET_OPTIONS=None`.

Questo rende verificabili registrazione e reset password senza account SMTP reale.

---

### 6.14 Porta pubblica e volume media del backend

```yaml
    ports:
      - "${FILMAPI_PUBLIC_PORT:-5000}:8080"
    volumes:
      - media-uploads:/app/wwwroot/media/covers
```

Qui succedono due cose diverse.

La prima è l'esposizione del backend:

- dentro il container ascolta su `8080`;
- sull'host viene pubblicato su `5000`.

La seconda è la persistenza delle cover caricate:

- senza volume, i file caricati a runtime sparirebbero al restart del container;
- con `media-uploads`, il filesystem dei media resta persistente tra restart normali del backend.

---

### 6.15 Servizio `cinebase-web`

```yaml
  cinebase-web:
    build:
      context: .
      dockerfile: frontend/CineBase.Web/Dockerfile
```

Il frontend usa il Dockerfile della FASE 2 e resta un servizio separato dal backend, coerente con la topologia `direct-backend` del progetto.

---

### 6.16 `depends_on` del frontend

```yaml
    depends_on:
      filmapi:
        condition: service_healthy
```

Il frontend aspetta che:

- `filmapi` sia healthy;
- `seeder` abbia completato con successo il popolamento catalogo.

Qui `healthy` significa che il probe Docker del backend su `/api/health/ready` sta rispondendo, quindi DB raggiungibile e bootstrap minimo completato.

---

### 6.17 Env del frontend

```yaml
    environment:
      API_BASE_URL: ${API_BASE_URL:-http://localhost:5000/api}
      MEDIA_BASE_URL: ${MEDIA_BASE_URL:-http://localhost:5000/media}
      DEPLOYMENT_MODE: ${DEPLOYMENT_MODE:-direct-backend}
```

Questo blocco non è più solo preparatorio: dopo la FASE 6 viene letto davvero da `frontend/CineBase.Web/Program.cs` per generare `/js/runtime-config.js` a runtime.

In pratica:

- il compose espone i nomi/env giusti;
- il frontend genera il JS runtime con `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode` coerenti con l'ambiente corrente.

Queste env hanno quindi effetto reale sia nello stack locale sia in futuri deploy ACA.

---

### 6.18 Porta pubblica del frontend

```yaml
    ports:
      - "${CINEBASE_WEB_PUBLIC_PORT:-5001}:8080"
```

Il frontend resta separato dal backend anche a livello porta:

- interno container: `8080`
- pubblico locale: `5001`

Questo è coerente con:

- il runtime-config frontend attuale;
- il CORS backend;
- la topologia locale documentata in FASE 0.

---

### 6.19 Volumi named finali

```yaml
volumes:
  mariadb-data:
  media-uploads:
```

Qui il file dichiara i due volumi minimi approvati dalla FASE 0.

Non ne sono stati aggiunti altri perché in questa fase non servono ancora:

- nessun volume per Data Protection;
- nessun bind mount del codice sorgente;
- nessuna share aggiuntiva per casi cloud-specific.

L'obiettivo della FASE 4 è bootstrap locale riproducibile, non ancora parità completa con ACA.

---

## 7. Topologia risultante

Schema logico dello stack locale dopo `docker compose up -d --build`:

```text
browser
  -> http://localhost:5001  (cinebase-web)
  -> http://localhost:5000  (filmapi)
  -> http://localhost:8025  (mailpit UI)

cinebase-web
  -> chiama filmapi su localhost:5000 dal browser

filmapi
  -> usa mariadb sulla rete Compose interna
  -> punta a mailpit come host SMTP interno

seeder
  -> usa mariadb sulla rete Compose interna
  -> popola il catalogo snapshot/live dopo la readiness del backend
```

L'assenza di `3306` pubblicata sull'host è voluta: riduce conflitti con setup locali già esistenti e forza lo stack a usare davvero il DB containerizzato.

---

## 8. Comandi operativi principali

Bootstrap completo:

```bash
docker compose up -d --build
```

Bootstrap minimale opzionale senza job `seeder`:

```bash
docker compose -f "docker-compose.yml" -f "docker-compose.no-seeder.yml" --env-file ".env.docker.example" up -d --build
```

Questa modalità è utile per debug bootstrap/auth/email/OAuth ed empty states. Su volume DB pulito il backend resta `ready`, ma `/api/films` può risultare vuoto perché il catalogo snapshot/live non viene popolato.

Stato servizi:

```bash
docker compose ps --all
```

Log del seeder:

```bash
docker compose logs --no-color seeder
```

Rilancio manuale del seeder:

```bash
docker compose run --rm seeder -- --reset-shows --force
```

Restart backend senza perdere DB/media:

```bash
docker compose restart filmapi
```

Distruzione completa con reset stato:

```bash
docker compose down -v
```

---

## 9. Verifiche pratiche eseguite sul compose aggiornato dopo FASE 6

Sul compose reale sono state verificate queste condizioni:

- `docker compose --env-file .env.docker.example config` valido;
- `docker compose --env-file .env.docker.example up -d --build` riuscito;
- `docker compose ps` con `mariadb` healthy, `filmapi` healthy, `cinebase-web` healthy/running e `mailpit` healthy; il `seeder` completa correttamente durante il bootstrap dello stack;
- `GET http://localhost:5000/api/health/ready` -> `200 OK`;
- `GET http://localhost:5001/healthz` -> `200 OK`;
- `GET http://localhost:5001/js/runtime-config.js` -> JS dinamico con `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode` coerenti col compose;
- `GET http://localhost:5000/api/auth/external/providers` -> lista vuota con OAuth non configurato nella baseline Docker;
- `GET http://localhost:5000/api/films` -> catalogo snapshot non vuoto;
- registrazione utente contro lo stack compose -> email di verifica catturata nella UI/API di `mailpit`.
- variante opzionale `docker-compose.no-seeder.yml` verificata con `docker compose -f docker-compose.yml -f docker-compose.no-seeder.yml --env-file .env.docker.example config` e con uno stack isolato: `GET /api/health/ready` -> `200 OK`, `GET /healthz` -> `200 OK`, `GET /api/films` -> `[]` su DB pulito.

---

## 10. Limiti residui dopo la FASE 6

Il compose aggiornato è realmente usabile e chiude i punti principali della FASE 6. I residui più naturali sono ora quelli della FASE 7:

1. manca ancora un report/script dedicato di smoke `clone-and-run` versionato come deliverable formale della FASE 7;
2. la persistenza upload/media va ancora coperta con una verifica esplicita e documentata di restart/reset stack;
3. gli smoke browser parametrizzati contro compose restano attività successive.

Questi limiti non invalidano il compose corrente: delimitano semplicemente il passaggio tra adattamento applicativo chiuso in FASE 6 e report/smoke formali della FASE 7.

---

## 11. Perché questo tutorial resta utile dopo la FASE 6

Questo tutorial resta utile perché documenta la fotografia reale del compose locale dopo il riallineamento FASE 6:

- cosa fa già oggi il compose;
- perché l'ordine `filmapi` -> `seeder` -> `cinebase-web` è coerente con il bootstrap applicativo reale;
- quali verifiche sono già state eseguite e quali restano ai deliverable della FASE 7.

---

## 12. Riassunto finale

Il `docker-compose.yml` root-level di CineBase è ora allineato al bootstrap container-aware introdotto in FASE 6 e rende lo stack locale avviabile in modo riproducibile senza dipendere dal MariaDB host.

Le scelte più importanti del file sono:

- `mariadb` isolato e non esposto sull'host;
- `seeder` one-shot snapshot-first;
- `filmapi` self-bootstrapping con readiness reale su `/api/health/ready`;
- `seeder` che parte solo dopo la readiness del backend;
- `cinebase-web` separato e pubblicato su `5001`;
- volumi `mariadb-data` e `media-uploads`;
- `mailpit` incluso e realmente usabile per i flussi email locali.

Il compose è quindi già utile per il requisito `clone-and-run` locale; i passi successivi non sono più adattamenti applicativi di base, ma il consolidamento di smoke/report formali previsto dalla FASE 7.
