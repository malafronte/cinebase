# FilmApiSeeder

`FilmApiSeeder` è un progetto console standalone pensato per inizializzare rapidamente un ambiente `CineBase` con dati realistici e credibili, senza dover inserire manualmente film, cinema, sale e programmazione.

Il progetto riusa i model e `FilmDbContext` di `FilmAPI`, quindi scrive dati coerenti con lo schema reale dell'applicazione e con gli endpoint usati dal frontend.

## Cosa fa

- Popola il database con un catalogo di almeno 50 film.
- Crea o aggiorna registi, categorie, cinema, sale e posti.
- Genera show realistici su un arco di giorni configurabile (default: 28).
- Riserva una quota di film come `InArrivo`, con data di rilascio futura e senza show associati.
- Supporta due sorgenti dati per il catalogo film: `snapshot` offline e `live` via TMDB.
- Offre modalità distruttive (reset parziale/completo) e non distruttive (append programmazione).
- Accetta una data di partenza personalizzata per tutte le modalità.
- Tutte le modalità sono lanciabili come job ACA senza redeploy del container.

## Modalità operative

### 1. Seed standard (default, nessun flag)

Comportamento idempotente: aggiunge categorie, film, registi, cinema, sale e posti mancanti; aggiorna quelli esistenti. Genera show per 28 giorni a partire da oggi.

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj
```

### 2. Reset programmazione (`--reset-shows --force`)

Elimina show, ordini, biglietti, rimborsi e dati ticketing collegati, poi rigenera la programmazione. **Preserva** film, registi, cinema, sale, posti, categorie, utenti e dati auth.

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force
```

### 3. Reset completo (`--reset-all --force`)

Come `--reset-shows` + elimina anche film, registi, cinema, sale e posti. **Preserva** utenti, refresh token, dati auth, `PlatformSettings` e `Categorie`. Nullifica `CinemaPreferitoId` sugli utenti prima di eliminare i cinema per evitare violazioni FK.

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force
```

### 4. Append non distruttivo (`--append-schedule`)

Aggiunge nuova programmazione **senza cancellare alcun dato esistente**. Pensata per ambienti dimostrativi in produzione dove ci sono già acquisti e utenti reali.

- **Non richiede `--force`** (è sempre non distruttivo).
- Mutuamente esclusivo con `--reset-shows`, `--reset-all` e `--refresh-snapshot`.
- Per il resto, upserta idempotentemente reference data (categorie, cinema, sale, film) come la modalità default.

**Ciclo di vita dei film in append mode:**

1. **Graduation**: i film `InArrivo` con `DataRilascio <= startDate` vengono promossi a `InCartellone` e ricevono show nel nuovo intervallo di date. La loro esclusione da future selezioni `InArrivo` è garantita dal fatto che ora hanno show attivi (`filmsWithActiveShows`), non dal valore di `DataRilascio`.
2. **Selezione nuovi InArrivo**: `PrepareComingSoonFilmsAsync` sceglie fino a 8 nuovi film `InArrivo` tra quelli eleggibili (no show attivi, no `DataRilascio = MinValue`, no biglietti/ordini). I candidati provengono dai film dello snapshot non ancora ciclati.
3. **Esaurimento riserva offline**: quando tutti i film dello snapshot sono stati ciclati (hanno già avuto show), la riserva si esaurisce.
4. **Arricchimento TMDB**: se `TMDB_BEARER_TOKEN` è disponibile, il seeder recupera nuovi film da TMDB tramite discovery per genere (`region=IT`), filtrando i titoli non latini (`IsLatinTitle`) e li aggiunge come `InArrivo` con date di rilascio scaglionate.
5. **Warning senza TMDB**: se il token non è disponibile, il seeder avvisa che la riserva è esaurita e non può aggiungere nuovi film `InArrivo`. L'append della programmazione prosegue comunque.

```bash
# Auto-detect: trova l'ultimo show esistente e parte dal giorno dopo (default 28 giorni)
dotnet run -- --append-schedule

# 4 settimane esplicite
dotnet run -- --append-schedule --weeks 4

# Da data specifica per 30 giorni
dotnet run -- --append-schedule --start-date 2026-08-01 --days 30

# Con TMDB per arricchimento automatico quando la riserva è esaurita
TMDB_BEARER_TOKEN=<token> dotnet run -- --append-schedule --weeks 3
```

**Logica auto-detect**: se `--start-date` non è specificato, il seeder esegue `SELECT MAX(StartAtUtc) FROM Shows`, converte nel fuso Roma (`Europe/Rome`) e imposta la data di partenza al giorno successivo. Se non esiste alcuno show nel database, usa la data odierna.

### 5. Refresh snapshot offline (`--refresh-snapshot`)

Richiede `TMDB_BEARER_TOKEN`. Rigenera `catalog-snapshot.json` e riscarica i poster offline. **Non tocca il database** — esce subito dopo aver scritto i file.

```bash
TMDB_BEARER_TOKEN=<token> dotnet run -- --refresh-snapshot
```

- Scarica poster, trailer e metadati per i primi 50 `MovieTarget` da TMDB.
- Ogni film deve avere un poster scaricabile e un trailer YouTube — altrimenti fallisce.
- I poster vengono salvati in `backend/FilmAPI/wwwroot/media/posters/snapshot/`.
- Lo snapshot JSON viene scritto in `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`.

### 6. Seed da data personalizzata (`--start-date`)

Specifica una data di partenza arbitraria per la generazione degli show. **Funziona con tutte le modalità** (default, `--reset-shows`, `--reset-all`, `--append-schedule`).

```bash
# Reset completo con programmazione da luglio per 14 giorni
dotnet run -- --reset-all --force --start-date 2026-07-01 --days 14

# Stesso risultato usando --weeks
dotnet run -- --reset-all --force --start-date 2026-07-01 --weeks 2

# Seed standard da data specifica (senza reset)
dotnet run -- --start-date 2026-09-01 --days 21
```

Se non specificato, il default è la data odierna (`DateTime.Today` in fuso locale). In `PrepareComingSoonFilmsAsync`, la stessa data viene usata come riferimento per calcolare le `DataRilascio` dei film "in arrivo".

### 7. Controllo durata (`--days` / `--weeks`)

Controlla quanti giorni di programmazione generare. Default: 28 giorni. `--days` e `--weeks` sono mutuamente esclusivi.

```bash
# 14 giorni
dotnet run -- --days 14

# 6 settimane (42 giorni)
dotnet run -- --weeks 6
```

## Riepilogo opzioni CLI

| Flag | Argomento | Default | Descrizione |
|---|---|---|---|
| `--help`, `-h`, `/?` | — | — | Mostra l'help. |
| `--reset-shows` | — | — | Elimina show e ticketing, preserva reference data. |
| `--reset-all` | — | — | Elimina tutto tranne utenti/auth, poi riseeda. |
| `--append-schedule` | — | — | Aggiunge programmazione senza eliminare dati. |
| `--start-date` | `YYYY-MM-DD` | oggi | Data di partenza per la generazione show. |
| `--days` | `N` | 28 | Giorni di programmazione. |
| `--weeks` | `N` | — | Settimane di programmazione (shortcut per `--days N*7`). |
| `--refresh-snapshot` | — | — | Rigenera catalogo offline e poster (non tocca il DB). |
| `--force` | — | — | Conferma obbligatoria per `--reset-shows` e `--reset-all`. |

### Vincoli di combinazione

- `--reset-shows` e `--reset-all` non possono coesistere.
- `--append-schedule` non può coesistere con `--reset-shows`, `--reset-all` o `--refresh-snapshot`.
- `--refresh-snapshot` non può coesistere con `--reset-shows`, `--reset-all` o `--append-schedule`.
- `--days` e `--weeks` non possono coesistere.
- `--reset-shows` e `--reset-all` richiedono `--force`.

## Sorgenti dati catalogo

### `SEED_SOURCE_MODE=snapshot` (default)

- Non richiede `TMDB_BEARER_TOKEN`.
- Legge il dataset committato in `data/catalog-snapshot.json`.
- Usa `posterFullUrl` locali sotto `/media/posters/snapshot/...` e `trailerUrl` reali già congelati nello snapshot.
- Pensata per il bootstrap containerizzato `clone-and-run`.

### `SEED_SOURCE_MODE=live`

- Usa TMDB per recuperare catalogo, registi, trailer e poster.
- Richiede `TMDB_BEARER_TOKEN` valorizzato.
- Se i `MovieTarget` non bastano a raggiungere 50 film, esegue discovery per genere come fallback.
- Utile come refresh opzionale o arricchimento dati fuori dal bootstrap base.

## Variabili d'ambiente

Il seeder prova a leggere un file `.env` in modo best-effort. Se non trova alcun file, usa le variabili d'ambiente già presenti nel processo.

Percorsi `.env` provati automaticamente:

1. `SEED_ENV_FILE`, se valorizzata
2. `backend/.env` dalla directory corrente
3. `.env` dalla directory corrente
4. `../../.env` dalla directory corrente
5. `.env` accanto al publish output

Una variabile già presente nell'ambiente **non** viene sovrascritta dal file `.env`.

| Variabile | Default | Descrizione |
|---|---|---|
| `SEED_SOURCE_MODE` | `snapshot` | `snapshot` o `live`. |
| `SEED_SNAPSHOT_FILE` | auto | Percorso opzionale del file JSON snapshot. |
| `TMDB_BEARER_TOKEN` | — | Obbligatoria solo con `SEED_SOURCE_MODE=live` o `--refresh-snapshot`. |
| `DB_HOST` | `localhost` | Host database MariaDB. |
| `DB_PORT` | `3306` | Porta database. |
| `DB_NAME` | `film-api-db` | Nome database. |
| `DB_USER` | `root` | Utente database. |
| `DB_PASSWORD` | `root` | Password database. |
| `DB_USE_AUTODETECT` | `true` | Auto-detect versione server MariaDB. |
| `DB_SERVER_VERSION` | `10.11.0-mariadb` | Usata quando `DB_USE_AUTODETECT=false`. |
| `DB_STARTUP_MAX_RETRIES` | `10` | Tentativi massimi di connessione/migrazione DB. |
| `DB_STARTUP_RETRY_DELAY_SECONDS` | `3` | Secondi di attesa tra i tentativi. |
| `DEFAULT_TICKET_PRICE` | `8.50` | Prezzo base fallback per gli show generati. |
| `SHOW_PRESHOW_MINUTES` | `15` | Minuti pre-show (pubblicità/trailer) prima del film. |
| `SHOW_INTERVAL_MINUTES` | `15` | Minuti di intervallo (pausa tra primo e secondo tempo). |
| `SHOW_TURNAROUND_MINUTES` | `30` | Minuti di buffer pulizia sala tra show successivi. |

### Esempio `.env` per snapshot locale

```env
SEED_SOURCE_MODE=snapshot
DB_HOST=localhost
DB_PORT=3306
DB_NAME=film-api-db
DB_USER=root
DB_PASSWORD=root
DB_USE_AUTODETECT=true
DB_SERVER_VERSION=10.11.0-mariadb
DEFAULT_TICKET_PRICE=8.50
DB_STARTUP_MAX_RETRIES=10
DB_STARTUP_RETRY_DELAY_SECONDS=3
```

### Esempio `.env` per live TMDB

```env
SEED_SOURCE_MODE=live
TMDB_BEARER_TOKEN=<tmdb_bearer_token>
DB_HOST=localhost
DB_PORT=3306
DB_NAME=film-api-db
DB_USER=root
DB_PASSWORD=root
DB_USE_AUTODETECT=true
DB_SERVER_VERSION=10.11.0-mariadb
DEFAULT_TICKET_PRICE=8.50
DB_STARTUP_MAX_RETRIES=10
DB_STARTUP_RETRY_DELAY_SECONDS=3
```

## Esecuzione con docker compose

Il seeder è disponibile come servizio `seeder` nel `docker-compose.yml`. Può essere eseguito in modalità one-shot con argomenti personalizzati tramite `docker compose run`.

```bash
# Seed standard (default, popola catalogo e 28 giorni di show)
docker compose --env-file ".env.docker.example" up -d --build

# Eseguire il seeder manualmente con reset completo
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force

# Append 3 settimane non distruttivo (auto-detect ultimo show)
docker compose --env-file ".env.docker.example" run --rm seeder --append-schedule --weeks 3

# Append da data specifica con TMDB per arricchimento
docker compose --env-file ".env.docker.example" --env-file ".env.docker" run --rm seeder --append-schedule --start-date 2026-08-01 --weeks 4

# Reset completo da data specifica
docker compose --env-file ".env.docker.example" run --rm seeder --reset-all --force --start-date 2026-07-01 --days 14

# Refresh snapshot offline (richiede TMDB_BEARER_TOKEN in .env.docker)
docker compose --env-file ".env.docker.example" --env-file ".env.docker" run --rm seeder --refresh-snapshot
```

## Esecuzione su Azure Container Apps (job)

Il seeder è deployato come ACA job (`filmapi-seeder`) con `triggerType: Manual`. Tutti i flag CLI sono passabili come args al momento dell'esecuzione, **senza bisogno di redeploy del container**.

```powershell
$RG = "rg-cinebase-aca"

# Append 4 settimane non distruttivo
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--append-schedule"

# Append 6 settimane da data specifica
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--append-schedule --start-date 2026-08-01 --weeks 6"

# Reset completo da data specifica
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-all --force --start-date 2026-07-01 --days 14"

# Solo reset programmazione
az containerapp job start --name filmapi-seeder --resource-group $RG --args "--reset-shows --force"

# Monitora esecuzione
az containerapp job execution list --name filmapi-seeder --resource-group $RG -o table
```

## Cosa viene generato

Output tipico di una run completa:

| Entità | Quantità | Note |
|---|---|---|
| `Categorie` | 12 | Drammatico, Commedia, Azione, ecc. — solo se mancanti. |
| `Registi` | 50+ | Uno per film, con nazionalità da TMDB o snapshot. |
| `Film` | ≥50 | Da `MovieTargets` + fallback discovery. |
| `FilmCategorie` | 2-4 per film | Join categorizzati. |
| `Cinema` | 20 | Città italiane (Roma, Milano, Napoli, ...). |
| `Sale` | 74+ | 3-6 per cinema (2D, 3D, XL, ISENSE). |
| `SalaPosti` | migliaia | Layout per tipologia sala con settori e accessibilità. |
| `Show` | ~9000+ | 20 cinema × 3-5 sale × 28 giorni × scheduling dinamico (variabile in base alla durata film). |
| `ShowSeatPrice` | 4 per show | Platea, Galleria, Vip (+20%), Access (-20%). |

### Dettaglio generazione show

- **Scheduling dinamico basato sulla durata reale del film**: ogni show occupa `durata_film + SHOW_PRESHOW_MINUTES + SHOW_INTERVAL_MINUTES` minuti, con un buffer di pulizia sala (`SHOW_TURNAROUND_MINUTES`) tra show successivi. Gli slot non sono più fissi (3/4 al giorno), ma calcolati iterativamente: un film da 90 min occupa ~150 min lordi, un film da 180 min ne occupa ~240.
- Il loop usa `DateTime` (non `TimeOnly`) sull'intervallo `[apertura_sala, 23:59]` per evitare wrap-around di mezzanotte.
- **Giorni feriali**: apertura sala alle 10:00; **weekend (ven-dom)**: apertura alle 9:30.
- Assegnazione film deterministica pseudo-casuale con preferenza per categorie adatte alla sala (es. Azione/Fantascienza per sale 3D/XL/ISENSE).
- Date e orari in UTC convertiti dal fuso Roma (`Europe/Rome` / `W. Europe Standard Time`).
- Ogni show memorizza `DurataMinutiSnapshot` (la durata TMDB reale del film) a fini di consultazione; la durata lorda di pianificazione non viene persistita.
- Gli show per film `InArrivo` vengono creati con `IsPublished = false` e `PublishAtUtc = DataRilascio`; il `CatalogLifecycleService` del backend li auto-pubblica alla data di rilascio.

### Film "In arrivo"

- Fino a 8 film con `Stato = InArrivo`, `DataRilascio` futura (da +2 a +14 giorni).
- I film con show già protetti da biglietti, ordini o cancellazioni sono esclusi dalla selezione.
- I film che hanno già avuto show in cartellone (`DataRilascio = MinValue` o show attivi presenti) sono esclusi.
- In **append mode**: i film `InArrivo` esistenti vengono graduati a `InCartellone` (se `DataRilascio <= startDate`), poi nuovi `InArrivo` vengono selezionati dalla riserva. Se la riserva offline è esaurita, il seeder tenta il recupero da TMDB.
- I film recuperati da TMDB in append mode vengono filtrati per titoli latini (`IsLatinTitle`) e con `region=IT` sulla discover API, garantendo titoli e descrizioni in italiano.

## Pipeline di seed

Ordine esatto delle operazioni:

1. **Connessione DB** con retry (`MigrateAsync` all'avvio).
2. *(Opzionale)* **Reset** (`--reset-all` o `--reset-shows`).
3. **Risoluzione data** di partenza (`--start-date` o auto-detect in append mode).
4. **Seed categorie** (solo se mancanti).
5. **Caricamento catalogo film** da snapshot (80 film, di cui ~30 di riserva) o TMDB.
6. **Upsert film e registi** (match per titolo/regista normalizzato). In append mode, preserva lo stato dei film esistenti.
7. **Gestione film "In arrivo"**:
   - *Default/Reset*: `PrepareComingSoonFilmsAsync` — seleziona 8 film come `InArrivo`.
   - *Append*: `GraduateInArrivoFilmsAsync` (promuove `InArrivo` → `InCartellone`) + `PrepareComingSoonFilmsAsync` (nuovi `InArrivo`) + `EnrichInArrivoIfNeededAsync` (TMDB se riserva esaurita).
8. **Upsert cinema, sale e posti** (match per `CodiceLocale`).
9. **Generazione show** per `[startDate, startDate + days)` — match per `{CinemaId, SalaId, StartAtUtc}`, crea solo se assente.
10. **Rigenerazione `ShowSeatPrices`** per tutti gli show toccati.

## Sicurezza operativa

- Le modalità di reset richiedono `--force` per evitare cancellazioni accidentali.
- `--append-schedule` è l'unica modalità che **non** richiede `--force` (è sempre non distruttiva).
- `--reset-shows` e `--reset-all` sono mutuamente esclusivi.
- `--append-schedule` non è combinabile con `--reset-*` o `--refresh-snapshot`.
- `--refresh-snapshot` non è combinabile con `--reset-*` o `--append-schedule`.
- `--days` e `--weeks` sono mutuamente esclusivi.
- `--refresh-snapshot` fallisce se TMDB non fornisce un poster scaricabile o un trailer reale per uno dei film target.
- Dopo `--reset-all --force`, `User.CinemaPreferitoId` viene nullificato prima di eliminare i cinema per evitare violazioni FK.
- I posti ricreati ricevono `SeatCategory` coerente con settore/accessibilità (Platea, Galleria, Vip, Access).
- I registi creati o aggiornati ricevono `CreatedAtUtc = DateTime.UtcNow`, usato dalla pagina `/admin/registi` per l'ordinamento "Aggiunti di recente".
- La generazione show usa una chiave unica `{CinemaId, SalaId, StartAtUtc}` — eseguire il seeder due volte sullo stesso intervallo di date produce update, non duplicati.

## Note

- Il bootstrap base non richiede `backend/.env` né `TMDB_BEARER_TOKEN`.
- La modalità `snapshot` è quella prevista per il container one-shot e per `docker compose up`.
- La modalità `live` richiede credenziali TMDB reali.
- `TMDB_BEARER_TOKEN` serve anche a `--refresh-snapshot`, ma non alla baseline `docker compose`.
- Prima di iniziare il seed, il processo ritenta `MigrateAsync()` per gestire latenze di disponibilità del DB in compose/ACA.
- La run standard non elimina show esistenti già protetti da ticketing o ordini.
- Il progetto è presente nella solution `CineBase.slnx` ed è eseguibile direttamente da Visual Studio.
- In append mode, se non ci sono show nel database, la data di partenza default è oggi — comportamento identico alla modalità standard.
- Il seeder ha un `ProjectReference` verso `FilmAPI.csproj`: modifiche al modello FilmAPI richiedono la ricompilazione di entrambi i progetti.
