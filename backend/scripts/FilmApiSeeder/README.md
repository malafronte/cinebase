# FilmApiSeeder

`FilmApiSeeder` e un progetto console standalone pensato per inizializzare rapidamente un ambiente locale di `CineBase` con dati realistici e credibili, senza dover inserire manualmente film, cinema, sale e programmazione.

Lo scopo del progetto e duplice:

- popolare il database con un catalogo film molto piu ricco rispetto al seed demo minimale del backend
- creare una base dati utile per sviluppo, demo e verifica end-to-end del frontend ticketing multisala

In particolare il seeder:

- film reali recuperati da TMDB
- aggiorna o crea registi reali associati ai film
- assegna categorie coerenti ai film in base ai genre TMDB
- valorizza le copertine film con URL reali TMDB
- valorizza i trailer film con URL esterni TMDB quando disponibili
- crea 20 cinema distribuiti sul territorio italiano
- crea sale multi-tipologia (`2D`, `3D`, `XL`, `ISENSE`)
- genera piantine posti persistite in `SalaPosti`, con coordinate, settori e posti wheelchair
- genera show realistici sulle prossime 4 settimane
- riserva una quota di film come `in uscita`, con data rilascio futura e senza show associati

Il progetto riusa i model e `FilmDbContext` di `FilmAPI`, quindi scrive dati coerenti con lo schema reale dell'applicazione e con gli endpoint usati dal frontend.

## Quando usarlo

Usa `FilmApiSeeder` quando vuoi:

- inizializzare un database locale vuoto o quasi vuoto
- rigenerare la programmazione show partendo dai film gia presenti
- avere dati realistici per provare catalogo film, scheda film, programmazione, cinema, sale e seat map
- fare demo interne o verifiche manuali dei flussi di ticketing

Non e pensato come seed di produzione e non sostituisce una pipeline editoriale reale.

## Configurazione

1. Copia `backend/.env.example` in `backend/.env`.
2. Valorizza almeno `TMDB_BEARER_TOKEN`.
3. Se necessario, adatta i parametri `DB_*` del file `backend/.env` al database usato da `FilmAPI`.

Esempio:

```env
TMDB_BEARER_TOKEN=<tmdb_bearer_token>
DB_HOST=localhost
DB_PORT=3306
DB_NAME=film-api-db
DB_USER=root
DB_PASSWORD=root
DB_USE_AUTODETECT=true
DB_SERVER_VERSION=10.11.0-mariadb
DEFAULT_TICKET_PRICE=8.50
```

Variabili rilevanti per il seeder:

- `TMDB_BEARER_TOKEN`: obbligatoria, usata per interrogare le API di The Movie Database
- `DB_*`: usate per connettersi allo stesso database del backend
- `DEFAULT_TICKET_PRICE`: prezzo base di fallback per gli show generati

## Esecuzione

Seed standard senza reset:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj
```

Questo aggiorna metadati film, trailer TMDB, film `in uscita` e aggiunge o riallinea gli show sulle prossime 4 settimane senza svuotare la programmazione esistente.

Reset della sola programmazione e rigenerazione show:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force
```

Questa e la modalita consigliata quando vuoi un palinsesto pulito e interamente rigenerato con le regole correnti del seeder. E particolarmente utile dopo cambi di logica scheduler, numero giorni seedati o criteri `in uscita`.

Reset completo del seed e rigenerazione totale:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force
```

Questa modalità azzera anche i riferimenti utente che impedirebbero la rimozione dei cinema seedati (`UserCinemaAssignments` e `CinemaPreferitoId`), così il catalogo locale può essere ricreato davvero da zero anche dopo prove con staff operativo o cinema preferito salvato.

Help:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --help
```

## Opzioni

- `--reset-shows`: elimina programmazione e dati ticketing collegati, poi rigenera gli show lasciando invariati film, registi, cinema, sale e posti.
- `--reset-all`: elimina anche film, registi, cinema, sale e posti seedati, poi rigenera tutto da zero.
- `--force`: conferma esplicita obbligatoria per le modalità di reset.
- `--help`: mostra l'help del comando.

## Cosa viene generato

Output tipico di una run completa:

- almeno 50 film reali da TMDB
- copertine film reali
- decine di registi distinti associati ai film
- 20 cinema italiani
- decine di sale distribuite tra le tipologie supportate
- migliaia di posti in `SalaPosti`
- trailer esterni per una parte del catalogo
- programmazione show sui prossimi 28 giorni
- un sottoinsieme di film `in uscita` senza show, visibile nel tab dedicato

Il numero esatto di film e show puo variare in base ai dati restituiti da TMDB e allo stato iniziale del database.

## Sicurezza operativa

- Le modalità di reset richiedono `--force` per evitare cancellazioni accidentali.
- `--reset-shows` e `--reset-all` sono mutuamente esclusivi.
- Il seeder usa `backend/.env` come unica sorgente condivisa con `FilmAPI`, evitando duplicazione di configurazione.
- Dopo `--reset-all --force`, i posti ricreati ricevono `SeatCategory` coerente con settore/accessibilità, così i prezzi per categoria posto restano immediatamente visibili anche su un DB locale ricostruito da zero.
- I registi creati o aggiornati dal seeder ricevono `CreatedAtUtc = DateTime.UtcNow`, utilizzato dalla pagina `/admin/registi` per l'ordinamento "Aggiunti di recente".

## Note

- Il seeder legge `backend/.env` come sorgente condivisa con `FilmAPI`.
- `--reset-shows` e `--reset-all` sono mutuamente esclusivi.
- Senza `TMDB_BEARER_TOKEN` il seed non parte.
- La run standard non elimina show esistenti gia protetti da ticketing o ordini; se ti serve riallineare completamente il palinsesto locale alla nuova logica, preferisci `--reset-shows --force`.
- Il progetto e presente anche nella solution `claude-code-test.sln`, quindi puo essere eseguito direttamente da Visual Studio.
