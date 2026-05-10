# Tutorial: Gestione Rimborsi e Annullamento Show — CineBase

**Data**: 2026-05-10
**Autore**: OpenCode
**Versione**: 1.0 — copre l'implementazione della FASE 7.5 dell'Iterazione 5

---

## 1. Introduzione

Questo documento descrive il funzionamento della gestione dei rimborsi e dell'annullamento degli spettacoli (show) implementata in CineBase durante la FASE 7.5 dell'Iterazione 5. Vengono illustrati il modello dati, il flusso di annullamento, la strategia di rimborso, il workspace manuale per i casi eccezionali, le notifiche agli utenti e l'architettura di sicurezza.

La funzionalità è accessibile esclusivamente agli utenti con ruolo **Admin** o **PowerUser**. Il personale operativo con ruolo **CinemaStaff** non può annullare show né processare rimborsi, anche se dispone della capability `CanManageShows`.

---

## 2. Concetti chiave

### 2.1 Annullamento vs Eliminazione

L'annullamento di uno show è un'operazione distinta dall'eliminazione fisica:

| Operazione | ShowState | Effetto sui biglietti | Effetto sugli ordini | Reversibilità |
|------------|-----------|-----------------------|----------------------|---------------|
| **Annullamento** | `Cancelled` | Marca i biglietti come `Cancelled` | Crea `OrdineRefund` per ogni ordine pagato | Irreversibile senza nuova programmazione manuale |
| **Eliminazione** | Record rimosso | Bloccata se esistono biglietti non cancellati | — | Fisicamente irreversibile |

L'eliminazione fisica (`DELETE /shows/{id}`) è consentita solo per show che non hanno mai avuto biglietti venduti. Dopo un annullamento, il backend rifiuta esplicitamente l'eliminazione perché lo storico deve essere preservato.

### 2.2 Rimborso con lo stesso metodo di pagamento

Il principio guida è che ogni rimborso utilizza lo stesso canale usato per l'acquisto:

| Metodo di pagamento originale | Canale di rimborso |
|-------------------------------|---------------------|
| Solo carta (Stripe) | Refund Stripe sul `PaymentIntent` originale |
| Solo credito piattaforma | Movimento credito di tipo `Refund` con nota `SHOW_CANCEL_REFUND:{cancellationId}:{orderId}` |
| Misto (carta + credito) | Refund Stripe per la quota carta **+** movimento credito per la quota credito |

L'operatore non può scegliere arbitrariamente il metodo di rimborso: il backend applica automaticamente la regola dello stesso metodo.

---

## 3. Modello dati

### 3.1 Diagramma entità-relazione

```
┌──────────────┐       ┌─────────────────────┐       ┌──────────────────┐
│     Show     │       │  ShowCancellation   │       │   OrdineRefund   │
├──────────────┤       ├─────────────────────┤       ├──────────────────┤
│ Id           │──1:1──│ ShowId              │──1:N──│ ShowCancellationId│
│ State        │       │ CancelledAtUtc      │       │ OrdineId         │
│ CancelledAt  │       │ CancelledByUserId   │       │ UserId           │
│ CinemaId     │       │ Reason              │       │ Status           │
│ SalaId       │       │ PublicMessage       │       │ Metodo           │
│ FilmId       │       │ InternalNotes       │       │ ImportoCarta     │
│ StartAtUtc   │       │ RefundMode          │       │ ImportoCredito   │
│ ...          │       │ EmailRequested      │       │ ImportoTotale    │
└──────────────┘       │ EmailSubject        │       │ StripeRefundId   │
       │               │ EmailBody           │       │ FailureMessage   │
       │               └─────────────────────┘       │ RetryCount       │
       │                        │                    │ EmailSentAtUtc   │
       │                        │                    │ ...              │
       │                        │                    └──────────────────┘
       │                        │                             │
       │                        │                    ┌────────┴──────────────┐
       │                        │                    │  ManualRefundReview   │
       │                        │                    ├───────────────────────┤
       │                        └──────────1:N──────│ ShowCancellationId    │
       │                                             │ OrdineId              │
       │                                             │ UserId                │
       │                                             │ ReasonCode            │
       │                                             │ Status                │
       │                                             │ Resolution            │
       │                                             │ ResolutionNotes       │
       │                                             └───────────────────────┘
       │
       └──────1:N──────► Ordine
                        ┌──────────┐
                        │ Biglietti│ (1:N per ordine)
                        └──────────┘
```

### 3.2 Enumerazioni

**ShowState** — Stato operativo dello show:
```
Scheduled = 0  → "Programmato"
Cancelled = 1  → "Annullato"
```

**RefundStatus** — Stato del rimborso per singolo ordine:
```
Pending    = 0  → In attesa di elaborazione
Processing = 1  → In fase di elaborazione
Completed  = 2  → Completato con successo
Failed     = 3  → Fallito (ritentabile)
Partial    = 4  → Parzialmente completato
```

### 3.3 Campi aggiuntivi su `Biglietto`

In seguito all'annullamento, ogni biglietto riceve:
- `CancelledAtUtc` — data/ora dell'annullamento
- `CancelledByUserId` — operatore che ha annullato lo show
- `CancellationReason` — motivo (ereditato dalla `ShowCancellation`)
- `OrdineRefundId` — riferimento al record di rimborso associato

---

## 4. Flusso di annullamento

### 4.1 Sequenza completa (Mermaid)

```mermaid
sequenceDiagram
    actor Op as Operatore (Admin/PowerUser)
    participant UI as Frontend (shows.html)
    participant API as Backend API
    participant Svc as ShowCancellationService
    participant DB as Database
    participant Stripe as Stripe Gateway
    participant SMTP as Server Email

    Note over Op,SMTP: Fase 1 — Anteprima
    Op->>UI: Clicca "Annulla show"
    UI->>API: GET /shows/{id}/cancellation-preview
    API->>Svc: PreviewCancellationAsync()
    Svc->>DB: Carica show + ordini + biglietti
    DB-->>Svc: Dati show, conteggi, importi
    Svc-->>API: ShowCancellationPreviewDTO
    API-->>UI: Anteprima: ordini pagati, importi, warning
    UI-->>Op: Mostra conteggi, importi carta/credito, destinatari email

    Note over Op,SMTP: Fase 2 — Conferma e annullamento
    Op->>UI: Inserisce motivo, seleziona opzioni, conferma
    UI->>API: POST /shows/{id}/cancel
    API->>Svc: CancelShowAsync(request)

    Svc->>Svc: Valida policy Admin/PowerUser
    Svc->>Svc: Rifiuta se già cancellato (409)

    rect rgb(220, 240, 255)
        Note over Svc,DB: Transazione DB
        Svc->>DB: BEGIN TRANSACTION
        Svc->>DB: Show.State = Cancelled, motivo, operatore
        Svc->>DB: Crea ShowCancellation
        Svc->>DB: Per ordini Pending: cancella, rimuovi hold
        Svc->>DB: Per ordini CheckoutInProgress: rilascia credito, cancella
        Svc->>DB: Per ordini Paid: crea OrdineRefund (Pending)
        Svc->>DB: Marca biglietti Issued come Cancelled
        Svc->>DB: Per casi eccezionali: crea ManualRefundReview
        Svc->>DB: COMMIT
    end

    Note over Svc,Stripe: Fuori transazione — Rimborsi
    Svc->>Stripe: ExpireCheckoutSessionAsync() per sessioni aperte
    opt ProcessRefundsNow == true
        Svc->>Stripe: CreateRefundAsync(PaymentIntentId, importoCarta)
        Stripe-->>Svc: StripeRefundSnapshot
        Svc->>DB: Aggiorna OrdineRefund (Completed/Failed)
        Svc->>DB: MovimentoCredito Refund per quota credito
    end

    opt SendEmail == true
        Svc->>SMTP: SendShowCancellationAsync(emailDto)
        SMTP-->>Svc: EmailSendResult
        Svc->>DB: Aggiorna stato email su OrdineRefund
    end

    Svc-->>API: ShowCancellationResultDTO
    API-->>UI: Risultato: biglietti cancellati, refund completati/falliti
    UI-->>Op: Mostra esito con conteggi
```

### 4.2 Gestione ordini per stato

Il comportamento di `CancelShowAsync` varia in base allo stato di ciascun ordine:

| Stato ordine | Azione | Effetto collaterale |
|-------------|--------|---------------------|
| `Pending` | Ordine → `Cancelled`, rimozione `ShowPostoStato` (hold) | Nessun rimborso |
| `CheckoutInProgress` | Rilascio `CreditoRiservato` via `ReleaseReservedOrderCreditAsync`, rimozione hold, ordine → `Cancelled` | Scadenza sessione Stripe via `ExpireCheckoutSessionAsync` |
| `Paid` (auto-rimborsabile) | Creazione `OrdineRefund` (Pending), biglietti → `Cancelled` | Se `ProcessRefundsNow`: refund Stripe + movimento credito |
| `Paid` (eccezione) | Creazione `ManualRefundReview` | Richiede decisione manuale nel workspace |

---

## 5. Strategia di rimborso idempotente

### 5.1 Idempotenza Stripe

Per ogni rimborso carta viene utilizzata una chiave di idempotenza Stripe così composta:

```
refund-show-{showCancellationId}-order-{orderId}-card
```

Esempio: `refund-show-5-order-12-card`

Questo garantisce che:
- Un secondo tentativo di rimborso sullo stesso ordine restituisca il refund già creato, senza duplicare l'addebito.
- In caso di timeout di rete, il retry è sicuro.
- La chiave è memorizzata nell'header `Idempotency-Key` della chiamata API Stripe.

### 5.2 Idempotenza credito piattaforma

Il metodo `RefundPaidOrderCreditAsync` controlla l'esistenza di un movimento credito con:
- Stesso `UserId`
- Stesso `OrdineId`
- Tipo `Refund`
- Nota che inizia con `SHOW_CANCEL_REFUND:{showCancellationId}:`

Se esiste già, restituisce il movimento esistente senza crearne uno nuovo.

### 5.3 Retry

I rimborsi in stato `Failed` o `Pending` possono essere ritentati tramite gli endpoint:
- `POST /show-cancellations/{id}/refunds/process` — processa tutti i refund pending
- `POST /show-cancellations/{id}/refunds/retry` — ritenta solo i refund failed

Il retry utilizza le stesse chiavi di idempotenza, quindi è sempre sicuro.

---

## 6. Workspace manuale per casi eccezionali

### 6.1 Quando si attiva la revisione manuale

Il percorso automatico si ferma e crea record `ManualRefundReview` nei seguenti casi:

| ReasonCode | Descrizione | Esempio |
|------------|-------------|---------|
| `ValidatedTickets` | Esistono biglietti già validati per lo show | Un biglietto è stato scansionato all'ingresso |
| `StartedShow` | Lo show è già iniziato o passato | `StartAtUtc <= DateTime.UtcNow` |
| `LateStripeWebhook` | Un webhook Stripe ha completato un pagamento dopo l'annullamento | Checkout completato quando lo show era già `Cancelled` |
| `RefundFailed` | Il rimborso automatico è fallito | Errore Stripe, carta scaduta, fondi insufficienti |
| `MissingPaymentData` | Dati di pagamento insufficienti per il rimborso automatico | `PaymentIntentId` mancante e `CheckoutSessionId` non recuperabile |

### 6.2 Flusso del workspace manuale (Mermaid)

```mermaid
sequenceDiagram
    actor Op as Operatore (Admin/PowerUser)
    participant UI as refund-review.html
    participant API as Backend API
    participant Svc as ShowCancellationService
    participant DB as Database

    Note over Op,DB: Caricamento casi in revisione
    Op->>UI: Apre pagina Revisione Rimborsi
    UI->>API: GET /show-cancellations/manual-reviews
    API->>Svc: GetManualReviewsAsync()
    Svc->>DB: Carica ManualRefundReview con Ordine/Show/User
    Svc-->>API: ManualRefundReviewListDTO
    API-->>UI: Tabella casi con filtri e KPI
    UI-->>Op: Mostra casi in attesa / in revisione / risolti

    Note over Op,DB: Decisione su un caso
    Op->>UI: Apre dettaglio, sceglie azione
    alt Rimborsa integralmente
        Op->>UI: Clicca "Rimborsa", conferma
        UI->>API: POST /manual-reviews/{id}/resolve (RefundFullSameMethod)
        API->>Svc: ResolveManualReviewAsync()
        Svc->>Svc: Valida policy Admin/PowerUser
        Svc->>DB: Crea OrdineRefund, processa refund
        Svc->>DB: Review.Status = Resolved, Resolution = Refunded
    else Non rimborsare
        Op->>UI: Inserisce motivazione obbligatoria, conferma
        UI->>API: POST /manual-reviews/{id}/resolve (NoRefund)
        API->>Svc: ResolveManualReviewAsync()
        Svc->>DB: Review.Status = Resolved, Resolution = NotRefunded
    else Rinvia decisione
        Op->>UI: Clicca "Rinvia"
        UI->>API: POST /manual-reviews/{id}/resolve (Defer)
        API->>Svc: Review.Status resta Pending/InReview, Resolution = Deferred
    end
    Svc-->>API: ManualRefundReviewResultDTO
    API-->>UI: Esito decisione
    UI-->>Op: Refresh tabella
```

### 6.3 Decisioni disponibili

| Decisione | Effetto | Requisiti |
|-----------|---------|-----------|
| `RefundFullSameMethod` | Crea `OrdineRefund` e processa il rimborso con lo stesso metodo di pagamento | Conferma esplicita con importi |
| `NoRefund` | Chiude la review senza rimborso | **Motivazione obbligatoria** (textarea) |
| `Defer` | Lascia la review in stato `Pending`/`InReview` | Nessuno |

### 6.4 UX del workspace manuale

La pagina `refund-review.html` (raggiungibile dalla sidebar admin → "Rimborsi", visibile solo a PowerUser e Admin) offre:

- **KPI iniziali**: card con conteggi rapidi (in attesa, in revisione, rimborsati, non rimborsati, webhook tardivi, refund falliti).
- **Barra filtri**: ricerca per codice ordine/email/film; select per motivo (`ValidatedTickets`, `StartedShow`, ecc.) e stato (`Pending`, `InReview`, `Resolved`).
- **Tabella casi**: colonne con show (film, cinema, data), utente (nome/email), ordine (codice, ticket), importi (carta, credito, totale), motivo (badge colorato), stato (badge).
- **Drawer dettaglio**: dati completi show/ordine, elenco ticket con stato, timeline eventi, importi, Stripe PaymentIntent/Refund ID, decision panel con azioni e motivazione.
- **Conferma anti-doppio click**: pulsanti disabilitati durante submit con spinner inline.
- **Protezione concorrenza**: se una review è già `InReview` da un altro operatore, viene mostrato il nome dell'operatore che l'ha presa in carico.

---

## 7. Blocchi di sicurezza

### 7.1 Acquisto e checkout

Dopo l'annullamento di uno show, le seguenti operazioni vengono bloccate con messaggi espliciti:

| Operazione | Endpoint/Service | Controllo | Messaggio |
|------------|-----------------|-----------|-----------|
| Hold posti | `SeatHoldService.CreateHoldAsync` | `show.State == Cancelled` | "Lo spettacolo è stato annullato. Non è possibile prenotare posti." |
| Creazione ordine | `CheckoutService.CreateOrdineAsync` | `show.State == Cancelled` | "Lo spettacolo è stato annullato. Non è possibile creare un ordine." |
| Checkout Stripe | `PagamentoService.CreateCheckoutSessionAsync` | `ordine.Show.State == Cancelled` | "Lo spettacolo è stato annullato. Non è possibile avviare un nuovo checkout." |
| Validazione biglietto | `ValidazioneBigliettoService.ValidateAsync` | `ticket.Show.State == Cancelled` | "Lo spettacolo di questo biglietto è stato annullato e non può essere validato." |

### 7.2 Webhook Stripe tardivo

Se un pagamento Stripe viene completato dopo l'annullamento dello show (race condition tra checkout utente e annullamento operatore), il metodo `FinalizePaidOrderAsync` rileva `Show.State == Cancelled` e:

1. **Non emette biglietti validi** (nessun ticket in stato `Issued`)
2. Imposta `LastPaymentError` con messaggio "Show annullato. Il pagamento sarà rimborsato."
3. Rilascia il credito riservato e rimuove gli hold
4. Imposta l'ordine come `Cancelled`
5. Salva il `PaymentIntentId` per consentire il rimborso successivo

Il caso finisce automaticamente nel workspace manuale con `ReasonCode = LateStripeWebhook`, dove un operatore può decidere se rimborsare o meno.

### 7.3 Eliminazione show annullato

Il metodo `DeleteAsync` di `ShowService` è stato rinforzato con un controllo esplicito:

```
Se Show.State == Cancelled → InvalidOperationException
  "Impossibile eliminare lo show: è stato annullato.
   Usare la funzione di annullamento per gestire i rimborsi."
```

Questo impedisce che uno show con storico economico venga cancellato fisicamente, anche se tutti i biglietti sono in stato `Cancelled`.

---

## 8. Notifiche email

### 8.1 Policy di invio

La policy email adottata prevede:

1. **Prima comunicazione**: inviata al termine dell'annullamento automatico, solo se l'operatore ha selezionato l'opzione "Invia email". Contiene lo stato del rimborso al momento dell'invio.
2. **Nessuna email automatica per casi manuali**: per gli ordini che finiscono nel workspace manuale, l'email non viene inviata automaticamente. Parte solo dopo la decisione dell'operatore.
3. **Seconda comunicazione**: inviata solo se lo stato del rimborso cambia in modo sostanziale rispetto alla prima, oppure se nessuna email era stata inviata in precedenza.
4. **Fallimento email non bloccante**: se l'invio email fallisce, l'annullamento e i rimborsi non vengono rollbackati. L'email può essere ritentata separatamente.

### 8.2 Contenuto dell'email

L'email (template HTML + testo semplice) contiene:

- Saluto con nome utente (se disponibile)
- Titolo film, cinema, sala, data/ora dello show annullato
- Elenco codici biglietto annullati (o numero biglietti)
- Importo rimborso totale
- Dettaglio quote: carta Stripe, credito piattaforma
- Stato rimborso: "avviato", "completato per credito piattaforma", "richiesto a Stripe", "in verifica"
- Nota sulle tempistiche Stripe: "l'accredito su carta può richiedere alcuni giorni lavorativi"
- Eventuale messaggio pubblico scritto dall'operatore
- Link al profilo utente e alle condizioni di vendita

### 8.3 Retry email

L'endpoint `POST /show-cancellations/{id}/emails/retry` consente di ritentare l'invio delle email fallite per una specifica cancellazione. Il tracciamento dell'esito è salvato sui campi `EmailSentAtUtc`, `EmailLastError` ed `EmailRetryCount` di `OrdineRefund`.

---

## 9. Endpoint API

### 9.1 Tabella riepilogativa

| Metodo | Percorso | Autorizzazione |
|--------|----------|----------------|
| `GET` | `/shows/{id}/cancellation-preview` | `GlobalBackoffice` (Admin, PowerUser) |
| `POST` | `/shows/{id}/cancel` | `GlobalBackoffice` |
| `GET` | `/show-cancellations/{id}` | `GlobalBackoffice` |
| `POST` | `/show-cancellations/{id}/refunds/process` | `GlobalBackoffice` |
| `POST` | `/show-cancellations/{id}/refunds/retry` | `GlobalBackoffice` |
| `POST` | `/show-cancellations/{id}/emails/retry` | `GlobalBackoffice` |
| `GET` | `/show-cancellations/manual-reviews` | `GlobalBackoffice` |
| `POST` | `/show-cancellations/manual-reviews/{id}/resolve` | `GlobalBackoffice` |

### 9.2 Codici di risposta

| Codice | Significato |
|--------|-------------|
| `200` | Operazione completata con successo |
| `400` | Payload non valido (es. motivo mancante) |
| `403` | Ruolo non autorizzato (es. CinemaStaff, User) |
| `404` | Show o cancellazione non trovati |
| `409` | Conflitto (es. show già annullato, refund già in processing) |

---

## 10. Test automatici

La suite di test per la FASE 7.5 è contenuta in `tests/backend/Integration/ShowCancellationIntegrationTests.cs` e copre 17 scenari:

### 10.1 Copertura

| Categoria | Test | Descrizione |
|-----------|------|-------------|
| **Autorizzazione** | 4 test | Admin cancella, PowerUser cancella, CinemaStaff 403, User 403, Anonimo 401 |
| **Validazione input** | 2 test | Show già annullato 409, secondo cancel 409, show inesistente 404 |
| **Ordini pending** | 1 test | Pending → Cancelled, hold rimossi, nessun refund |
| **Refund carta** | 1 test | Paid carta → refund Stripe, biglietti Cancelled |
| **Refund credito** | 1 test | Paid credito → movimento credito Refund, saldo incrementato |
| **Refund misto** | 1 test | Paid misto → refund Stripe + movimento credito |
| **Preview** | 1 test | Preview 403 per User |
| **Dettaglio** | 1 test | GET cancellation detail, 404 per inesistente |
| **Manual reviews** | 2 test | Lista manual reviews (Admin OK, User 403) |
| **Totale** | **17 test** | Tutti verdi (`355/355 PASS` complessivi) |

---

## 11. Architettura dei servizi

### 11.1 ShowCancellationService

Il servizio principale `ShowCancellationService` (~930 righe) orchestra l'intero flusso e dipende da:

```
ShowCancellationService
├── FilmDbContext              (persistenza)
├── IStripePaymentGateway      (refund carta, scadenza sessione)
├── ICreditoService            (rimborso credito piattaforma)
├── IEmailService              (notifiche email)
└── IUserSecurityAuditService  (audit log)
```

### 11.2 StripePaymentGateway (estensioni)

L'interfaccia `IStripePaymentGateway` è stata estesa con tre nuovi metodi:

```
IStripePaymentGateway
├── CreateRefundAsync          (crea refund su PaymentIntent)
├── GetRefundAsync             (recupera stato refund)
├── ExpireCheckoutSessionAsync (fa scadere sessione Checkout hosted)
└── CustomerEmail su CreateCheckoutSessionRequest (prefill email)
```

### 11.3 CreditoService (estensione)

È stato aggiunto il metodo `RefundPaidOrderCreditAsync`:

```
RefundPaidOrderCreditAsync(userId, orderId, importo, operatorUserId, cinemaId, note)
├── Controllo idempotenza (stesso userId + orderId + tipo Refund + nota SHOW_CANCEL_REFUND)
├── Creazione MovimentoCredito con Tipo = Refund
├── Aggiornamento CreditoResiduo utente
└── Salvataggio
```

---

## 12. Frontend

### 12.1 shows.html — Annullamento show

La pagina di gestione show è stata estesa con:

- **Badge stato**: "Annullato" in rosso accanto al titolo del film, riga in opacità ridotta.
- **Bottone Annulla** (icona 🚫): visibile solo per Admin e PowerUser, nascosto per CinemaStaff.
- **Bottone Elimina disabilitato** per show annullati (tooltip: "Show annullato, usa Annulla").
- **Modale in due step**:
  - **Step 1 — Anteprima**: mostra conteggi (ordini pagati, in attesa, checkout aperti), biglietti (emessi, validati), importi da rimborsare (carta, credito, totale), numero destinatari email, warning su ticket validati o show iniziati.
  - **Step 2 — Conferma**: motivo obbligatorio, messaggio pubblico opzionale, checkbox "Rimborsa subito" (default on), checkbox "Invia email", checkbox conferma biglietti pagati.

### 12.2 refund-review.html — Workspace manuale

Nuova pagina accessibile da sidebar → "Rimborsi" (Admin e PowerUser):

- **KPI cards**: conteggi rapidi per stato.
- **Filtri**: ricerca testo, motivo, stato.
- **Tabella**: show, utente, ordine, ticket (emessi/validati/annullati), importi, motivo (badge colorato), stato.
- **Drawer dettaglio**: dati completi, timeline, decision panel.
- **Azioni**: Rimborsa, Non rimborsare (con motivazione obbligatoria), Rinvia.

### 12.3 Badge ruolo

- **Navbar**: badge "Admin" (rosso), "Power" (giallo), "Staff" (verde) accanto al nome utente.
- **Admin shell**: badge ruolo nell'header.
- **Nessun badge** per utenti `User`.

---

## 13. Riepilogo tecnico

| Componente | File principali |
|------------|-----------------|
| **Modello** | `ShowState.cs`, `ShowCancellation.cs`, `OrdineRefund.cs`, `RefundStatus.cs`, `ManualRefundReview.cs` |
| **DTO** | `ShowCancellationDTO.cs` (12 DTO), `ShowDTO.cs` (esteso) |
| **Gateway Stripe** | `StripeGateway.cs` (CreateRefund, ExpireSession, CustomerEmail) |
| **Servizi** | `ShowCancellationService.cs` (~930 righe), `CreditoService.cs` (RefundPaidOrderCredit), `EmailService.cs` (SendShowCancellation) |
| **Endpoint** | `ShowCancellationEndpoints.cs` (8 endpoint) |
| **Blocchi** | `SeatHoldService.cs`, `CheckoutService.cs`, `PagamentoService.cs`, `ValidazioneBigliettoService.cs`, `ShowService.cs` |
| **Frontend** | `shows.html` + `shows.js`, `refund-review.html` + `refund-review.js`, `api.js`, `admin-shell.js`, `navbar-landing.html` |
| **Test** | `ShowCancellationIntegrationTests.cs` (17 test), `CustomWebApplicationFactory.cs` (fake estesi) |
| **Documentazione** | `PianoDiLavoro.md`, `changelog.md`, `status.md`, questo tutorial |

---

## 14. Limitazioni e lavoro futuro

### 14.1 Non implementato in questa fase

- Rimborso parziale discrezionale non legato all'annullamento show
- Gestione chargeback/dispute Stripe
- Storni manuali fuori piattaforma
- Gestione contabile/fiscale completa dei rimborsi
- Riconciliazione automatica webhook `charge.refunded` di Stripe (il webhook handler attuale non processa eventi di refund)

### 14.2 Miglioramenti suggeriti

- Aggiungere gestione webhook `charge.refunded` per aggiornare automaticamente `StripeRefundStatus` su `OrdineRefund`
- Introdurre una coda di elaborazione asincrona per i rimborsi (evitare chiamate Stripe bloccanti nella richiesta HTTP)
- Aggiungere notifiche in-app (non solo email) per gli utenti con biglietti annullati
- Filtrare show annullati anche in `GET /shows` pubblico (attualmente la logica di filtro è principalmente lato frontend/acquisto)
