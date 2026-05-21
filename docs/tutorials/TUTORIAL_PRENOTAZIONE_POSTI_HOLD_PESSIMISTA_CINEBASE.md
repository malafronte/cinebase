# Tutorial: Prenotazione Posti con Hold Immediato e Conferma al Pagamento in CineBase

**Data**: 2026-05-21
**Autore**: OpenCode
**Versione**: 1.0

---

## 1. Scopo del documento

Questo tutorial spiega in dettaglio come CineBase gestisce la prenotazione dei posti lato backend e lato frontend usando un approccio basato su:

- hold immediato dei posti selezionati;
- conferma definitiva solo al momento del pagamento riuscito;
- rilascio automatico dei posti non confermati.

Il documento chiarisce in particolare:

- perché questo approccio viene spesso definito "pessimistico" a livello applicativo;
- come funziona la temporizzazione degli hold;
- quale meccanismo libera i posti scaduti o abbandonati;
- cosa succede se l'utente torna indietro, annulla l'acquisto, chiude il browser o il browser crasha;
- quali sono le responsabilità del client JavaScript e quali del backend;
- dove vengono usate transazioni ACID e dove invece non vengono usate;
- in che cosa questo approccio differisce da un modello più "ottimistico" adatto ad altri domini, come la vendita di articoli con più unità a magazzino.

---

## 2. Idea di fondo

Nel dominio cinema, un posto per uno specifico show è una risorsa a capacità unitaria:

- il posto `A-12` per lo show `19528` può essere venduto una sola volta;
- due utenti non possono completare con successo l'acquisto dello stesso posto;
- l'utente deve vedere rapidamente che il posto è stato "preso" mentre sta pagando.

Per questo CineBase non aspetta il pagamento finale prima di "segnare" i posti come occupati. Appena l'utente seleziona i posti, il sistema crea un hold temporaneo.

Questo è pessimista nel senso applicativo, perché:

- il sistema assume che il conflitto vada prevenuto subito;
- blocca la risorsa appena l'utente manifesta l'intenzione concreta di acquisto;
- non rimanda la risoluzione del conflitto all'ultimo passo.

Non è però un lock pessimista di database nel senso classico di `SELECT ... FOR UPDATE` mantenuto per minuti. Il database non tiene aperta una transazione lunga mentre l'utente decide o paga. Il blocco è implementato come stato persistito applicativamente in tabella.

---

## 3. Visione ad alto livello

### 3.1 Stati principali del posto e dell'ordine

Per i posti nello show:

- `Available`: il posto è libero;
- `HeldByMe`: il posto è in hold per l'utente corrente;
- `HeldByOther`: il posto è in hold per un altro utente;
- `Sold`: il posto è stato venduto.

Nel database, però, il modello persistito del posto nello show è più minimale:

- `ShowPostoState.Hold`
- `ShowPostoState.Sold`

La distinzione `HeldByMe` vs `HeldByOther` viene derivata dal backend quando costruisce la `seat-map` per l'utente corrente.

Per gli ordini:

- `Pending`: ordine creato, pagamento non ancora finalizzato;
- `CheckoutInProgress`: checkout Stripe hosted aperto;
- `Paid`: pagamento completato;
- `Cancelled`: ordine annullato;
- `Expired`: checkout scaduto;
- `Failed`: tentativo di pagamento fallito.

### 3.2 Flusso sintetico

```mermaid
flowchart TD
    A[Utente apre pagina posti] --> B[GET seat-map]
    B --> C[Utente seleziona posti]
    C --> D[POST /checkout/holds]
    D --> E[DB: ShowPostiStato = Hold con ScadeAtUtc]
    E --> F[Frontend mostra countdown]
    F --> G[POST /checkout/orders]
    G --> H[Ordine = Pending]
    H --> I{Metodo pagamento}
    I -->|Credito| J[Finalize paid order]
    I -->|Carta o Misto hosted| K[POST stripe-checkout-session]
    K --> L[Ordine = CheckoutInProgress]
    L --> M{Webhook / riconciliazione / scadenza}
    M -->|Successo| N[Hold -> Sold, Ordine = Paid, emetti ticket]
    M -->|Annullato o scaduto| O[Rilascia hold, ordine Cancelled o Expired]
```

---

## 4. Modello dati coinvolto

## 4.1 `ShowPostoStato`: il cuore dell'hold

Il record che implementa davvero l'hold è `ShowPostoStato`.

Campi rilevanti:

- `ShowId`: show specifico;
- `SalaPostoId`: posto fisico nella sala;
- `UserId`: utente che detiene l'hold o ha acquistato;
- `Stato`: `Hold` o `Sold`;
- `HoldToken`: token applicativo che raggruppa i posti dello stesso hold;
- `ScadeAtUtc`: scadenza dell'hold;
- `OrdineId`: opzionale, valorizzato quando l'hold viene associato a un ordine;
- snapshot pricing:
  - `SeatCategorySnapshot`
  - `PrezzoBaseSnapshot`
  - `SupplementoSalaSnapshot`
  - `PrezzoTotaleSnapshot`
- `UpdatedAtUtc`.

Questa tabella non descrive solo un lock temporaneo: descrive anche il passaggio da prenotazione temporanea a vendita definitiva, perché lo stesso record può evolvere da `Hold` a `Sold`.

## 4.2 Vincoli e indici importanti

Nel `FilmDbContext` esiste un vincolo unico su:

- `(ShowId, SalaPostoId)`

Questo significa che per ogni coppia show-posto esiste al massimo un record `ShowPostoStato`.

È un guardrail fondamentale perché impedisce doppie righe concorrenti per lo stesso posto nello stesso show.

Esistono inoltre indici su:

- `HoldToken`
- `ScadeAtUtc`

che rendono efficienti:

- la ricerca dei posti in hold appartenenti a un token;
- il cleanup degli hold scaduti.

## 4.3 `Ordine`: separazione tra hold e acquisto

L'ordine è una seconda entità, distinta dal hold. Contiene tra l'altro:

- `HoldToken`
- `TotaleLordo`
- `ImportoCredito`
- `ImportoCarta`
- `StripePaymentIntentId`
- `StripeCheckoutSessionId`
- `CheckoutExpiresAtUtc`
- `CreditoRiservato`
- `Stato`

Questa separazione è importante:

- `ShowPostoStato` protegge la disponibilità dei posti;
- `Ordine` rappresenta la transazione commerciale dell'utente.

---

## 5. Gli endpoint coinvolti

Gli endpoint principali del flusso sono sotto `/api/checkout`, più il webhook Stripe root-level.

### 5.1 Seat map e hold

- `GET /api/checkout/shows/{showId}/seat-map`
- `POST /api/checkout/holds`
- `POST /api/checkout/holds/{holdToken}/refresh`
- `DELETE /api/checkout/holds/{holdToken}`

### 5.2 Ordine e pagamento

- `POST /api/checkout/orders`
- `GET /api/checkout/orders/{orderId}`
- `POST /api/checkout/orders/{orderId}/pay`
- `POST /api/checkout/orders/{orderId}/cancel`
- `POST /api/checkout/orders/{orderId}/stripe-checkout-session`
- `GET /api/checkout/orders/{orderId}/checkout-status`
- `POST /api/checkout/orders/{orderId}/reconcile-checkout-session`

Nota:

- l'endpoint `POST /api/checkout/orders/{orderId}/pay` esiste e supporta i casi carta/credito/misto;
- nella UX attuale, per carta e misto la pagina `pagamento.js` usa soprattutto `POST /api/checkout/orders/{orderId}/stripe-checkout-session` con redirect a Stripe Checkout hosted;
- il pagamento solo credito resta invece gestito inline.

### 5.3 Webhook esterno

- `POST /payments/stripe/webhook`

Questo endpoint è fuori da `/api` perché è un callback esterno di Stripe.

---

## 6. Temporizzazione reale

## 6.1 TTL dell'hold

Il tempo di vita dell'hold è controllato da:

- `HOLD_TTL_MINUTES`

Nel repository è configurato a:

- `10` minuti in `backend/.env` e `backend/.env.example`.

Il backend usa questo valore in `SeatHoldService` per impostare:

- `expiresAt = now + _holdTtl`

quindi ogni hold ha una scadenza assoluta persistita in `ScadeAtUtc`.

## 6.2 Cleanup periodico backend

La pulizia automatica usa un background service:

- `ExpiredHoldCleanupService`

configurato da:

- `HOLD_CLEANUP_INTERVAL_MINUTES`

nel repository impostato a:

- `5` minuti.

Questo significa che l'architettura ha due linee di difesa complementari:

1. cleanup opportunistico on-demand quando si consulta o modifica uno show;
2. cleanup batch periodico in background.

## 6.3 Timer lato frontend

La pagina `acquista.js` usa tre meccanismi distinti:

- countdown UI: aggiornamento ogni `1` secondo;
- keep-alive hold: `POST /holds/{holdToken}/refresh` ogni `60000 ms`;
- polling seat-map: `GET /seat-map` ogni `15000 ms`.

Quindi:

- il countdown è solo visualizzazione lato client;
- la verità della scadenza vive nel backend e nel database;
- il frontend prova a estendere l'hold periodicamente, ma non è la fonte di verità.

---

## 7. Flusso completo della pagina posti

## 7.1 Apertura pagina

Quando l'utente apre `/prenotazione/posti/{showId}`:

1. il frontend verifica che l'utente sia autenticato;
2. chiama `GET /api/checkout/shows/{showId}/seat-map`;
3. il backend fa cleanup opportunistico degli hold scaduti per quello show;
4. costruisce la seat-map con:
   - disponibilità posti;
   - prezzi per posto;
   - eventuale `HoldToken` corrente dell'utente;
   - eventuale `ScadeAtUtc`;
   - eventuale `OrdineAttivoId` e `OrdineAttivoStato`.

### 7.1.1 Mermaid

```mermaid
sequenceDiagram
    actor U as Utente
    participant FE as acquista.js
    participant API as CheckoutEndpoints
    participant HoldSvc as SeatHoldService
    participant DB as Database

    U->>FE: Apre /prenotazione/posti/{showId}
    FE->>API: GET /checkout/shows/{showId}/seat-map
    API->>HoldSvc: GetSeatMapAsync(showId, userId)
    HoldSvc->>DB: CleanupExpiredHoldsForShowAsync(showId)
    HoldSvc->>DB: Carica show, posti, stati, eventuali hold utente
    HoldSvc-->>API: SeatMapDTO
    API-->>FE: Seat map + HoldToken + ScadeAtUtc + OrdineAttivo*
    FE->>FE: renderSeatMap() + updateSummary() + syncHoldLifecycle()
```

## 7.2 Selezione di un posto: hold immediato

Quando l'utente clicca un posto libero:

1. il frontend aggiorna la selezione desiderata;
2. chiama `POST /api/checkout/holds` con `showId` e lista completa dei posti selezionati;
3. il backend esegue il controllo conflitti e crea o aggiorna l'hold;
4. il frontend riceve:
   - `holdToken`
   - `scadeAtUtc`
   - `salaPostoIds`
5. il frontend ricarica la seat-map e avvia countdown, keep-alive e polling.

### 7.2.1 Perché il client invia l'intera selezione

CineBase non invia un comando del tipo "aggiungi solo questo posto". Invia l'intero insieme desiderato.

Questo consente al backend di:

- deduplicare la selezione;
- rilasciare i posti che non fanno più parte della selezione;
- mantenere un solo `holdToken` coerente per quel gruppo di posti.

### 7.2.2 Mermaid

```mermaid
sequenceDiagram
    actor U as Utente
    participant FE as acquista.js
    participant API as POST /checkout/holds
    participant HoldSvc as SeatHoldService
    participant DB as Database

    U->>FE: Clicca posto libero
    FE->>API: showId + lista completa salaPostoIds selezionati
    API->>HoldSvc: CreateHoldAsync(showId, userId, salaPostoIds)
    HoldSvc->>DB: BEGIN TRANSACTION
    HoldSvc->>DB: CleanupExpiredHoldsForShowAsync(showId)
    HoldSvc->>DB: Verifica show e posti validi
    HoldSvc->>DB: Cerca conflitti su ShowPostiStato
    HoldSvc->>DB: Rilascia eventuali hold propri rimossi dalla selezione
    HoldSvc->>DB: Crea/aggiorna record Hold con ScadeAtUtc
    HoldSvc->>DB: COMMIT
    HoldSvc-->>API: HoldToken + ScadeAtUtc + SalaPostoIds
    API-->>FE: risposta hold
    FE->>API: GET seat-map
    FE->>FE: startCountdown + startKeepAlive + startPolling
```

---

## 8. Che cosa rende questo approccio "pessimista"

Il sistema è pessimista lato applicazione perché appena l'utente seleziona un posto:

- lo stato condiviso nel database cambia subito;
- gli altri utenti vedono quel posto come `HeldByOther`;
- l'utente corrente lo vede come `HeldByMe`.

Il sistema non aspetta di arrivare al pagamento per scoprire il conflitto.

Però non tiene aperta una transazione di database per 10 minuti. Quindi è più corretto parlare di:

- hold pessimista applicativo persistito;
- non di lock pessimista DB di lunga durata.

---

## 9. Conflitti e concorrenza

## 9.1 Come vengono gestiti

`SeatHoldService.CreateHoldAsync(...)`:

- carica gli stati esistenti per i posti richiesti;
- se trova `Sold`, produce conflitto;
- se trova `Hold` non scaduto di un altro utente, produce conflitto;
- se trova `Hold` non scaduto dello stesso utente, lo considera riusabile;
- se trova `Hold` scaduto, lo considera acquisibile.

## 9.2 Perché serve il vincolo unico DB

Il controllo applicativo da solo non basta come garanzia teorica in caso di race condition strettissime. Il vincolo unico `(ShowId, SalaPostoId)` su `ShowPostoStato` è l'ultimo guardrail strutturale.

In pratica la coerenza nasce da tre strati:

1. controlli di business nel service;
2. transazione breve durante create/update hold;
3. vincolo unico sul database.

---

## 10. Responsabilità del frontend

Il frontend non decide mai da solo se un posto è davvero libero. Le sue responsabilità sono di orchestrazione UX e best effort.

## 10.1 Caricare e renderizzare la seat-map

Responsabilità JS:

- chiamare `getSeatMap(showId)`;
- renderizzare prezzi, stati, riepilogo;
- ricostruire `selectedSeatIds` dai posti `HeldByMe`;
- mostrare lo stato di resume se esiste un ordine attivo.

## 10.2 Avviare e mantenere vivo l'hold

Responsabilità JS:

- chiamare `createHold(showId, seatIds)` a ogni modifica di selezione;
- far partire countdown, keep-alive e polling;
- usare `refreshHold(holdToken)` per estendere la scadenza.

## 10.3 Rilasciare il hold quando l'utente abbandona consapevolmente

Responsabilità JS:

- su pulsante back interno: `leaveSeatSelection()` -> `DELETE /holds/{holdToken}`;
- su back button dedicato: stesso comportamento;
- su deselection totale: `releaseCurrentHold()`;
- su `beforeunload`: best effort `fetch(..., { method: 'DELETE', keepalive: true })`.

## 10.4 Che cosa il frontend non può garantire

Il frontend non può garantire il rilascio in tutti i casi:

- il browser può essere chiuso brutalmente;
- la rete può cadere;
- il processo può crashare;
- il sistema operativo può sospendere o terminare il tab.

Per questo il backend deve sempre avere un meccanismo autonomo di expiry e cleanup.

---

## 11. Responsabilità del backend

Il backend è la sorgente di verità.

## 11.1 Validare disponibilità e creare l'hold

Responsabilità backend:

- verificare autenticazione e ownership;
- verificare che lo show esista e non sia annullato;
- verificare che i posti appartengano alla sala giusta;
- risolvere conflitti con hold altrui o posti già sold;
- creare/aggiornare `ShowPostoStato`;
- assegnare `ScadeAtUtc`;
- restituire il `HoldToken`.

## 11.2 Liberare hold scaduti o abbandonati

Responsabilità backend:

- cleanup opportunistico su `seat-map` e `createHold`;
- cleanup periodico tramite `ExpiredHoldCleanupService`;
- expiry degli ordini hosted checkout scaduti con rilascio posti e credito riservato.

## 11.3 Creare l'ordine senza vendere ancora i posti

`CheckoutService.CreateOrdineAsync(...)`:

- prende i record in hold già esistenti;
- crea `Ordine` in stato `Pending`;
- associa `OrdineId` ai `ShowPostoStato`;
- non marca ancora i posti come `Sold`.

Questo passaggio è cruciale: l'ordine esiste, ma i posti restano temporaneamente in hold finché il pagamento non si chiude davvero.

## 11.4 Finalizzare la vendita

`PagamentoService.FinalizePaidOrderAsync(...)`:

- valida gli hold collegati all'ordine;
- addebita credito se necessario;
- trasforma i record `ShowPostoStato` da `Hold` a `Sold`;
- azzera `HoldToken` e `ScadeAtUtc`;
- marca l'ordine `Paid`;
- emette i biglietti.

Qui avviene la vera conferma definitiva dell'acquisto.

## 11.5 Idempotenza e retry

Il backend usa meccanismi di idempotenza in più punti per evitare duplicazioni accidentali.

Esempi:

- `CheckoutService.CreateOrdineAsync(...)` può riutilizzare un ordine già creato se trova lo stesso `HoldToken` ancora in `Pending` o la stessa `IdempotencyKey`;
- `PagamentoService.CreateCheckoutSessionAsync(...)` passa una chiave di idempotenza verso Stripe derivata dall'ordine;
- il webhook Stripe può essere ricevuto più volte, ma la finalizzazione è progettata per risultare sicura anche in caso di notifiche duplicate.

Questa idempotenza è importante perché il workflow reale è distribuito tra browser, backend e provider di pagamento.

---

## 12. Uso delle transazioni ACID

## 12.1 Dove vengono usate

Nel flusso posti/ordine/pagamento vengono usate transazioni brevi del database in punti critici:

- `SeatHoldService.CreateHoldAsync(...)`
- `CheckoutService.CreateOrdineAsync(...)`
- `PagamentoService.CancelPendingOrdineAsync(...)`
- `PagamentoService.FinalizePaidOrderAsync(...)`
- `PagamentoService.CreateCheckoutSessionAsync(...)`

In questi punti la transazione serve a garantire atomicità tra aggiornamenti correlati nel DB.

Esempi:

- creare o aggiornare l'hold di più posti come singola unità logica;
- creare l'ordine e collegare gli hold a quell'ordine;
- finalizzare il pagamento e convertire i posti in `Sold` insieme all'ordine `Paid`;
- annullare l'ordine e rimuovere i relativi hold.

## 12.2 Dove non vengono usate

Non esiste una transazione DB lunga che resti aperta per tutta la sessione utente dalla selezione al pagamento.

Questo sarebbe impraticabile perché:

- terrebbe lock aperti per minuti;
- peggiorerebbe scalabilità e disponibilità;
- non sopravviverebbe bene a redirect esterni come Stripe Checkout hosted.

## 12.3 Che cosa garantisce davvero ACID qui

Le transazioni ACID garantiscono consistenza locale e breve in singoli step.

Non garantiscono da sole l'intero workflow cross-request, perché il workflow completo comprende:

- più richieste HTTP;
- timer lato client;
- background cleanup;
- callback Stripe via webhook.

Quindi il design reale è:

- ACID per i singoli passaggi critici sul database;
- process state machine applicativa per il workflow complessivo.

## 12.4 Diagramma concettuale

```mermaid
flowchart LR
    A[Selezione posto] --> B[Transazione breve: CreateHold]
    B --> C[Tempo utente / countdown / polling]
    C --> D[Transazione breve: CreateOrdine]
    D --> E[Redirect / pagamento / webhook]
    E --> F[Transazione breve: FinalizePaidOrder o Cancel/Expire]
```

---

## 13. Che cosa succede nei casi pratici richiesti

## 13.1 L'utente preme Back nel browser dalla pagina posti

Caso tipico dentro la pagina posti:

- i bottoni back interni (`#back-button`, `#btn-back`) chiamano `leaveSeatSelection()`;
- il frontend prova a fare `DELETE /holds/{holdToken}`;
- poi torna indietro nella history.

Effetto atteso:

- i posti vengono rilasciati subito se la richiesta arriva al backend;
- se la rete fallisce, restano comunque protetti dal timeout hold e dal cleanup automatico.

## 13.2 L'utente preme “Annulla acquisto” nella pagina pagamento

Su `pagamento.js`:

- il bottone annulla chiama `POST /orders/{orderId}/cancel`.

Il backend:

- verifica che l'ordine sia `Pending` o `CheckoutInProgress`;
- rilascia eventuale credito riservato;
- rimuove i record `ShowPostoStato` collegati all'ordine;
- imposta l'ordine a `Cancelled`.

Quindi questo è un annullamento esplicito e forte, più affidabile del semplice back browser.

## 13.3 L'utente chiude il browser o il tab normalmente

Il frontend usa `beforeunload` con:

- `fetch(..., { method: 'DELETE', keepalive: true })`

per tentare il rilascio dell'hold.

Questo è best effort:

- spesso funziona;
- non è garantito al 100%.

Se non funziona:

- il hold scade per timeout;
- viene pulito dal backend on-demand o dal background service.

## 13.4 Il browser crasha improvvisamente

In questo caso il client non può fare cleanup.

Succede quindi questo:

- nessun `DELETE` esplicito arriva;
- il record `ShowPostoStato` resta in `Hold` fino a `ScadeAtUtc`;
- dopo la scadenza il backend lo considera non più valido;
- il cleanup opportunistico o il background service lo rimuovono.

## 13.5 L'utente torna sulla pagina posti dopo aver già creato un ordine

Se l'ordine è ancora `Pending` o `CheckoutInProgress`:

- la `seat-map` espone `OrdineAttivoId` e `OrdineAttivoStato`;
- il frontend ricostruisce i posti `HeldByMe`;
- il bottone principale diventa `Riprendi pagamento`;
- il countdown viene nascosto.

Questo evita che l'utente tenti di mutare una selezione che è già stata "congelata" nel flusso ordine/pagamento.

## 13.6 L'utente torna da Stripe Checkout hosted

Quando Stripe rimanda il browser su `/prenotazione/esito/{orderId}`:

- se il return URL contiene `success=true`, il frontend prova una riconciliazione immediata via `POST /api/checkout/orders/{orderId}/reconcile-checkout-session`;
- se contiene `cancelled=true`, il frontend prova `POST /api/checkout/orders/{orderId}/cancel`;
- se il webhook non è ancora arrivato, la pagina esito attiva un polling di riconciliazione/stato fino alla convergenza.

Questo riduce la dipendenza temporale dal solo webhook e migliora la robustezza percepita lato utente.

---

## 14. Come vengono liberati i posti non confermati

Ci sono quattro meccanismi, non uno solo.

## 14.1 Rilascio esplicito dal client

Avviene con:

- `DELETE /api/checkout/holds/{holdToken}`

in risposta a:

- back interno pagina posti;
- deselection totale;
- `beforeunload` best effort.

## 14.2 Expiry logico durante lettura/scrittura

Prima di servire `seat-map` o creare hold, il backend chiama:

- `CleanupExpiredHoldsForShowAsync(showId)`

Quindi anche senza aspettare il job periodico, gli hold scaduti vengono ripuliti quando qualcuno torna a interagire con quello show.

## 14.3 Cleanup periodico di background

`ExpiredHoldCleanupService` ogni `HOLD_CLEANUP_INTERVAL_MINUTES`:

- elimina gli `ShowPostoStato` in `Hold` con `ScadeAtUtc <= now`;
- trova gli ordini `CheckoutInProgress` con `CheckoutExpiresAtUtc <= now`;
- li marca `Expired`;
- rimuove i posti collegati;
- rilascia eventuale credito riservato.

## 14.4 Expiry specifico del checkout hosted

Per Stripe hosted il backend gestisce anche un timeout separato dell'ordine in checkout:

- `CheckoutExpiresAtUtc`

Se scade:

- l'ordine va a `Expired`;
- i posti vengono rilasciati;
- il credito riservato viene restituito.

Questa logica esiste sia:

- in `ExpiredHoldCleanupService`;
- sia nella lettura `GetCheckoutStatusAsync(...)`;
- sia nella riconciliazione `ReconcileCheckoutSessionAsync(...)`.

---

## 15. Hosted checkout e hold: relazione precisa

Quando l'utente dalla pagina pagamento sceglie carta o misto hosted:

1. l'ordine deve essere `Pending`;
2. gli hold collegati all'ordine devono ancora essere validi;
3. il backend crea la sessione Stripe Checkout;
4. l'ordine passa a `CheckoutInProgress`;
5. viene salvato `CheckoutExpiresAtUtc`;
6. se c'è quota credito, questa viene riservata subito.

### 15.1 Mermaid

```mermaid
sequenceDiagram
    actor U as Utente
    participant FE as pagamento.js
    participant API as Checkout/Pagamento endpoints
    participant PaySvc as PagamentoService
    participant DB as Database
    participant Stripe as Stripe Hosted Checkout

    U->>FE: Clicca Paga
    FE->>API: POST /orders/{id}/stripe-checkout-session
    API->>PaySvc: CreateCheckoutSessionAsync(...)
    PaySvc->>DB: BEGIN TRANSACTION
    PaySvc->>DB: Verifica ordine Pending + hold validi
    PaySvc->>DB: Riserva eventuale credito
    PaySvc->>Stripe: CreateCheckoutSession
    Stripe-->>PaySvc: SessionId + Url + ExpiresAtUtc
    PaySvc->>DB: ordine.Stato = CheckoutInProgress
    PaySvc->>DB: ordine.CheckoutExpiresAtUtc = session.ExpiresAt
    PaySvc->>DB: COMMIT
    PaySvc-->>API: StripeCheckoutUrl
    API-->>FE: redirect URL
    FE->>Stripe: redirect browser
```

---

## 16. Perché il cleanup backend è indispensabile anche se esiste il client

Un principio importante di progettazione è questo:

> il client può accelerare il rilascio, ma non può essere la garanzia finale di consistenza.

Motivi:

- il client non è affidabile al 100%;
- il browser può chiudersi senza preavviso;
- l'utente può perdere connettività;
- esistono redirect verso servizi esterni come Stripe;
- non tutti gli ambienti browser rispettano allo stesso modo le semantiche di `beforeunload` e `keepalive`.

In CineBase il backend è progettato come fonte di verità proprio per questo.

---

## 17. Punti forti dell'approccio adottato

- previene overbooking sul singolo posto;
- dà feedback immediato all'utente sui posti presi;
- funziona bene con risorse unitarie molto contese;
- mantiene storico e snapshot prezzo già al livello hold;
- supporta flussi hosted checkout e resume pagamento;
- resta robusto anche in presenza di crash client, grazie al cleanup server-side.

---

## 18. Limiti e costi dell'approccio

- maggiore complessità rispetto a un checkout senza hold;
- necessità di timer lato client e cleanup lato backend;
- più stati da gestire (`Hold`, `Pending`, `CheckoutInProgress`, `Expired`, `Cancelled`, `Paid`);
- possibilità di "falsi blocchi temporanei" se un utente seleziona posti e poi abbandona, fino alla scadenza dell'hold;
- bisogno di riconciliazione con provider esterni di pagamento.

---

## 19. Confronto con un approccio ottimista

## 19.1 Che cosa sarebbe un approccio ottimista

In un modello ottimista il sistema non blocca la risorsa subito. Lascia che più utenti procedano e verifica il conflitto solo al momento finale del commit.

Esempio tipico:

- e-commerce con magazzino di `100` pezzi uguali;
- due utenti mettono nel carrello lo stesso articolo;
- nessuno "blocca" una specifica unità fisica;
- al checkout finale si verifica se c'è ancora quantità disponibile.

## 19.2 Perché spesso funziona bene con stock multi-unità

Per articoli fungibili con quantità > 1:

- il conflitto è meno critico sul singolo oggetto;
- tenere riserve lunghe può creare più problemi che benefici;
- un fallimento al checkout finale può essere gestito come "out of stock" o riduzione quantità.

## 19.3 Perché è meno adatto al posto cinema singolo

Nel cinema:

- il posto è univoco e non fungibile;
- la scelta del posto è parte del valore percepito;
- dire all'utente "quel posto non c'è più" solo al pagamento è una pessima UX;
- il conflitto sul singolo posto è molto più frequente e significativo.

## 19.4 Tabella di confronto

| Aspetto | Hold pessimista applicativo | Approccio ottimista |
| --- | --- | --- |
| Momento del blocco | Subito alla selezione | Solo al commit finale |
| UX su risorsa unitaria | Molto buona | Spesso frustrante |
| Complessità di cleanup | Alta | Bassa |
| Scalabilità concettuale | Più complessa | Più semplice |
| Adatto a posti cinema | Sì | Di solito no |
| Adatto a stock multi-unità | A volte eccessivo | Spesso sì |

## 19.5 Esempio di approccio ottimista per e-commerce

```mermaid
flowchart TD
    A[Utente aggiunge articolo al carrello] --> B[Nessun lock hard sul DB]
    B --> C[Checkout finale]
    C --> D[Verifica disponibilita residua]
    D -->|Stock sufficiente| E[Decrementa giacenza e conferma ordine]
    D -->|Stock insufficiente| F[Errore: quantita non piu disponibile]
```

Nel cinema, lo stesso schema porterebbe troppo spesso a negare il posto all'ultimo secondo.

---

## 20. Chiarimento terminologico importante

Se si vuole essere precisi, CineBase usa:

- un approccio pessimista a livello di business/application workflow;
- non un lock pessimista SQL di lunga durata.

Una formulazione accurata è:

> CineBase adotta una strategia di prenotazione con hold immediato persistito, cioè un controllo pessimistico della disponibilità a livello applicativo, con transazioni DB brevi e cleanup server-side degli hold scaduti.

---

## 21. Riassunto finale

- Il posto viene bloccato subito, non al pagamento finale.
- Il blocco vive in `ShowPostoStato`, non in una transazione DB lunga.
- Il frontend gestisce UX, countdown, keep-alive, polling e rilascio best effort.
- Il backend è la fonte di verità su disponibilità, scadenza, cleanup e conferma finale.
- Il rilascio dei posti può avvenire:
  - esplicitamente dal client;
  - on-demand alla successiva interazione;
  - via background cleanup;
  - via expiry del checkout hosted.
- Le transazioni ACID vengono usate nei passaggi critici brevi, non per tutta la durata del funnel utente.
- L'approccio è molto adatto a risorse unitarie e non fungibili, come i posti cinema.
- Un approccio ottimista è spesso migliore in domini con stock multi-unità e fungibile, come l'e-commerce classico.

---

## 22. Riferimenti al codice

- Backend:
  - `backend/FilmAPI/Services/SeatHoldService.cs`
  - `backend/FilmAPI/Services/CheckoutService.cs`
  - `backend/FilmAPI/Services/PagamentoService.cs`
  - `backend/FilmAPI/Services/ExpiredHoldCleanupService.cs`
  - `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`
  - `backend/FilmAPI/Endpoints/PagamentoEndpoints.cs`
  - `backend/FilmAPI/Data/FilmDbContext.cs`
  - `backend/FilmAPI/Model/ShowPostoStato.cs`
  - `backend/FilmAPI/Model/Ordine.cs`
  - `backend/FilmAPI/DTO/CheckoutDTO.cs`
  - `backend/FilmAPI/DTO/OrdineDTO.cs`
- Frontend:
  - `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
  - `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`
  - `frontend/CineBase.Web/wwwroot/js/api.js`
