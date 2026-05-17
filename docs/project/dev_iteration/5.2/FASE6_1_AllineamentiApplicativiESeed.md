# FASE 6.1 - Allineamenti applicativi e dati seed post-FASE 6

Data: 2026-05-17
Stato: **Completata**

---

## Scopo

Documentare le variazioni emerse nella sessione successiva alla chiusura della FASE 6, non previste nel suo perimetro originario ma necessarie per mantenere coerenza tra runtime API-first, superfici pubbliche del frontend e dati seedati localmente.

La FASE 6 aveva chiuso il contratto runtime `/api` e `/media`.

Nel lavoro successivo sono emerse esigenze applicative e dati-correlate che richiedevano un allineamento ulteriore:

- la scheda film esponeva già `filmatoPath` lato admin/backend, ma non lo mostrava nel frontend pubblico;
- la semantica di `In uscita` doveva essere resa coerente con il requisito prodotto "film in arrivo senza show";
- il seeder locale continuava a generare solo 7 giorni di programmazione e non importava ancora i trailer TMDB;
- il refresh della scheda film su cambio cinema richiedeva un hardening per evitare doppio reload e risposte stale.

---

## Modifiche applicate

## 1. `FilmSchedaDTO` ora espone anche `FilmatoPath`

`backend/FilmAPI/DTO/ProgrammazioneDTO.cs` è stato esteso per includere `FilmatoPath` in `FilmSchedaDTO`.

`backend/FilmAPI/Services/ProgrammazioneService.cs` propaga ora il valore del trailer dalla entity `Film` alla scheda pubblica usata da `GET /films/{id}/scheda`.

Questo riallinea il contratto pubblico della scheda film al backend/admin, evitando che il trailer resti salvato ma invisibile nel frontend pubblico.

## 2. `In uscita` formalizzato come film senza show schedulati

La logica `In uscita` in `ProgrammazioneService` è stata aggiornata per aderire alla semantica richiesta dal prodotto:

- `DataRilascio` compresa tra oggi e oggi + 14 giorni;
- nessuno show schedulato per il film nella rete.

Non basta più escludere i film con show attivi oggi o disponibili nel cinema selezionato.

L'etichetta `In uscita` ora identifica esplicitamente titoli prossimi alla programmazione ma non ancora programmati.

## 3. Trailer click-to-load in `scheda-film`

`frontend/CineBase.Web/wwwroot/scheda-film.html` e `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` sono stati estesi con una UI trailer dedicata.

Comportamento introdotto:

- se `filmatoPath` è valorizzato, la scheda mostra una sezione trailer;
- il video non viene caricato all'apertura della pagina;
- il player viene creato solo dopo click utente;
- YouTube e Vimeo vengono embeddati in lazy-load;
- altri provider validi vengono aperti esternamente, senza nascondere il trailer all'utente;
- la chiusura del player rimuove `src` dall'iframe, evitando embed persistenti non necessari.

Questa scelta mantiene coerenza con il vincolo privacy/GDPR già fissato nella 5.x: i media terzi devono restare user-triggered e non auto-embedded.

## 4. Hardening di `scheda-film.js` sul cambio cinema

Il cambio cinema sulla scheda film è stato stabilizzato.

Correzioni applicate:

- eliminato il rischio di doppio `loadFilm()` tra `selectCinema(...)` e listener globale `cinema:changed`;
- aggiunto un controllo sugli ID cinema per ignorare eventi ridondanti;
- introdotto un contatore `loadFilmRequestId` per impedire che una risposta stale sovrascriva una richiesta più recente;
- sostituito l'accumulo di listener sul bottone `Vai agli show` con assegnazione `onclick` idempotente.

Il risultato è una scheda film più stabile nelle interazioni reali, soprattutto dopo selezione cinema o reload rapidi.

## 5. Seeder TMDB esteso a trailer e palinsesto 28 giorni

`backend/scripts/FilmApiSeeder/TmdbClient.cs` è stato aggiornato per interrogare anche `videos` da TMDB e selezionare un trailer preferito secondo priorità semplici e ripetibili:

- sito `YouTube`;
- tipo `Trailer`;
- lingua `it`, poi `en`;
- `official = true` se disponibile;
- video più recente come tie-breaker.

`backend/scripts/FilmApiSeeder/Program.cs` è stato esteso per:

- salvare il trailer esterno in `film.FilmatoPath`;
- portare `SeedDays` da `7` a `28`;
- riservare una quota deterministica di film `coming soon`/`in uscita` senza show;
- evitare di schedulare show prima della data rilascio;
- restare compatibile con database locali già seedati, scegliendo i film `coming soon` in modo da non interferire con show protetti da ticketing o ordini esistenti.

## 6. Documentazione e note operative riallineate

Sono stati aggiornati i documenti correnti che descrivevano ancora la semantica precedente o il comportamento seed storico:

- `docs/project/status.md`
- `docs/project/changelog.md`
- `docs/project/dev_iteration/4/PianoDiLavoro.md`
- `docs/project/dev_iteration/5/PianoDiLavoro.md`
- `docs/tutorials/TUTORIAL_INDEX_PROGRAMMAZIONE_FRONTEND_CINEBASE.md`
- `backend/scripts/FilmApiSeeder/README.md`

In particolare il README del seeder ora chiarisce esplicitamente quando preferire:

- run standard del seed;
- `--reset-shows --force` per rigenerare un palinsesto pulito dopo cambi di logica scheduler o `In uscita`.

---

## Copertura test e verifiche

È stata estesa `tests/backend/Integration/ProgrammazioneIntegrationTests.cs` con verifiche dedicate a:

- presenza di `FilmatoPath` in `GetFilmScheda`;
- esclusione dei film futuri da `In uscita` quando esistono già show pianificati.

Sono inoltre state eseguite verifiche dirette su frontend e seeder.

---

## Verifiche eseguite

| Comando | Esito |
| --- | --- |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` | **OK** |
| `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **443/443 PASS** |
| `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force` | **OK** |

---

## Esito FASE 6.1

La FASE 6.1 è completata perché il sistema risulta ora coerente non solo nel contratto runtime API-first, ma anche nel comportamento applicativo e nei dati locali di sviluppo:

- la scheda film pubblica può consumare e mostrare i trailer già presenti nel modello dati;
- `In uscita` rappresenta davvero film prossimi alla programmazione ma ancora senza show;
- il seeder locale produce trailer, 28 giorni di palinsesto e una quota reale di titoli `coming soon`;
- il frontend resta stabile nel cambio cinema anche sotto reload rapidi o richieste concorrenti;
- la documentazione corrente riflette il comportamento effettivamente implementato.

---

## Riferimenti

- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`
- `backend/FilmAPI/Services/ProgrammazioneService.cs`
- `frontend/CineBase.Web/wwwroot/scheda-film.html`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `backend/scripts/FilmApiSeeder/TmdbClient.cs`
- `backend/scripts/FilmApiSeeder/Program.cs`
- `backend/scripts/FilmApiSeeder/README.md`
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/status.md`
- `docs/project/changelog.md`
