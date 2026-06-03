# Acquisto Biglietti e Integrazione Stripe

## Panoramica

CineBase supporta due metodi di pagamento per l'acquisto dei biglietti:
1. **Credito interno** — saldo prepagato ricaricabile dallo staff del cinema
2. **Stripe Checkout** — pagamento con carta tramite Stripe (hosted checkout page)

Il flusso di acquisto è progettato con un meccanismo di **hold pessimistico** dei posti per prevenire conflitti di prenotazione.

## Flusso di acquisto completo

### Fase 1: Scelta posto e hold

```mermaid
sequenceDiagram
        participant Browser
        participant API as FilmAPI
        participant DB as MariaDB

        Note over Browser: L'utente sceglie i posti
        Browser->>API: POST /api/checkout/holds
        Note right of API: body: showId + salaPostoIds
        API->>DB: BEGIN TRANSACTION
        API->>DB: SELECT FOR UPDATE sui posti richiesti
        API->>DB: Verifica che tutti i posti siano Available
        API->>DB: UPDATE posti a Held
        Note right of DB: HoldToken + ScadeAtUtc
        API->>DB: COMMIT
        API-->>Browser: 200 OK
        Note left of API: holdToken, posti, scadeAt, totale

        Note over Browser,API: Se conflitto - posto gia occupato
        API-->>Browser: 409 Conflict
        Note left of API: dettagli conflitti
```

### Fase 2: Creazione ordine

```mermaid
sequenceDiagram
    participant Browser
    participant API as FilmAPI
    participant DB as MariaDB

    Browser->>API: POST /api/checkout/orders (holdToken, showId)
    API->>DB: Verifica hold valido e non scaduto
    API->>DB: Crea Ordine (stato Pending)
    API->>DB: Associa ShowPostiStato all'Ordine
    API->>DB: Genera CodiceOrdine univoco
    API-->>Browser: 201 Created (id, codiceOrdine, stato, totale)
```

### Fase 3: Pagamento

#### Pagamento con credito interno

```mermaid
sequenceDiagram
    participant Browser
    participant API as FilmAPI
    participant DB as MariaDB

    Browser->>API: POST /api/checkout/orders/id/pay (metodo: credito)
    API->>DB: Verifica ordine Pending e appartenenza utente
    API->>DB: Verifica saldo credito maggiore o uguale al totale
    API->>DB: Deduce credito (INSERT MovimentoCredito)
    API->>DB: Posti: Held diventa Sold
    API->>DB: Emette Biglietti con QR code
    API->>DB: Ordine: Pending diventa Paid
    API-->>Browser: 200 OK (stato Paid, biglietti)
    API->>Browser: Email con PDF biglietti (async)
```

#### Pagamento con Stripe Checkout

```mermaid
sequenceDiagram
    participant Browser
    participant API as FilmAPI
    participant Stripe
    participant DB as MariaDB

    Browser->>API: POST /api/checkout/orders/id/stripe-checkout-session
    API->>DB: Verifica ordine Pending
    API->>API: Costruisce line items per ogni biglietto
    API->>Stripe: POST /v1/checkout/sessions
    Stripe-->>API: Session creata (id + url)
    API->>DB: Salva StripeSessionId su Ordine
    API-->>Browser: 200 OK (stripeCheckoutUrl)

    Note over Browser: L'utente paga sulla pagina Stripe
    Browser->>Stripe: Redirect a Stripe Checkout
    Stripe->>Stripe: L'utente inserisce i dati carta e paga
    Stripe-->>Browser: Redirect a successUrl

    Note over API: Webhook asincrono
    Stripe->>API: POST /stripe/webhook (checkout.session.completed)
    API->>API: Valida firma webhook
    API->>Stripe: GET /v1/checkout/sessions/id
    Stripe-->>API: Session status: complete
    API->>DB: Ordine: Pending diventa Paid
    API->>DB: Posti: Held diventano Sold
    API->>DB: Emette Biglietti con QR code
    API-->>Stripe: 200 OK

    Note over Browser: Riconciliazione client-side (fallback)
    Browser->>API: POST /api/checkout/orders/id/reconcile-checkout-session
    API->>Stripe: GET /v1/checkout/sessions/id
    API->>API: Se completata, finalizza l'ordine
    API-->>Browser: 200 OK
```

### Meccanismo di Hold

Il sistema di hold è **pessimistico** per prevenire vendite duplicate:

- `SELECT ... FOR UPDATE` blocca le righe durante la transazione
- Hold scade dopo 10 minuti (`HOLD_TTL_MINUTES`, configurabile)
- `ExpiredHoldCleanupService` pulisce periodicamente gli hold scaduti
- L'utente può **rilasciare** (`DELETE /api/checkout/holds/{token}`) o **rinnovare** (`POST .../refresh`) un hold
- Quando un ordine viene creato, i posti in hold vengono associati all'ordine

## Stripe Gateway

### `StripePaymentGateway` (`Services/StripeGateway.cs`, 403 righe)

Implementa `IStripePaymentGateway` ed è condizionale: se le chiavi Stripe non sono configurate (valori vuoti o placeholder `<...>`), tutte le operazioni lanciano un'eccezione descrittiva invece di crashare.

**Operazioni supportate:**

| Metodo | Descrizione |
|---|---|
| `CreateCheckoutSessionAsync` | Crea una Stripe Checkout Session con line items, success/cancel URL, customer email e metadata |
| `GetCheckoutSessionAsync` | Recupera lo stato di una sessione |
| `ExpireCheckoutSessionAsync` | Scade una sessione pendente |
| `CreatePaymentIntentAsync` | Crea un PaymentIntent (usato in passato, ora sostituito da Checkout) |
| `CreateRefundAsync` | Crea un rimborso per annullamento show |
| `GetRefundAsync` | Recupera stato di un rimborso |
| `ParseWebhookEvent` | Valida la firma del webhook Stripe e restituisce un evento tipizzato |

### Line Items

Il checkout session viene creato con **line items dettagliati** — un item per ogni biglietto:

```
"Posto Platea Fila A Num 5" — €8.50 × 1
"Posto Galleria Fila C Num 12" — €8.50 × 1
"Posto VIP Fila B Num 3" — €10.20 × 1
```

Questo fornisce trasparenza all'utente nella pagina di pagamento Stripe.

### Webhook

L'endpoint webhook è al percorso root `POST /stripe/webhook` (non sotto `/api`). Riceve eventi da Stripe:

- `checkout.session.completed` — Pagamento completato, l'ordine viene finalizzato
- `checkout.session.expired` — Sessione scaduta
- `payment_intent.succeeded` / `payment_intent.payment_failed` — Eventi alternativi

La firma del webhook è validata con `STRIPE_WEBHOOK_SECRET`.

### Riconciliazione client-side

Dopo il redirect da Stripe al `successUrl`, il frontend tenta la riconciliazione chiamando `POST /api/checkout/orders/{id}/reconcile-checkout-session`. Questo è un fallback nel caso il webhook non sia ancora stato processato — l'API interroga direttamente Stripe per verificare lo stato della sessione e completa l'ordine se necessario.

## Idempotenza

Tutte le operazioni di pagamento supportano l'**idempotency key**:
- `POST /api/checkout/orders/{id}/pay` accetta header `Idempotency-Key`
- `POST /api/checkout/orders/{id}/stripe-checkout-session` accetta header `Idempotency-Key`
- L'`Ordine` ha un indice unique su `IdempotencyKey`

## Rimborsi per annullamento show

Quando uno show viene cancellato da un amministratore:
1. `ShowCancellationService` identifica tutti gli ordini pagati per lo show
2. Per ogni ordine:
   - **Pagamento con credito**: crea un `MovimentoCredito` di tipo Rimborso
   - **Pagamento con Stripe**: chiama `StripePaymentGateway.CreateRefundAsync()` per rimborsare il payment intent
3. Ogni rimborso è tracciato in `OrdineRefund` con `StripeRefundId` (per Stripe) o `CreditRefundMovementId` (per credito)
4. Invia email di notifica all'utente

I rimborsi che falliscono o richiedono attenzione manuale vengono tracciati in `ManualRefundReview`.

## Configurazione Stripe

| Variabile | Descrizione |
|---|---|
| `STRIPE_SECRET_API_KEY` | Chiave segreta Stripe (sk_live_... o sk_test_...) |
| `STRIPE_PUBLISHABLE_API_KEY` | Chiave pubblica Stripe (pk_live_... o pk_test_...) |
| `STRIPE_WEBHOOK_SECRET` | Segreto per validazione firma webhook (whsec_...) |

Se le chiavi non sono configurate, Stripe è disabilitato e solo il pagamento con credito interno è disponibile. Il frontend rileva questo stato tramite `GET /api/config/frontend` (campo `stripeCheckoutEnabled`).
