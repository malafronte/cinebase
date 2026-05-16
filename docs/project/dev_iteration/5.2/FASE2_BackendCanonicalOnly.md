# FASE 2 - Backend Canonical-only `/api` e `/media`

Data: 2026-05-16
Stato: **Completata**

---

## Scopo

Rendere il backend coerente con la direzione API-first della 5.2:

- API browser-consumate solo sotto `/api/*`;
- media pubblici letti solo sotto `/media/*`;
- rimozione degli alias root legacy introdotti o mantenuti nella 5.1;
- eccezioni root limitate alle sole callback tecniche con motivazione concreta.

---

## Modifiche applicate

## 1. Alias root legacy rimossi

Da `backend/FilmAPI/Program.cs` sono stati rimossi i mapping root legacy di:

- auth browser-consumata;
- registi;
- film;
- cinema;
- categorie;
- profilo;
- admin utenti;
- programmazione;
- sale;
- shows;
- checkout;
- credito;
- validazione biglietti;
- show cancellation;
- upload media root;
- `/config/frontend` root.

Conseguenza:

- le superfici canoniche browser/API sono ora solo sotto `/api/*`;
- `GET /config/frontend` non esiste più come alias root;
- `POST /media/covers` non esiste più come alias root API.

## 2. Superfici canoniche confermate

Restano canoniche:

- `/api/*` per gli endpoint applicativi;
- `/api/config/frontend` per la config runtime frontend;
- `/api/media/covers` per l'upload copertine autorizzato;
- `/media/*` per la lettura pubblica degli asset serviti come static files backend.

## 3. Callback tecniche mantenute a root

Le sole superfici root preservate intenzionalmente sono:

- `/payments/stripe/webhook`;
- `/auth/external/google/callback`;
- `/auth/external/microsoft/callback`.

Motivazione:

- il webhook Stripe è una callback tecnica esterna e non una API browser-consumata;
- le callback OIDC Google/Microsoft restano raggiungibili anche a root perché i provider redirectano direttamente verso URI registrate esternamente e questa è una dipendenza concreta già presente nella configurazione locale e nella documentazione operativa.

Nota importante:

- gli endpoint browser-consumati di external auth non restano a root: `providers`, `start` ed `exchange` sono ormai canonici sotto `/api/auth/external/*`.

## 4. Riallineamento della service layer

`backend/FilmAPI/Services/ExternalAuthService.cs` ora pubblica gli authorization URL frontend verso:

- `/api/auth/external/google/start`;
- `/api/auth/external/microsoft/start`.

Questo evita che il frontend riceva URL di avvio social login verso le vecchie superfici root.

---

## Impatto sui test

Per evitare una riscrittura massiva immediata della suite storica, `tests/backend/Integration/CustomWebApplicationFactory.cs` introduce un adapter di test che inoltra verso `/api` le vecchie richieste root ancora presenti nei test legacy, con esclusione delle superfici root tecniche legittime:

- `/payments/stripe/webhook`;
- `/auth/external/google/callback`;
- `/auth/external/microsoft/callback`.

In parallelo, `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs` aggiunge verifiche esplicite che:

- `/api/media/covers` funzioni come endpoint canonico;
- i vecchi alias root `/auth/login`, `/config/frontend`, `/films` e `/media/covers` non esistano più;
- le callback tecniche OIDC restino raggiungibili a root.

---

## Verifiche eseguite

| Comando | Esito |
| --- | --- |
| `dotnet build tests/backend/FilmAPI.Tests.csproj` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **434/434 PASS, 0 FAIL, 0 SKIP** |

Nota:

- `dotnet build backend/FilmAPI/FilmAPI.csproj` ha dato inizialmente un file lock transitorio su `FilmAPI.dll`, ma il backend è stato compilato con successo durante `dotnet build` e `dotnet test` del progetto test.

---

## Esito FASE 2

La FASE 2 è completata perché ora il backend espone come superfici canoniche:

- `/api/*` per le API applicative;
- `/media/*` per la lettura asset pubblici.

I vecchi alias root browser-consumati non esistono più.

Le uniche eccezioni root rimaste sono callback tecniche esterne motivate e documentate.

---

## Riferimenti

- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`
- `backend/FilmAPI/Endpoints/MediaEndpoints.cs`
- `backend/FilmAPI/Services/ExternalAuthService.cs`
- `tests/backend/Integration/CustomWebApplicationFactory.cs`
- `tests/backend/Integration/ApiCanonicalNamespaceIntegrationTests.cs`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
