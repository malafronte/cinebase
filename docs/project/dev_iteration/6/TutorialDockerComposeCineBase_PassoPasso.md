# Tutorial Docker Compose CineBase - FASE 4 passo passo

Data: 2026-05-29
Stato: documento di supporto alla **FASE 4 - docker-compose.yml e orchestrazione locale completa**

---

## 1. Scopo

Spiegare in modo operativo e blocco per blocco il `docker-compose.yml` locale di CineBase, così da chiarire:

- perché lo stack usa 5 servizi distinti;
- perché MariaDB non viene esposto sull'host;
- perché il bootstrap reale attuale parte da `seeder` prima di `filmapi`;
- come funzionano volumi, porte, healthcheck e variabili di default;
- quali limiti restano ancora esplicitamente rinviati alla FASE 6.

---

## 2. File coinvolti

- `docker-compose.yml`
- `backend/FilmAPI/Dockerfile`
- `frontend/CineBase.Web/Dockerfile`
- `backend/scripts/FilmApiSeeder/Dockerfile`
- `backend/FilmAPI/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
- `backend/FilmAPI/Services/EmailService.cs`
- `backend/FilmAPI/Services/AccountEmailService.cs`

Il compose non vive da solo: orchestri i tre container applicativi già creati nelle FASI 1-3, ma il suo ordine di bootstrap dipende anche dai limiti reali ancora presenti nel codice applicativo.

---

## 3. `docker-compose.yml` completo

```yaml
# FASE 4 baseline locale: finché la FASE 6 non introduce bootstrap auto-migrante nel backend,
# il seeder inizializza schema e catalogo prima dell'avvio di FilmAPI su volume DB pulito.
# Mailpit è già orchestrato nella topologia locale, ma l'invio SMTP end-to-end resta limitato
# dal codice attuale che richiede auth + STARTTLS lato backend.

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
    environment:
      DB_HOST: mariadb
      DB_PORT: "3306"
      DB_NAME: ${DB_NAME:-film-api-db}
      DB_USER: ${DB_USER:-cinebase}
      DB_PASSWORD: ${DB_PASSWORD:-cinebase}
      DB_USE_AUTODETECT: "false"
      DB_SERVER_VERSION: ${DB_SERVER_VERSION:-10.11.0-mariadb}
      DEFAULT_TICKET_PRICE: ${DEFAULT_TICKET_PRICE:-8.50}
      SEED_SOURCE_MODE: ${SEED_SOURCE_MODE:-snapshot}
      SEED_SNAPSHOT_FILE: /app/data/catalog-snapshot.json
      TMDB_BEARER_TOKEN: ${TMDB_BEARER_TOKEN:-}
    restart: "no"

  filmapi:
    build:
      context: .
      dockerfile: backend/FilmAPI/Dockerfile
    depends_on:
      mariadb:
        condition: service_healthy
      seeder:
        condition: service_completed_successfully
      mailpit:
        condition: service_started
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ASPNETCORE_URLS: http://+:8080
      DB_HOST: mariadb
      DB_PORT: "3306"
      DB_NAME: ${DB_NAME:-film-api-db}
      DB_USER: ${DB_USER:-cinebase}
      DB_PASSWORD: ${DB_PASSWORD:-cinebase}
      DB_USE_AUTODETECT: "false"
      DB_SERVER_VERSION: ${DB_SERVER_VERSION:-10.11.0-mariadb}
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
3. `seeder`: job one-shot che crea schema e catalogo snapshot.
4. `filmapi`: backend pubblico locale su `http://localhost:5000`.
5. `cinebase-web`: frontend pubblico locale su `http://localhost:5001`.

In più definisce 2 volumi named:

- `mariadb-data`
- `media-uploads`

Il punto chiave della FASE 4 non è solo “accendere 5 container”, ma farli partire nell'ordine giusto rispetto al codice reale oggi esistente.

---

## 5. Perché il bootstrap reale parte da `seeder`

Nel piano ideale della iterazione 6 il backend dovrebbe fare:

1. `Database.MigrateAsync()`
2. `DataSeeder.SeedAsync()`
3. readiness `200`

Ma oggi `backend/FilmAPI/Program.cs` non fa ancora `MigrateAsync()` all'avvio.

Questo significa che su un DB vuoto il backend non può ancora essere il primo servizio applicativo utile da accendere.

Per questo il compose reale della FASE 4 usa invece quest'ordine:

1. `mariadb` diventa healthy
2. `seeder` applica migrazioni e popola il catalogo snapshot
3. `filmapi` parte contro un DB già inizializzato
4. `cinebase-web` parte dopo l'healthcheck `live` del backend

Questa non è una deviazione nascosta dal piano: è l'adattamento esplicito al codice pre-FASE 6.

---

## 6. Spiegazione passo passo

### 6.1 Commento iniziale del file

```yaml
# FASE 4 baseline locale: finché la FASE 6 non introduce bootstrap auto-migrante nel backend,
# il seeder inizializza schema e catalogo prima dell'avvio di FilmAPI su volume DB pulito.
```

Il commento in testa non è decorativo: documenta subito la decisione architetturale più importante del file.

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
```

Il seeder parte solo dopo che il DB è davvero pronto.

Questo è importante perché il seeder applica le migrazioni all'inizio della sua esecuzione e un DB ancora non pronto renderebbe fragile il bootstrap.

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
- seeder completato con successo;
- mailpit almeno avviato.

Perché non parte prima del seeder?

- perché oggi non sa ancora bootstrapparsi da solo su schema vuoto;
- perché l'endpoint disponibile è solo `/api/health/live`, non una vera readiness DB-backed;
- perché il compose FASE 4 deve funzionare sul codice reale attuale, non su quello atteso dopo la FASE 6.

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
- `JWT_SECRET`: obbligatoria per il fail-fast introdotto nelle iterazioni precedenti;
- `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS`: allineano i link generati dal backend e il CORS verso il frontend locale.

Le env SMTP puntano già a `mailpit`, ma qui c'è un limite importante: il backend oggi richiede ancora auth SMTP + `StartTls`, quindi il wiring compose è pronto ma il flusso email completo resta materia della FASE 6.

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

Il frontend aspetta che `filmapi` sia healthy.

Qui `healthy` significa che il probe Docker del backend su `/api/health/live` sta rispondendo, non che esista già una readiness completa con DB verificato. Anche questo aspetto verrà raffinato in FASE 6.

---

### 6.17 Env del frontend

```yaml
    environment:
      API_BASE_URL: ${API_BASE_URL:-http://localhost:5000/api}
      MEDIA_BASE_URL: ${MEDIA_BASE_URL:-http://localhost:5000/media}
      DEPLOYMENT_MODE: ${DEPLOYMENT_MODE:-direct-backend}
```

Questo blocco prepara il terreno alla FASE 6, ma oggi non viene ancora letto dinamicamente da `Program.cs`.

In pratica:

- il compose espone già i nomi/env giusti per il futuro;
- il frontend attuale continua però a usare `wwwroot/js/runtime-config.js` statico, già hardcoded su `localhost:5000`.

Quindi queste env non sono inutili, ma oggi hanno soprattutto valore di coerenza documentale e di stabilizzazione del naming futuro.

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
  -> inizializza schema + catalogo prima del backend
```

L'assenza di `3306` pubblicata sull'host è voluta: riduce conflitti con setup locali già esistenti e forza lo stack a usare davvero il DB containerizzato.

---

## 8. Comandi operativi principali

Bootstrap completo:

```bash
docker compose up -d --build
```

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

## 9. Verifiche pratiche eseguite in FASE 4

Sul compose reale sono state verificate queste condizioni:

- `docker compose config` valido;
- `docker compose up -d --build` riuscito;
- `docker compose ps --all` con `mariadb` healthy, `filmapi` healthy, `cinebase-web` healthy/running, `mailpit` running e `seeder` `Exited (0)`;
- `GET http://localhost:5000/api/health/live` -> `200 OK`;
- `GET http://localhost:5001/` -> `200 OK`;
- `GET http://localhost:5001/programmazione` -> `200 OK`;
- `GET http://localhost:8025/` -> `200 OK`;
- `GET http://localhost:5000/api/films?pageSize=1` -> catalogo non vuoto con `totalCount=50`;
- login admin `admin@cinebase.it` / `Admin123!` riuscito;
- `docker compose restart filmapi` con dati ancora presenti;
- `docker compose down -v && docker compose up -d --build` riuscito con ricreazione coerente.

---

## 10. Limiti residui della FASE 4

Il compose creato è realmente usabile, ma non chiude ancora alcuni punti esplicitamente rinviati alla FASE 6:

1. `filmapi` non esegue ancora `MigrateAsync()` all'avvio.
2. Non esiste ancora `/api/health/ready`.
3. Il frontend non genera ancora `runtime-config.js` dinamicamente da env.
4. `EmailService` e `AccountEmailService` richiedono ancora auth SMTP + `StartTls`, quindi `mailpit` è già nella topologia ma non è ancora il percorso email end-to-end completo.

Questi limiti non invalidano la FASE 4: spiegano perché l'orchestrazione reale usa `seeder` prima del backend e perché la parte email resta solo cablata, non ancora pienamente sfruttabile.

---

## 11. Perché questo tutorial è utile anche dopo la FASE 6

Quando la FASE 6 introdurrà:

- bootstrap backend auto-migrante;
- readiness DB-backed;
- `runtime-config.js` dinamico;
- SMTP locale no-auth;

probabilmente cambierà l'ordine di bootstrap e alcune env diventeranno davvero attive lato frontend.

Ma questo tutorial resterà utile perché documenta la fotografia reale della FASE 4:

- cosa fa già oggi il compose;
- cosa è stato volutamente preparato ma non ancora sfruttato;
- perché alcune scelte che sembrano “strane” sono in realtà conseguenza diretta del codice applicativo attuale.

---

## 12. Riassunto finale

La FASE 4 ha introdotto un `docker-compose.yml` root-level che rende CineBase avviabile in locale con stack completo e riproducibile, senza dipendere dal MariaDB host.

Le scelte più importanti del file sono:

- `mariadb` isolato e non esposto sull'host;
- `seeder` one-shot snapshot-first;
- `filmapi` che parte solo dopo il completamento del seeder;
- `cinebase-web` separato e pubblicato su `5001`;
- volumi `mariadb-data` e `media-uploads`;
- `mailpit` già incluso nella topologia locale.

Il compose è quindi già utile per il requisito `clone-and-run`, ma documenta anche con trasparenza i limiti residui che verranno chiusi nella FASE 6.
