# FilmApiSeeder

`FilmApiSeeder` è un progetto console standalone pensato per inizializzare rapidamente un ambiente locale di `CineBase` con dati realistici e credibili, senza dover inserire manualmente film, cinema, sale e programmazione.

Il progetto riusa i model e `FilmDbContext` di `FilmAPI`, quindi scrive dati coerenti con lo schema reale dell'applicazione e con gli endpoint usati dal frontend.

## Cosa fa

- popola il database con un catalogo film molto più ricco rispetto al seed demo minimale del backend;
- crea o aggiorna registi, categorie, cinema, sale e posti;
- genera show realistici sulle prossime 4 settimane;
- riserva una quota di film come `InArrivo`, con data di rilascio futura e senza show associati;
- supporta due sorgenti dati per il catalogo film: `snapshot` offline e `live` via TMDB.

## Modalità supportate

### `SEED_SOURCE_MODE=snapshot`

- è la modalità predefinita;
- non richiede `TMDB_BEARER_TOKEN`;
- legge il dataset committato in `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`;
- usa `posterFullUrl` locali sotto `/media/posters/snapshot/...` e `trailerUrl` reali già congelati nello snapshot;
- è la modalità pensata per il bootstrap containerizzato `clone-and-run`.

### `SEED_SOURCE_MODE=live`

- usa TMDB per recuperare catalogo, registi, trailer e poster;
- richiede `TMDB_BEARER_TOKEN` valorizzato;
- è utile come refresh opzionale o arricchimento dati fuori dal bootstrap base.

## Configurazione

Il seeder prova a leggere un file `.env` solo in modo best-effort. Se non trova alcun file, usa semplicemente le variabili d'ambiente già presenti nel processo.

Percorsi `.env` provati automaticamente:

- `SEED_ENV_FILE`, se valorizzata;
- `backend/.env` dalla directory corrente;
- `.env` dalla directory corrente;
- `../../.env` dalla directory corrente;
- `.env` accanto al publish output.

Variabili rilevanti:

- `SEED_SOURCE_MODE`: `snapshot` oppure `live`; default `snapshot`.
- `SEED_SNAPSHOT_FILE`: percorso opzionale del file JSON snapshot.
- `TMDB_BEARER_TOKEN`: obbligatoria solo con `SEED_SOURCE_MODE=live`.
- `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`: connessione DB.
- `DB_USE_AUTODETECT`: default codice `true`, ma nei container è pensato per stare a `false`.
- `DB_SERVER_VERSION`: usata quando `DB_USE_AUTODETECT=false`.
- `DB_STARTUP_MAX_RETRIES`: tentativi massimi di connessione/migrazione DB; default `10`.
- `DB_STARTUP_RETRY_DELAY_SECONDS`: attesa tra i tentativi DB; default `3` secondi.
- `DEFAULT_TICKET_PRICE`: prezzo base fallback per gli show generati.

Esempio locale snapshot:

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

Esempio locale live TMDB:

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

## Esecuzione

Seed standard offline snapshot:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj
```

Seed live TMDB:

```bash
SEED_SOURCE_MODE=live dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj
```

Refresh manutentivo dello snapshot offline TMDB:

```bash
TMDB_BEARER_TOKEN=<tmdb_bearer_token> dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --refresh-snapshot
```

Questo comando:

- rigenera `backend/scripts/FilmApiSeeder/data/catalog-snapshot.json`;
- scarica i poster offline in `backend/FilmAPI/wwwroot/media/posters/snapshot/`;
- non fa parte del bootstrap base `docker compose`, che continua a usare solo gli asset già committati.

Reset della sola programmazione e rigenerazione show:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force
```

Reset completo del seed e rigenerazione totale:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force
```

Help:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --help
```

## Opzioni

- `--reset-shows`: elimina programmazione e dati ticketing collegati, poi rigenera gli show lasciando invariati film, registi, cinema, sale e posti.
- `--reset-all`: elimina anche film, registi, cinema, sale e posti seedati, poi rigenera tutto da zero.
- `--refresh-snapshot`: richiede `TMDB_BEARER_TOKEN`, rigenera il file snapshot offline e riscarica i poster locali usati dalla baseline.
- `--force`: conferma esplicita obbligatoria per le modalità di reset.
- `--help`: mostra l'help del comando.

## Cosa viene generato

Output tipico di una run completa:

- almeno 50 film nel catalogo seedato;
- decine di registi distinti associati ai film;
- 20 cinema italiani;
- decine di sale distribuite tra le tipologie supportate;
- migliaia di posti in `SalaPosti`;
- programmazione show sui prossimi 28 giorni;
- un sottoinsieme di film `InArrivo` senza show, visibile nel tab dedicato.

Con `live` il catalogo è arricchito da TMDB. Con `snapshot` il catalogo usa invece il dataset offline committato nel repository, che include già poster locali e trailer reali.

## Sicurezza operativa

- le modalità di reset richiedono `--force` per evitare cancellazioni accidentali;
- `--reset-shows` e `--reset-all` sono mutuamente esclusivi;
- `--refresh-snapshot` non è combinabile con `--reset-shows` o `--reset-all` e fallisce se TMDB non fornisce un poster scaricabile o un trailer reale per uno dei film target;
- dopo `--reset-all --force`, i posti ricreati ricevono `SeatCategory` coerente con settore/accessibilità, così i prezzi per categoria posto restano immediatamente visibili anche su un DB locale ricostruito da zero;
- i registi creati o aggiornati dal seeder ricevono `CreatedAtUtc = DateTime.UtcNow`, usato dalla pagina `/admin/registi` per l'ordinamento “Aggiunti di recente”.

## Note

- il bootstrap base non richiede più obbligatoriamente `backend/.env` né `TMDB_BEARER_TOKEN`;
- la modalità `snapshot` è quella prevista per il container one-shot della FASE 3 dell'iterazione 6;
- la modalità `live` resta disponibile ma richiede credenziali TMDB reali;
- `TMDB_BEARER_TOKEN` serve anche alla manutenzione offline di `--refresh-snapshot`, ma non alla baseline `docker compose --env-file ".env.docker.example" up -d --build`;
- prima di iniziare il seed il processo ritenta `MigrateAsync()` per gestire latenze di disponibilità del DB in compose/ACA;
- la run standard non elimina show esistenti già protetti da ticketing o ordini; se ti serve riallineare completamente il palinsesto locale alla nuova logica, preferisci `--reset-shows --force`;
- il progetto è presente anche nella solution `CineBase.slnx`, quindi può essere eseguito direttamente da Visual Studio.
