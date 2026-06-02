# Studio di fattibilità - Lifecycle film InArrivo e show pianificati

Data: 2026-06-02
Stato: **Bozza tecnica da validare**

---

## 1. Scopo

Verificare con il codice reale:

- se l'ipotesi di drift dei film `InArrivo` sia corretta;
- come vengano classificati oggi i film `InArrivo`, `InCartellone` e `FuoriCartellone`;
- se sia fattibile introdurre show pianificati ma non visibili al pubblico prima della data di rilascio;
- quali impatti avrebbe la modifica su seeder, backend, pagine pubbliche, admin/power user, checkout e test.

---

## 2. File analizzati

- `backend/FilmAPI/Model/FilmStatus.cs`
- `backend/FilmAPI/Model/Film.cs`
- `backend/FilmAPI/Model/Show.cs`
- `backend/FilmAPI/Model/ShowState.cs`
- `backend/FilmAPI/Services/FilmService.cs`
- `backend/FilmAPI/Services/ShowService.cs`
- `backend/FilmAPI/Services/ProgrammazioneService.cs`
- `backend/FilmAPI/Services/SeatHoldService.cs`
- `backend/FilmAPI/Services/TmdbImportService.cs`
- `backend/FilmAPI/Endpoints/FilmsEndpoints.cs`
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`
- `backend/FilmAPI/Endpoints/ProgrammazioneEndpoints.cs`
- `backend/FilmAPI/Migrations/20260523182615_AddFilmStatusAndTmdbId.cs`
- `backend/scripts/FilmApiSeeder/Program.cs`
- `tests/backend/Integration/FilmIntegrationTests.cs`
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`
- `frontend/CineBase.Web/wwwroot/js/pages/home.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`

---

## 3. Sintesi esecutiva

L'ipotesi è **confermata**.

Oggi il sistema non promuove automaticamente un film da `InArrivo` a `InCartellone` solo perché la `DataRilascio` è arrivata o passata. La promozione automatica esiste soltanto in due casi:

1. quando il seeder gira in append mode e invoca `GraduateInArrivoFilmsAsync` (`backend/scripts/FilmApiSeeder/Program.cs:112-117`, `887-940`);
2. quando un admin/power user crea o pianifica il primo show per quel film (`backend/FilmAPI/Services/ShowService.cs:142-199`, `606-724`).

Quindi, se un film seedato come `InArrivo` non riceve nuove azioni applicative, può restare `InArrivo` anche dopo la data di rilascio.

La proposta di introdurre show già pianificati ma non ancora visibili al pubblico è **fattibile**, ma richiede una modifica trasversale e non può essere implementata riusando l'attuale `ShowState`, perché oggi `ShowState` modella solo `Scheduled` e `Cancelled` ed è già usato da refund, seat map, holds, checkout e query pubbliche.

La raccomandazione tecnica è:

1. introdurre una **seconda dimensione** per la pubblicazione degli show, separata da `ShowState`;
2. aggiungere una **riconciliazione automatica del lifecycle film** per evitare che `InArrivo` resti stale;
3. gestire il rollout in **due step**: hotfix rapido del drift logico, poi modello completo con show pianificati non pubblici.

---

## 4. Classificazione attuale verificata

### 4.1 Stato film persistito

L'enum è esplicito e persistito su `Film.Stato`:

- `InArrivo = 0`
- `InCartellone = 1`
- `FuoriCartellone = 2`

Riferimenti:

- `backend/FilmAPI/Model/FilmStatus.cs:3-8`
- `backend/FilmAPI/Model/Film.cs:39-43`

### 4.2 Come viene determinato oggi `InArrivo`

Nel codice applicativo attuale un film è `InArrivo` **quando `film.Stato == FilmStatus.InArrivo`**. Non viene ricalcolato dinamicamente dal fatto di avere o non avere show.

Evidenze:

- `GET /films?stato=InArrivo` filtra direttamente su `Film.Stato` in `FilmService.GetPagedAsync` (`backend/FilmAPI/Services/FilmService.cs:58-129`);
- la tab pubblica `uscita` usa `film.Stato == FilmStatus.InArrivo` in `ProgrammazioneService` (`backend/FilmAPI/Services/ProgrammazioneService.cs:81-97`);
- i test backend verificano esplicitamente questa semantica (`tests/backend/Integration/FilmIntegrationTests.cs:35-48`, `tests/backend/Integration/ProgrammazioneIntegrationTests.cs:394-427`).

Conclusione: oggi `InArrivo` non significa tecnicamente "nessuno show"; significa "stato esplicito del film impostato a InArrivo".

### 4.3 Come viene determinato oggi `InCartellone`

Nel codice applicativo attuale un film è `InCartellone` **quando `film.Stato == FilmStatus.InCartellone`**.

Evidenze:

- `GET /films?stato=InCartellone` filtra direttamente su `Film.Stato` (`backend/FilmAPI/Services/FilmService.cs:58-129`);
- la home chiama `getFilms({ stato: 'InCartellone' })` e `getFilms({ stato: 'InArrivo' })` in parallelo (`frontend/CineBase.Web/wwwroot/js/pages/home.js:31-33`);
- la tab `evidenza` richiede sia show entro 7 giorni sia `film.Stato == FilmStatus.InCartellone` (`backend/FilmAPI/Services/ProgrammazioneService.cs:83-92`).

Conclusione: `InCartellone` è anch'esso uno stato persistito, non una semplice derivazione dal fatto di avere show futuri.

### 4.4 Come viene determinato oggi `FuoriCartellone`

`FuoriCartellone` è uno stato esplicito che esclude il film dal perimetro pubblico e blocca varie operazioni operative.

Evidenze:

- la query pubblica `/programmazione/films` esclude `FuoriCartellone` alla radice (`backend/FilmAPI/Services/ProgrammazioneService.cs:27-32`);
- `ShowService.CreateAsync`, `UpdateAsync` e `PlanShowsAsync` bloccano la gestione show su film `FuoriCartellone` (`backend/FilmAPI/Services/ShowService.cs:162-164`, `239-240`, `618-619`);
- `SeatHoldService` blocca seat map e hold se il film è `FuoriCartellone` (`backend/FilmAPI/Services/SeatHoldService.cs:49-54`, `182-186`);
- `FilmService.UpdateAsync` ha una protezione specifica quando si tenta di passare a `FuoriCartellone` con show futuri ancora attivi (`backend/FilmAPI/Services/FilmService.cs:215-250`).

---

## 5. Comportamento reale del seeder

### 5.1 Flusso corrente

Il seeder esegue questo flusso:

1. carica o aggiorna i film;
2. in reset mode sceglie alcuni film `InArrivo`;
3. in append mode promuove gli `InArrivo` scaduti e poi sceglie nuovi `InArrivo`;
4. genera la programmazione show.

Riferimento: `backend/scripts/FilmApiSeeder/Program.cs:86-127`.

### 5.2 Come il seeder crea i film `InArrivo`

`PrepareComingSoonFilmsAsync`:

- seleziona film eleggibili senza show attivi e senza dati "protetti";
- imposta `film.DataRilascio = today + offset`;
- imposta `film.Stato = FilmStatus.InArrivo`;
- marca il record seedato con `IsComingSoonOnly = true`.

Riferimento: `backend/scripts/FilmApiSeeder/Program.cs:816-885`.

Il test `AppendMode_SkipsPrepareComingSoonFilms_DoesNotModifyFilmStatus` e il test che invoca `PrepareComingSoonFilmsAsync` confermano questa semantica (`tests/backend/Integration/FilmApiSeederIntegrationTests.cs:619-676`).

### 5.3 Come il seeder decide se generare show

`UpsertShowsAsync` genera gli show soltanto per:

- `seededFilms.Where(f => !f.IsComingSoonOnly)`

Riferimento: `backend/scripts/FilmApiSeeder/Program.cs:1248-1260`.

Questo significa che i film marcati come "coming soon only" vengono **esclusi completamente** dalla generazione degli show.

### 5.4 Dettaglio importante: l'algoritmo è già date-aware

`PickFilm(...)` considera già la `DataRilascio` e seleziona i film con:

- `!f.Film.DataRilascio.HasValue || f.Film.DataRilascio.Value <= scheduleDate`

Riferimento: `backend/scripts/FilmApiSeeder/Program.cs:1488-1519`.

Questa è un'evidenza utile: l'algoritmo di scheduling è già in grado di evitare slot prima della data di rilascio. Il vero blocco attuale non è il picker, ma l'esclusione totale dei `IsComingSoonOnly` in `UpsertShowsAsync`.

### 5.5 Append mode e promozione `InArrivo -> InCartellone`

In append mode il seeder promuove automaticamente i film `InArrivo` con `DataRilascio <= startDate`:

- `film.Stato = FilmStatus.InCartellone`;
- `film.DataRilascio = DateOnly.MinValue`.

Riferimento: `backend/scripts/FilmApiSeeder/Program.cs:887-940`.

Questo evita il drift solo quando il seeder viene rieseguito. Non lo evita durante il normale runtime dell'applicazione.

---

## 6. Verifica dell'ipotesi del bug logico

Scenario reale oggi:

1. oggi il seeder gira e imposta un film come `InArrivo` con `DataRilascio = oggi + 4`;
2. il seeder non crea show per quel film perché `IsComingSoonOnly = true`;
3. tra 4 o 5 giorni il backend non esegue nessuna promozione automatica basata solo sulla data;
4. il film continua a essere restituito come `InArrivo` dalla tab `uscita` e dalle API film;
5. il film non compare come `InCartellone` finché non succede uno di questi eventi:
   - gira di nuovo il seeder in append mode;
   - un operatore crea o pianifica almeno uno show.

Conclusione: il bug logico descritto è reale.

---

## 7. Gap tra regola di business desiderata e modello attuale

La regola di business che emerge dalla richiesta è questa:

- `InArrivo` = film annunciato, non ancora pubblico come film in sala, ma eventualmente già pianificato internamente;
- `InCartellone` = film pubblico e fruibile nella programmazione;
- `FuoriCartellone` = film rimosso dal circuito pubblico.

Il modello attuale è più povero:

- `FilmStatus` viene usato come unico interruttore di visibilità/lifecycle lato film;
- gli show hanno solo `ShowState = Scheduled | Cancelled` (`backend/FilmAPI/Model/ShowState.cs:3-7`);
- tutti gli show `Scheduled` sono oggi leggibili da endpoint anonimi (`backend/FilmAPI/Endpoints/ShowsEndpoints.cs:14-63`);
- non esiste una nozione di "show pianificato ma non ancora pubblicato".

---

## 8. Validazione della proposta di cambiamento

### 8.1 Fattibilità

La proposta è **fattibile** e coerente con il dominio.

È anche compatibile con il seeder attuale, perché il picker degli show già rispetta la `DataRilascio`.

### 8.2 Punto critico: non riusare `ShowState`

Non è consigliato trasformare `ShowState` in un contenitore di concetti diversi come:

- show pianificato ma nascosto;
- show pubblicato;
- show annullato.

Motivo:

- oggi `ShowState` è già usato per cancellazioni, rimborsi, checkout e query (`backend/FilmAPI/Services/ShowService.cs:273-286`, `366-405`; `backend/FilmAPI/Services/ShowCancellationService.cs:227-367`; `backend/FilmAPI/Services/PagamentoService.cs` con molte verifiche su show cancellato).

Mescolare "stato operativo" e "visibilità editoriale" aumenterebbe il rischio di regressioni funzionali.

### 8.3 Modello raccomandato

Si raccomanda di mantenere due assi distinti:

1. `FilmStatus` per il lifecycle editoriale del film.
2. Un nuovo attributo show per la pubblicazione pubblica.

La forma più pragmatica è:

- aggiungere su `Show` un campo tipo `PublishAtUtc` nullable;
- uno show è pubblico se `PublishAtUtc` è `null` oppure `<= nowUtc`;
- uno show è pianificato ma non pubblico se `PublishAtUtc > nowUtc`.

Per gli show seedati di un film `InArrivo` si può valorizzare:

- `PublishAtUtc = inizio del giorno di rilascio in fuso Roma`, oppure
- `PublishAtUtc = momento scelto di pubblicazione` se si desidera una finestra più precisa.

Questo approccio è più flessibile di un semplice booleano e non richiede di introdurre un secondo enum se non serve davvero.

### 8.4 Riconciliazione automatica del film

Per chiudere il bug logico serve comunque una riconciliazione del film, indipendentemente dagli show nascosti.

Regola raccomandata:

- se `film.Stato == InArrivo` e `film.DataRilascio <= today`, il film deve passare automaticamente a `InCartellone`.

Questa regola può essere implementata con un servizio idempotente di lifecycle richiamato:

1. all'avvio dell'applicazione;
2. con `BackgroundService` periodico;
3. opzionalmente in punti caldi applicativi, se si vuole un'ulteriore rete di sicurezza.

### 8.5 Nota critica su `DataRilascio = DateOnly.MinValue`

Oggi il seeder usa `DateOnly.MinValue` come marker tecnico quando promuove un film (`backend/scripts/FilmApiSeeder/Program.cs:907-908`).

Se la `DataRilascio` diventa il perno del lifecycle automatico e della pubblicazione differita degli show, questo pattern diventa fragile perché:

- perde il significato storico della data di rilascio;
- sovraccarica un dato di dominio con una semantica tecnica del seeder;
- rende più difficile spiegare e mantenere il sistema.

Raccomandazione: nel modello target conviene **preservare la vera `DataRilascio`** e sostituire quel marker con una strategia dedicata al seeder.

---

## 9. Impatti tecnici per area

### 9.1 Dominio e database

Impatto richiesto:

- nuova colonna su `Shows`, ad esempio `PublishAtUtc`;
- migrazione EF Core;
- backfill dei record esistenti con `PublishAtUtc = null` per renderli immediatamente pubblici.

### 9.2 Endpoint pubblici show

Impatto richiesto su:

- `GET /shows`;
- `GET /shows/{id}`;
- `GET /films/{id}/scheda`;
- `GET /my-cinemas/{cinemaId}/schedule`;
- `GET /programmazione/films` in tutte le logiche che contano o deducono disponibilità dagli show;
- home page che usa `getShows({ dateFrom })` per il ranking featured.

Oggi tutti questi flussi considerano ogni show non cancellato come pubblico:

- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs:14-63`
- `backend/FilmAPI/Services/ProgrammazioneService.cs:49-77`, `260-325`, `344-417`
- `frontend/CineBase.Web/wwwroot/js/pages/home.js:31-33`

Con show nascosti, queste query dovranno filtrare per visibilità pubblica.

### 9.3 Endpoint admin/power user

Impatto richiesto su:

- `ShowDTO`, `ShowCreateDTO`, `ShowUpdateDTO`, `BatchShowPlanRequestDTO` (`backend/FilmAPI/DTO/ShowDTO.cs:12-116`);
- `ShowService.CreateAsync`, `UpdateAsync`, `PlanShowsAsync`;
- pagina admin show `frontend/CineBase.Web/wwwroot/js/pages/shows.js`.

Effetti attesi:

- il backoffice deve poter vedere anche show non pubblici;
- deve poterli distinguere con badge/colonna dedicata;
- probabilmente servirà un filtro tipo `Pubblici / Pianificati non pubblici / Tutti`.

### 9.4 Occupancy e conflitti sala

`GET /shows/occupancy` oggi è anonimo e restituisce anche `FilmTitolo` (`backend/FilmAPI/Endpoints/ShowsEndpoints.cs:43-57`, `backend/FilmAPI/DTO/ShowDTO.cs:77-89`, `backend/FilmAPI/Services/ShowService.cs:578-604`).

Con show nascosti questo endpoint va rivalutato, perché oggi potrebbe esporre indirettamente show non pubblici.

Opzioni ragionevoli:

1. mantenerlo completo ma solo autenticato backoffice;
2. filtrarlo per i chiamanti anonimi.

### 9.5 Checkout, seat map e hold

Con show pianificati ma non pubblici, i normali utenti non devono poter:

- vedere la seat map;
- creare hold;
- avviare checkout.

Quindi `SeatHoldService` dovrà aggiungere un blocco esplicito per show non ancora pubblici, oltre ai blocchi già esistenti su `Cancelled` e `FuoriCartellone` (`backend/FilmAPI/Services/SeatHoldService.cs:23-143`, `145-260`).

### 9.6 Lifecycle film lato admin

La pagina admin film oggi espone solo i tre stati `InArrivo`, `InCartellone`, `FuoriCartellone` (`frontend/CineBase.Web/wwwroot/js/pages/films.js:517-520`, `660-663`).

Con il nuovo modello occorrerà decidere se:

- lasciare invariato il select film, trattando la pubblicazione show come concetto separato;
- oppure introdurre messaggi/indicatori che avvisino l'operatore che un film `InArrivo` ha già show pianificati ma non pubblici.

La prima opzione è più minimale e preferibile.

### 9.7 Seeder

Il seeder è l'area più direttamente impattata.

Modifiche attese:

- non escludere più in modo assoluto i `IsComingSoonOnly` dalla generazione show;
- usare la `DataRilascio` come gate naturale già presente in `PickFilm`;
- creare show futuri per i film `InArrivo` con `PublishAtUtc` valorizzato;
- mantenere il fallback "film annunciato senza show" quando la finestra di scheduling non arriva alla data di rilascio o quando non ci sono slot validi.

### 9.8 TMDB import e creazione film manuale

`TmdbImportService` oggi importa i film direttamente come `InCartellone` (`backend/FilmAPI/Services/TmdbImportService.cs:197-210`).

Va deciso se mantenerlo così oppure consentire anche import `InArrivo` con show non pubblici successivi.

La creazione manuale film oggi defaulta a `InArrivo` (`backend/FilmAPI/Services/FilmService.cs:145-178`; `tests/backend/Integration/FilmIntegrationTests.cs:93-113`). Questo resta compatibile con la proposta.

### 9.9 Cancellazione o rimozione show

Oggi non esiste una retrocessione automatica da `InCartellone` a `InArrivo` quando l'ultimo show viene cancellato o eliminato.

Evidenze:

- `ShowService.DeleteAsync` rimuove lo show ma non tocca `Film.Stato` (`backend/FilmAPI/Services/ShowService.cs:268-286`);
- `ShowCancellationService` annulla show e ordini, ma non modifica `Film.Stato` (`backend/FilmAPI/Services/ShowCancellationService.cs:227-367`);
- non esiste una logica che riporti il film a `InArrivo` quando gli show spariscono.

Questo comportamento non è necessariamente un bug, ma va deciso esplicitamente nel target model.

---

## 10. Strategia raccomandata di rollout

### 10.1 Step A - Hotfix rapido del bug logico online

Obiettivo: evitare subito che un film resti `InArrivo` dopo la data di rilascio.

Intervento minimo:

1. introdurre un servizio di riconciliazione lifecycle che promuova `InArrivo -> InCartellone` quando `DataRilascio <= today`;
2. eseguirlo a startup e periodicamente;
3. aggiungere test backend mirati.

Vantaggi:

- chiude il bug logico segnalato;
- impatto molto più piccolo;
- nessun cambiamento immediato su DTO show, checkout e frontend pubblico.

Limiti:

- non abilita ancora gli show pianificati ma nascosti;
- il seeder continuerà a creare film `InArrivo` senza show.

### 10.2 Step B - Modello completo con show pianificati non pubblici

Obiettivo: consentire al seeder e al backoffice di pianificare show futuri prima della pubblicazione al pubblico.

Intervento completo:

1. aggiungere `PublishAtUtc` su `Show`;
2. filtrare gli show pubblici in tutti gli endpoint anonimi;
3. mantenere visibili i record completi al backoffice;
4. impedire seat map/hold/checkout per show non pubblici;
5. modificare il seeder per creare show nascosti a partire dalla `DataRilascio`;
6. aggiungere badge e filtri admin;
7. riallineare test backend e frontend.

---

## 11. Valutazione finale

La proposta è architetturalmente corretta, ma il cambiamento è **medio-ampio** perché tocca contemporaneamente:

- dominio show;
- query pubbliche;
- query/admin show;
- checkout e seat map;
- seeder;
- test automatici;
- decisioni di lifecycle film.

La parte davvero necessaria per risolvere il problema già osservato in produzione demo è più piccola: basta introdurre la promozione automatica per data.

La parte "show pianificati ma non pubblici" è un'ottima evoluzione, ma conviene trattarla come seconda fase controllata.

---

## 12. Decisioni già chiuse con il committente

Le seguenti decisioni risultano già approvate:

1. Quando arriva la `DataRilascio`, il film deve passare a `InCartellone` **anche se non ha ancora show**. Questo evita lo stato logicamente errato di `InArrivo` oltre la data prevista.
2. Gli show non pubblici devono essere visibili anche a `CinemaStaff` del cinema assegnato, oltre che a `Admin` e `PowerUser`.
3. La pubblicazione degli show deve supportare sia:
   - pubblicazione automatica alla `DataRilascio`;
   - controllo manuale di publish/unpublish del singolo show.
4. Gli show non pubblici devono comunque contare come show attivi quando si tenta di portare un film a `FuoriCartellone`.
5. Il rollout va diviso in due step:
   - prima hotfix rapido del drift `InArrivo -> InCartellone`;
   - poi modello completo con show pianificati non pubblici.

---

## 13. Decisioni residue chiuse

Le ultime decisioni residue risultano ora chiuse:

1. `GET /shows/occupancy` nel modello nuovo può diventare endpoint autenticato per `CinemaStaff`, `PowerUser` e `Admin`.
2. La vera `DataRilascio` va preservata anche dopo la promozione del film.
3. L'uso di `DateOnly.MinValue` come marker tecnico del seeder va eliminato.
4. La scorciatoia attuale del seeder va sostituita con una regola tecnica dedicata, da progettare esplicitamente durante la fase implementativa del modello completo.

---

## 14. Chiarimenti operativi sui punti ancora aperti

### 14.1 A cosa serve `GET /shows/occupancy`

`GET /shows/occupancy` serve oggi al planner della pagina admin show per caricare gli slot già occupati in una sala, dentro un intervallo temporale, e impedire sovrapposizioni durante la pianificazione batch.

Evidenze:

- endpoint: `backend/FilmAPI/Endpoints/ShowsEndpoints.cs:43-57`
- servizio: `backend/FilmAPI/Services/ShowService.cs:578-604`
- uso frontend backoffice: `frontend/CineBase.Web/wwwroot/js/api.js:629-635`, `frontend/CineBase.Web/wwwroot/js/pages/shows.js:1680-1799`

Quindi non è un endpoint pensato per l'utente pubblico finale. È una utility del backoffice per la griglia di pianificazione sale/show.

Per questo motivo, nel modello nuovo la scelta approvata è:

- renderlo **autenticato** e disponibile ai ruoli che gestiscono show (`CinemaStaff`, `PowerUser`, `Admin`);
- continuare a restituire anche gli show non pubblici, perché servono comunque per bloccare le sovrapposizioni sala.

Questa è anche la scelta più sicura, perché oggi l'endpoint espone `FilmTitolo`, `ShowId`, inizio e fine occupazione.

### 14.2 Implicazioni della scelta su `DataRilascio`

Oggi il seeder, quando promuove un film `InArrivo`, imposta:

- `film.Stato = InCartellone`
- `film.DataRilascio = DateOnly.MinValue`

Riferimento: `backend/scripts/FilmApiSeeder/Program.cs:905-909`.

Se manteniamo questo comportamento:

- vantaggio: il seeder continua a distinguere facilmente i film già "consumati" nel proprio ciclo interno;
- svantaggio: si perde la data reale di rilascio nel dato persistito;
- svantaggio: la semantica di `DataRilascio` smette di essere pura e diventa un mix tra dato di dominio e flag tecnico;
- svantaggio: nel modello futuro con publish automatico degli show, la `DataRilascio` serve proprio come riferimento stabile di business, quindi alterarla complica la logica.

Se invece preserviamo la vera `DataRilascio`:

- vantaggio: il dato resta storicamente corretto;
- vantaggio: la regola "pubblica lo show alla data del film" resta semplice e leggibile;
- vantaggio: la UI pubblica e admin può mostrare sempre la data reale senza ambiguità;
- svantaggio: il seeder deve smettere di usare `DateOnly.MinValue` come scorciatoia e deve introdurre una regola tecnica diversa per capire quali film sono già passati nel suo ciclo.

Decisione approvata: **preservare la vera `DataRilascio`** e rimuovere gradualmente l'uso di `DateOnly.MinValue`, perché nel modello target la data di rilascio diventa un dato di dominio troppo importante per essere riutilizzato come marker tecnico.

### 14.3 Stato finale delle decisioni

Le decisioni di business e di perimetro per questo studio risultano ora chiuse.

Resta da definire in implementazione soltanto il dettaglio tecnico della nuova regola interna del seeder che dovrà sostituire l'attuale marker `DateOnly.MinValue`, senza alterare il significato di `DataRilascio`.

---

## 15. Verifiche eseguite

- Nessuna modifica codice applicativo in questa attività: analisi documentale e di codice reale.
- Nessuna suite test eseguita: lo studio si basa sulla lettura puntuale delle implementazioni e dei test esistenti.
