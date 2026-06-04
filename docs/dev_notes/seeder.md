# FilmApiSeeder

## Panoramica

FilmApiSeeder è un'applicazione console .NET standalone che popola il database CineBase con dati di catalogo realistici. È progettata per funzionare come **job one-shot** in ambienti containerizzati (Docker Compose, Azure Container Apps).

## Modalità di esecuzione

### Snapshot mode (default)

`SEED_SOURCE_MODE=snapshot`

Carica i film da un file JSON pre-generato (`catalog-snapshot.json`) contenente 50+ film completi di poster, descrizioni, cast e generi. È la modalità predefinita in Docker perché:
- Non richiede token TMDB
- È riproducibile e idempotente
- È veloce (nessuna chiamata API esterna)

### Live mode

`SEED_SOURCE_MODE=live`

Recupera i film in tempo reale dall'API di TMDB. Richiede `TMDB_BEARER_TOKEN` configurato. Utile per aggiornare il catalogo con film recenti.

## Cosa popola

1. **Categorie** (12 generi): Azione, Commedia, Drammatico, Horror, Fantascienza, Thriller, Animazione, Documentario, Romantico, Avventura, Fantastico, Poliziesco

2. **Film** (minimo 50): ogni film ha titolo, descrizione, durata, anno, regista, cover image, categorie e stato (`InCartellone` o `InArrivo`)

3. **Cinema** (3): Roma (4 sale), Milano (3 sale), Napoli (3 sale). Ogni sala ha una disposizione di posti realistica (Platea, Galleria, Vip) con posti per sedie a rotelle.

4. **Programmazione** (28 giorni): per ogni cinema e sala, il seeder genera una programmazione di spettacoli con slot orari predefiniti (pomeriggio e sera). Ogni show ha `ShowSeatPrices` calcolati in base alla categoria del posto:
   - Platea: prezzo base
   - Galleria: prezzo base
   - Vip: +20%
   - Access (sedie a rotelle): -20%

5. **Film in arrivo** (8): film con `Stato = InArrivo` e `DataRilascio` sfalsate nel futuro. Quando la data di rilascio viene raggiunta, `CatalogLifecycleService` li promuove automaticamente a `InCartellone`.

## Opzioni da riga di comando

| Opzione | Descrizione |
|---|---|
| `--reset-shows` | Elimina e rigenera tutta la programmazione |
| `--reset-all` | Elimina tutti i dati seed e ricomincia da zero |
| `--force` | Richiesto per confermare operazioni distruttive |
| `--append` | Aggiunge programmazione senza cancellare quella esistente |
| `--days N` | Numero di giorni da generare (default: 28) |
| `--start-date YYYY-MM-DD` | Data di inizio programmazione |
| `--refresh-snapshot` | Scarica nuovi poster TMDB e rigenera il file snapshot |
| `--help` | Mostra aiuto |

## Connessione al database

Il seeder si connette allo stesso MariaDB del backend usando le stesse variabili d'ambiente (`DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`). Supporta logica di retry (10 tentativi, 3 secondi di pausa) per attendere che il database sia pronto.

## Idempotenza

Il seeder è progettato per essere idempotente:
- I film vengono upsertati per `TmdbId`
- Le categorie vengono create solo se non esistono
- I cinema e le sale vengono creati solo se non esistono
- La programmazione viene cancellata e rigenerata solo in modalità `--reset-shows` (in append mode viene aggiunta senza duplicati)
- Doppia esecuzione produce lo stesso numero di show

## Container Docker

Il Dockerfile del seeder (`backend/scripts/FilmApiSeeder/Dockerfile`) è un build multi-stage:

1. **Restore**: `sdk:10.0`, copia solution + csproj, `dotnet restore`
2. **Publish**: copia sorgenti, `dotnet publish -c Release`
3. **Final**: `aspnet:10.0` runtime, copia binari e `catalog-snapshot.json`, entrypoint `dotnet FilmApiSeeder.dll`

Nel `docker-compose.yml`, il seeder è configurato come servizio con `restart: "no"` e dipende da:
- `mariadb` (service_healthy)
- `filmapi` (service_healthy)

## Variabili d'ambiente specifiche

| Variabile | Default | Descrizione |
|---|---|---|
| `SEED_SOURCE_MODE` | `snapshot` | `snapshot` o `live` |
| `SEED_SNAPSHOT_FILE` | `/app/data/catalog-snapshot.json` | Percorso file snapshot |
| `TMDB_BEARER_TOKEN` | *(vuoto)* | Token API TMDB (richiesto per live mode) |
| `DEFAULT_TICKET_PRICE` | `8.50` | Prezzo base biglietto |
| `DB_STARTUP_MAX_RETRIES` | `10` | Tentativi connessione DB |
| `DB_STARTUP_RETRY_DELAY_SECONDS` | `3` | Pausa tra tentativi |
