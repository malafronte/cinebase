# Hardening del contratto UTC Date/Time

Data: 2026-06-02
Stato: **Documento tecnico operativo**

---

## 1. Scopo

Fissare e blindare il contratto temporale di CineBase prima della fase B del piano di adeguamento del lifecycle di film e show.

Contratto desiderato:

1. il server gestisce sempre date/istanti in UTC;
2. il client adatta il dato alla timezone locale solo in visualizzazione;
3. le trasformazioni di visualizzazione lato server (PDF, email, report) devono essere esplicite e partire da input UTC affidabile.

Questo documento nasce da una verifica del codice reale backend/frontend e serve a:

- chiarire dove il contratto UTC è già rispettato;
- identificare i punti fragili o non coerenti;
- definire una mini-patch UTC trasversale;
- stabilire se lo Step A del lifecycle film sia implementabile subito oppure se richieda prima una patch UTC minima.

---

## 2. File analizzati

- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Services/ProgrammazioneService.cs`
- `backend/FilmAPI/Services/ShowService.cs`
- `backend/FilmAPI/Services/SeatHoldService.cs`
- `backend/FilmAPI/Services/ShowDateTimeFormatter.cs`
- `backend/FilmAPI/Services/PdfService.cs`
- `backend/FilmAPI/Services/EmailService.cs`
- `backend/FilmAPI/Services/DashboardStatsService.cs`
- `backend/FilmAPI/DTO/ShowDTO.cs`
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`
- `backend/FilmAPI/DTO/CheckoutDTO.cs`
- `backend/scripts/FilmApiSeeder/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/utils.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js`
- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`

---

## 3. Sintesi esecutiva

Il codicebase è **prevalentemente orientato a UTC**, ma il contratto non è ancora blindato in modo uniforme.

### 3.1 Cose già corrette o nella direzione giusta

- i nomi dei campi temporali principali sono espliciti: `StartAtUtc`, `CreatedAtUtc`, `UpdatedAtUtc`, `PaidAtUtc`, `CheckoutExpiresAtUtc`;
- il backend usa spesso `DateTime.UtcNow` come riferimento di business;
- il frontend possiede già un helper condiviso che assume UTC per i valori server-side:
  - `frontend/CineBase.Web/wwwroot/js/utils.js:1-10`
- PDF ed email usano un formatter esplicito che interpreta l'input come UTC e poi lo converte per la resa leggibile:
  - `backend/FilmAPI/Services/ShowDateTimeFormatter.cs:24-30`
  - `backend/FilmAPI/Services/PdfService.cs:45`
  - `backend/FilmAPI/Services/EmailService.cs:162`, `261`

### 3.2 Punti fragili reali emersi dal codice

1. Non esiste una garanzia centralizzata che tutti i `DateTime` serializzati dal backend escano sempre come UTC con suffisso esplicito `Z`.
2. Esiste almeno una query backend che dipende dal timezone locale del server:
   - `backend/FilmAPI/Services/ProgrammazioneService.cs:340-342`
3. Esistono pagine frontend che leggono valori UTC dal server usando ancora `new Date(rawValue)` invece dell'helper `parseUtcDateTime(...)`:
   - `frontend/CineBase.Web/wwwroot/js/pages/settings.js:20`, `94`
   - `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js:56`
4. Gli endpoint show che accettano `DateTime` in query/body non mostrano oggi una normalizzazione UTC coerente e centralizzata all'ingresso.

### 3.3 Valutazione sullo Step A

Lo **Step A è fattibile subito**, perché lavora soprattutto su:

- `Film.Stato`
- `Film.DataRilascio` (`DateOnly`)
- `DateTime.UtcNow`

e non dipende direttamente dai flussi più fragili di serializzazione/parsing di `StartAtUtc`.

Tuttavia, se l'obiettivo è davvero "blindare" il contratto UTC prima di espandere il dominio temporale con la parte B, è fortemente raccomandata una **mini-patch UTC preliminare o contestuale** allo Step A.

Conclusione raccomandata:

1. eseguire prima una mini-patch UTC trasversale, piccola e mirata;
2. poi implementare Step A;
3. solo dopo avviare Step B.

---

## 4. Contratto temporale target

## 4.1 Principi generali

1. Tutti gli istanti persistiti e trasmessi dal backend sono UTC.
2. Tutti i `DateTime` con suffisso semantico `Utc` devono essere trattati come UTC in ogni layer.
3. I `DateOnly` rappresentano date di dominio senza timezone.
4. Il frontend converte i valori UTC ricevuti in ora locale solo per la visualizzazione.
5. I filtri e le query date/time devono definire esplicitamente se rappresentano:
   - un istante UTC;
   - un giorno UTC;
   - un giorno locale poi tradotto in intervallo UTC.

## 4.2 Distinzione tra dato di business e resa visuale

Sono ammessi adattamenti di timezone in questi casi:

- frontend browser, per rendere leggibili gli orari all'utente;
- PDF e email, in quanto artefatti di presentazione.

Non sono ammessi adattamenti impliciti o dipendenti dall'ambiente in questi casi:

- query DB;
- serializzazione API;
- confronto di istanti lato backend;
- logica di business su scadenze, disponibilità, release, hold o checkout.

---

## 5. Audit del backend

## 5.1 Stato attuale complessivo

Il backend usa diffusamente `DateTime.UtcNow`, ma non ha ancora una policy UTC centralizzata e uniforme per:

- serializzazione JSON;
- normalizzazione dei `DateTime` in ingresso;
- costruzione dei range giornalieri.

## 5.2 Punto corretto: formatter di visualizzazione server-side

`ShowDateTimeFormatter` è coerente con il contratto atteso:

- assume UTC se il `Kind` non è marcato;
- converte esplicitamente verso il timezone di visualizzazione.

Riferimento:

- `backend/FilmAPI/Services/ShowDateTimeFormatter.cs:24-30`

Questo è corretto per PDF/email e non va rimosso.

## 5.3 Punto fragile critico: `ToUniversalTime()` ambiguo

In `ProgrammazioneService.GetCinemaScheduleAsync` oggi c'è:

```csharp
var dayStartUtc = targetDate.ToDateTime(TimeOnly.MinValue).ToUniversalTime();
var dayEndUtc = targetDate.AddDays(1).ToDateTime(TimeOnly.MinValue).ToUniversalTime();
```

Riferimento:

- `backend/FilmAPI/Services/ProgrammazioneService.cs:340-342`

Problema:

- `targetDate.ToDateTime(...)` crea un `DateTime` senza `Kind` UTC esplicito;
- `ToUniversalTime()` usa il timezone locale del server;
- il risultato può cambiare tra ambienti diversi o cambiare semanticamente il range atteso.

Questo è il punto backend più urgente da correggere.

## 5.4 Punto fragile: input `DateTime` non normalizzati centralmente

`ShowService.GetPagedAsync`, `GetByDateAsync` e `GetOccupancyAsync` accettano `DateTime` in ingresso ma non mostrano oggi una normalizzazione centralizzata del kind UTC.

Esempi:

- `backend/FilmAPI/Services/ShowService.cs:57-123`
- `backend/FilmAPI/Services/ShowService.cs:323-340`
- `backend/FilmAPI/Services/ShowService.cs:578-604`

Nota:

- in `PlanShowsAsync` c'è già una correzione utile per `DateTimeKind.Unspecified`:
  - `backend/FilmAPI/Services/ShowService.cs:656-657`

Ma questa logica non è condivisa in modo sistematico dagli altri ingressi.

## 5.5 Punto fragile: serializzazione JSON non blindata

Non risulta oggi in `Program.cs` una configurazione esplicita del serializer HTTP per imporre sempre:

- output UTC con suffisso `Z`;
- interpretazione coerente di `DateTime`/`DateTime?` in input.

Riferimento principale:

- `backend/FilmAPI/Program.cs:27-336`

Implicazione pratica:

- se un `DateTime` recuperato dal DB arriva con `Kind = Unspecified`, il backend può serializzarlo senza timezone esplicita;
- il frontend allora sopravvive solo perché ha un helper compensativo, ma il contratto resta implicito e fragile.

## 5.6 Seeder

Il seeder è in larga parte coerente per `StartAtUtc`, ma usa ancora alcuni punti non perfettamente allineati al contratto puro UTC per le date di seed.

Riferimenti:

- `backend/scripts/FilmApiSeeder/Program.cs:157`, `167` usano `DateTime.Today`
- `backend/scripts/FilmApiSeeder/Program.cs:160-164` converte l'ultimo show UTC in orario Roma per calcolare la prossima data locale

Questo è accettabile solo se il seeder vuole espressamente ragionare in calendario locale di programmazione. Non è un problema da blocco per lo Step A, ma va tenuto separato dal contratto API/backend generale.

---

## 6. Audit del frontend

## 6.1 Punto corretto: helper condiviso UTC-aware

Il frontend dichiara esplicitamente questa assunzione:

- `frontend/CineBase.Web/wwwroot/js/utils.js:1-10`

```javascript
// Il backend serializza DateTime senza indicatore di timezone; noi assumiamo sempre UTC.
function parseUtcDateTime(value) { ... }
```

Questo helper è corretto come rete di protezione client-side.

## 6.2 Punto fragile: parsing non uniforme

Esistono ancora pagine che non usano sempre `parseUtcDateTime(...)` per valori server-side UTC.

Esempi certi:

- `frontend/CineBase.Web/wwwroot/js/pages/settings.js:20`, `94`
- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js:56`

Problema:

- `new Date(rawValue)` è sicuro solo se il backend emette sempre un ISO con timezone esplicita;
- se il backend emette stringhe senza `Z`, il parsing dipende dal browser e dal timezone locale.

## 6.3 Punto corretto: visualizzazione show/checkout quasi sempre coerente

Nelle pagine più critiche per biglietti e prenotazioni vedo uso consistente di `parseUtcDateTime(...)`:

- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`

Questo è un buon segnale e riduce il rischio sui flussi utente più sensibili.

## 6.4 Punto da chiarire ma non bloccante per Step A

Nella pagina admin show ci sono vari `new Date(...)` su input locali per costruire istanti da inviare al backend.

Esempio utile e corretto per input `datetime-local`:

- `frontend/CineBase.Web/wwwroot/js/pages/shows.js:940`

```javascript
startAtUtc: form.startAtUtc.value ? new Date(form.startAtUtc.value).toISOString() : null
```

Questo comportamento è coerente se l'input rappresenta un orario locale inserito dall'operatore e lo si vuole convertire a UTC per il server.

Non va corretto "a tappeto" senza distinguere:

- parsing di valori ricevuti dal server;
- conversione di input locali inviati al server.

---

## 7. Problemi prioritari da correggere

### P1. Eliminare `ToUniversalTime()` ambiguo in `ProgrammazioneService`

Gravità: alta.

Motivo:

- dipendenza dal timezone del server;
- rischio diretto sui risultati della programmazione giornaliera.

### P2. Blindare serializzazione JSON `DateTime` UTC lato backend

Gravità: alta.

Motivo:

- oggi il frontend compensa, ma il contratto server non è esplicito e autosufficiente.

### P3. Uniformare il frontend su `parseUtcDateTime(...)` per tutti i valori server-side UTC

Gravità: media.

Motivo:

- evita bug dipendenti dal browser e dal formato stringa restituito dalle API.

### P4. Normalizzare gli input `DateTime` negli endpoint show/programmazione

Gravità: media.

Motivo:

- riduce i casi in cui query params o payload arrivano con `Kind` ambiguo.

---

## 8. Mini-patch UTC raccomandata

Questa mini-patch è pensata per essere piccola, mirata e propedeutica allo Step A e soprattutto allo Step B.

## 8.1 Backend - helper UTC centralizzato

Introdurre un helper dedicato, per esempio:

- `backend/FilmAPI/Services/UtcDateTime.cs`

API minima raccomandata:

```csharp
internal static class UtcDateTime
{
    public static DateTime AssumeUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    public static DateTime? AssumeUtc(DateTime? value)
        => value.HasValue ? AssumeUtc(value.Value) : null;

    public static DateTime StartOfDayUtc(DateOnly date)
        => DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

    public static DateTime EndExclusiveOfDayUtc(DateOnly date)
        => DateTime.SpecifyKind(date.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
}
```

## 8.2 Backend - fix immediato `ProgrammazioneService`

Sostituire:

```csharp
targetDate.ToDateTime(TimeOnly.MinValue).ToUniversalTime()
```

con:

```csharp
UtcDateTime.StartOfDayUtc(targetDate)
UtcDateTime.EndExclusiveOfDayUtc(targetDate)
```

File:

- `backend/FilmAPI/Services/ProgrammazioneService.cs`

## 8.3 Backend - serializzazione JSON UTC esplicita

Valutare e preferibilmente introdurre in `Program.cs` una configurazione HTTP JSON che forzi i `DateTime` a uscire come UTC esplicito.

Scelta raccomandata:

- custom `JsonConverter<DateTime>`
- custom `JsonConverter<DateTime?>`

Comportamento target:

1. in scrittura:
   - se il value è `Utc`, serializza ISO 8601 con `Z`;
   - se è `Unspecified`, assumilo UTC e serializza con `Z`;
   - se è `Local`, converti a UTC e serializza con `Z`.
2. in lettura:
   - se manca timezone esplicita, assumi UTC.

Obiettivo:

- spostare la responsabilità primaria sul backend;
- evitare che il frontend debba inferire sempre il contratto.

## 8.4 Backend - normalizzazione input endpoint show

Applicare `UtcDateTime.AssumeUtc(...)` nei punti di ingresso principali:

- `ShowService.GetPagedAsync(...)`
- `ShowService.GetByDateAsync(...)`
- `ShowService.GetOccupancyAsync(...)`
- eventuali altri punti dove arrivano `DateTime` query/body non già normalizzati.

Nota:

- non bisogna alterare gli input `DateOnly`.

## 8.5 Frontend - cleanup parsing server-side

Sostituire gli usi diretti di `new Date(serverUtcValue)` con `parseUtcDateTime(serverUtcValue)` nei file già identificati:

- `frontend/CineBase.Web/wwwroot/js/pages/settings.js`
- `frontend/CineBase.Web/wwwroot/js/pages/dashboard.js`

Regola generale:

- valore server-side UTC ricevuto via API: `parseUtcDateTime(...)`
- input locale dell'utente da convertire per invio al server: `new Date(localInput).toISOString()` oppure helper dedicato equivalente.

---

## 9. Test da introdurre per il contratto UTC

## 9.1 Backend

1. serializzazione API di `DateTime` UTC con suffisso `Z`.
2. serializzazione API di `DateTime` con `Kind = Unspecified` ma semanticamente UTC produce comunque `Z`.
3. `ProgrammazioneService.GetCinemaScheduleAsync` restituisce range coerente indipendentemente dal timezone locale del processo.
4. `GET /shows/occupancy` con parametri UTC mantiene correttamente il range richiesto.

## 9.2 Frontend

1. `settings.js` visualizza `updatedAtUtc` correttamente usando `parseUtcDateTime(...)`.
2. `dashboard.js` conta gli show del giorno in modo coerente con input UTC.
3. checkout / acquisto / esito acquisto continuano a mostrare correttamente gli orari locali a partire da valori UTC.

---

## 10. Valutazione su Step A

## 10.1 Domanda

Lo Step A è già fattibile subito, oppure richiede prima una patch tecnica minima UTC?

## 10.2 Risposta tecnica

Lo Step A è **tecnicamente fattibile subito** perché:

- usa `Film.DataRilascio` (`DateOnly`), non `StartAtUtc`;
- confronta lo stato film con una data corrente calcolabile in modo puro con `DateOnly.FromDateTime(DateTime.UtcNow)`;
- non dipende dalla serializzazione frontend delle date show;
- non richiede nuove API time-sensitive verso il client.

## 10.3 Risposta architetturale raccomandata

Pur essendo fattibile subito, **non è consigliabile passare direttamente a Step B senza prima una mini-patch UTC**.

Ordine raccomandato:

1. mini-patch UTC trasversale;
2. Step A lifecycle film;
3. Step B show hidden/publish.

## 10.4 Compromesso pragmatico migliore

Se si vuole accelerare, il miglior compromesso è:

- implementare la mini-patch UTC e lo Step A nello **stesso ciclo di lavoro**, ma come due sottoblocchi distinti e verificati separatamente.

Motivo:

- la mini-patch è piccola;
- Step A non ne è strettamente dipendente;
- però così si evita di aprire Step B su fondamenta temporali ancora fragili.

---

## 11. Sequenza operativa raccomandata

### Fase UTC-0

- creare helper UTC backend
- correggere `ProgrammazioneService.GetCinemaScheduleAsync`
- uniformare parsing frontend identificato
- decidere e applicare la policy JSON UTC backend
- aggiungere test UTC minimi

### Fase UTC-1

- implementare Step A (`InArrivo -> InCartellone` alla `DataRilascio`)

### Fase UTC-2

- rieseguire smoke mirati su:
  - programmazione pubblica
  - dashboard admin
  - acquisto / checkout / PDF / email

### Fase UTC-3

- solo dopo avviare Step B del piano lifecycle/show hidden.

---

## 12. Criteri di accettazione del hardening UTC

Il contratto UTC può considerarsi blindato per il perimetro attuale quando:

1. nessun endpoint backend usa `ToUniversalTime()` su `DateTime` non marcati UTC per calcolare range di business;
2. i `DateTime` API server-side escono con semantica UTC esplicita e coerente;
3. il frontend usa un parsing UTC uniforme per tutti i valori server-side temporali;
4. PDF ed email continuano a mostrare l'orario corretto a partire da input UTC;
5. lo Step A viene implementato senza introdurre nuove ambiguità temporali.

---

## 13. Deliverable

- documento tecnico: `docs/project/dev_iteration/6/HardeningContrattoUtcDateTime.md`
- mini-patch UTC backend/frontend
- test UTC minimi
- valutazione architetturale chiusa: Step A sì, Step B solo dopo hardening UTC
