# Piano operativo di implementazione - Lifecycle film e show pianificati

Data: 2026-06-02
Stato: **Proposta operativa approvabile**

Riferimento principale:

- `docs/project/dev_iteration/6/StudioFattibilitaLifecycleFilmInArrivoEShowPianificati.md`

---

## 1. Scopo

Definire in modo operativo e dettagliato l'implementazione di due step consecutivi:

- **Step A**: hotfix rapido del bug logico per cui i film `InArrivo` possono restare tali anche dopo la `DataRilascio`;
- **Step B**: introduzione del modello completo con show pianificati ma non pubblici, pubblicazione automatica e controllo manuale publish/unpublish.

Questo documento non è uno studio di fattibilità astratto: fissa file, contratti, regole dati, migrazioni, test, rollout e criteri di accettazione.

---

## 2. Decisioni vincolanti già chiuse

Le seguenti decisioni sono da considerare vincolanti per l'implementazione:

1. Quando arriva la `DataRilascio`, il film deve diventare `InCartellone` anche se non ha alcuno show.
2. Gli show non pubblici devono essere visibili anche a `CinemaStaff` del cinema assegnato, oltre che a `PowerUser` e `Admin`.
3. La pubblicazione degli show deve supportare sia:
   - pubblicazione automatica alla `DataRilascio`;
   - publish/unpublish manuale del singolo show.
4. Gli show non pubblici devono contare come show attivi quando si tenta di mettere un film `FuoriCartellone`.
5. `GET /shows/occupancy` può diventare endpoint autenticato per `CinemaStaff` / `PowerUser` / `Admin`.
6. La vera `DataRilascio` deve essere preservata.
7. L'uso di `DateOnly.MinValue` come marker tecnico del seeder deve essere eliminato.
8. Il rollout va fatto in due passaggi: prima Step A, poi Step B.
9. Il server usa date/istanti canonici in **UTC**.

---

## 3. Regole temporali canoniche

Per evitare ambiguità, tutte le regole backend di questo piano devono usare UTC.

### 3.1 Regola base server-side

- la data corrente di riferimento per il lifecycle film è `DateOnly.FromDateTime(DateTime.UtcNow)`;
- gli istanti di publish degli show sono persistiti in `UTC`;
- le API continuano a scambiare `DateTime` in UTC, come già accade oggi per `StartAtUtc`.

### 3.2 Implicazione pratica

Se un film ha:

- `DataRilascio = 2026-06-10`

allora:

- nello Step A verrà promosso a `InCartellone` a partire dal giorno UTC `2026-06-10`;
- nello Step B gli show auto-pubblicati useranno come default `PublishAtUtc = 2026-06-10T00:00:00Z`.

Se in futuro si vorrà una semantica "giorno locale Roma", questa andrà trattata come change request separata. Non fa parte del presente piano.

### 3.3 Audit del codice attuale sul contratto UTC

Dal controllo del codice reale emerge questo quadro:

1. Il backend usa **prevalentemente** campi e confronti UTC (`StartAtUtc`, `CreatedAtUtc`, `DateTime.UtcNow`).
2. Il frontend ha già un helper esplicito che dichiara il contratto atteso:
   - `frontend/CineBase.Web/wwwroot/js/utils.js:1-10`
   - commento: il backend serializza `DateTime` senza indicatore timezone e il client assume UTC.
3. Il contratto però **non è centralmente garantito** oggi, perché nel backend non risulta configurato un converter JSON globale che forzi sempre serializzazione UTC con suffisso esplicito.
4. Esistono punti del frontend che usano ancora `new Date(rawValue)` invece di `parseUtcDateTime(...)`, quindi dipendono dal fatto che il backend invii o meno il suffisso `Z`.
5. Esiste almeno un punto backend che non rispetta in modo rigoroso il contratto UTC puro:
   - `backend/FilmAPI/Services/ProgrammazioneService.cs:340-342`
   - `DateOnly -> DateTime -> ToUniversalTime()` dipende dal timezone locale del server.

Conclusione operativa:

- il codicebase è **UTC-oriented**, ma non ancora **UTC-hardened** in modo uniforme;
- Step A non deve peggiorare questa situazione;
- Step B deve includere un mini-hardening del contratto UTC nei punti sensibili legati a show/programmazione.

---

## 4. Modello target finale

### 4.1 Lifecycle film

Il significato target degli stati film resta:

- `InArrivo`: film annunciato, non ancora pubblico come film in cartellone;
- `InCartellone`: film pubblico;
- `FuoriCartellone`: film ritirato dal circuito pubblico.

### 4.2 Stato operativo show

`ShowState` non va toccato come semantica di base:

- `Scheduled`
- `Cancelled`

Riferimento attuale:

- `backend/FilmAPI/Model/ShowState.cs`

### 4.3 Nuova dimensione di pubblicazione show

Per lo Step B si introduce una seconda dimensione distinta da `ShowState`.

Scelta raccomandata:

- `Show.IsPublished` di tipo `bool`
- `Show.PublishAtUtc` di tipo `DateTime?`

Regole:

1. Uno show è **pubblico** se:
   - `show.State != Cancelled`
   - e vale almeno una delle seguenti:
     - `show.IsPublished == true`
     - `show.PublishAtUtc.HasValue && show.PublishAtUtc.Value <= DateTime.UtcNow`
2. Uno show è **nascosto/non pubblico** se:
   - `show.State != Cancelled`
   - `show.IsPublished == false`
   - e `show.PublishAtUtc` è `null` oppure `> DateTime.UtcNow`
3. Uno show auto-programmato prima della release usa:
   - `IsPublished = false`
   - `PublishAtUtc = releaseDate at 00:00:00 UTC`
4. Manual publish:
   - `IsPublished = true`
   - `PublishAtUtc = nowUtc`
5. Manual unpublish:
   - `IsPublished = false`
   - `PublishAtUtc = null` di default
   - opzionalmente `PublishAtUtc = futureUtc` se si vuole ripubblicazione programmata

Questa modellazione è preferibile a un overload di `ShowState` e copre sia auto-publish sia manual publish/unpublish.

### 4.4 Preservazione di `DataRilascio`

`Film.DataRilascio` deve restare il dato reale di business. Non deve più essere sovrascritta a `DateOnly.MinValue`.

---

## 5. Step A - Hotfix rapido del drift `InArrivo -> InCartellone`

## Obiettivo

Correggere subito il bug logico dell'istanza online senza introdurre ancora il modello di show nascosti.

## Risultato atteso

Ogni film con:

- `Stato == InArrivo`
- `DataRilascio != null`
- `DataRilascio <= currentUtcDate`

deve essere promosso automaticamente a `InCartellone`, anche se non ha show.

## Fuori scope dello Step A

- nessuna nuova colonna database;
- nessun cambiamento ai DTO show;
- nessun filtro nuovo su endpoint pubblici show;
- nessun controllo manuale publish/unpublish;
- nessuna modifica obbligatoria al frontend pubblico.

---

## 6. Step A - Implementazione backend dettagliata

### 6.1 Nuovo servizio di lifecycle catalogo

Introdurre un servizio scoped dedicato, preferibilmente con naming già riusabile anche per Step B.

Scelta raccomandata:

- nuovo file `backend/FilmAPI/Services/ICatalogLifecycleService.cs`
- nuovo file `backend/FilmAPI/Services/CatalogLifecycleService.cs`

Contratto minimo Step A:

```csharp
public interface ICatalogLifecycleService
{
    Task<int> PromoteReleasedFilmsAsync(CancellationToken cancellationToken = default);
}
```

Responsabilità Step A:

- calcolare `currentUtcDate = DateOnly.FromDateTime(DateTime.UtcNow)`;
- selezionare i film `InArrivo` già scaduti;
- promuoverli a `InCartellone`;
- **non** alterare `DataRilascio`;
- restituire il numero di record modificati;
- emettere log informativi.

### 6.2 Query di promozione

Query target:

```csharp
var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

var films = await _context.Films
    .Where(f => f.Stato == FilmStatus.InArrivo
        && f.DataRilascio.HasValue
        && f.DataRilascio.Value <= todayUtc)
    .ToListAsync(cancellationToken);
```

Aggiornamento:

```csharp
foreach (var film in films)
{
    film.Stato = FilmStatus.InCartellone;
}

await _context.SaveChangesAsync(cancellationToken);
```

Vincoli:

- nessuna promozione per `DataRilascio == null`;
- nessuna promozione per `FuoriCartellone`;
- nessuna retrocessione automatica di film già `InCartellone`.

### 6.3 Esecuzione a startup

Dopo `DatabaseBootstrap.BootstrapAsync(...)` in `backend/FilmAPI/Program.cs`, eseguire una sincronizzazione immediata prima di `app.Run()`.

Punto di integrazione attuale:

- `backend/FilmAPI/Program.cs:331-336`

Inserimento raccomandato:

```csharp
await using (var scope = app.Services.CreateAsyncScope())
{
    var lifecycle = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
    await lifecycle.PromoteReleasedFilmsAsync();
}
```

Scopo:

- evitare finestra morta tra startup del container e primo tick del background service.

### 6.4 Esecuzione periodica

Introdurre un hosted service dedicato.

Scelta raccomandata:

- nuovo file `backend/FilmAPI/Services/CatalogLifecycleHostedService.cs`

Pattern operativo:

- `BackgroundService` con `PeriodicTimer`;
- legge un intervallo da env, per esempio `CATALOG_LIFECYCLE_INTERVAL_MINUTES`, default `15`;
- usa `IServiceScopeFactory`;
- se `BackendBootstrapState.IsReady == false`, non esegue il job;
- chiama `PromoteReleasedFilmsAsync()`;
- logga solo quando trova modifiche o quando c'è errore.

### 6.5 Registrazione DI e hosted service

File da modificare:

- `backend/FilmAPI/Program.cs`

Azioni:

1. registrare `ICatalogLifecycleService`;
2. registrare `CatalogLifecycleHostedService` con `AddHostedService<>();`

### 6.6 Nessuna modifica schema nello Step A

Lo Step A non richiede migration EF Core.

### 6.7 Nessuna modifica frontend nello Step A

La UI pubblica e admin riceveranno semplicemente film coerenti lato API.

---

## 7. Step A - File da modificare

| File | Tipo intervento |
| --- | --- |
| `backend/FilmAPI/Program.cs` | registrazione servizi + run immediato post-bootstrap |
| `backend/FilmAPI/Services/ICatalogLifecycleService.cs` | nuovo |
| `backend/FilmAPI/Services/CatalogLifecycleService.cs` | nuovo |
| `backend/FilmAPI/Services/CatalogLifecycleHostedService.cs` | nuovo |
| `tests/backend/Integration/FilmIntegrationTests.cs` oppure nuovo test file dedicato | nuovi test lifecycle |

---

## 8. Step A - Test da implementare

### 8.1 Backend integration test minimi

1. Film `InArrivo` con `DataRilascio = ieri` viene promosso a `InCartellone`.
2. Film `InArrivo` con `DataRilascio = oggi UTC` viene promosso a `InCartellone`.
3. Film `InArrivo` con `DataRilascio = domani` resta `InArrivo`.
4. Film `InArrivo` senza show viene comunque promosso.
5. La promozione **preserva** `DataRilascio`.
6. Film già `InCartellone` resta invariato.
7. Film `FuoriCartellone` resta invariato.
8. La sincronizzazione è idempotente: due esecuzioni consecutive non generano side effect ulteriori.

### 8.2 Verifiche manuali raccomandate

1. Seedare un film `InArrivo` con release scaduta.
2. Avviare backend.
3. Verificare `GET /api/films?stato=InArrivo`.
4. Verificare `GET /api/films?stato=InCartellone`.
5. Verificare che il film sia passato in cartellone senza necessità di nuovo seed.

---

## 9. Step A - Rollout operativo

### 9.1 Deploy scope

Solo backend.

Non serve:

- migration DB;
- deploy frontend;
- rerun obbligatorio del seeder.

### 9.2 Sequenza consigliata

1. implementazione codice;
2. `dotnet build` backend;
3. suite test backend mirata o completa;
4. build immagine backend;
5. deploy backend ACA;
6. verifica API stato film;
7. verifica homepage/programmazione con film scaduti.

### 9.3 Criteri di accettazione Step A

- nessun film con `DataRilascio` passata resta `InArrivo`;
- `DataRilascio` resta invariata;
- nessuna regressione su create/update film;
- nessuna regressione su create/plan show;
- nessuna migration richiesta.

---

## 10. Step B - Modello completo con show pianificati non pubblici

## Obiettivo

Consentire a seeder e backoffice di creare show già pianificati prima della release del film, mantenendoli nascosti al pubblico fino al momento di pubblicazione automatica o manuale.

## Risultato atteso

1. Un film `InArrivo` può avere già show nel database.
2. Quegli show non sono visibili agli utenti pubblici finché non diventano pubblici.
3. Alla `DataRilascio`:
   - il film passa a `InCartellone`;
   - gli show pianificati diventano pubblici automaticamente.
4. Backoffice e `CinemaStaff` vedono anche gli show non pubblici.
5. Gli show non pubblici bloccano comunque la pianificazione concorrente nella stessa sala.

---

## 11. Step B - Modifiche schema dati

### 11.1 Modello `Show`

File da modificare:

- `backend/FilmAPI/Model/Show.cs`

Campi da aggiungere:

```csharp
public bool IsPublished { get; set; } = true;
public DateTime? PublishAtUtc { get; set; }
```

### 11.2 Migrazione EF Core

Nuova migration, ad esempio:

- `AddShowPublicationFields`

Contenuto atteso:

1. colonna `IsPublished` non nullable con default `true`;
2. colonna `PublishAtUtc` nullable;
3. backfill automatico per i record esistenti:
   - `IsPublished = true`
   - `PublishAtUtc = null`
4. indice raccomandato per query frequenti, per esempio su:
   - `State`
   - `IsPublished`
   - `StartAtUtc`

Indice possibile:

- `IX_Shows_State_IsPublished_StartAtUtc`

### 11.3 Nessuna modifica schema film nello Step B

Non è necessaria una nuova colonna su `Film` per il lifecycle.

Il lifecycle film continua a usare `Film.Stato` + `DataRilascio`.

---

## 12. Step B - Regole backend dettagliate

### 12.1 Servizio lifecycle catalogo esteso

Lo stesso `ICatalogLifecycleService` introdotto nello Step A va esteso con un secondo metodo:

```csharp
Task<int> PublishDueShowsAsync(CancellationToken cancellationToken = default);
```

Responsabilità:

- trovare show con:
  - `State == Scheduled`
  - `IsPublished == false`
  - `PublishAtUtc.HasValue`
  - `PublishAtUtc <= DateTime.UtcNow`
- impostare `IsPublished = true`
- lasciare invariato `PublishAtUtc` oppure normalizzarlo a `nowUtc` solo se serve uniformità; raccomandazione: **lasciarlo invariato** per conservare l'istante pianificato originario.

### 12.2 Ordine di esecuzione lifecycle

Ad ogni run del lifecycle service, eseguire in quest'ordine:

1. `PromoteReleasedFilmsAsync()`
2. `PublishDueShowsAsync()`

Motivo:

- prima si porta il film nello stato coerente di cartellone;
- poi si rendono pubblici gli show.

### 12.3 Predicato di visibilità pubblica show

Introdurre un helper riusabile nel layer servizi, ad esempio in `ShowService` o helper dedicato.

Predicato canonico:

```csharp
show.State != ShowState.Cancelled &&
(
    show.IsPublished ||
    (show.PublishAtUtc.HasValue && show.PublishAtUtc.Value <= DateTime.UtcNow)
)
```

Scopo:

- evitare finestre di incoerenza se il timer lifecycle non è ancora passato ma l'istante di pubblicazione è già scaduto.

### 12.4 Regole create/update single show

File da modificare:

- `backend/FilmAPI/DTO/ShowDTO.cs`
- `backend/FilmAPI/Services/ShowService.cs`

Nuovi campi DTO raccomandati:

```csharp
public bool? IsPublished { get; set; }
public DateTime? PublishAtUtc { get; set; }
```

Regole su create:

1. Se il film è `InCartellone` e il client non specifica nulla:
   - `IsPublished = true`
   - `PublishAtUtc = null`
2. Se il film è `InArrivo` e il client non specifica nulla:
   - `IsPublished = false`
   - `PublishAtUtc = releaseDate at 00:00:00 UTC`
3. Se il client forza publish immediato:
   - `IsPublished = true`
   - `PublishAtUtc = nowUtc`
   - se film era `InArrivo`, promuoverlo a `InCartellone`
4. Se il client salva show nascosto manualmente:
   - `IsPublished = false`
   - `PublishAtUtc = valore fornito oppure default releaseDateUtc`

Regole su update:

1. publish manuale:
   - `IsPublished = true`
   - `PublishAtUtc = nowUtc`
   - se film era `InArrivo`, promuoverlo a `InCartellone`
2. unpublish manuale:
   - `IsPublished = false`
   - `PublishAtUtc = null` oppure valore futuro scelto
3. cambiare `PublishAtUtc` su show nascosto non deve influire su conflitti sala, seat prices o durata.

### 12.5 Regole batch planning

File da modificare:

- `backend/FilmAPI/DTO/ShowDTO.cs`
- `backend/FilmAPI/Services/ShowService.cs`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`

Per il batch planning si raccomanda di aggiungere i campi a livello di richiesta batch, non sulla singola entry, perché il batch rappresenta normalmente una singola strategia di pubblicazione per un film.

Estensione raccomandata:

```csharp
public class BatchShowPlanRequestDTO
{
    public int FilmId { get; set; }
    public int CinemaId { get; set; }
    public bool? IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public List<BatchShowEntryDTO> Entries { get; set; } = new();
}
```

Default batch:

1. film `InCartellone`:
   - `IsPublished = true`
   - `PublishAtUtc = null`
2. film `InArrivo`:
   - `IsPublished = false`
   - `PublishAtUtc = releaseDate midnight UTC`

### 12.6 Regole `FuoriCartellone`

`FilmService.UpdateAsync` oggi conta gli show futuri non cancellati.

La regola va mantenuta e chiarita: gli show nascosti contano comunque come show attivi.

Quindi il conteggio deve continuare a considerare:

- `State != Cancelled`

senza filtrare per pubblicazione.

### 12.7 Nessuna retrocessione automatica film

Anche nello Step B il piano non introduce una retrocessione automatica da `InCartellone` a `InArrivo` quando gli show spariscono.

Questa scelta mantiene il comportamento coerente con la decisione già emersa: superata la `DataRilascio`, il film non deve tornare automaticamente `InArrivo`.

### 12.8 Hardening del contratto UTC

Lo Step B deve includere una sotto-attività tecnica esplicita di consolidamento UTC sui flussi show/programmazione.

Azioni minime richieste:

1. eliminare la logica server dipendente da `ToUniversalTime()` su `DateTime` non esplicitamente UTC in `ProgrammazioneService.GetCinemaScheduleAsync`;
2. introdurre una normalizzazione server-side chiara per i parametri query `dateFrom` / `dateTo` e per gli altri `DateTime` che entrano negli endpoint show;
3. verificare se è opportuno introdurre una serializzazione JSON esplicita/centralizzata per i `DateTime` UTC esposti dalle API;
4. riallineare le pagine frontend che ancora usano `new Date(rawUtc)` sui campi server-side invece di `parseUtcDateTime(...)`.

Scopo:

- evitare regressioni del tipo già osservato in passato su PDF, prenotazioni e orari visualizzati.

---

## 13. Step B - Endpoint e policy di accesso

### 13.1 `GET /shows`

File da modificare:

- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`
- `backend/FilmAPI/Services/IShowService.cs`
- `backend/FilmAPI/Services/ShowService.cs`

Evoluzione raccomandata:

1. aggiungere parametro query `includeHidden=false`;
2. se il caller non è `CinemaStaff` / `PowerUser` / `Admin`, `includeHidden=true` va ignorato oppure rifiutato; raccomandazione: **ignorarlo**;
3. i caller anonimi vedono solo show pubblici;
4. i caller autorizzati possono richiedere anche gli show nascosti.

### 13.2 `GET /shows/{id}`

Regola raccomandata:

- se lo show non è pubblico e il caller non è autorizzato a vedere hidden, restituire `404`.

Motivo:

- non esporre indirettamente l'esistenza di show nascosti.

### 13.3 `GET /shows/occupancy`

File da modificare:

- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`

Cambio richiesto:

- rimuovere `.AllowAnonymous()`;
- usare `.RequireAuthorization("CinemaStaffOrPowerUserOrAdmin")`.

Regola dati:

- restituire tutti gli show `Scheduled` non cancellati, pubblici e non pubblici.

Motivo:

- il planner admin deve vedere ogni occupazione reale della sala.

### 13.4 `/programmazione/films`

File da modificare:

- `backend/FilmAPI/Services/ProgrammazioneService.cs`

Regola:

- tutti i conteggi e le disponibilità che oggi usano "show non cancellati" devono passare a "show pubblici non cancellati".

In particolare:

1. `showCountsByFilm`
2. `hasAnyShowByFilm`
3. `prossimoShowByFilm`
4. `disponibileNelCinemaByFilm`
5. `FilmScheda` show calendar
6. `CinemaSchedule` giornaliero

### 13.5 Home page featured

File impattati:

- `frontend/CineBase.Web/wwwroot/js/pages/home.js`
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`
- `backend/FilmAPI/Services/ShowService.cs`

Regola:

- la home continua a chiamare `API.getShows({ dateFrom })`, ma per caller anonimo il backend deve restituire solo show pubblici.

### 13.6 Seat map, hold e checkout

File da modificare:

- `backend/FilmAPI/Services/SeatHoldService.cs`
- eventuali endpoint checkout che validano lo show

Regola:

- show non pubblico = non acquistabile dall'utente finale.

Comportamento raccomandato:

- seat map/hold/checkout su show non pubblico devono restituire un errore equivalente a "show non disponibile" e non esporre dettagli non necessari.

---

## 14. Step B - Seeder dettagliato

### 14.1 Obiettivo seeder Step B

Quando il seeder sceglie film `InArrivo`, non deve più lasciarli senza show per definizione.

Deve invece:

1. continuare a marcare il film come `InArrivo`;
2. creare show futuri per quel film nella finestra di scheduling compatibile;
3. salvare tali show come non pubblici fino alla release.

### 14.2 Modifica a `UpsertShowsAsync`

File da modificare:

- `backend/scripts/FilmApiSeeder/Program.cs`

Modifica chiave:

- rimuovere la dipendenza totale da `scheduledFilms = seededFilms.Where(f => !f.IsComingSoonOnly)`

Nuovo comportamento:

- il picker può considerare anche film `InArrivo`, purché `scheduleDate >= film.DataRilascio`;
- gli show creati per film `InArrivo` devono avere:
  - `IsPublished = false`
  - `PublishAtUtc = releaseDate midnight UTC`

Nota importante:

- `PickFilm(...)` è già compatibile con il vincolo data, perché filtra con `DataRilascio <= scheduleDate`;
- quindi la modifica principale è smettere di escludere a priori i `coming soon only`.

### 14.3 Eliminazione di `DateOnly.MinValue`

File da modificare:

- `backend/scripts/FilmApiSeeder/Program.cs`
- documentazione seeder correlata

Azioni richieste:

1. rimuovere in `GraduateInArrivoFilmsAsync` l'assegnazione:
   - `film.DataRilascio = DateOnly.MinValue`
2. aggiornare tutti i filtri che oggi usano `DataRilascio != DateOnly.MinValue`

### 14.4 Nuova regola tecnica del seeder

Per sostituire la scorciatoia `DateOnly.MinValue`, la regola tecnica raccomandata è questa:

Un film è eleggibile come nuovo `InArrivo` del seeder solo se:

1. non ha alcuno show associato di qualunque stato;
2. non è già `InArrivo`;
3. non ha dati protetti (`Biglietti`, `Ordini`, `ShowPostiStato`, `ShowCancellations`), come già previsto;
4. appartiene al pool snapshot/TMDB disponibile per il seed.

Motivazione:

- nello Step B, un film scelto come `InArrivo` riceverà immediatamente show nascosti;
- quindi smetterà di essere eleggibile da solo, senza dover alterare `DataRilascio`.

### 14.5 Edge case da gestire esplicitamente

Se per una ragione eccezionale un film `InArrivo` venisse creato dal seeder senza alcuno show, la regola sopra potrebbe renderlo nuovamente eleggibile in un ciclo futuro dopo la promozione a `InCartellone`.

Per questo motivo, durante l'implementazione reale del seeder Step B, va verificato uno di questi due approcci:

1. garantire che il seeder assegni sempre almeno uno show ai film `InArrivo` selezionati;
2. introdurre una guardia aggiuntiva nel pool candidati per escludere film già passati in un ciclo coming-soon del seeder.

Raccomandazione:

- preferire l'approccio 1 per mantenere il modello più pulito e senza nuovo stato persistito tecnico.

### 14.6 Fusi orari nel seeder

Il seeder oggi genera `StartAtUtc` convertendo slot Roma in UTC. Questo può restare invariato.

Per la pubblicazione, invece, il piano approvato usa UTC puro:

- `PublishAtUtc = releaseDate 00:00:00Z`

Quindi non va riutilizzata la conversione Roma -> UTC per l'istante di pubblicazione, salvo future decisioni diverse.

---

## 15. Step B - DTO, mapping e frontend admin

### 15.1 DTO backend

File da modificare:

- `backend/FilmAPI/DTO/ShowDTO.cs`

Campi da aggiungere a `ShowDTO`:

```csharp
public bool IsPublished { get; set; }
public DateTime? PublishAtUtc { get; set; }
```

Campi da aggiungere a `ShowCreateDTO` e `ShowUpdateDTO`:

```csharp
public bool? IsPublished { get; set; }
public DateTime? PublishAtUtc { get; set; }
```

### 15.2 Mapping `Show -> ShowDTO`

File da modificare:

- `backend/FilmAPI/Services/ShowService.cs`

`MapToDTO` deve includere i nuovi campi.

### 15.3 Pagina admin show

File da modificare:

- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`

UI minima raccomandata:

1. nuova colonna badge stato pubblicazione:
   - `Pubblico`
   - `Nascosto`
   - `Auto-publish programmato`
2. filtro elenco:
   - `Solo pubblici`
   - `Solo nascosti`
   - `Tutti`
3. nel form single show:
   - toggle `Pubblica subito`
   - campo opzionale `PublishAtUtc`
4. nel batch planner:
   - toggle `Pubblica subito`
   - oppure default automatico in base a stato film

### 15.4 Dashboard admin

File da modificare:

- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js`

Motivo:

- oggi usa `API.getShows()` senza filtri;
- dopo Step B il dashboard backoffice deve vedere anche show nascosti.

Modifica raccomandata:

- chiamare `API.getShows({ includeHidden: true })` quando l'utente è autorizzato.

### 15.5 API client frontend

File da modificare:

- `frontend/CineBase.Web/wwwroot/js/api.js`

Azioni:

1. estendere `getShows(params)` con supporto a `includeHidden`;
2. mantenere default `includeHidden` assente/false;
3. rendere `getShowsOccupancy` coerente con l'endpoint autenticato.

---

## 16. Step B - Test da implementare

### 16.1 Backend integration test

Area `ShowService` / endpoint show:

1. show nascosto non visibile da anonimo in `GET /shows`;
2. show nascosto visibile da `CinemaStaff` autorizzato con `includeHidden=true`;
3. show nascosto non visibile da anonimo in `GET /shows/{id}`;
4. `GET /shows/occupancy` richiede autenticazione backoffice;
5. occupancy include show nascosti.

Area lifecycle:

6. show con `PublishAtUtc <= now` risulta pubblico anche prima della normalizzazione del timer;
7. `PublishDueShowsAsync` normalizza `IsPublished = true`;
8. film `InArrivo` con hidden show alla release viene promosso;
9. manual publish di hidden show promuove film a `InCartellone`.

Area programmazione pubblica:

10. `/programmazione/films?tab=evidenza` non conta show nascosti;
11. `/films/{id}/scheda` non mostra show nascosti a caller anonimo;
12. `/my-cinemas/{cinemaId}/schedule` non mostra show nascosti.

Area checkout:

13. seat map su show nascosto non disponibile all'utente finale;
14. hold su show nascosto fallisce;
15. checkout su show nascosto fallisce.

Area film state:

16. `FuoriCartellone` continua a bloccare publish/create/update/plan show;
17. hidden show contano in `GET /films/{id}/show-count`.

Area seeder:

18. i film `InArrivo` seedati ricevono show con `IsPublished = false`;
19. `PublishAtUtc` dei show seedati corrisponde alla release date UTC midnight;
20. `GraduateInArrivoFilmsAsync` non altera più `DataRilascio`.

### 16.2 Frontend / browser test raccomandati

1. admin shows list mostra badge pubblicazione;
2. filtro `Solo nascosti` funziona;
3. planner batch crea show nascosti per film `InArrivo`;
4. show nascosti non compaiono in programmazione pubblica;
5. dashboard backoffice continua a funzionare con `includeHidden=true`.

---

## 17. Step B - Sequenza implementativa consigliata

Per ridurre regressioni, implementare nello Step B in questo ordine:

1. schema `Show` + migration;
2. DTO/mapping show;
3. estensione `ICatalogLifecycleService` con autopublish show;
4. filtri backend per show pubblici/non pubblici;
5. auth `GET /shows/occupancy`;
6. seat map / hold / checkout hidden-safe;
7. admin UI show;
8. dashboard admin;
9. seeder;
10. test backend completi;
11. test browser;
12. deploy backend;
13. deploy frontend;
14. deploy seeder aggiornato.

---

## 18. Rollout operativo completo

### 18.1 Rollout Step A

- deploy backend solo
- verifiche funzionali rapide
- osservazione produzione demo per 24-48h

### 18.2 Rollout Step B

Ordine consigliato:

1. backend con migration e supporto hidden show
2. frontend admin aggiornato
3. seeder aggiornato
4. test di regressione su programmazione pubblica e checkout

### 18.3 Strategia di backward compatibility

Durante lo Step B:

- tutti gli show esistenti saranno backfillati come pubblici;
- quindi il rollout non deve alterare la programmazione attuale visibile agli utenti;
- il nuovo comportamento si applicherà solo agli show creati con i nuovi flussi o ai futuri seed.

---

## 19. Rischi principali e mitigazioni

### 19.1 Rischio: leak di show nascosti a utenti anonimi

Mitigazione:

- centralizzare il predicato di visibilità pubblica;
- coprire con test integration ogni endpoint pubblico che usa show.

### 19.2 Rischio: regressione del planner admin

Mitigazione:

- cambiare `GET /shows/occupancy` insieme alla UI admin;
- testare i conflitti sala con show pubblici e nascosti.

### 19.3 Rischio: film promossi senza show e reselezionati dal seeder

Mitigazione:

- garantire che lo Step B assegni show ai film `InArrivo` seedati;
- verificare l'eleggibilità seeder con test dedicati.

### 19.4 Rischio: comportamenti diversi tra UTC e attese utente

Mitigazione:

- documentare esplicitamente che il backend usa UTC;
- mostrare chiaramente le date/ore nel backoffice;
- valutare in futuro una change request separata se si vuole semantica Roma-local per publish.

---

## 20. Criteri di accettazione finali

### 20.1 Accettazione Step A

- nessun film con release scaduta resta `InArrivo`;
- `DataRilascio` non viene alterata;
- nessuna migration;
- nessuna regressione su suite backend.

### 20.2 Accettazione Step B

- un film `InArrivo` può avere show nel DB senza esporli al pubblico;
- gli show diventano pubblici automaticamente alla release UTC o per azione manuale;
- gli utenti pubblici non vedono show nascosti in nessun endpoint pubblico;
- `CinemaStaff` / `PowerUser` / `Admin` vedono gli show nascosti nei flussi backoffice autorizzati;
- `GET /shows/occupancy` è autenticato e include hidden;
- i show nascosti contano come show attivi per le regole `FuoriCartellone`;
- `DataRilascio` resta sempre quella reale;
- il seeder non usa più `DateOnly.MinValue`.

---

## 21. Deliverable attesi

### Step A

- servizio lifecycle catalogo
- hosted service periodico
- test backend lifecycle
- deploy backend

### Step B

- migration schema show
- estensione backend show/programmazione/checkout
- aggiornamento admin frontend
- aggiornamento seeder
- aggiornamento test backend e browser
- documentazione tecnica e operativa aggiornata
