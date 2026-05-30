# Tutorial FASE 6 - Modifiche codice e opzioni Docker Compose

Data: 2026-05-30
Stato: documento di razionale tecnico FASE 6, complementare a `TutorialDebugESviluppoContainerizzatoConVSCode.md` e `TutorialDockerComposeCineBase_PassoPasso.md`

---

## 1. Scopo

Questo tutorial non rispiega riga per riga il `docker-compose.yml`: quel livello di lettura resta il compito di `TutorialDockerComposeCineBase_PassoPasso.md`.

Non svolge nemmeno il ruolo di guida operativa principale per sviluppo e debug quotidiani: quel ruolo è ora coperto da `TutorialDebugESviluppoContainerizzatoConVSCode.md`.

Qui il focus è diverso:

- chiarire quali modifiche di codice hanno chiuso davvero la FASE 6;
- spiegare perché l'ordine dello stack è cambiato in `mariadb` -> `filmapi` -> `seeder` -> `cinebase-web`;
- spiegare il motivo tecnico delle varie modalità di lancio `docker compose`;
- chiarire la differenza tra `.env.docker.example`, `.env.docker` e i file `.env` host-based già presenti nel repository;
- chiarire il ruolo di `/api/health/live` rispetto a `/api/health/ready`.

---

## 2. Risultato pratico della FASE 6

Dopo la FASE 6 lo stack locale non è più soltanto “containerizzato”: è anche coerente con il codice reale che gira nei container.

In pratica oggi succede questo:

1. `filmapi` può partire su database vuoto, applicare le migrazioni e completare il seed minimo da solo.
2. Il backend risponde `ready` solo quando il bootstrap è davvero finito.
3. Il job `seeder` parte dopo la readiness del backend e popola il catalogo snapshot/live.
4. Il frontend parte dopo backend healthy e dopo il completamento del `seeder`.
5. `runtime-config.js` non è più hardcoded nel file statico: viene generato a runtime.
6. L'invio email locale verso `mailpit` è realmente compatibile con SMTP no-auth/plaintext.
7. I provider OAuth non configurati non compaiono più come disponibili.

---

## 3. Modifiche codice principali

## 3.1 Backend: bootstrap reale e readiness

File principali:

- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Data/DataSeeder.cs`

Le modifiche chiave sono queste:

- il caricamento di `.env` è best-effort: il backend usa un file solo se esiste davvero, altrimenti usa le env già presenti nel processo/container;
- sono stati introdotti `BackendStartupOptions` e `BackendBootstrapState` per separare configurazione e stato del bootstrap;
- all'avvio il backend esegue `Database.MigrateAsync()` -> `DataSeeder.SeedAsync()` con retry limitato e loggato;
- il fallback `EnsureCreatedAsync()` esiste solo per SQLite nei test, non per MariaDB dello stack Docker;
- sono presenti sia `GET /api/health/live` sia `GET /api/health/ready`, ma con semantiche diverse;
- `GET /api/health/ready` restituisce `200` solo quando bootstrap e connettività DB sono realmente a posto;
- `APP_SKIP_STARTUP_BOOTSTRAP=true` consente all'harness di test di saltare il bootstrap reale.

Effetto operativo: `filmapi` è diventato il primo servizio applicativo che ha senso far partire dopo `mariadb`.

In più `backend/FilmAPI/Data/DataSeeder.cs` ora salta `SeedDevDataAsync()` quando `DOTNET_RUNNING_IN_CONTAINER=true`, così il backend non sporca il catalogo prima del job `seeder`.

---

## 3.1.1 Ruolo di `/api/health/live`

`/api/health/live` e `/api/health/ready` non servono alla stessa cosa.

| Endpoint | Cosa misura | Controlla il DB? | Uso principale |
| --- | --- | --- | --- |
| `/api/health/live` | liveness minima del processo HTTP | No | diagnostica leggera e contratto di liveness |
| `/api/health/ready` | readiness reale del servizio | Sì | healthcheck Docker attuale e orchestrazione Compose |

In concreto:

- `GET /api/health/live` restituisce sempre `200 OK` quando l'app sta rispondendo HTTP;
- non legge `BackendBootstrapState` e non chiama `Database.CanConnectAsync()`;
- `GET /api/health/ready` restituisce `503` se il bootstrap non è marcato ready oppure se il DB non è raggiungibile;
- per questo, dalla FASE 6, il `HEALTHCHECK` del Dockerfile backend usa `ready` e non più `live`.

`/api/health/live` resta comunque utile perché separa il concetto di processo vivo dal concetto di servizio davvero pronto.

Nota importante sul comportamento attuale: nel bootstrap standard il backend esegue `BootstrapDatabaseAsync(...)` prima di `app.Run()`, quindi durante l'avvio normale non vedrai tipicamente una fase pubblica con `live=200` e `ready=503`. La distinzione resta però corretta e utile come contratto applicativo, soprattutto per test e per capire la differenza tra “processo su” e “servizio pronto con DB raggiungibile”.

---

## 3.2 Email locale realmente compatibile con `mailpit`

File principali:

- `backend/FilmAPI/Services/SmtpDeliverySettings.cs`
- `backend/FilmAPI/Services/EmailService.cs`
- `backend/FilmAPI/Services/AccountEmailService.cs`

Le modifiche chiave sono queste:

- parsing centralizzato delle env `SMTP_*`;
- supporto a `SMTP_REQUIRE_AUTH=false`;
- supporto a `SMTP_SECURE_SOCKET_OPTIONS=None`;
- mantenimento di default sicuri per ambienti reali quando le env non sono valorizzate.

Effetto operativo: la baseline Docker con `mailpit` funziona davvero per registrazione e verifica email, senza richiedere un relay SMTP reale.

---

## 3.3 Provider OAuth davvero opzionali

File principali:

- `backend/FilmAPI/Services/IExternalAuthProvider.cs`
- `backend/FilmAPI/Services/GoogleExternalAuthProvider.cs`
- `backend/FilmAPI/Services/MicrosoftExternalAuthProvider.cs`
- `backend/FilmAPI/Services/ExternalAuthService.cs`

Le modifiche chiave sono queste:

- ogni provider espone ora `IsConfigured`;
- valori placeholder tipo `<google_client_id>` o `<microsoft_client_id>` non vengono più trattati come configurazione valida;
- `/api/auth/external/providers` restituisce solo i provider realmente configurati.

Effetto operativo: la baseline Docker senza credenziali OAuth espone correttamente `[]` invece di fingere provider disponibili.

---

## 3.4 Seeder: retry DB e funzionamento env-only

File principali:

- `backend/scripts/FilmApiSeeder/Program.cs`
- `backend/scripts/FilmApiSeeder/README.md`

Le modifiche chiave sono queste:

- retry di connessione/migrazione DB con `DB_STARTUP_MAX_RETRIES` e `DB_STARTUP_RETRY_DELAY_SECONDS`;
- esecuzione compatibile con il container published, senza dipendere dalla root Git;
- mantenimento della modalità `snapshot` come default clone-and-run.

Effetto operativo: il job one-shot `seeder` tollera meglio le latenze iniziali del DB e resta riutilizzabile anche con `docker compose run --rm seeder ...`.

---

## 3.5 Frontend: `runtime-config.js` dinamico e probe dedicato

File principali:

- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`

Le modifiche chiave sono queste:

- `Program.cs` genera `/js/runtime-config.js` a runtime da `API_BASE_URL`, `MEDIA_BASE_URL` e `DEPLOYMENT_MODE`;
- il template statico resta nel repository, ma il contenuto finale servito al browser viene risolto a runtime;
- è stato aggiunto `GET /healthz` come probe leggero del container frontend.

Effetto operativo: il frontend non è più bloccato su URL hardcoded da sviluppo host-based e il Dockerfile può fare `HEALTHCHECK` su un endpoint esplicito.

---

## 3.6 Dockerfile, compose ed env riallineati al codice reale

File principali:

- `backend/FilmAPI/Dockerfile`
- `frontend/CineBase.Web/Dockerfile`
- `docker-compose.yml`
- `.env.docker.example`
- `backend/.env.example`

Le modifiche chiave sono queste:

- `backend/FilmAPI/Dockerfile` usa ora il probe `http://127.0.0.1:8080/api/health/ready`;
- `frontend/CineBase.Web/Dockerfile` usa ora `http://127.0.0.1:8080/healthz`;
- `docker-compose.yml` riflette l'ordine reale `mariadb` -> `filmapi` -> `seeder` -> `cinebase-web`;
- le env SMTP locale no-auth e retry DB sono propagate ai servizi che le consumano davvero;
- `.env.docker.example` documenta la baseline Docker committata e le opzioni di avvio consigliate.

---

## 4. Perché l'ordine del compose è cambiato

Prima della FASE 6 il backend non era ancora self-bootstrapping su schema vuoto, quindi il `seeder` doveva precederlo.

Dopo la FASE 6 la sequenza corretta è invece:

1. `mariadb` diventa healthy.
2. `filmapi` parte, applica migrazioni, esegue `DataSeeder` minimo e diventa healthy solo quando `/api/health/ready` risponde `200`.
3. `seeder` parte dopo la readiness del backend e popola il catalogo snapshot/live.
4. `cinebase-web` parte dopo backend healthy e dopo il completamento del job one-shot.

Questa non è una convenzione documentale: è la conseguenza diretta delle modifiche a `Program.cs`, `DataSeeder.cs`, `FilmApiSeeder/Program.cs` e ai due Dockerfile.

---

## 5. File env: chi fa cosa davvero

| File | Ruolo reale |
| --- | --- |
| `.env.docker.example` | baseline Docker committata, pensata per `docker compose --env-file ...` |
| `.env.docker` | override locale non tracciato, opzionale |
| `backend/.env.example` | template host-based per backend e seeder eseguiti fuori Docker |
| `backend/.env` | file locale host-based reale, letto dal backend solo se esiste |
| `frontend/CineBase.Web/.env` | file locale host-based del frontend fuori Docker |
| `docker-compose.yml` | ultimo fallback grazie ai `${VAR:-default}` inline |

La distinzione più importante è questa:

- `.env.docker.example` appartiene al percorso Docker/Compose;
- `backend/.env.example` e `backend/.env` appartengono al percorso host-based fuori Docker.

### 5.1 A cosa serve davvero `.env.docker.example`

`.env.docker.example` serve a due cose insieme:

1. documentare in un file committato la baseline Docker ufficiale del progetto;
2. fornire un file realmente usabile come input di Compose con `--env-file`.

Quindi non è solo un esempio teorico: è una baseline eseguibile.

Punto importante: Compose non carica automaticamente `.env.docker.example`.

Per usare proprio quel file, è necessario passarlo esplicitamente:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

Se invece viene eseguito solo:

```bash
docker compose up -d --build
```

allora Compose userà i fallback `${VAR:-default}` nel `docker-compose.yml`, non il contenuto di `.env.docker.example` come file caricato implicitamente.

### 5.2 Devo creare `.env.docker` a partire da `.env.docker.example`?

No: non è obbligatorio.

Nel percorso standard FASE 6 si può usare direttamente `.env.docker.example` senza creare nessun `.env.docker`.

Ha senso creare `.env.docker` solo quando serve un override locale, per esempio:

- token TMDB reale;
- credenziali SMTP reali;
- porte diverse;
- valori locali che non si vogliono committare.

Per crearlo esistono due modalità corrette:

1. copiare `.env.docker.example` in `.env.docker` e poi modificarlo;
2. creare un `.env.docker` minimale con solo le variabili da sovrascrivere.

Nel caso 2 il comando resta questo:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Il secondo file sovrascrive solo le variabili presenti al suo interno.

### 5.3 Relazione con `backend/.env.example` e `backend/.env`

`backend/.env.example` non è la baseline del compose.

Serve invece come template per il backend e per il seeder quando li esegui fuori Docker, ad esempio con `dotnet run` o in setup host-based.

La relazione pratica è questa:

- `backend/.env.example` documenta quali variabili servono in esecuzione host-based;
- `backend/.env` è il file reale locale che si può creare a partire da quel template;
- `backend/FilmAPI/Program.cs` carica best-effort un `.env` solo se trova davvero un file esistente;
- nello stack Docker standard non si fa affidamento su `backend/.env`, perché i container ricevono le variabili da Compose.

Quindi:

- per Docker standard: riferimento principale `.env.docker.example`;
- per run host-based backend/seeder: riferimento principale `backend/.env.example`.

### 5.4 Relazione con i file `.env` già presenti nel repository

I file `.env` e `.env.example` nella cartella `backend` non vengono "sostituiti" da `.env.docker.example`: servono a uno scenario diverso.

La regola semplice è:

- `backend/.env.example` -> esempio per esecuzioni fuori Docker;
- `backend/.env` -> configurazione reale locale fuori Docker;
- `.env.docker.example` -> baseline ufficiale per lo stack Compose;
- `.env.docker` -> eventuale override locale aggiuntivo per Compose.

### 5.5 Cosa rappresenta la baseline committata oggi

La baseline reale in `.env.docker.example` oggi rappresenta questo scenario:

- niente OAuth configurato;
- niente email reale;
- email locali instradate a `mailpit`;
- `SMTP_REQUIRE_AUTH=false`;
- `SMTP_SECURE_SOCKET_OPTIONS=None`;
- variabili Google e Microsoft lasciate vuote.

Quindi lo scenario standard out-of-the-box della FASE 6 è:

- stack avviabile;
- provider OAuth non esposti;
- email catturate localmente da `mailpit`, non inviate verso internet.

È il motivo per cui, nella baseline Docker verificata, `GET /api/auth/external/providers` restituisce `[]`.

Regola pratica:

- conviene usare `.env.docker.example` quando serve una baseline riproducibile e coerente con la documentazione;
- conviene non creare `.env.docker` se non esiste un override reale da applicare;
- `.env.docker` va riservato a override locali o segreti non committabili;
- `backend/.env` e `backend/.env.example` non vanno usati come baseline del compose, perché servono ai run host-based, non al bootstrap Docker standard.

---

## 6. Modalità operative `docker compose`

## 6.1 Scenari di avvio più comuni

Prima di guardare la tabella, il punto più importante è questo:

- non esistono comandi `docker compose` diversi “per OAuth” o “per email reale”;
- il meccanismo Compose resta lo stesso;
- quello che cambia è quali env passi ai servizi: sola baseline `.env.docker.example`, oppure baseline + override `.env.docker`;
- l'unica eccezione pratica aggiunta qui è la modalità opzionale senza `seeder`, che usa anche il file override `docker-compose.no-seeder.yml`.

| Scenario | OAuth | Email | File env consigliati | Comando |
| --- | --- | --- | --- | --- |
| Baseline locale standard | No | No, usa `mailpit` | `.env.docker.example` | `docker compose --env-file ".env.docker.example" up -d --build` |
| Modalità minimale no-seeder | No di default, ma combinabile con override | No, usa `mailpit` di default | `.env.docker.example` + `docker-compose.no-seeder.yml` | `docker compose -f "docker-compose.yml" -f "docker-compose.no-seeder.yml" --env-file ".env.docker.example" up -d --build` |
| Solo email reale | No | Sì | `.env.docker.example` + `.env.docker` | `docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build` |
| Solo OAuth | Sì | No, usa `mailpit` | `.env.docker.example` + `.env.docker` | `docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build` |
| OAuth + email reale | Sì | Sì | `.env.docker.example` + `.env.docker` | `docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build` |
| No-seeder + OAuth + email reale + TMDB admin import | Sì | Sì | `.env.docker.example` + `.env.docker` + `docker-compose.no-seeder.yml` | `docker compose -f "docker-compose.yml" -f "docker-compose.no-seeder.yml" --env-file ".env.docker.example" --env-file ".env.docker" up -d --build` |

Riassunto operativo:

- per lo stack locale standard senza integrazioni esterne, è sufficiente `.env.docker.example`;
- per abilitare OAuth e/o email reale, ha senso aggiungere `.env.docker` come override locale.

## 6.2 Scenario consigliato: senza OAuth e senza email reale

Questo è lo scenario più semplice e più verificato.

Comando:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

Cosa ottieni:

- backend, frontend, MariaDB, seeder e Mailpit avviati;
- nessun provider OAuth esposto;
- email locali catturate in `http://localhost:8025`;
- nessuna necessità di creare `.env.docker`.

Questo è il percorso da preferire per bootstrap, demo locali, smoke e troubleshooting iniziale.

### Variante opzionale: stack minimale senza `seeder`

Comando base:

```bash
docker compose -f "docker-compose.yml" -f "docker-compose.no-seeder.yml" --env-file ".env.docker.example" up -d --build
```

Questa modalità usa l'override `docker-compose.no-seeder.yml` e cambia solo due cose:

- il servizio `seeder` non viene incluso nello stack standard di avvio;
- `cinebase-web` non richiede più il completamento del job one-shot come dipendenza obbligatoria.

Cosa ottieni:

- `mariadb`, `mailpit`, `filmapi` e `cinebase-web` partono comunque;
- il backend continua a fare bootstrap minimo (`MigrateAsync()` + `DataSeeder` minimo);
- `GET /api/health/ready` e `GET /healthz` restano verdi;
- su database pulito `GET /api/films` può restituire `[]`, perché il catalogo snapshot/live non viene popolato.

Quando usarla:

- debug bootstrap del backend;
- test auth locale, OAuth ed email;
- verifica empty states del frontend;
- avvio rapido minimo senza catalogo realistico.

Quando non usarla:

- demo clone-and-run standard;
- verifica home/programmazione con catalogo già popolato;
- smoke che richiedono film, cinema e show snapshot.

Per combinarla con OAuth e/o email reale, il pattern resta lo stesso ma richiede anche `.env.docker`:

```bash
docker compose -f "docker-compose.yml" -f "docker-compose.no-seeder.yml" --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Se in un secondo momento serve popolare il catalogo, il job `seeder` può essere rilanciato con i comandi standard già documentati.

### Variante opzionale completa: no-seeder + OAuth + email reale + TMDB admin import

Questo scenario ha senso quando serve:

- evitare il popolamento automatico snapshot/live del job `seeder`;
- usare login OAuth reale;
- usare un relay SMTP reale;
- importare film da TMDB dall'interno dell'app come admin/power user.

Comando:

```bash
docker compose -f "docker-compose.yml" -f "docker-compose.no-seeder.yml" --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

In questo caso `.env.docker` deve contenere almeno:

```dotenv
GOOGLE_OAUTH_CLIENT_ID=...
GOOGLE_OAUTH_CLIENT_SECRET=...
# oppure le variabili Microsoft equivalenti

SMTP_HOST=...
SMTP_PORT=587
SMTP_USER=...
SMTP_PASSWORD=...
SMTP_FROM_EMAIL=...
SMTP_FROM_NAME=CineBase
SMTP_REQUIRE_AUTH=true
SMTP_SECURE_SOCKET_OPTIONS=StartTls

TMDB_BEARER_TOKEN=...
```

Cosa ottieni:

- il job `seeder` non popola automaticamente il catalogo snapshot/live;
- i provider OAuth vengono esposti solo se realmente configurati;
- le email vengono inviate tramite il provider SMTP reale configurato;
- gli endpoint admin TMDB del backend sono disponibili se `TMDB_BEARER_TOKEN` è presente;
- un admin o power user può cercare e importare film da TMDB dall'interno dell'app.

Punto importante: qui TMDB serve all'import manuale dall'app, non al seed iniziale del catalogo. Quindi su DB pulito si può partire con `/api/films` vuoto e costruire il catalogo dall'interfaccia admin invece di usare il job `seeder`.

Questo scenario è utile soprattutto per testare il backoffice e le integrazioni reali senza mischiare il bootstrap minimo con il popolamento automatico snapshot.

## 6.3 Avvio rapido con soli fallback inline

```bash
docker compose up -d --build
```

Quando ha senso usarlo:

- serve il percorso più rapido;
- sono sufficienti i default inline già presenti in `docker-compose.yml`;
- non si sta documentando un bootstrap riproducibile basato sulla baseline committata.

Nota: funziona perché il compose contiene già `${VAR:-default}` coerenti con la baseline locale.

---

## 6.4 Avvio esplicito dalla baseline committata

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

Quando ha senso usarlo:

- serve il percorso più riproducibile e documentabile;
- serve la certezza di usare esattamente la baseline committata;
- si vuole restare allineati ai test e alle verifiche già registrate per la FASE 6.

Questa è la modalità consigliata per tutorial, smoke e dimostrazioni locali.

È anche la modalità che rende esplicito che stai usando la baseline Docker committata, invece dei soli fallback inline del compose.

---

## 6.5 Scenario: senza OAuth ma con email reale

In questo scenario si mantiene il login locale classico, senza Google/Microsoft, ma si vuole che le email escano davvero verso un provider SMTP reale.

`.env.docker.example` resta la base, mentre `.env.docker` contiene solo gli override SMTP.

Esempio minimale di `.env.docker`:

```dotenv
SMTP_HOST=smtp.gmail.com
SMTP_PORT=587
SMTP_USER=account@example.com
SMTP_PASSWORD=app-password-o-secret
SMTP_FROM_EMAIL=account@example.com
SMTP_FROM_NAME=CineBase
SMTP_REQUIRE_AUTH=true
SMTP_SECURE_SOCKET_OPTIONS=StartTls

GOOGLE_OAUTH_CLIENT_ID=
GOOGLE_OAUTH_CLIENT_SECRET=
MICROSOFT_OAUTH_CLIENT_ID=
MICROSOFT_OAUTH_CLIENT_SECRET=
```

Comando:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Risultato atteso:

- nessun provider OAuth disponibile;
- il backend usa il relay SMTP reale configurato in override;
- `mailpit` può anche restare acceso come servizio del compose, ma non sarà più il destinatario effettivo delle email se `SMTP_HOST` punta altrove.

---

## 6.6 Scenario: con OAuth ma senza email reale

In questo scenario si vogliono abilitare Google e/o Microsoft, mantenendo però le email locali su `mailpit`.

Esempio `.env.docker` con solo Google:

```dotenv
GOOGLE_OAUTH_CLIENT_ID=google-client-id-locale
GOOGLE_OAUTH_CLIENT_SECRET=google-client-secret-locale
GOOGLE_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/google/callback

MICROSOFT_OAUTH_CLIENT_ID=
MICROSOFT_OAUTH_CLIENT_SECRET=
```

Esempio `.env.docker` con solo Microsoft:

```dotenv
MICROSOFT_OAUTH_CLIENT_ID=microsoft-client-id-locale
MICROSOFT_OAUTH_CLIENT_SECRET=microsoft-client-secret-locale
MICROSOFT_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/microsoft/callback
MICROSOFT_AUTHORITY=common
```

Comando:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Risultato atteso:

- `/api/auth/external/providers` espone solo i provider realmente configurati nel file override;
- le email restano su `mailpit`, perché le env SMTP della baseline non vengono cambiate.

Nello stesso `.env.docker` si possono configurare sia Google sia Microsoft: il backend esporrà entrambi solo se risultano completi e validi.

---

## 6.7 Scenario: con OAuth e con email reale

Questo è lo scenario più completo in locale: OAuth attivo e invio email verso un relay reale.

In pratica `.env.docker` conterrà sia gli override SMTP sia quelli OAuth.

Comando:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Risultato atteso:

- provider OAuth disponibili solo se configurati davvero;
- email inviate tramite il provider SMTP reale configurato;
- `mailpit` non è più il canale effettivo delle email, anche se il servizio compose resta presente.

---

## 6.8 Avvio con override locale non tracciato

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" up -d --build
```

Quando ha senso usarlo:

- si vuole partire dalla baseline committata ma cambiare alcune env locali;
- si vuole usare un token TMDB reale, un relay SMTP reale o porte diverse;
- si vogliono tenere i valori locali fuori dal repository.

Questa è la modalità giusta se `.env.docker` contiene solo differenze locali.

In altre parole: `.env.docker.example` resta la base, `.env.docker` aggiunge solo il delta locale.

---

## 6.9 Controllo della configurazione risolta prima dell'avvio

```bash
docker compose --env-file ".env.docker.example" config
```

Oppure, se hai override locali:

```bash
docker compose --env-file ".env.docker.example" --env-file ".env.docker" config
```

Quando ha senso usarlo:

- serve vedere la configurazione finale interpolata da Compose;
- serve verificare rapidamente porte, env e `depends_on` prima di fare `up`.

---

## 6.10 Verifica stato servizi

```bash
docker compose ps
```

Mostra lo stato corrente dei container attivi.

```bash
docker compose ps --all
```

Mostra anche i servizi one-shot terminati, quindi è il comando più utile per vedere `seeder` in `Exited (0)`.

---

## 6.11 Lettura log

```bash
docker compose logs -f filmapi seeder cinebase-web
```

Quando ha senso usarlo:

- si stanno indagando bootstrap backend, readiness o seed del catalogo;
- si vuole vedere in tempo reale se `filmapi` è diventato `ready` prima del job `seeder`.

---

## 6.12 Stop stack senza perdere i volumi

```bash
docker compose down
```

Quando ha senso usarlo:

- si vuole fermare lo stack ma conservare `mariadb-data` e `media-uploads`.

---

## 6.13 Reset completo dello stato persistente

```bash
docker compose down -v
```

Quando ha senso usarlo:

- si vuole ripartire da zero;
- si vogliono ricreare database e media persistenti;
- si sta simulando il percorso clone-and-run su volumi puliti.

---

## 6.14 Rilancio manuale del job `seeder`

```bash
docker compose run --rm seeder --reset-shows --force
```

Quando ha senso usarlo:

- si vuole rigenerare la programmazione senza distruggere tutto lo stack;
- si vuole testare manualmente il job one-shot fuori dal bootstrap iniziale.

Il comando riusa l'immagine del seeder e la stessa configurazione Docker già definita nel compose.

---

## 7. Cosa è stato verificato davvero

Le affermazioni sopra sono state allineate a verifiche già eseguite sullo stack reale:

- `dotnet build` riuscito;
- `dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore` con **577/577 PASS**;
- `docker compose --env-file .env.docker.example config` riuscito;
- `docker compose --env-file .env.docker.example up -d --build` riuscito;
- `docker compose ps` e `docker compose ps --all` con `mariadb`, `filmapi`, `cinebase-web`, `mailpit` healthy e `seeder` terminato con `Exited (0)`;
- `GET http://localhost:5000/api/health/ready` -> `200 OK`;
- `GET http://localhost:5001/healthz` -> `200 OK`;
- `GET http://localhost:5001/js/runtime-config.js` -> JS dinamico coerente con le env del compose;
- `GET http://localhost:5000/api/auth/external/providers` -> `[]` nella baseline senza OAuth;
- `GET http://localhost:5000/api/films` -> catalogo snapshot non vuoto;
- registrazione utente -> email di verifica catturata in `mailpit`.

---

## 8. Quando Consultare Questo Tutorial E Gli Altri

Questo documento serve quando occorre capire:

- quali file di codice sono cambiati in FASE 6;
- perché il backend è ora il perno del bootstrap;
- quale comando `docker compose` scegliere;
- come distinguere baseline committata e override locale.

`TutorialDebugESviluppoContainerizzatoConVSCode.md` è invece il riferimento corretto quando serve il workflow quotidiano completo con:

- `devcontainer`;
- task e launch VS Code;
- debug backend e frontend;
- runner Playwright containerizzato;
- smoke script FASE 7.

`TutorialDockerComposeCineBase_PassoPasso.md` resta invece il documento corretto quando serve:

- la lettura completa del `docker-compose.yml` blocco per blocco;
- il dettaglio dei singoli servizi, volumi, porte, `depends_on` e healthcheck.

I due documenti sono complementari, non alternativi.

---

## 9. Riassunto Operativo

Se serve il percorso standard più chiaro, oggi la sequenza consigliata è:

```bash
docker compose --env-file ".env.docker.example" up -d --build
docker compose ps --all
docker compose logs -f filmapi seeder cinebase-web
```

Se in un secondo momento servono credenziali o override locali, `.env.docker` va aggiunto come secondo `--env-file`.

Questa è la fotografia reale dello stack CineBase dopo la chiusura della FASE 6.
