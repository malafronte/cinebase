# Manuale Utente CinemaStaff — CineBase

## Introduzione

Il ruolo **CinemaStaff** è pensato per il personale operativo dei cinema. Un utente CinemaStaff può:

- Validare i biglietti all'ingresso della sala (scansione codice a barre)
- Ricaricare il credito degli utenti
- Gestire la programmazione degli show per i cinema di competenza
- Visualizzare la dashboard con le statistiche operative

Il CinemaStaff ha un **accesso limitato ai soli cinema assegnati**. Non può gestire film, registi, categorie, sale, utenti, impostazioni o rimborsi (queste funzioni sono riservate a PowerUser e Admin).

### Differenze con gli altri ruoli

| Funzionalità | User | CinemaStaff | PowerUser | Admin |
|---|---|---|---|---|
| Esplorare programmazione | ✅ | ✅ | ✅ | ✅ |
| Acquistare biglietti | ✅ | ✅ | ✅ | ✅ |
| Gestire profilo | ✅ | ✅ | ✅ | ✅ |
| Dashboard | ❌ | ✅ | ✅ | ✅ |
| Validare biglietti | ❌ | ✅ | ✅ | ✅ |
| Ricaricare credito | ❌ | ✅ | ✅ | ✅ |
| Gestire show | ❌ | ✅ (solo cinema assegnati) | ✅ | ✅ |
| Annullare show | ❌ | ❌ | ✅ | ✅ |
| Gestire film/registi/categorie | ❌ | ❌ | ✅ | ✅ |
| Gestire cinema | ❌ | ❌ | ❌ | ✅ |
| Gestire utenti | ❌ | ❌ | ❌ | ✅ |
| Gestire impostazioni | ❌ | ❌ | ❌ | ✅ |
| Gestire rimborsi | ❌ | ❌ | ✅ | ✅ |

---

## 1. Accesso e Navigazione

### 1.1 Login

Il login per un account CinemaStaff segue lo stesso flusso dell'utente standard (email + password). **Non è possibile usare il social login** (Google/Microsoft) per account con ruoli elevati.

### 1.2 Barra di navigazione

Dopo il login, la barra mostra:

```
[Logo CineBase]  [Cinema ▼]  [Programmazione]  [Area Admin]  [☀/🌙]  [👤 Nome ▼]
```

Rispetto all'utente standard, compare il pulsante **Area Admin** che porta direttamente alla dashboard amministrativa.

### 1.3 Menu utente

Il menu a tendina sotto il tuo nome mostra:
- **Nome e cognome**
- **Badge "Staff"** (verde)
- **Profilo**: gestione dati personali, sicurezza, ordini, biglietti
- **I miei biglietti**: link rapido ai biglietti acquistati
- **Esci**: logout

### 1.4 Area Admin — Dashboard

Cliccando "Area Admin" accedi all'interfaccia amministrativa con sidebar. La sidebar mostra solo le voci accessibili al tuo ruolo:

```
┌──────────────────────────────────────────────┐
│ SIDEBAR                                 Area │
│                                              │
│ 📊 Dashboard                                 │
│ 🎬 Show                                      │
│ 💰 Ricarica Credito                          │
│ 🎫 Validazione Biglietti                     │
│                                              │
│ [Logo CineBase]                              │
└──────────────────────────────────────────────┘
```

Le voci **non visibili** al CinemaStaff: Film, Registi, Cinema, Categorie, Sale, Utenti, Rimborsi, Impostazioni.

---

## 2. Dashboard (`/admin`)

La dashboard mostra una panoramica operativa:

### 2.1 KPI rapidi

Nella parte alta, card riepilogative mostrano:
- **Film in cartellone**: numero di film attualmente in programmazione
- **Film in arrivo**: numero di film in uscita prossima
- **Fuori cartellone**: film non più in programmazione
- **Registi**: numero totale di registi nel database
- **Cinema**: numero di cinema (vedi solo quelli a te assegnati)
- **Proiezioni oggi**: numero di show in programma per la giornata corrente

### 2.2 Prossimi Show

Tabella paginata (5 per pagina) con i prossimi spettacoli: ID, Film, Cinema, Data, Ora, Stato.

### 2.3 Statistiche ricavi (se disponibili)

Se il tuo ruolo ha accesso, vedrai anche le statistiche di vendita, ma queste sono tipicamente visibili a PowerUser e Admin.

---

## 3. Validazione Biglietti (`/admin/biglietti/validazione`)

Questa è la funzione principale del CinemaStaff: **verificare i biglietti all'ingresso** della sala.

### 3.1 Interfaccia

```
┌──────────────────────────────────────────────────┐
│ VALIDAZIONE BIGLIETTI                            │
│                                                  │
│ Cinema: [Roma Centro ▼]                          │
│                                                  │
│ ○ Normale    ● Auto Click                        │
│                                                  │
│ ┌──────────────────────────────────────┐         │
│ │ Codice biglietto:                    │         │
│ │ [________________________] [Valida]  │         │
│ └──────────────────────────────────────┘         │
│                                                  │
│ ─── ULTIME VALIDAZIONI ───                        │
│ Codice           Film        Posto   Stato        │
│ CB-20260601-A1B2 Inception   F3-P5   ✅ Validato  │
│ CB-20260601-C3D4 Inception   F2-P8   ✅ Validato  │
└──────────────────────────────────────────────────┘
```

### 3.2 Selezione cinema

Il menu a tendina "Cinema" mostra solo i cinema a te assegnati con permesso `CanValidateTickets`. Se non hai nessun cinema con questo permesso, non puoi validare biglietti.

### 3.3 Modalità di validazione

#### Modalità Normale

1. Seleziona il cinema
2. Inserisci il codice del biglietto (manualmente o con scanner di codici a barre)
3. Clicca **Valida**
4. Il sistema mostra le informazioni del biglietto: film, data, ora, posto, categoria
5. Verifica visivamente che corrispondano
6. Clicca **Conferma Validazione** per completare

#### Modalità Auto Click

Progettata per l'uso con **scanner di codici a barre**:
1. Attiva la modalità "Auto Click"
2. Ogni scansione di un codice a barre:
   - Cerca automaticamente il biglietto
   - Mostra brevemente le informazioni
   - Conferma automaticamente la validazione

**Utilizzo con scanner**: puoi accedere direttamente a `/admin/biglietti/validazione?scanner=1` per una versione ottimizzata per scanner. Se arrivi con un parametro `?codice=...`, il codice viene cercato automaticamente.

### 3.4 Risultati della validazione

| Risultato | Significato |
|---|---|
| ✅ Biglietto validato | Il biglietto è valido e viene marcato come "Usato" |
| ❌ Biglietto già validato | Il biglietto è già stato usato per l'ingresso |
| ❌ Cinema non corrispondente | Il biglietto è per un altro cinema, non dove ti trovi |
| ❌ Biglietto annullato | Il biglietto non è più valido (spettacolo cancellato) |
| ❌ Codice non trovato | Il codice inserito non corrisponde a nessun biglietto |

### 3.5 Informazioni sul biglietto

Quando cerchi un biglietto, il sistema mostra:
- Codice biglietto (formato `CB-YYYYMMDD-XXXXXXXX`)
- Titolo del film
- Cinema e sala
- Data e ora dello spettacolo
- Posto: settore, fila, numero
- Categoria del posto (Platea, Galleria, VIP, Access)

### 3.6 Validazioni recenti

In fondo alla pagina, una lista mostra le ultime validazioni effettuate con:
- Codice biglietto
- Film
- Posto
- Stato (✅ Validato)
- Orario della validazione

### 3.7 Diagramma del flusso di validazione

```mermaid
stateDiagram-v2
    [*] --> SelezioneCinema: Apri pagina validazione
    SelezioneCinema --> InserimentoCodice: Scegli cinema
    
    state InserimentoCodice {
        [*] --> Scanner: Auto Click attivo
        [*] --> Manuale: Modalità Normale
        Scanner --> Ricerca: Scansione codice
        Manuale --> Ricerca: Invio manuale
    }
    
    Ricerca --> Errore: Codice non trovato
    Ricerca --> Errore: Biglietto annullato/cinema errato
    Ricerca --> Dettaglio: Biglietto trovato
    Dettaglio --> Conferma: Operatore verifica
    Conferma --> Validato: Biglietto marcato come usato
    
    Errore --> InserimentoCodice
    Validato --> InserimentoCodice
```

---

## 4. Ricarica Credito (`/admin/credito/ricariche`)

### 4.1 Interfaccia

```
┌──────────────────────────────────────────────────┐
│ RICARICA CREDITO                                 │
│                                                  │
│ Cerca utente:                                    │
│ [Email                          ] [Cerca]        │
│                                                  │
│ ─── UTENTE TROVATO ───                            │
│ Nome: Mario Rossi                                │
│ Email: mario@email.com                           │
│ Saldo attuale: €15,00                            │
│                                                  │
│ Importo ricarica: [________] EUR                 │
│ Cinema: [Roma Centro ▼]                          │
│ Nota: [________________________]                 │
│                                                  │
│ [Conferma Ricarica]                              │
│                                                  │
│ ─── STORICO RICARICHE ───                         │
│ Data        Utente       Importo  Operatore      │
│ 01/06 2026  Mario Rossi  €10,00   Tu             │
│ 28/05 2026  Luigi Verdi  €20,00   Tu             │
└──────────────────────────────────────────────────┘
```

### 4.2 Flusso di ricarica

1. **Cerca l'utente** per email (almeno 3 caratteri). Il sistema mostra gli utenti che corrispondono alla ricerca
2. **Seleziona l'utente** dalla lista. Vedi nome, email e saldo attuale
3. **Inserisci l'importo** della ricarica in EUR
4. **Seleziona il cinema** dove viene effettuata la ricarica. Puoi selezionare solo cinema dove hai il permesso `CanTopUpCredit`
5. **Aggiungi una nota** (opzionale) per riferimento interno
6. **Conferma la ricarica**. Il credito viene immediatamente accreditato all'utente

### 4.3 Storico ricariche

In fondo alla pagina, una tabella mostra lo storico delle ricariche filtrate per utente o per cinema. Include:
- Data e ora
- Utente destinatario
- Importo
- Operatore che ha effettuato la ricarica
- Cinema
- Eventuali note

### 4.4 Tipi di movimento credito

| Tipo | Descrizione |
|---|---|
| **Ricarica** | Accredito manuale effettuato da te |
| **Acquisto** | Addebito per acquisto biglietti |
| **Rimborso** | Accredito per rimborso (cancellazione show) |
| **Riserva** | Blocco temporaneo per checkout Stripe |

### 4.5 Note importanti

- Non esiste un limite massimo di ricarica
- Il credito non ha scadenza
- Non puoi annullare una ricarica dopo averla confermata
- Le ricariche sono tracciate nell'audit log
- Se un utente ha credito insufficiente per un acquisto, può chiederti una ricarica prima di procedere

---

## 5. Gestione Show (`/admin/shows`)

Come CinemaStaff puoi creare, modificare ed eliminare show **solo nei cinema a te assegnati** con permesso `CanManageShows`.

### 5.1 Lista Show

```
┌──────────────────────────────────────────────────┐
│ SHOW                                             │
│                                                  │
│ Filtri:  [Cinema ▼] [Sala ▼] [Film ▼]          │
│          [Da: ___] [A: ___] [● Includi nascosti]│
│                                                  │
│ ┌──────────────────────────────────────────────┐ │
│ │ ID   Film         Cinema   Sala  Data     Stato│ │
│ │ 42   Inception    Roma C.  S3   01/06 20:30 ✅│ │
│ │ 43   Dune 2       Roma C.  S3   01/06 18:00 ✅│ │
│ │ 44   Il Padrino   Roma C.  S1   02/06 21:00 👁│ │
│ │                                   [Pagina 1]  │ │
│ └──────────────────────────────────────────────┘ │
│                                                  │
│ [+ Nuovo Show]   [📋 Pianifica Show]            │
└──────────────────────────────────────────────────┘
```

Tabella paginata (10 per pagina) con:
- **ID**: identificativo univoco dello show
- **Film**: titolo del film
- **Cinema**: nome del cinema (solo quelli assegnati)
- **Sala**: nome della sala
- **Data e ora**: inizio programmato
- **Stato**: ✅ In programma, ❌ Annullato, 👁 Nascosto (non pubblicato)

**Azioni per riga**:
- ✏️ Modifica show
- 🗑 Elimina show
- ⛔ Annulla show (non disponibile per CinemaStaff)

### 5.2 Filtri

- **Cinema**: menu a tendina con i cinema assegnati
- **Sala**: cascata in base al cinema selezionato
- **Film**: cerca e seleziona un film specifico
- **Date**: filtra per intervallo di date
- **Includi nascosti**: mostra anche gli show non ancora pubblicati

### 5.3 Creare un nuovo Show

Cliccando **"+ Nuovo Show"** si apre la form di creazione:

```
┌──────────────────────────────────────────────────┐
│ NUOVO SHOW                              [×]      │
│                                                  │
│ Film:      [Cerca film...            ▼]          │
│ Cinema:    [Roma Centro ▼]                       │
│ Sala:      [Sala 3 - 2D ▼]                       │
│                                                  │
│ Data e ora inizio:  [01/06/2026] [20:30]         │
│ Prezzo base:        [8.00] EUR                   │
│                                                  │
│ ─── PREZZI PER CATEGORIA POSTO ───                │
│ Platea:    [8.00] EUR (prezzo base)              │
│ Galleria:  [8.00] EUR (prezzo base)              │
│ VIP:       [9.60] EUR (base + 20%)               │
│ Access:    [6.40] EUR (base - 20%)               │
│                                                  │
│ □ Pubblica subito                                │
│   Oppure pubblica il: [___] alle [___]           │
│                                                  │
│ [Annulla]                        [Crea Show]     │
└──────────────────────────────────────────────────┘
```

**Campi obbligatori**:
- **Film**: seleziona da lista. Puoi cercare per titolo. I film devono essere "In cartellone" o "In arrivo"
- **Cinema**: solo i cinema dove hai `CanManageShows`
- **Sala**: filtrata in base al cinema scelto. Solo sale attive
- **Data e ora inizio**: quando inizia lo spettacolo
- **Prezzo base**: prezzo di partenza per il calcolo dei prezzi dei posti

**Prezzi per categoria**:
- **Platea** e **Galleria**: prezzo base
- **VIP**: prezzo base + percentuale di maggiorazione (configurabile, default 20%)
- **Access**: prezzo base - percentuale di sconto (configurabile, default 20%)

Puoi sovrascrivere i prezzi di singole categorie inserendo un valore assoluto.

**Pubblicazione**:
- **Pubblica subito**: lo show è immediatamente visibile e prenotabile
- **Pubblicazione programmata**: lo show è nascosto fino alla data/ora specificata. Utile per preparare la programmazione in anticipo

**Validazioni**:
- Il film non può essere "Fuori cartellone"
- La sala deve essere attiva
- Non ci devono essere conflitti di orario con altri show nella stessa sala (il sistema calcola automaticamente la durata e verifica le sovrapposizioni)

### 5.4 Modificare uno Show

Cliccando l'icona ✏️ su uno show esistente si apre la stessa form di creazione pre-popolata. Puoi modificare:
- Data e ora
- Prezzo base
- Prezzi per categoria
- Stato di pubblicazione

**Nota**: se lo show ha già biglietti venduti, alcune modifiche potrebbero essere limitate.

### 5.5 Eliminare uno Show

Cliccando l'icona 🗑 puoi eliminare uno show. **Attenzione**:
- Se lo show ha ordini attivi (biglietti venduti), l'eliminazione viene bloccata
- In quel caso, solo un PowerUser o Admin può annullare lo show (con gestione rimborsi)

### 5.6 Pianificazione Batch (`📋 Pianifica Show`)

Per creare più show in una volta sola:

```
┌──────────────────────────────────────────────────┐
│ PIANIFICA SHOW                          [×]      │
│                                                  │
│ Film:      [Inception ▼]                         │
│ Cinema:    [Roma Centro ▼]                       │
│ Sala:      [Sala 3 - 2D ▼]                       │
│ Prezzo base:  [8.00] EUR                         │
│                                                  │
│ Periodo:    Da [01/06/2026] a [07/06/2026]       │
│                                                  │
│ Orari:                                            │
│ ☑ 15:00  ☑ 18:00  ☑ 21:00                       │
│                                                  │
│ Giorni:                                           │
│ ☑ Lun  ☑ Mar  ☑ Mer  ☑ Gio  ☑ Ven              │
│ ☐ Sab  ☐ Dom                                     │
│                                                  │
│ □ Pubblica tutti subito                           │
│                                                  │
│ Anteprima: 15 show da creare                      │
│  01/06 Lun: 15:00, 18:00, 21:00                  │
│  02/06 Mar: 15:00, 18:00, 21:00                  │
│  ...                                             │
│                                                  │
│ [Annulla]                [Pianifica Show]        │
└──────────────────────────────────────────────────┘
```

**Risultato**: 15 show creati in un'unica operazione, uno per ogni combinazione data+ora selezionata. La durata di ogni show viene calcolata automaticamente in base alla durata del film + buffer (configurabile dall'admin, default 30 minuti).

---

## 6. Profilo Personale

Come CinemaStaff hai accesso alla stessa pagina profilo dell'utente standard (`/account`), con tutte le funzionalità descritte nel manuale standard: dati personali, sicurezza, credito, ordini, biglietti.

Vedi il [Manuale Utente Standard](standard_user.md), Sezioni 5 e 9.

---

## 7. Flusso Tipico di una Giornata Lavorativa

```mermaid
sequenceDiagram
    participant S as CinemaStaff
    participant C as CineBase

    Note over S: Inizio turno
    S->>C: Login
    S->>C: Vai alla Dashboard
    C-->>S: Riepilogo proiezioni oggi
    
    Note over S: Durante il giorno
    S->>C: Ricarica credito utenti
    S->>C: Validazione biglietti all'ingresso
    
    Note over S: Gestione programmazione
    S->>C: Crea/modifica show
    S->>C: Pianifica show per i prossimi giorni
    
    Note over S: Fine turno
    S->>C: Logout
```

### Consigli operativi

- **All'inizio del turno**: controlla la dashboard per vedere quanti show hai oggi e in quali sale
- **Prima di ogni spettacolo**: attiva la modalità Auto Click per validare rapidamente i biglietti all'ingresso
- **Ricariche credito**: verifica sempre il nome e l'email dell'utente prima di confermare la ricarica
- **Programmazione**: pianifica gli show con anticipo usando la funzione batch per risparmiare tempo

---

## 8. Riepilogo Accessi

### Sei autorizzato a:
| Area | Funzione |
|---|---|
| **Dashboard** | Visualizzare KPI, proiezioni oggi, prossimi show |
| **Validazione Biglietti** | Cercare e validare biglietti per i cinema assegnati |
| **Ricarica Credito** | Ricaricare il credito degli utenti per i cinema assegnati |
| **Gestione Show** | Creare, modificare, eliminare show nei cinema assegnati |
| **Profilo** | Gestire dati personali, password, ordini e biglietti |
| **Acquisti** | Acquistare biglietti per te stesso |

### NON sei autorizzato a:
| Area | Motivo |
|---|---|
| **Annullare show** | Richiede permessi GlobalBackoffice (PowerUser/Admin) |
| **Gestire Film** | Richiede permessi PowerUserOrAdmin |
| **Gestire Registi** | Richiede permessi PowerUserOrAdmin |
| **Gestire Cinema** | Richiede permessi AdminOnly |
| **Gestire Sale** | Richiede permessi PowerUserOrAdmin |
| **Gestire Categorie** | Richiede permessi PowerUserOrAdmin |
| **Gestire Utenti** | Richiede permessi AdminOnly |
| **Impostazioni** | Richiede permessi AdminOnly |
| **Rimborsi** | Richiede permessi GlobalBackoffice (PowerUser/Admin) |
