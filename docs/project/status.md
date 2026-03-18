# Stato Progetto

Data aggiornamento: 2026-03-18

## Branch di lavoro
- `dev_iteration_2_frontend`

## Stato generale
- Iterazione 2 frontend: **in avanzamento, stabile per test manuale**
- Backend API: **stabile**, endpoint allineati e test automatici verdi

## Completato in questa sessione
- Creato progetto `CineBase.Web` (ASP.NET Core) con pagine statiche e moduli JS.
- Definite porte fisse:
  - Backend `FilmAPI` su `http://localhost:5000`
  - Frontend `CineBase.Web` su `http://localhost:5001`
- Configurato CORS backend per il frontend locale.
- Risolto conflitto di compilazione multi-progetto escludendo i sorgenti `CineBase.Web` dal `FilmAPI.csproj`.
- Corretto mapping endpoint per gruppi Minimal API (`""` al posto di `"/"` nei route builder di gruppo).
- Risolti errori JS bloccanti nelle pagine CRUD (`Invalid left-hand side in assignment`).
- Allineato il frontend ai DTO backend per CRUD:
  - `films`: campi `dataProduzione`, `copertinaPath`, `filmatoPath`, `registaId`
  - `cinemas`: escluso dal payload il campo `telefono` (non supportato dal backend)
  - `proiezioni`: payload coerente con `cinemaId`, `filmId`, `data`, `ora`
- Migliorata gestione errori lato frontend (`api.js`, `utils.js`).
- Refactor struttura repository:
  - `frontend/CineBase.Web` per la web app
  - `backend/FilmAPI` per API, configurazioni e variabili ambiente
  - `tests/backend/` per il progetto test backend
  - `docs/` mantenuta top-level
- Rimossa configurazione hardcoded delle porte in codice (`Program.cs`) per frontend e backend.
- Configurazione porta via environment:
  - Backend: `backend/FilmAPI/.env` (`ASPNETCORE_URLS=http://localhost:5000`)
  - Frontend: `frontend/CineBase.Web/.env` (`ASPNETCORE_URLS=http://localhost:5001`)
- Aggiornata solution con i nuovi path dei progetti (`backend/FilmAPI`, `frontend/CineBase.Web`, `tests/backend`).

## Verifiche eseguite
- Smoke test API backend CRUD: **OK** (create/delete cinema, film, proiezione).
- Test backend (`tests/backend/FilmAPI.Tests.csproj`): **66/66 PASS**.
- Verifica manuale frontend:
  - `registi.html`: caricamento elenco registi ripristinato.
  - `films.html`: errore JS bloccante risolto.

## Prossimi passi suggeriti
- Eseguire un giro manuale completo CRUD su tutte le pagine (`films`, `cinemas`, `proiezioni`).
- Verificare che gli script/README usino i nuovi path (`backend`, `frontend`, `tests/backend`).
