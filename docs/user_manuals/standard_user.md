# Manuale Utente Standard — CineBase

## Introduzione

CineBase è una piattaforma per la gestione di cinema, film e biglietti. Come **utente standard** (registrato con ruolo `User`) puoi:

- Sfogliare la programmazione dei film in cartellone e in uscita
- Consultare la scheda di ogni film con trailer, cast e orari
- Cercare cinema e visualizzare la programmazione giornaliera
- Registrare un account con email e password oppure con Google/Microsoft
- Prenotare posti e acquistare biglietti (carta, credito interno o misto)
- Visualizzare e scaricare i tuoi biglietti in PDF
- Gestire il tuo profilo, credito, preferenze e sicurezza
- Esercitare i diritti GDPR (export dati, cancellazione account)

Anche **senza login** puoi esplorare liberamente film, cinema e orari. Il login è richiesto solo per l'acquisto e la gestione del profilo.

---

## 1. Navigazione (senza login)

### 1.1 Barra di navigazione

Quando **non hai effettuato il login**, la barra di navigazione mostra:

```
[Logo CineBase]    [Programmazione]              [☀/🌙] [Accedi] [Registrati]
```

| Elemento | Funzione |
|---|---|
| **Logo CineBase** | Cliccabile, torna sempre alla home page `/` |
| **Programmazione** | Link alla pagina di programmazione film |
| **Tema chiaro/scuro** | Icona luna/sole per alternare tra tema chiaro e scuro. La preferenza viene salvata nel browser |
| **Accedi** | Apre la pagina di login |
| **Registrati** | Apre la pagina di registrazione |

Su **dispositivi mobili** la barra si comprime in un menu hamburger (☰) che espande le stesse voci.

### 1.2 Footer

Il footer è sempre visibile e contiene:
- **Navigazione**: Home, Programmazione
- **Link legali**: Termini e Condizioni, Privacy Policy, Cookie Policy
- **Social**: link placeholder a Facebook, Instagram, Twitter

---

## 2. Esplorazione (senza login)

### 2.1 Home page (`/`)

La home page è il punto di ingresso principale e mostra:

```
┌─────────────────────────────────────────────────┐
│  HERO: Scopri film, cinema e spettacoli         │
│  [Scopri Orari]  → /programmazione              │
├─────────────────────────────────────────────────┤
│  IN EVIDENZA (carosello automatico)             │
│  ┌────────┐ ┌────────┐ ┌────────┐             │
│  │ Film 1 │ │ Film 2 │ │ Film 3 │ → 5 film    │
│  └────────┘ └────────┘ └────────┘             │
│                                                 │
│  I film in evidenza sono i 3 più proiettati     │
│  nella settimana + 2 in uscita imminente        │
├─────────────────────────────────────────────────┤
│  CARD INFORMATIVE                               │
│  📽 Programmazione  🏛 Cinema  🎫 Biglietti    │
│  [Vai alla        ] [Esplora i  ] (richiede   │
│   programmazione  ]  cinema     ]  login)      │
└─────────────────────────────────────────────────┘
```

Il carosello ruota automaticamente ogni 6 secondi. Cliccando su un film del carosello vieni portato alla programmazione. Se sei già loggato, il pulsante hero cambia in "Vai alla Programmazione".

### 2.2 Programmazione (`/programmazione`)

La pagina principale per esplorare i film. È organizzata in tre tab:

#### Tab "In evidenza" (default)
Mostra i film **attualmente in cartellone** con proiezioni attive. Ogni card mostra:
- Copertina del film
- Titolo
- Durata
- Badge di disponibilità:
  - **Verde**: "Prossimo spettacolo: [data/ora]" (il film ha proiezioni)
  - **Grigio**: nessuna proiezione disponibile

#### Tab "In uscita"
Mostra i film con **data di uscita futura**. Badge ambra con la data di rilascio prevista.

#### Tab "Tutti i film"
Griglia paginata (20 film per pagina) con ricerca testuale e filtro per categoria. Pulsante "Carica altri film" in fondo alla pagina.

#### Funzionalità comuni a tutti i tab:

**Selezione cinema**: in alto, un selettore mostra il cinema attualmente scelto. Cliccando si apre una finestra modale con la lista dei cinema disponibili, ricercabile per nome. Se hai attivato la geolocalizzazione, i cinema vengono ordinati per distanza e mostrano i km.

**Ricerca**: campo di testo che filtra i film per titolo.

**Filtro categorie**: menu a tendina per filtrare per genere/categoria (es. Azione, Commedia, Drammatico).

**Geolocalizzazione**: se il browser lo supporta, puoi cliccare "Usa la mia posizione" per ordinare i cinema per distanza. La preferenza viene ricordata per 7 giorni. Puoi disattivarla in qualsiasi momento.

**Cliccando su una card film** vieni portato alla scheda del film.

### 2.3 Scheda film (`/film/:id-nome-film`)

La pagina di dettaglio di un film mostra tutte le informazioni necessarie per decidere se e dove vederlo:

```
┌──────────────────────────────────────────────────┐
│ [Copertina]   TITOLO                            │
│               Durata: 120 min                    │
│               Data di uscita: 15/06/2026         │
│               Categorie: Azione, Thriller        │
│               Regista: Nome Cognome              │
│               Cast: Attore 1, Attore 2, ...      │
│               Descrizione (espandibile)           │
│               ▶ Trailer (YouTube/Vimeo)          │
├──────────────────────────────────────────────────┤
│ CINEMA: [Nome Cinema ▼]           [Cambia cinema]│
├──────────────────────────────────────────────────┤
│ DATE: ← [Oggi] Mer 4 Gio 5 Ven 6 Sab 7 ... →   │
├──────────────────────────────────────────────────┤
│ ORARI:                                          │
│  2D:  15:00 Sala 3  18:30 Sala 3  21:00 Sala 1  │
│  3D:  17:00 Sala 5  20:00 Sala 5               │
│  ISENSE:  19:30 Sala 2                          │
└──────────────────────────────────────────────────┘
```

**Selezione cinema**: cliccando sul nome del cinema si apre la modale di selezione. Puoi cambiare cinema per vedere gli orari in una sede diversa.

**Date**: una barra orizzontale scorrevole mostra da 7 a 30 giorni a partire da oggi. Il giorno corrente è evidenziato. Puoi scorrere lateralmente per vedere date future.

**Orari**: raggruppati per tipo di sala (2D, 3D, ISENSE, XL). Ogni orario è un pulsante. Cliccando un orario:
- Se **sei loggato**: vieni portato alla pagina di selezione posti
- Se **non sei loggato**: vieni reindirizzato alla pagina di login con redirect automatico alla selezione posti dopo l'autenticazione

**Trailer**: se il film ha un trailer YouTube o Vimeo, viene mostrato un player incorporato. Altrimenti un link esterno.

**SEO**: la pagina genera automaticamente titolo, descrizione, Open Graph e dati strutturati JSON-LD (schema Movie) per i motori di ricerca.

### 2.4 I Nostri Cinema (`/cinema`)

Pagina che elenca tutti i cinema CineBase. Ogni card mostra:
- Nome del cinema
- Città e indirizzo
- Distanza (se geolocalizzazione attiva)
- Tipologie di sala disponibili (badge 2D, 3D, ISENSE, XL)
- Servizi offerti

Cliccando su un cinema vieni portato alla **pagina dettaglio cinema** (`/cinema/:id-nome-cinema`) che mostra la programmazione giornaliera con tutti i film e gli orari in programmazione per la data selezionata.

**Geolocalizzazione**: stessa funzionalità della programmazione (ordinamento per distanza, preferenza 7 giorni).

### 2.5 Pagine legali (senza login)

Tre pagine statiche sempre accessibili:
- **Privacy Policy** (`/privacy`)
- **Cookie Policy** (`/cookie`)
- **Termini e Condizioni** (`/termini-e-condizioni`)

Queste pagine contengono le informazioni sul trattamento dei dati, il titolare (CineBase S.r.l.), il DPO, i responsabili esterni, i cookie tecnici utilizzati e i termini di servizio.

### 2.6 Banner cookie

Al primo accesso, un banner in fondo alla pagina informa che CineBase utilizza solo cookie tecnici e funzionali necessari al funzionamento. **Nessun cookie di profilazione, analytics o marketing**. Puoi chiudere il banner con "Ho capito" e la scelta viene ricordata nel browser.

---

## 3. Registrazione e Accesso

### 3.1 Registrazione (`/registrati`)

Per creare un account compila il form con:

| Campo | Obbligatorio | Note |
|---|---|---|
| Nome | Sì | |
| Cognome | Sì | |
| Email | Sì | Deve essere unica nel sistema |
| Telefono | No | Opzionale |
| Password | Sì | Minimo 8 caratteri, almeno 1 maiuscola, 1 minuscola, 1 cifra |
| Conferma Password | Sì | Deve corrispondere alla password |
| Accetto la Privacy Policy | Sì | Checkbox obbligatoria |
| Accetto i Termini e Condizioni | Sì | Checkbox obbligatoria |

L'indicatore di forza password mostra 4 livelli:
- **Debole** (rossa): password troppo corta o semplice
- **Discreta** (arancione): requisiti base soddisfatti
- **Buona** (gialla): buona complessità
- **Ottima** (verde): password molto sicura

Dopo l'invio, il sistema:
1. Crea l'account con ruolo `User`
2. Invia un'email di verifica all'indirizzo fornito
3. Mostra un messaggio "Controlla la tua casella email" con un pulsante per andare al login

**Nota**: non puoi effettuare il login finché non hai verificato l'email.

### 3.2 Verifica email

Riceverai un'email con un link di verifica. Cliccandolo arrivi alla pagina `/account/verifica-email?token=...` che conferma l'avvenuta verifica.

Se non ricevi l'email:
1. Prova a fare login: il sistema ti mostrerà un avviso "Email non verificata"
2. Clicca "Reinvia link" per ricevere una nuova email di verifica
3. Controlla la cartella spam

### 3.3 Login con email e password (`/accedi`)

Il form di login richiede:

| Campo | Descrizione |
|---|---|
| Email | L'indirizzo con cui ti sei registrato |
| Password | La tua password (puoi mostrarla/nasconderla con l'icona 👁) |

Azioni disponibili:
- **Accedi**: invia le credenziali e, se corrette, ricevi un token di accesso
- **Password dimenticata?**: link alla pagina di recupero password
- **Registrati**: link alla pagina di registrazione
- **Login con Google**: se configurato, pulsante per l'accesso con account Google
- **Login con Microsoft**: se configurato, pulsante per l'accesso con account Microsoft

Dopo il login:
- L'access token viene salvato in memoria (mai in localStorage)
- Il refresh token viene salvato in un cookie HTTP-only (protetto da XSS)
- Vieni reindirizzato alla pagina da cui provenivi (parametro `?redirect=...`) o alla home

**Limite di tentativi**: per proteggere da attacchi brute force, puoi fare massimo 10 tentativi di login in 60 secondi per la stessa email. Superato il limite riceverai un messaggio "Troppi tentativi. Riprova tra N secondi." e dovrai attendere.

**Messaggi di errore**:
- Credenziali errate: messaggio di errore generico
- Email non verificata: avviso specifico con pulsante per reinviare il link
- Sessione scaduta: se arrivi con `?expired=true`, vedi un avviso "Sessione scaduta"

### 3.4 Login con Google

Se l'amministratore ha configurato il provider Google OAuth, vedrai il pulsante "Accedi con Google".

```mermaid
sequenceDiagram
    participant Utente
    participant Browser
    participant CineBase
    participant Google

    Utente->>Browser: Clicca "Accedi con Google"
    Browser->>CineBase: GET /api/auth/external/google/start?redirect=/programmazione
    CineBase-->>Browser: Redirect a Google OAuth
    Browser->>Google: Consenso OAuth
    Google-->>Browser: Redirect a CineBase con codice
    Browser->>CineBase: GET /auth/external/google/callback?code=...&state=...
    CineBase->>Google: Scambia codice per token
    Google-->>CineBase: Info utente (email, nome, foto)
    CineBase-->>Browser: Redirect a /accesso/social/callback?code=...
    Browser->>CineBase: POST /api/auth/external/exchange
    CineBase-->>Browser: JWT + refresh token
    Browser->>Browser: Salva sessione
    Browser->>CineBase: Redirect a /programmazione
```

Al primo accesso con Google:
- Se l'email non esiste nel sistema, viene creato automaticamente un nuovo account
- Se l'email esiste già, l'account Google viene collegato all'account esistente

**Accettazione documenti legali**: al primo accesso con social login, potrebbe esserti richiesto di accettare Privacy Policy e Termini e Condizioni prima di procedere.

**Limitazioni**: gli account con ruoli elevati (Admin, PowerUser, CinemaStaff) non possono usare il social login per motivi di sicurezza.

### 3.5 Login con Microsoft

Flusso identico a Google, sostituendo il provider. Supporta sia account personali che work/school.

**Nota**: se l'amministratore non ha configurato uno o entrambi i provider, i relativi pulsanti vengono nascosti automaticamente.

### 3.6 Password dimenticata (`/password/dimenticata`)

Se hai dimenticato la password:

1. Vai alla pagina di login e clicca "Password dimenticata?"
2. Inserisci la tua email
3. Riceverai un'email con un link per reimpostare la password
4. Clicca il link e arrivi alla pagina di reset password

**Nota sulla privacy**: il sistema restituisce sempre un messaggio di successo generico ("Se l'email esiste, riceverai un link"), indipendentemente dal fatto che l'email sia registrata o meno. Questo previene l'enumerazione degli account.

**Limite**: 3 richieste di reset password in 300 secondi per la stessa email.

### 3.7 Reimposta password (`/password/reimposta`)

La pagina si apre automaticamente dal link ricevuto via email (contiene il parametro `?token=...`):

| Campo | Descrizione |
|---|---|
| Nuova password | Minimo 8 caratteri, 1 maiuscola, 1 minuscola, 1 cifra |
| Conferma password | Deve corrispondere |

Dopo il reset:
- La password viene aggiornata
- Tutti i dispositivi connessi vengono scollegati (per sicurezza)
- Vieni reindirizzato al login

---

## 4. Navigazione (dopo il login)

### 4.1 Barra di navigazione (utente loggato)

Dopo il login, la barra cambia:

```
[Logo CineBase]  [Cinema ▼]  [Programmazione]    [☀/🌙]  [👤 Nome ▼]
                                                           ├ Profilo
                                                           ├ I miei biglietti
                                                           └ Esci
```

| Elemento | Funzione |
|---|---|
| **Logo CineBase** | Home page |
| **Cinema ▼** | Mostra il tuo cinema preferito. Cliccando puoi cambiarlo |
| **Programmazione** | Link alla programmazione |
| **Tema** | Alterna chiaro/scuro |
| **👤 Nome ▼** | Menu a tendina con Profilo, Biglietti, Esci (logout) |

### 4.2 Menu utente

Il menu a tendina sotto il tuo nome mostra:
- **Il tuo nome e cognome**
- **Ruolo**: badge "Utente" (grigio)
- **Profilo**: link a `/account` per gestire dati, sicurezza, ordini e biglietti
- **I miei biglietti**: link rapido ai tuoi biglietti
- **Esci**: effettua il logout, cancella la sessione e torna alla home

### 4.3 Footer (utente loggato)

Il footer si arricchisce con:
- **Navigazione**: Home, Programmazione, Profilo, Biglietti
- **Supporto**: Termini e Condizioni, Privacy Policy, Cookie Policy

### 4.4 Logout

Cliccando "Esci" dal menu utente:
1. Viene inviata una richiesta di logout al server
2. Il refresh token viene revocato
3. Il cookie HTTP-only viene cancellato
4. L'access token in memoria viene azzerato
5. I dati utente in localStorage vengono rimossi
6. Vieni reindirizzato alla home page

---

## 5. Profilo (`/account`)

La pagina del profilo è organizzata in **5 sezioni a fisarmonica**. Clicca su ciascuna per espanderla.

### 5.1 Dati Personali

```
┌─────────────────────────────────────────────┐
│ DATI PERSONALI                         [▼] │
├─────────────────────────────────────────────┤
│ Email          user@email.com (non modificabile) │
│ Nome           [Mario              ]        │
│ Cognome        [Rossi              ]        │
│ Telefono       [+39 333 1234567    ]        │
│                                      [Salva]│
└─────────────────────────────────────────────┘
```

- **Email**: campo di sola lettura, non modificabile
- **Nome, Cognome, Telefono**: campi editabili
- **Salva**: invia le modifiche al server

### 5.2 Accesso e Password

```
┌─────────────────────────────────────────────┐
│ ACCESSO E PASSWORD                     [▼] │
├─────────────────────────────────────────────┤
│ Accessi esterni collegati:                  │
│   ✅ Google: user@gmail.com                 │
│   ❌ Microsoft: non collegato               │
│                                             │
│ ─── CAMBIO PASSWORD ───                     │
│ Password attuale    [************]          │
│ Nuova password      [************]          │
│ Conferma password   [************]          │
│                                      [Salva]│
│                                             │
│ Se non hai mai impostato una password:      │
│ [Imposta password]                          │
│                                             │
│ ─── CANCELLAZIONE ACCOUNT ───               │
│ [Richiedi cancellazione account]            │
└─────────────────────────────────────────────┘
```

**Accessi esterni**: mostra quali provider (Google/Microsoft) hai collegato al tuo account.

**Cambio password**: inserisci la password attuale e la nuova password. Requisiti identici alla registrazione. Dopo il cambio:
- La `AuthVersion` viene incrementata
- Tutti i dispositivi connessi vengono scollegati
- Ricevi un'email di notifica

**Imposta password**: visibile solo se hai effettuato l'accesso solo con social login e non hai mai impostato una password locale. Cliccando ricevi un'email con il link per impostarla.

**Richiedi cancellazione account**: vedi [Sezione 9 — GDPR](#9-gdpr-e-gestione-dati).

### 5.3 Preferenze e Credito

```
┌─────────────────────────────────────────────┐
│ PREFERENZE E CREDITO                   [▼] │
├─────────────────────────────────────────────┤
│ Cinema preferito: Cinema Roma Centro         │
│ [Cambia cinema preferito]                    │
│                                             │
│ Credito disponibile: € 25,00                │
│                                             │
│ ─── MOVIMENTI CREDITO ───                    │
│ Data        Tipo      Importo  Saldo        │
│ 01/06 2026  Ricarica  +€10,00  €25,00       │
│ 28/05 2026  Acquisto  -€5,00   €15,00       │
│ 15/05 2026  Ricarica  +€20,00  €20,00       │
│                          [Pagina 1 di 1]    │
└─────────────────────────────────────────────┘
```

**Cinema preferito**: impostando un cinema preferito, questo verrà preselezionato nella programmazione e nella scheda film. Puoi cambiarlo o rimuoverlo in qualsiasi momento.

**Credito disponibile**: saldo attuale del tuo credito interno, utilizzabile per acquistare biglietti.

**Movimenti credito**: tabella paginata con lo storico di tutti i movimenti (ricariche, acquisti, rimborsi), con data, tipo, importo e saldo progressivo.

### 5.4 I Miei Ordini

```
┌─────────────────────────────────────────────┐
│ I MIEI ORDINI                          [▼] │
├─────────────────────────────────────────────┤
│ Codice     Film        Cinema  Data     Stato   Totale  Azioni │
│ ABC-1234  Inception   Roma    01/06    ✅ Pagato €12,00 [PDF] │
│ DEF-5678  Il Padrino  Milano  28/05    ❌ Annull. €10,00       │
│ GHI-9012  Dune 2      Roma    15/05    🟡 In attesa €8,00 [Paga]│
│                                            [Pagina 1 di 1]    │
└─────────────────────────────────────────────┘
```

Tabella paginata (5 ordini per pagina) con:

| Colonna | Descrizione |
|---|---|
| Codice | Identificativo univoco dell'ordine |
| Film | Titolo del film |
| Cinema | Nome del cinema |
| Data | Data dello spettacolo |
| Stato | Badge colorato: ✅ Pagato, ❌ Annullato/Fallito, 🟡 In attesa, ⏳ In elaborazione |
| Totale | Importo totale dell'ordine |
| Azioni | Pulsanti contestuali in base allo stato |

**Azioni disponibili per stato**:
- **Pagato**: [PDF] scarica i biglietti in formato PDF, [Dettagli] vedi i dettagli dell'ordine
- **In attesa**: [Paga] vai alla pagina di pagamento per completare l'acquisto, [Annulla] cancella l'ordine
- **Annullato/Fallito**: [Dettagli] vedi i dettagli

### 5.5 I Miei Biglietti

```
┌─────────────────────────────────────────────┐
│ I MIEI BIGLIETTI                       [▼] │
├─────────────────────────────────────────────┤
│ Codice           Film        Data    Posto  Stato    │
│ CB-20260601-A1B2 Inception   01/06   F3-P5  ✅ Emesso│
│ CB-20260528-C3D4 Il Padrino  28/05   F2-P8  ✅ Usato │
│ CB-20260415-E5F6 Dune 2      15/04   F1-P3  ❌ Annul.│
│                                            [Pagina 1]│
└─────────────────────────────────────────────┘
```

Tabella paginata (5 biglietti per pagina) con:

| Colonna | Descrizione |
|---|---|
| Codice | Codice univoco del biglietto (formato `CB-AAAAMMGG-XXXXXXXX`) |
| Film | Titolo del film |
| Data | Data e ora dello spettacolo |
| Posto | Settore, fila e numero del posto |
| Stato | Badge: ✅ Emesso, 🔵 Usato (validato), ❌ Annullato |

I biglietti in stato "Emesso" possono essere scaricati in PDF dalla pagina dell'ordine corrispondente.

---

## 6. Acquisto Biglietti

Il flusso di acquisto si compone di 4 fasi. Ecco il diagramma completo:

```mermaid
sequenceDiagram
    participant U as Utente
    participant B as Browser
    participant API as CineBase API
    participant Stripe

    Note over U: Fase 1 — Scelta posto
    U->>B: Clicca orario su scheda film
    B->>API: GET seat-map
    API-->>B: Mappa posti (disponibili/occupati)
    B->>B: Mostra mappa posti interattiva
    U->>B: Clicca posti desiderati
    B->>API: POST create-hold
    API-->>B: holdToken + scadenza (10 min)
    B->>B: Avvia countdown 10 minuti

    Note over U: Fase 2 — Creazione ordine
    U->>B: Clicca "Continua al pagamento"
    B->>API: POST create-order (holdToken + idempotencyKey)
    API-->>B: Order creato (Pending)

    Note over U: Fase 3 — Pagamento
    B->>B: Mostra scelta metodo pagamento
    U->>B: Seleziona metodo (carta/credito/misto)
    U->>B: Clicca "Paga"
    B->>API: POST stripe-checkout-session
    API->>Stripe: Crea Stripe Checkout
    Stripe-->>API: URL checkout
    API-->>B: URL Stripe Checkout
    B->>Stripe: Redirect a Stripe
    Stripe->>Stripe: Pagamento
    Stripe-->>B: Redirect a esito acquisto

    Note over U: Fase 4 — Esito
    B->>API: GET order-status (polling)
    API-->>B: Stato: Paid ✅
    B->>B: Mostra biglietti + download PDF
```

### 6.1 Selezione Posti (`/prenotazione/posti/:showId`)

La pagina mostra:

```
┌─────────────────────────────────────────────────────────┐
│ Film: Inception — Cinema Roma Centro — Sala 3           │
│ Data: 01 Giugno 2026, 20:30 — Prezzo base: €8,00       │
├─────────────────────────────────────────────────────────┤
│                                                         │
│              SCHERMO                                    │
│  ┌──────────────────────────────────────────┐          │
│  │ Fila A  □ □ □ □ □ □ □ □                   │          │
│  │ Fila B  □ □ □ □ □ □ □ □                   │          │
│  │ Fila C  □ □ ■ □ □ □ □ □    ← posto sold   │          │
│  │ Fila D  □ □ □ ● □ □ □ □    ← selezionato  │          │
│  │ Fila E  □ □ □ □ □ □ □ □                   │          │
│  └──────────────────────────────────────────┘          │
│                                                         │
│  LEGENDA: □ Disponibile  ■ Occupato  ● Selezionato     │
│           ♿ Wheelchair                                   │
│                                                         │
├─────────────────────────────────────────────────────────┤
│ RIEPILOGO:                                             │
│ Posti selezionati: 2                    Totale: €16,00 │
│ Fila D, Posto 4 — Platea (€8,00)                       │
│ Fila F, Posto 2 — Galleria (€8,00)                     │
│                                                         │
│ ⏱ Hold in scadenza tra 08:32      [Continua al pagamento]│
└─────────────────────────────────────────────────────────┘
```

#### Funzionamento della mappa posti

- **Posti disponibili** (□): cliccabili per selezionarli
- **Posti occupati** (■): già acquistati da altri utenti, non selezionabili
- **Posti in hold** (giallo): temporaneamente bloccati da un altro utente in fase di acquisto
- **Posti selezionati** (●): da te selezionati
- **Posti wheelchair** (♿): accessibili a sedie a rotelle
- **Massimo 10 posti** per ordine

#### Meccanismo di Hold

Quando clicchi un posto per la prima volta, il sistema crea automaticamente un **hold**:
- Il posto viene bloccato per te per **10 minuti**
- Un countdown in alto mostra il tempo rimanente
- L'hold viene rinnovato automaticamente ogni 60 secondi
- Se abbandoni la pagina, l'hold viene rilasciato automaticamente
- Se scade il tempo, i posti tornano disponibili

#### Zoom e navigazione

La mappa posti supporta:
- **Zoom**: pulsanti + e - per ingrandire/ridurre (6 livelli da 0.6x a 1.5x)
- **Reset zoom**: pulsante per tornare allo zoom predefinito
- **Aggiornamento automatico**: la mappa si aggiorna ogni 15 secondi per riflettere eventuali cambiamenti

#### Categorie di posto e prezzi

I posti possono avere categorie diverse con prezzi diversi:

| Categoria | Prezzo base |
|---|---|
| Platea | €8,00 (prezzo base) |
| Galleria | €8,00 (prezzo base) |
| VIP | €8,00 + 20% = €9,60 |
| Access (ridotto) | €8,00 - 20% = €6,40 |

Il supplemento/sconto è configurabile dall'amministratore.

### 6.2 Pagamento (`/prenotazione/pagamento/:orderId`)

Dopo aver cliccato "Continua al pagamento", arrivi alla pagina di pagamento:

```
┌──────────────────────────────────────────────────┐
│ RIEPILOGO ORDINE                                 │
│ Film: Inception                                  │
│ Cinema: Roma Centro — Sala 3                     │
│ Data e ora: 01/06/2026, 20:30                    │
│ Biglietti: 2                                     │
│ Codice ordine: ORD-ABC123                        │
│ Totale: €16,00                                   │
├──────────────────────────────────────────────────┤
│ METODO DI PAGAMENTO                              │
│ ● Carta di credito/debito  (€16,00 con Stripe)   │
│ ○ Credito interno  (Saldo: €25,00)               │
│ ○ Misto (credito + carta)                        │
├──────────────────────────────────────────────────┤
│ Il tuo credito disponibile: €25,00               │
│                                                  │
│ [Paga €16,00]                                    │
└──────────────────────────────────────────────────┘
```

#### Metodi di pagamento

**1. Solo Carta** (selezionato di default):
- L'intero importo viene pagato con carta di credito/debito
- Vieni reindirizzato alla pagina di checkout sicuro di Stripe
- Inserisci i dati della carta sul sito Stripe (CineBase non vede mai i dati della carta)
- Al termine vieni reindirizzato alla pagina di esito

**2. Solo Credito** (disponibile se il saldo copre l'importo):
- L'intero importo viene scalato dal tuo credito interno
- Pagamento immediato, senza reindirizzamento a Stripe
- Utile se hai credito residuo da ricariche o rimborsi

**3. Misto** (disponibile se hai credito > €0):
- Una parte viene pagata con il credito, il resto con carta
- Utile se il credito non copre l'intero importo
- La parte con carta viene gestita tramite Stripe Checkout

#### Pagamento con Stripe

Stripe è il processore di pagamento sicuro. Quando paghi con carta:
1. Vieni reindirizzato a una pagina ospitata da Stripe (`checkout.stripe.com`)
2. Inserisci i dati della tua carta in un ambiente sicuro e certificato PCI-DSS
3. Stripe processa il pagamento e ti reindirizza a CineBase
4. CineBase riceve una notifica da Stripe e finalizza l'ordine

**Importante**: CineBase non memorizza mai i dati della tua carta di credito.

#### Se Stripe non è configurato

Se l'amministratore non ha configurato Stripe, vedrai un avviso e il pagamento verrà processato direttamente dal backend (solo credito).

### 6.3 Esito Acquisto (`/prenotazione/esito/:orderId`)

La pagina di esito mostra lo stato dell'ordine e si aggiorna automaticamente:

```
┌──────────────────────────────────────────────────┐
│                                                  │
│              ✅  ACQUISTO COMPLETATO!             │
│                                                  │
│  Film: Inception — 01/06/2026, 20:30             │
│  Cinema Roma Centro, Sala 3                      │
│                                                  │
│  BIGLIETTI                                       │
│  CB-20260601-A1B2C3  Fila D, Posto 4  €8,00     │
│  CB-20260601-D4E5F6  Fila F, Posto 2  €8,00     │
│                                                  │
│  📧 Riepilogo inviato a: user@email.com          │
│  📄 [Scarica biglietti PDF]                      │
│                                                  │
│  [Torna alla programmazione]                     │
└──────────────────────────────────────────────────┘
```

#### Stati dell'ordine

| Stato | Icona | Descrizione |
|---|---|---|
| **Pagato** | ✅ | Acquisto completato con successo. I biglietti sono visibili e scaricabili |
| **In attesa** | 🟡 | Pagamento in elaborazione (es. riconciliazione Stripe in corso). La pagina fa polling ogni 3 secondi |
| **In elaborazione** | ⏳ | Checkout Stripe in corso. La pagina verifica lo stato ogni 3 secondi |
| **Fallito** | ❌ | Pagamento non riuscito. Puoi tornare alla programmazione e riprovare |
| **Annullato** | ⊘ | Pagamento annullato (es. hai chiuso la pagina Stripe senza pagare) |
| **Scaduto** | ⌛ | L'ordine è scaduto perché non è stato pagato in tempo |

#### Download biglietti

Il pulsante **Scarica biglietti PDF** genera un file PDF multipagina contenente:
- Un biglietto per ogni posto acquistato
- Codice a barre univoco per la validazione all'ingresso
- Informazioni sul film, cinema, sala, data, ora, posto, categoria e prezzo

**Conserva il PDF** e portalo con te al cinema (digitale o stampato). Il codice a barre verrà scansionato all'ingresso.

---

## 7. Notifiche Email

CineBase invia email automatiche per:

| Evento | Contenuto |
|---|---|
| **Registrazione** | Link di verifica email |
| **Reset password** | Link per reimpostare la password |
| **Cambio password** | Notifica di sicurezza |
| **Acquisto completato** | Riepilogo ordine con codici biglietti |
| **Cancellazione show** | Notifica di spettacolo annullato (se l'admin invia email) |
| **Richiesta cancellazione account** | Link di conferma |
| **Invito admin** | Link per impostare la password (solo per ruoli backoffice) |

---

## 8. Credito Interno

Il credito interno è un sistema di portafoglio virtuale utilizzabile per acquistare biglietti.

### Come funziona

- Il credito viene ricaricato da un operatore CinemaStaff/Admin al cinema
- Puoi usarlo per pagare totalmente o parzialmente un ordine
- Ogni movimento (ricarica, acquisto, rimborso) è tracciato nello storico

### Come ottenere credito

Rivolgiti a un operatore al cinema. L'operatore:
1. Cerca il tuo account tramite email
2. Inserisce l'importo della ricarica
3. Conferma la ricarica (puoi pagare in contanti o con carta al bancone)

Il credito è immediatamente disponibile.

### Storico

Nella sezione "Preferenze e Credito" del profilo puoi vedere tutti i movimenti con:
- Data e ora
- Tipo (Ricarica, Acquisto, Rimborso)
- Importo (+ o -)
- Saldo progressivo

---

## 9. GDPR e Gestione Dati

### 9.1 Export dei tuoi dati

Puoi richiedere una copia completa dei tuoi dati personali:

1. Vai al profilo (`/account`)
2. Nella sezione "Accesso e Password" trovi l'opzione

In alternativa, puoi chiedere a un amministratore di esportare i tuoi dati per te.

I dati esportati includono:
- Dati anagrafici (nome, cognome, email, telefono)
- Informazioni di sicurezza (data ultimo accesso, provider esterni collegati)
- Storico ordini e biglietti
- Movimenti credito
- Assegnazioni CinemaStaff (se applicabile)

### 9.2 Cancellazione account (autonoma)

Puoi richiedere la cancellazione del tuo account in autonomia:

1. Vai al profilo (`/account`)
2. Nella sezione "Accesso e Password", clicca **"Richiedi cancellazione account"**
3. Riceverai un'email con un link di conferma
4. Clicca il link nell'email e conferma la cancellazione

**Cosa comporta la cancellazione**:
- Il tuo account viene **anonimizzato**: email, nome, cognome e telefono vengono sostituiti con dati anonimi
- L'account viene disabilitato (non puoi più fare login)
- Eventuali assegnazioni CinemaStaff vengono revocate
- **I dati transazionali (ordini, biglietti, movimenti credito) vengono conservati per 10 anni** per obblighi fiscali, ma non sono più collegabili a te personalmente
- Il processo è irreversibile

### 9.3 Disabilitazione account (da parte dell'Admin)

Un amministratore può disabilitare temporaneamente il tuo account:
- Non puoi fare login
- L'account non viene anonimizzato
- Un admin può riabilitarlo in qualsiasi momento

### 9.4 Dati conservati

| Tipo di dato | Conservazione dopo cancellazione |
|---|---|
| Dati anagrafici (nome, cognome, email, telefono) | Anonimizzati immediatamente |
| Password e refresh token | Eliminati immediatamente |
| Login esterni (Google/Microsoft) | Scollegati immediatamente |
| Ordini | Conservati 10 anni (fiscalmente obbligatori) |
| Biglietti | Conservati 10 anni |
| Movimenti credito | Conservati 10 anni |
| Audit log | Conservati |

### 9.5 Documenti legali

In qualsiasi momento puoi consultare:
- **Privacy Policy** (`/privacy`): come trattiamo i tuoi dati, chi è il titolare, chi è il DPO, quali dati raccogliamo e perché
- **Cookie Policy** (`/cookie`): quali cookie utilizziamo (solo tecnici) e a cosa servono
- **Termini e Condizioni** (`/termini-e-condizioni`): condizioni di utilizzo della piattaforma

### 9.6 Consenso

Durante la registrazione devi accettare esplicitamente Privacy Policy e Termini e Condizioni. La versione accettata viene registrata. Se i documenti vengono aggiornati, potrebbe esserti richiesto di accettare le nuove versioni.

---

## 10. Geolocalizzazione

CineBase può usare la tua posizione per:
- Ordinare i cinema per distanza nella programmazione
- Mostrare la distanza in km per ogni cinema
- Ordinare i cinema nella lista "I Nostri Cinema"

### Come funziona

- Clicca il pulsante "Usa la mia posizione" nella programmazione o nella lista cinema
- Il browser ti chiederà il permesso di accedere alla posizione
- Se accetti, i cinema vengono ordinati per distanza
- La preferenza viene salvata per **7 giorni** (poi dovrai riattivarla)
- Puoi disattivarla in qualsiasi momento cliccando "Disattiva"

**Nota sulla privacy**: la posizione viene usata solo lato browser per calcolare le distanze. Non viene inviata al server né memorizzata in modo permanente.

---

## 11. Tema Chiaro/Scuro

CineBase supporta il tema chiaro e scuro:

- Icona luna/sole nella barra di navigazione
- La preferenza viene salvata nel browser
- Al primo accesso, viene rilevata la preferenza di sistema
- Il tema si applica a tutte le pagine

---

## 12. Riepilogo Flussi Principali

### Flusso di registrazione
```
Registrati → Compila form → Ricevi email verifica → Clicca link → Login
```

### Flusso di acquisto
```
Programmazione → Scheda film → Seleziona cinema/data/ora → 
Selezione posti → Pagamento → Stripe/Credito → Esito → Scarica PDF
```

### Flusso recupero password
```
Login → Password dimenticata → Ricevi email → Clicca link → Nuova password → Login
```

### Flusso cancellazione account
```
Profilo → Richiedi cancellazione → Ricevi email → Clicca link → Conferma → Account anonimizzato
```

```mermaid
stateDiagram-v2
    [*] --> Anonimo
    Anonimo --> Registrato: Registrazione
    Registrato --> Verificato: Verifica email
    Verificato --> Loggato: Login
    Loggato --> Acquistando: Seleziona posti
    Acquistando --> Pagamento: Crea ordine
    Pagamento --> Completato: Pagamento riuscito
    Pagamento --> Loggato: Pagamento fallito
    Completato --> Loggato
    Loggato --> Anonimo: Logout
    Loggato --> Cancellato: Cancellazione account
    Cancellato --> [*]
```

---

## 13. Domande Frequenti

### Non riesco a fare login
- Verifica di aver confermato l'email (controlla la casella di posta e lo spam)
- Controlla che email e password siano corrette
- Se hai fatto troppi tentativi, attendi 60 secondi prima di riprovare
- Usa "Password dimenticata" se non ricordi la password

### Non ho ricevuto l'email di verifica
- Controlla la cartella spam
- Se usi Gmail, controlla la tab "Promozioni"
- Vai alla pagina di login e clicca "Reinvia link"
- Se il problema persiste, contatta il cinema

### Come scarico i biglietti?
- Dalla pagina profilo, sezione "I miei ordini" → clicca [PDF]
- Dalla pagina di esito acquisto, subito dopo il pagamento
- Puoi scaricarli anche in un secondo momento dal profilo

### Posso acquistare senza carta di credito?
Sì, puoi usare il credito interno. Rivolgiti al cinema per fare una ricarica e poi usa il metodo "Solo credito" al momento del pagamento.

### Cosa succede se lo spettacolo viene cancellato?
Riceverai una notifica via email. Se avevi già acquistato i biglietti:
- I biglietti vengono annullati
- Riceverai un rimborso: sulla carta se hai pagato con carta, come credito se hai pagato con credito
- In caso di pagamento misto, entrambe le componenti vengono rimborsate

### Per quanto tempo sono validi i biglietti?
I biglietti sono validi esclusivamente per lo spettacolo specificato (data, ora, cinema, sala). Non sono rimborsabili né trasferibili, salvo cancellazione dello spettacolo.

### Cosa sono i posti VIP e Access?
- **VIP**: posti con supplemento (es. più spazio, posizione migliore)
- **Access**: posti con tariffa ridotta
- I prezzi esatti sono visibili durante la selezione posti e variano in base alla configurazione del cinema

### Quanti biglietti posso acquistare?
Massimo **10 posti** per singolo ordine. Se devi acquistare più biglietti, puoi fare più ordini.

### Il credito ha una scadenza?
No, il credito non scade e rimane disponibile finché il tuo account è attivo.
