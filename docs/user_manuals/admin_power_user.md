# Manuale Amministratore — CineBase  
## Ruoli: Admin e PowerUser

## Introduzione

I ruoli **Admin** e **PowerUser** rappresentano il livello amministrativo della piattaforma CineBase. Condividono la maggior parte delle funzionalità di backoffice, con alcune differenze chiave.

### Differenze tra Admin e PowerUser

| Funzionalità | PowerUser | Admin |
|---|---|---|
| Dashboard e statistiche | ✅ | ✅ |
| Gestione Film (CRUD) | ✅ | ✅ |
| Gestione Registi (CRUD) | ✅ | ✅ |
| Gestione Categorie (CRUD) | ✅ | ✅ |
| Gestione Sale (CRUD + layout posti) | ✅ | ✅ |
| Gestione Show (CRUD + batch) | ✅ | ✅ |
| Annullamento Show + Rimborsi | ✅ | ✅ |
| Validazione Biglietti | ✅ | ✅ |
| Ricarica Credito | ✅ | ✅ |
| Import TMDB | ✅ | ✅ |
| Upload cover | ✅ | ✅ |
| Gestione Rimborsi (revisione manuale) | ✅ | ✅ |
| **Gestione Cinema (CRUD)** | ❌ | ✅ |
| **Gestione Utenti** | ❌ | ✅ |
| **Impostazioni Piattaforma** | ❌ | ✅ |

In sintesi: il PowerUser può gestire tutto ciò che riguarda i contenuti (film, show, sale) e le operazioni di cassa (validazione, ricariche, rimborsi). L'Admin ha in più il controllo su cinema, utenti e configurazioni di sistema.

### Accesso

Come per il CinemaStaff, **non è possibile usare il social login**. L'accesso avviene esclusivamente con email e password. Gli account Admin e PowerUser vengono creati su invito da un Admin esistente.

---

## 1. Navigazione e Admin Shell

### 1.1 Barra di navigazione

Dopo il login, la barra mostra:

```
[Logo CineBase]  [Cinema ▼]  [Programmazione]  [Area Admin]  [☀/🌙]  [👤 Nome ▼]
```

### 1.2 Menu utente

Il menu a tendina sotto il tuo nome mostra:
- **Nome e cognome**
- **Badge "Admin"** (rosso) o **"Power"** (giallo)
- **Profilo**, **Biglietti**, **Esci**

### 1.3 Admin Shell — Sidebar

Cliccando **Area Admin** accedi all'interfaccia amministrativa completa:

```
┌──────────────────────────────────────────────────────────┐
│ SIDEBAR                                HEADER    👤 Nome│
│                                                          │
│ 🏠 Dashboard                                             │
│ 🎬 Film                                                  │
│ 🎥 Registi                                               │
│ 🏛 Cinema          ← SOLO ADMIN                          │
│ 📅 Show                                                  │
│ 🏷 Categorie                                             │
│ ─────────────                                            │
│ 🏟 Sale                                                  │
│ 💰 Ricarica Credito                                      │
│ 🎫 Validazione Biglietti                                 │
│ 👥 Utenti          ← SOLO ADMIN                          │
│ 🔄 Rimborsi                                              │
│ ⚙ Impostazioni     ← SOLO ADMIN                          │
└──────────────────────────────────────────────────────────┘
```

La sidebar è **collassabile su mobile** (hamburger menu). Ogni voce ha un'icona e il link alla pagina corrispondente.

**Voci solo Admin**: Cinema, Utenti, Impostazioni. Se sei PowerUser, queste voci non compaiono.

---

## 2. Dashboard (`/admin`)

La dashboard fornisce una panoramica completa dello stato della piattaforma.

### 2.1 KPI

Nella parte alta, card riepilogative mostrano i totali:

| KPI | Aggiornamento |
|---|---|
| Film in cartellone | Numero di film attualmente in programmazione |
| Film in arrivo | Film con data di uscita futura |
| Fuori cartellone | Film non più in programmazione |
| Registi | Numero totale di registi nel database |
| Cinema | Numero totale di cinema |
| Proiezioni oggi | Show in programma per la data corrente |

### 2.2 Ricavi

#### Riepilogo ricavi

Filtro per cinema disponibile. Card riepilogative:

| Periodo | Mostra |
|---|---|
| Questa settimana (corrente) | Totale ricavi della settimana in corso |
| Settimana scorsa | Totale + delta percentuale (es. +12% o -5%) |
| Questo mese (corrente) | Totale ricavi del mese in corso |
| Mese scorso | Totale + delta percentuale |
| Anno corrente (YTD) | Totale da inizio anno |

#### Grafico trend ricavi

Un grafico a barre interattivo mostra l'andamento dei ricavi nel tempo:

- **Barre**: ricavi per periodo (mensile o settimanale, selezionabile)
- **Linea**: ricavi cumulativi
- **Zoom e pan**: trascina per zoomare, usa la rotellina per ingrandire
- **Esportazione**: PNG (immagine) o CSV (dati grezzi)
- **Scorciatoie**: help panel con tutte le scorciatoie da tastiera
- **Granularità**: toggle Mensile / Settimanale

#### Top Film

Classifica dei 10 film con maggiori incassi:

| # | Titolo | Incasso |
|---|---|---|
| 1 | Inception | €12.450,00 |
| 2 | Dune 2 | €10.230,00 |
| ... | ... | ... |

Periodo selezionabile: Settimana, Mese, Anno.

### 2.3 Prossimi Show

Tabella paginata con i prossimi spettacoli in programma: ID, Film, Cinema, Data, Ora, Stato.

---

## 3. Gestione Film (`/admin/films`)

### 3.1 Lista Film

```
┌──────────────────────────────────────────────────┐
│ FILM                                    [+ Nuovo]│
│                                                  │
│ Filtri: [Tutti gli stati ▼] [Cerca...]          │
│                                                  │
│ Stato: [In cartellone] [In arrivo] [Fuori] [Tutti]│
│                                                  │
│ ┌────────────────────────────────────────────┐   │
│ │ Titolo       Regista    Durata  Stato    Azioni│
│ │ Inception    C. Nolan   148 min ✅ Cart. ✏️🗑 │
│ │ Dune 2       D. Villen. 166 min ✅ Cart. ✏️🗑 │
│ │ Avatar 3     J. Cameron 190 min 🟡 Arrivo ✏️🗑 │
│ │ Pulp Fiction Q. Tarant. 154 min ⬜ Fuori  ✏️🗑 │
│ └────────────────────────────────────────────┘   │
│                          [◀ 1 2 3 ... ▶]        │
└──────────────────────────────────────────────────┘
```

Tabella paginata (10 per pagina) con:
- **Titolo**, **Regista**, **Durata**, **Categorie**, **Stato** (badge colorato)
- **Ricerca**: filtra per titolo
- **Filtro stato**: tab per In cartellone / In arrivo / Fuori cartellone / Tutti
- **Azioni**: ✏️ Modifica, 🗑 Elimina

### 3.2 Stati dei film

```mermaid
stateDiagram-v2
    [*] --> InArrivo: Creazione
    InArrivo --> InCartellone: Data rilascio raggiunta (auto)
    InArrivo --> InCartellone: Primo show pubblicato (auto)
    InCartellone --> FuoriCartellone: Rimosso manualmente
    FuoriCartellone --> InCartellone: Ripristinato
    
    note right of InArrivo: DataRilascio futura
    note right of InCartellone: Proiezioni attive
    note right of FuoriCartellone: Non più in programmazione
```

- **In arrivo** (`InArrivo`): film non ancora uscito, data di rilascio futura. Non può avere show
- **In cartellone** (`InCartellone`): film in programmazione, può avere show pubblicati. Passaggio automatico da InArrivo quando la data di rilascio viene raggiunta o quando viene pubblicato il primo show
- **Fuori cartellone** (`FuoriCartellone`): film rimosso dalla programmazione. Non accetta nuovi show

### 3.3 Creare un Film

Cliccando **"+ Nuovo"** si apre la form:

```
┌──────────────────────────────────────────────────┐
│ NUOVO FILM                               [×]     │
│                                                  │
│ Titolo:           [____________________]         │
│ Regista:          [Seleziona regista ▼]          │
│ Categorie:        ☑ Azione  ☑ Thriller           │
│                   ☐ Commedia  ☐ Drammatico       │
│ Genere:           [____________________]         │
│ Durata (min):     [___]                          │
│ Data produzione:  [________]                     │
│ Data rilascio:    [________]                     │
│                                                  │
│ Descrizione breve:                               │
│ [________________________________________]       │
│                                                  │
│ Descrizione lunga:                               │
│ [________________________________________]       │
│ [________________________________________]       │
│                                                  │
│ Cast:             [____________________]         │
│ Trailer URL:      [____________________]         │
│                                                  │
│ ─── COPERTINA ───                                 │
│ ○ URL:  [____________________]                   │
│ ○ File: [Sfoglia...]          [Anteprima]        │
│ ○ Nessuna copertina                              │
│                                                  │
│ [Annulla]                           [Crea Film]  │
└──────────────────────────────────────────────────┘
```

**Campi**:
- **Titolo** (obbligatorio): nome del film
- **Regista** (obbligatorio): seleziona da elenco registi esistenti
- **Categorie**: checkbox multiple (Azione, Commedia, Drammatico, Horror, Thriller, Fantascienza, Animazione, Documentario, etc.)
- **Genere**: campo di testo libero
- **Durata**: minuti
- **Data produzione**: anno di uscita originale
- **Data rilascio**: quando il film sarà disponibile nelle sale
- **Descrizione breve**: sinossi compatta
- **Descrizione lunga**: sinossi completa
- **Cast**: elenco attori (testo libero)
- **Trailer URL**: link YouTube o Vimeo
- **Copertina**: puoi caricare un file, inserire un URL o non impostarla

**Validazioni**:
- Il titolo non può essere vuoto
- Il regista è obbligatorio
- La durata deve essere > 0
- L'URL del trailer deve essere un URL valido (se inserito)

### 3.4 Modificare un Film

La form di modifica è identica a quella di creazione, pre-popolata con i dati esistenti.

**Attenzione**: se il film ha show attivi (in corso o futuri), la modifica è limitata. In particolare, il sistema restituisce un errore con codice `SHOW_ATTIVI` e il numero di show interessati. Per modificare un film con show attivi devi prima cancellare o annullare tutti gli show collegati.

### 3.5 Eliminare un Film

L'eliminazione è possibile solo se il film non ha show associati. Il sistema mostra un messaggio di conferma con il numero di show collegati.

### 3.6 Import da TMDB

CineBase si integra con **The Movie Database (TMDB)** per importare film con tutti i metadati.

```
┌──────────────────────────────────────────────────┐
│ IMPORTA DA TMDB                         [×]      │
│                                                  │
│ Cerca: [Inception___________________] [Cerca]    │
│                                                  │
│ ─── RISULTATI ───                                 │
│ ┌──────────────────────────────────────┐         │
│ │ 🎬 Inception (2010)                 │ [Importa]│
│ │    Christopher Nolan                 │         │
│ │    Azione, Fantascienza, Thriller     │         │
│ │    ★ 8.8/10                          │         │
│ ├──────────────────────────────────────┤         │
│ │ 🎬 Inception: The Cobol Job (2010)  │ [Importa]│
│ │    ...                               │         │
│ └──────────────────────────────────────┘         │
└──────────────────────────────────────────────────┘
```

**Flusso**:
1. Cerca il film per titolo (minimo 2 caratteri)
2. Sfoglia i risultati con titolo, regista, anno, genere e voto TMDB
3. Clicca **Importa** sul film desiderato
4. Il sistema crea automaticamente:
   - Il regista (se non esiste già)
   - Il film con tutti i metadati (titolo, durata, descrizione, cast, generi, copertina)
   - Le categorie corrispondenti
5. Dopo l'import, puoi modificare i dati come preferisci

**Nota**: non puoi importare lo stesso film TMDB due volte (il sistema rileva il `tmdbId` duplicato).

**Requisito**: l'API key di TMDB deve essere configurata nelle impostazioni di sistema.

### 3.7 Upload Copertina

Puoi caricare un'immagine di copertina per il film. Supporta i formati JPEG, PNG, WebP. L'immagine viene salvata nella cartella `wwwroot/media/covers/` e il percorso viene associato al film.

---

## 4. Gestione Registi (`/admin/registi`)

### 4.1 Lista Registi

```
┌──────────────────────────────────────────────────┐
│ REGISTI                                  [+ Nuovo]│
│                                                  │
│ Filtri: [Cerca...]  Ordina: [Recenti ▼]         │
│         ☑ In cartellone  ☑ In arrivo            │
│                                                  │
│ ┌────────────────────────────────────────────┐   │
│ │ Nome          Film   Nazionalità  Azioni      │
│ │ C. Nolan      3      UK           ✏️🗑        │
│ │ D. Villeneuve 2      Canada       ✏️🗑        │
│ │ Q. Tarantino  1      USA          ✏️🗑        │
│ └────────────────────────────────────────────┘   │
│                          [◀ 1 2 3 ... ▶]        │
└──────────────────────────────────────────────────┘
```

Funzionalità:
- **Ricerca per nome**
- **Ordinamento**: recenti, nome A-Z, più film
- **Filtro per stato film**: mostra registi con film In cartellone e/o In arrivo
- **Contatore film**: numero di film associati al regista
- Paginazione (10 per pagina)

### 4.2 Creare/Modificare un Regista

```
┌──────────────────────────────────────────────────┐
│ NUOVO REGISTA                            [×]     │
│                                                  │
│ Nome:        [Christopher__________]             │
│ Cognome:     [Nolan_______________]              │
│ Data nascita:[30/07/1970__________]              │
│ Nazionalità: [Regno Unito__________]             │
│ Biografia:                                       │
│ [Regista, sceneggiatore e produttore...]          │
│                                                  │
│ [Annulla]                     [Crea Regista]     │
└──────────────────────────────────────────────────┘
```

### 4.3 Eliminare un Regista

L'eliminazione è bloccata se il regista ha film collegati. Il sistema mostra il numero di film associati e impedisce l'operazione finché tutti i film non sono stati rimossi o riassegnati.

---

## 5. Gestione Cinema (`/admin/cinema`) — SOLO ADMIN

### 5.1 Lista Cinema

```
┌──────────────────────────────────────────────────┐
│ CINEMA                                   [+ Nuovo]│
│                                                  │
│ Cerca: [____________________]                    │
│                                                  │
│ ┌────────────────────────────────────────────┐   │
│ │ Nome        Città      Sale  Stato  Azioni    │
│ │ Roma Centro Roma        3     ✅ Attivo ✏️🗑  │
│ │ Milano Nord Milano       2     ✅ Attivo ✏️🗑  │
│ │ Napoli Sud  Napoli       1     ❌ Inattivo✏️🗑 │
│ └────────────────────────────────────────────┘   │
│                          [◀ 1 2 3 ... ▶]        │
└──────────────────────────────────────────────────┘
```

### 5.2 Creare/Modificare un Cinema

```
┌──────────────────────────────────────────────────┐
│ NUOVO CINEMA                             [×]     │
│                                                  │
│ Nome:          [____________________]            │
│ Città:         [____________________]            │
│ Indirizzo:     [____________________]            │
│ CAP:           [_____]                           │
│ Telefono:      [____________________]            │
│ Email:         [____________________]            │
│ Sito web:      [____________________]            │
│                                                  │
│ Tipologie sala:                                   │
│ ☑ 2D  ☑ 3D  ☐ ISENSE  ☐ XL                      │
│                                                  │
│ Servizi:                                          │
│ ☐ Parcheggio  ☐ Bar  ☐ Accesso disabili          │
│                                                  │
│ ● Attivo                                         │
│                                                  │
│ Descrizione:                                      │
│ [________________________________________]       │
│                                                  │
│ [Annulla]                      [Crea Cinema]     │
└──────────────────────────────────────────────────┘
```

**Campi**:
- **Nome, Città, Indirizzo, CAP**: dati anagrafici del cinema
- **Telefono, Email, Sito web**: contatti pubblici (visibili nella pagina cinema)
- **Tipologie sala**: badge visualizzati nella lista cinema e nella programmazione (es. "2D, 3D, ISENSE")
- **Servizi**: icone descrittive visibili agli utenti
- **Attivo/Inattivo**: se disattivato, il cinema non appare nelle ricerche pubbliche e non può avere nuovi show
- **Descrizione**: testo descrittivo visualizzato nella pagina del cinema

### 5.3 Eliminare un Cinema

Possibile solo se il cinema non ha show associati. Richiede conferma esplicita.

---

## 6. Gestione Show (`/admin/shows`)

La gestione show per Admin e PowerUser è più potente rispetto al CinemaStaff perché **non ha limitazioni di cinema** (vedi tutti i cinema) e include la **cancellazione show con gestione rimborsi**.

### 6.1 Lista Show

Interfaccia identica a quella del CinemaStaff (vedi [Manuale CinemaStaff](cinema_staff.md), Sezione 5), ma con accesso a tutti i cinema e con l'azione aggiuntiva **Annulla Show**.

### 6.2 Creare e Modificare Show

Stesse funzionalità del CinemaStaff.

### 6.3 Pianificazione Batch

Stesse funzionalità del CinemaStaff.

### 6.4 Annullare uno Show

**Questa funzione è disponibile solo per Admin e PowerUser (GlobalBackoffice).** Non disponibile per CinemaStaff.

```mermaid
sequenceDiagram
    participant A as Admin
    participant API as CineBase
    participant Stripe
    participant Utente

    A->>API: Clicca "Annulla Show"
    API-->>A: Anteprima impatto
    
    Note over A: Mostra: ordini pagati, biglietti, rimborsi previsti
    
    A->>API: Conferma annullamento
    API->>API: Show.State = Cancelled
    API->>API: Biglietti → Cancelled
    API->>API: Ordini pending → Cancelled
    API->>API: Crea ShowCancellation
    
    A->>API: Processa rimborsi
    API->>Stripe: Rimborso carta (per ordini carta)
    Stripe-->>API: Rimborso completato
    API->>API: Accredito credito (per ordini credito)
    
    A->>API: Invia email notifica
    API->>Utente: Email cancellazione + rimborso
```

#### Anteprima annullamento

Prima di annullare, il sistema mostra un riepilogo dell'impatto:

```
┌──────────────────────────────────────────────────┐
│ ANTEPRIMA ANNULLAMENTO SHOW             [×]      │
│                                                  │
│ Show: Inception — Roma Centro, 01/06 20:30       │
│                                                  │
│ IMPATTO:                                         │
│ 📦 Ordini pagati: 15                             │
│ 🎫 Biglietti emessi: 42                          │
│ ✅ Biglietti già validati: 3                     │
│ 🟡 Ordini in attesa: 2                           │
│ ⏳ Checkout in corso: 1                           │
│                                                  │
│ RIMBORSI PREVISTI:                                │
│ 💳 Carta: €96,00 (12 ordini)                     │
│ 🪙 Credito: €24,00 (3 ordini)                    │
│                                                  │
│ ⚠ RICHIEDONO REVISIONE MANUALE:                  │
│ 3 ordini hanno biglietti già validati             │
│ (rimborso da valutare manualmente)               │
│                                                  │
│ [Annulla]     [Procedi con Annullamento]         │
└──────────────────────────────────────────────────┘
```

#### Form di annullamento

```
┌──────────────────────────────────────────────────┐
│ ANNULLA SHOW                             [×]     │
│                                                  │
│ Motivo:       [Problemi tecnici________]         │
│                                                  │
│ Messaggio pubblico (visibile agli utenti):       │
│ [Lo spettacolo è stato annullato per...]          │
│                                                  │
│ Note interne (solo staff):                        │
│ [Proiettore fuori servizio_________________]      │
│                                                  │
│ ☑ Invia email di notifica agli utenti            │
│ Oggetto: [Spettacolo annullato: Inception]        │
│ Corpo:   [Gentile cliente, lo spettacolo...]      │
│                                                  │
│ ☑ Processa automaticamente i rimborsi            │
│                                                  │
│ ☑ Confermo l'annullamento e i rimborsi           │
│                                                  │
│ [Annulla]        [Conferma Annullamento Show]    │
└──────────────────────────────────────────────────┘
```

**Cosa succede quando annulli**:
1. Lo show viene marcato come `Cancelled`
2. Tutti gli ordini in stato `Pending` o `CheckoutInProgress` vengono cancellati
3. Tutti i biglietti vengono marcati come `Cancelled`
4. Le hold attive vengono rilasciate
5. I rimborsi vengono creati automaticamente:
   - **Pagamenti con carta**: rimborso tramite Stripe (sulla carta originale)
   - **Pagamenti con credito**: credito riaccreditato sul conto utente
   - **Pagamenti misti**: entrambe le componenti rimborsate

#### Rimborsi con revisione manuale

Alcuni ordini richiedono una **revisione manuale** e non vengono rimborsati automaticamente:

| Motivo | Spiegazione |
|---|---|
| **Biglietti già validati** (`VALIDATED_TICKETS`) | L'utente è già entrato in sala. Il rimborso va valutato caso per caso |
| **Show già iniziato** (`SHOW_STARTED`) | Lo spettacolo era già cominciato al momento dell'annullamento. Valutare se e quanto rimborsare |
| **Combinazione** (`VALIDATED_TICKETS_AND_SHOW_STARTED`) | Entrambe le condizioni |
| **Dati pagamento mancanti** (`MissingPaymentData`) | L'ordine non ha dati Stripe completi. Rimborso manuale necessario |
| **Rimborso fallito** (`RefundFailed`) | Il rimborso automatico non è riuscito. Richiede un nuovo tentativo |

Questi casi vanno gestiti nella sezione **Rimborsi** (vedi Sezione 13).

---

## 7. Gestione Categorie (`/admin/categorie`)

### 7.1 Lista Categorie

Tabella semplice con:
- Nome della categoria
- Descrizione
- Azioni: ✏️ Modifica, 🗑 Elimina

### 7.2 Creare/Modificare una Categoria

```
┌──────────────────────────────────────────────────┐
│ NUOVA CATEGORIA                         [×]      │
│                                                  │
│ Nome:        [Azione_______________]             │
│ Descrizione: [Film d'azione e avventura]          │
│                                                  │
│ [Annulla]                  [Crea Categoria]      │
└──────────────────────────────────────────────────┘
```

**Nota**: non puoi creare due categorie con lo stesso nome.

### 7.3 Eliminare una Categoria

Rimuove la categoria. I film che avevano questa categoria rimangono ma senza l'associazione.

---

## 8. Gestione Sale (`/admin/sale`)

### 8.1 Lista Sale

```
┌──────────────────────────────────────────────────┐
│ SALE                                     [+ Nuova]│
│                                                  │
│ Cinema: [Roma Centro ▼]                          │
│                                                  │
│ ┌──────────────────────────────────────────┐     │
│ │ Nome    Tipo  Capienza Stato  Azioni        │
│ │ Sala 1  2D    120      ✅      ✏️🗑🪑       │
│ │ Sala 2  3D    80       ✅      ✏️🗑🪑       │
│ │ Sala 3  ISENSE 200     ✅      ✏️🗑🪑       │
│ └──────────────────────────────────────────┘     │
└──────────────────────────────────────────────────┘
```

Selezione cinema in alto. La lista sale si aggiorna in cascata. Ogni riga mostra:
- **Nome**, **Tipo sala** (2D, 3D, ISENSE, XL), **Capienza**, **Stato** (Attiva/Inattiva)
- **Azioni**: ✏️ Modifica, 🗑 Elimina, 🪑 Gestione posti (layout editor)

### 8.2 Creare/Modificare una Sala

```
┌──────────────────────────────────────────────────┐
│ NUOVA SALA                               [×]     │
│                                                  │
│ Cinema:       [Roma Centro ▼]                    │
│ Nome:         [Sala 4_______________]            │
│ Progressivo:  [4]                                │
│ Tipo sala:    [2D ▼]   (2D, 3D, ISENSE, XL)     │
│ Capienza:     [150]                              │
│ ● Attiva                                         │
│                                                  │
│ [Annulla]                          [Crea Sala]   │
└──────────────────────────────────────────────────┘
```

**Nota**: se la sala ha show, il campo capienza potrebbe non essere modificabile. La disattivazione di una sala con show attivi viene impedita.

### 8.3 Eliminare una Sala

Bloccata se la sala ha show associati. Il sistema mostra il numero di show e impedisce l'eliminazione.

### 8.4 Layout Posti (Editor Posti) 🪑

Questa è una delle funzionalità più avanzate. Cliccando l'icona 🪑 si apre l'editor visuale dei posti:

```
┌──────────────────────────────────────────────────┐
│ LAYOUT POSTI — Sala 3, Roma Centro      [×]      │
│                                                  │
│ ─── GRIGLIA POSTI ───                             │
│ Righe:  [8]  Posti per riga: [10]                │
│ [Genera Griglia]  [Pulisci Griglia]              │
│                                                  │
│ Modalità: [● Normale] [♿ Wheelchair]             │
│                                                  │
│        1  2  3  4  5  6  7  8  9  10            │
│ Fila A □  □  □  □  □  □  □  □  □  □             │
│ Fila B □  □  □  □  □  □  □  □  □  □             │
│ Fila C □  □  □  □  □  □  □  □  □  □             │
│ Fila D □  □  ♿  ♿  □  □  □  □  □  □             │
│ Fila E □  □  □  □  □  □  □  □  □  □             │
│ Fila F □  □  □  □  □  □  □  □  □  □             │
│ Fila G □  □  □  □  □  □  □  □  □  □             │
│ Fila H □  □  □  □  □  □  □  □  □  □             │
│                                                  │
│ LEGENDA: □ Platea  ■ Galleria  ● VIP  ♿ Access   │
│          ✕ Non attivo (clicca per attivare)       │
│                                                  │
│ [Annulla]                    [Salva Layout]      │
└──────────────────────────────────────────────────┘
```

#### Generazione Griglia

1. Inserisci il numero di righe (file) e di posti per riga
2. Clicca **Genera Griglia**: crea automaticamente tutti i posti
3. I posti sono inizialmente tutti in categoria "Platea" e attivi

#### Modifica Categoria Posti

Seleziona un posto per cambiarne la categoria:
- **Platea** (default): prezzo base
- **Galleria**: prezzo base
- **VIP**: prezzo base + maggiorazione %
- **Access**: prezzo base - sconto %

#### Posti Wheelchair ♿

1. Attiva la modalità "Wheelchair" 
2. Clicca sui posti da marcare come accessibili
3. I posti wheelchair vengono visualizzati con l'icona ♿ sulla mappa pubblica

#### Disabilitare/Abilitare Posti

Clicca un posto già esistente per disabilitarlo (non sarà più prenotabile). Riclicca per riabilitarlo. Utile per posti rotti o in manutenzione.

#### Pulisci Griglia

Rimuove tutti i posti dalla sala. Usa con cautela: se ci sono show con posti già venduti, la cancellazione del layout potrebbe causare problemi.

**Importante**: il layout posti si applica a tutti gli show della sala. Modificare il layout dopo che sono stati venduti biglietti può causare incongruenze. È consigliabile modificare il layout solo quando la sala non ha show attivi.

---

## 9. Ricarica Credito (`/admin/credito/ricariche`)

Funzionalità identica a quella del CinemaStaff. Vedi [Manuale CinemaStaff](cinema_staff.md), Sezione 4.

Come Admin/PowerUser, hai accesso a **tutti i cinema** per le ricariche, senza restrizioni di assegnazione.

---

## 10. Validazione Biglietti (`/admin/biglietti/validazione`)

Funzionalità identica a quella del CinemaStaff. Vedi [Manuale CinemaStaff](cinema_staff.md), Sezione 3.

Come Admin/PowerUser, puoi validare biglietti in **qualsiasi cinema**, senza restrizioni.

---

## 11. Gestione Utenti (`/admin/utenti`) — SOLO ADMIN

### 11.1 Lista Utenti

```
┌──────────────────────────────────────────────────┐
│ UTENTI                                  [Invita] │
│                                                  │
│ Cerca: [______________]  Ruolo: [Tutti ▼]        │
│                                                  │
│ ┌────────────────────────────────────────────┐   │
│ │ Nome     Email         Ruolo  Provider  Azioni│
│ │ M. Rossi mario@...     User   Google     👤🔐  │
│ │ L. Verdi luigi@...     Power  -          👤🔐  │
│ │ A. Bianchi anna@...    Admin  -          👤🔐  │
│ │ P. Neri  paolo@...     Staff  Microsoft  👤🔐  │
│ └────────────────────────────────────────────┘   │
│                          [◀ 1 2 3 ... ▶]        │
└──────────────────────────────────────────────────┘
```

Tabella paginata (20 per pagina) con:
- **Avatar** (iniziali), **Nome**, **Email**, **Telefono**
- **Ruolo**: badge colorato (User grigio, Power giallo, Admin rosso, Staff verde)
- **Provider esterni**: badge Google (blu) e/o Microsoft (azzurro) se collegati
- **Ultimo accesso**: data ultimo login
- **Azioni**: 👤 Dettaglio, 🔐 Sicurezza

### 11.2 Filtri e Ricerca

- **Ricerca testuale**: per nome o email
- **Filtro ruolo**: User, PowerUser, Admin, CinemaStaff, Disabilitati

### 11.3 Dettaglio Utente

Cliccando 👤 su un utente si apre un pannello con:

#### Informazioni generali
- Nome, cognome, email, telefono
- Ruolo attuale
- Data registrazione
- Data ultimo accesso
- Stato account (attivo/disabilitato/anonimizzato)

#### Azioni disponibili

| Azione | Descrizione | Vincoli |
|---|---|---|
| **Cambia ruolo** | Promuovi o degrada l'utente | Non puoi degradare l'ultimo admin. Per promuovere a CinemaStaff servono assegnazioni. Da social-only, serve password |
| **Assegnazioni cinema** | Gestisci i cinema assegnati (solo per CinemaStaff) | Richiede almeno 1 cinema con almeno 1 capability |
| **Sicurezza** | Vedi dettagli di sicurezza | Login history, provider, auth version |
| **Invia setup password** | Invia email per impostare la password | Solo se l'utente non ha password locale |
| **Disabilita account** | Impedisce il login | Non puoi disabilitare l'ultimo admin attivo |
| **Riabilita account** | Riattiva un account disabilitato | |
| **Esporta dati (GDPR)** | Scarica tutti i dati dell'utente | |
| **Elimina utente** | Anonimizza l'account | Non puoi eliminare l'ultimo admin |

### 11.4 Cambio Ruolo

```
┌──────────────────────────────────────────────────┐
│ CAMBIA RUOLO — Mario Rossi              [×]      │
│                                                  │
│ Ruolo attuale: User                              │
│ Nuovo ruolo:  [PowerUser ▼]                      │
│               User                               │
│               PowerUser                          │
│               Admin                              │
│               CinemaStaff                        │
│                                                  │
│ ⚠ Passando a CinemaStaff devi assegnare          │
│   almeno un cinema con permessi operativi         │  
│                                                  │
│ ⚠ L'utente ha solo social login. Per ruoli       │
│   elevati deve prima impostare una password.      │
│                                                  │
│ [Annulla]                    [Cambia Ruolo]      │
└──────────────────────────────────────────────────┘
```

**Regole**:
- Non puoi degradare l'ultimo Admin rimasto (deve esserci sempre almeno un Admin attivo)
- Per promuovere a CinemaStaff, devi assegnare almeno un cinema con permessi
- Utenti con solo social login (Google/Microsoft) non possono ricevere ruoli elevati: devono prima impostare una password locale
- Il cambio ruolo incrementa l'`AuthVersion`, invalidando tutti i token esistenti dell'utente

### 11.5 Assegnazioni Cinema (per CinemaStaff)

```
┌──────────────────────────────────────────────────┐
│ ASSEGNAZIONI CINEMA — Paolo Neri        [×]      │
│                                                  │
│ ┌────────────────────────────────────────────┐   │
│ │ Cinema        Valida  Ricarica  Gestisci  Attiva│
│ │ Roma Centro   ☑       ☑         ☑         ✅   │
│ │ Milano Nord   ☑       ☐         ☐         ✅   │
│ │ Napoli Sud    ☐       ☐         ☐         ❌   │
│ └────────────────────────────────────────────┘   │
│                                                  │
│ [+ Aggiungi Cinema]                              │
│                                                  │
│ [Annulla]               [Salva Assegnazioni]     │
└──────────────────────────────────────────────────┘
```

Per ogni cinema assegnato, puoi abilitare tre permessi indipendenti:
- **Valida** (`CanValidateTickets`): può scansionare biglietti
- **Ricarica** (`CanTopUpCredit`): può ricaricare credito
- **Gestisci** (`CanManageShows`): può creare/modificare/eliminare show

Un'assegnazione può essere attiva o inattiva. Le assegnazioni inattive non danno accesso.

**Vincolo**: un utente CinemaStaff deve avere almeno 1 assegnazione attiva con almeno 1 capability.

### 11.6 Sicurezza Utente

```
┌──────────────────────────────────────────────────┐
│ SICUREZZA — Mario Rossi                 [×]      │
│                                                  │
│ Login locale: ✅ Abilitato                        │
│ Ultimo cambio password: 15/05/2026               │
│ Auth version: 3                                  │
│                                                  │
│ Accessi esterni:                                 │
│ ✅ Google: mario@gmail.com                       │
│ ❌ Microsoft: non collegato                       │
│                                                  │
│ Ultimo accesso: 01/06/2026, 20:30                │
│ Provider ultimo accesso: Local                   │
│                                                  │
│ Stato account: Attivo                            │
│                                                  │
│ [Chiudi]                                         │
└──────────────────────────────────────────────────┘
```

### 11.7 Invitare un Nuovo Utente

```
┌──────────────────────────────────────────────────┐
│ INVITA NUOVO UTENTE                     [×]      │
│                                                  │
│ Email:    [____________________]                 │
│ Nome:     [____________________]                 │
│ Cognome:  [____________________]                 │
│ Ruolo:    [PowerUser ▼]                          │
│                                                  │
│ ─── ASSEGNAZIONI CINEMA (solo per CinemaStaff) ─── │
│ Cinema:        [Roma Centro ▼]                   │
│ ☑ Validazione  ☑ Ricarica  ☑ Gestione Show      │
│ Nota: [________________________________]         │
│                         [+ Aggiungi Cinema]      │
│                                                  │
│ [Annulla]                       [Invia Invito]   │
└──────────────────────────────────────────────────┘
```

**Flusso di invito**:
1. Inserisci email, nome, cognome e ruolo
2. Se il ruolo è CinemaStaff, assegna almeno un cinema con permessi
3. Clicca **Invia Invito**
4. Il sistema crea un account disabilitato e invia un'email con link per impostare la password
5. Il link di invito ha validità 24 ore
6. L'utente clicca il link, imposta la password e l'account viene attivato

**Nota**: non puoi invitare un utente con un'email già registrata.

### 11.8 Disabilitare/Riabilitare

- **Disabilita**: l'utente non può più fare login. I biglietti esistenti rimangono validi
- **Riabilita**: ripristina l'accesso

### 11.9 Esportare Dati Utente (GDPR)

Scarica un export JSON completo di tutti i dati dell'utente: profilo, ordini, biglietti, movimenti credito, accessi esterni, assegnazioni staff. Utile per rispondere a richieste GDPR di accesso ai dati.

### 11.10 Eliminare Utente (Anonimizzazione)

L'eliminazione admin anonimizza l'account:
- Email, nome, cognome, telefono → sostituiti con dati anonimi
- L'account viene disabilitato
- I dati transazionali rimangono (obblighi fiscali)
- Non puoi eliminare l'ultimo Admin

---

## 12. Impostazioni Piattaforma (`/admin/settings`) — SOLO ADMIN

```
┌──────────────────────────────────────────────────┐
│ IMPOSTAZIONI PIATTAFORMA                         │
│                                                  │
│ Prezzo base default biglietti: [8.00] EUR        │
│ Buffer Pianifica Show:        [30] minuti        │
│ Maggiorazione VIP:            [20] %             │
│ Sconto Access:                [20] %             │
│ Blocco acquisto prima show:   [15] minuti        │
│                                                  │
│ Ultimo aggiornamento: 01/06/2026, 10:15         │
│                                                  │
│ [Salva Impostazioni]                             │
└──────────────────────────────────────────────────┘
```

| Impostazione | Default | Range | Descrizione |
|---|---|---|---|
| **Prezzo base biglietti** | €8,00 | > 0 | Prezzo di partenza per il calcolo dei prezzi. Usato come default per Platea e Galleria |
| **Buffer Pianifica Show** | 30 min | 0-120 | Minuti extra dopo la durata del film per pulizie/cambio sala. Usato nel batch planning e per rilevare conflitti di orario |
| **Maggiorazione VIP** | 20% | 0-100% | Percentuale aggiunta al prezzo base per i posti VIP |
| **Sconto Access** | 20% | 0-100% | Percentuale di sconto sul prezzo base per i posti Access |
| **Blocco acquisto prima show** | 15 min | 0-120 | Minuti prima dell'inizio dello show oltre i quali non è più possibile acquistare biglietti. Es: con 15 min, se lo show inizia alle 20:30, l'acquisto è bloccato dalle 20:15 |

**Validazioni**:
- Il prezzo base deve essere > 0
- Il buffer deve essere tra 0 e 120 minuti
- Le percentuali VIP e Access devono essere tra 0 e 100%
- Il blocco acquisto deve essere tra 0 e 120 minuti

**Effetti immediati**: le modifiche hanno effetto immediato su tutti i nuovi show creati. Gli show esistenti mantengono i prezzi configurati al momento della creazione.

---

## 13. Gestione Rimborsi (`/admin/rimborsi/revisioni`)

### 13.1 Dashboard Rimborsi

```
┌──────────────────────────────────────────────────┐
│ RIMBORSI — REVISIONI MANUALI                     │
│                                                  │
│ ┌──────┐ ┌──────┐ ┌──────┐ ┌──────┐ ┌──────┐    │
│ │  5   │ │  3   │ │ 12   │ │  1   │ │  2   │    │
│ │In att│ │In rev│ │Risolti│ │Non r│ │Late S│    │
│ └──────┘ └──────┘ └──────┘ └──────┘ └──────┘    │
│                                                  │
│ Filtri:                                          │
│ Cerca: [_____________]  Motivo: [Tutti ▼]        │
│ Stato: [Tutti ▼]                                 │
│                                                  │
│ ┌────────────────────────────────────────────┐   │
│ │Ordine  Utente   Film    Motivo   Stato  Azioni│
│ │ORD-12  m@...   Incept. Validati In att.  ▶   │
│ │ORD-34  l@...   Dune 2  Started  In rev. ▶   │
│ └────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────┘
```

### 13.2 KPI

| Card | Descrizione |
|---|---|
| **In attesa** | Rimborsi da revisionare |
| **In revisione** | Rimborsi presi in carico da qualcuno |
| **Risolti** | Rimborsi completati (approvati o respinti) |
| **Non rimborsati** | Rimborsi respinti |
| **Late Stripe webhook** | Rimborsi creati da webhook Stripe tardivi (dopo cancellazione show) |
| **Refund falliti** | Rimborsi dove il pagamento automatico non è riuscito |

### 13.3 Filtri

- **Ricerca**: per codice ordine, email utente o titolo film
- **Motivo**: ValidatedTickets, StartedShow, combinazioni, MissingPaymentData, RefundFailed
- **Stato**: Pending, InReview, Resolved

### 13.4 Flusso di Revisione

1. **Prendi in carico**: clicca su un elemento in attesa. Lo stato passa a "In Revisione" e viene assegnato a te
2. **Valuta**: esamina i dettagli (ordine, biglietti, importi, motivo della revisione)
3. **Risolvi**: clicca "Risolvi" e scegli l'esito

```
┌──────────────────────────────────────────────────┐
│ RISOLVI REVISIONE — ORD-12              [×]      │
│                                                  │
│ Ordine: ORD-12345678                             │
│ Utente: mario@email.com                          │
│ Film: Inception                                 │
│ Data show: 01/06/2026, 20:30                     │
│ Biglietti: 2 (entrambi validati alle 20:25)      │
│ Importo: €16,00                                 │
│ Metodo: Carta di credito                         │
│                                                  │
│ Motivo revisione: Biglietti già validati         │
│ (L'utente era già entrato prima dell'annullamento)│
│                                                  │
│ Risoluzione:                                      │
│ ○ Approva rimborso totale (€16,00)               │
│ ○ Approva rimborso parziale: [____] EUR          │
│ ○ Rifiuta rimborso                              │
│                                                  │
│ Note:                                            │
│ [________________________________________]       │
│                                                  │
│ [Annulla]                     [Conferma]         │
└──────────────────────────────────────────────────┘
```

**Opzioni di risoluzione**:
- **Approva totale**: l'intero importo viene rimborsato (carta o credito)
- **Approva parziale**: viene rimborsato solo l'importo specificato (es. rimborso del 50%)
- **Rifiuta**: il rimborso non viene effettuato

Dopo la risoluzione, se approvato, il rimborso viene processato:
- **Carta**: rimborso tramite Stripe sulla carta originale
- **Credito**: accredito sul conto utente

### 13.5 Riprocessare Rimborsi Falliti

Se un rimborso automatico è fallito (es. problema tecnico con Stripe), puoi riprovarlo dalla pagina di dettaglio della cancellazione show.

---

## 14. Annullamento Show e Gestione Completa

### 14.1 Flusso completo di annullamento

```mermaid
stateDiagram-v2
    [*] --> Anteprima: Admin clicca Annulla Show
    
    state Anteprima {
        [*] --> Analisi: Calcola impatto
        Analisi --> Riepilogo: Mostra ordini/biglietti/rimborsi
    }
    
    Anteprima --> Annullamento: Conferma
    Annullamento --> Processato
    
    state Processato {
        [*] --> RimborsiAuto: Ordini senza biglietti validati
        [*] --> RevisioneManuale: Ordini con biglietti validati
        
        RimborsiAuto --> Stripe: Carta di credito
        RimborsiAuto --> Credito: Pagamento credito
        
        Stripe --> Completato: Rimborso OK
        Stripe --> Fallito: Errore Stripe
        Credito --> Completato: Accredito OK
        
        RevisioneManuale --> InAttesa
        InAttesa --> InRevisione: Admin prende in carico
        InRevisione --> Risolto: Admin decide
    end
    
    Completato --> [*]
    Fallito --> [*]
    Risolto --> [*]
```

### 14.2 Dettaglio Cancellazione

Dalla lista show, cliccando su uno show cancellato, puoi accedere al dettaglio della cancellazione:

```
┌──────────────────────────────────────────────────┐
│ CANCELLAZIONE SHOW #42                           │
│                                                  │
│ Show: Inception — Roma Centro, 01/06 20:30       │
│ Annullato da: Admin (tu)                         │
│ Data annullamento: 01/06/2026, 15:30             │
│ Motivo: Problemi tecnici                         │
│                                                  │
│ ─── RIMBORSI ───                                  │
│ Stato: 12 Completati, 3 Revisione, 1 Fallito     │
│                                                  │
│ [Processa rimborsi]  [Riprova falliti]            │
│ [Invia email]                                     │
└──────────────────────────────────────────────────┘
```

Azioni:
- **Processa rimborsi**: avvia il processo di rimborso per tutti gli ordini in attesa
- **Riprova falliti**: ritenta i rimborsi che hanno fallito
- **Invia email**: invia (o reinvia) le email di notifica agli utenti

---

## 15. Profilo Personale

Come Admin/PowerUser hai accesso alla stessa pagina profilo dell'utente standard (`/account`), con tutte le funzionalità: dati personali, sicurezza, credito, ordini, biglietti.

Vedi il [Manuale Utente Standard](standard_user.md), Sezioni 5 e 9.

---

## 16. Riepilogo Comandi Rapidi

### Admin

| Cosa fare | Dove andare |
|---|---|
| Vedere KPI e ricavi | `/admin` (Dashboard) |
| Aggiungere un film | `/admin/films` → + Nuovo |
| Importare da TMDB | `/admin/films` → Importa TMDB |
| Aggiungere un regista | `/admin/registi` → + Nuovo |
| Aggiungere un cinema | `/admin/cinema` → + Nuovo |
| Creare show | `/admin/shows` → + Nuovo |
| Pianificare show in batch | `/admin/shows` → Pianifica Show |
| Annullare show | `/admin/shows` → ⛔ Annulla |
| Gestire categorie | `/admin/categorie` |
| Gestire sale e posti | `/admin/sale` → 🪑 Layout |
| Ricaricare credito | `/admin/credito/ricariche` |
| Validare biglietti | `/admin/biglietti/validazione` |
| Gestire utenti | `/admin/utenti` |
| Invitare nuovo staff | `/admin/utenti` → Invita |
| Revisionare rimborsi | `/admin/rimborsi/revisioni` |
| Modificare impostazioni | `/admin/settings` |

### PowerUser

Stesse funzionalità Admin tranne:
- ❌ `/admin/cinema` — non disponibile
- ❌ `/admin/utenti` — non disponibile
- ❌ `/admin/settings` — non disponibile

---

## 17. Flussi di Lavoro Tipici

### Aggiungere un nuovo film in programmazione

```
1. /admin/films → Importa TMDB → Cerca film → Importa
2. /admin/sale → Verifica/seleziona sale disponibili
3. /admin/shows → + Nuovo Show → Seleziona film, cinema, sala, data/ora
4. /admin/shows → Pianifica Show → Crea tutti gli orari per la settimana
```

### Annullare uno spettacolo per problemi tecnici

```
1. /admin/shows → Trova lo show → ⛔ Annulla
2. Verifica anteprima impatto
3. Compila form: motivo, messaggio pubblico, note interne
4. Spunta "Invia email" e "Processa rimborsi"
5. Conferma
6. /admin/rimborsi/revisioni → Gestisci eventuali revisioni manuali
```

### Preparare la programmazione settimanale

```
1. /admin/films → Verifica film In arrivo (prossime uscite)
2. Se necessario: /admin/films → Importa TMDB per nuovi film
3. /admin/shows → Pianifica Show → Batch per ogni cinema/sala
4. /admin/shows → Verifica la lista (filtri per data)
```

### Onboarding nuovo CinemaStaff

```
1. /admin/utenti → Invita → Compila form (ruolo: CinemaStaff)
2. Assegna cinema con permessi (Validazione, Ricarica, Gestione Show)
3. Invia invito
4. Il nuovo staff riceve email, imposta password, può fare login
```

---

## 18. Consigli e Best Practice

1. **Pianifica in anticipo**: usa la funzione batch per creare la programmazione settimanale in pochi click
2. **Importa da TMDB**: risparmia tempo nell'inserimento dati dei film. Poi personalizza se necessario
3. **Layout posti**: crea il layout una volta per ogni sala e mantienilo stabile. Modificalo solo in assenza di show attivi
4. **Annullamento show**: leggi sempre l'anteprima prima di annullare per capire l'impatto
5. **Revisione rimborsi**: gestisci tempestivamente le revisioni in attesa per non lasciare utenti in sospeso
6. **Non rimanere senza Admin**: il sistema impedisce di eliminare/disabilitare l'ultimo Admin. Assicurati che ci siano sempre almeno 2 Admin attivi per ridondanza
7. **Verifica le impostazioni**: dopo la configurazione iniziale, verifica che i valori (prezzo base, buffer, percentuali) siano corretti
8. **Usa la dashboard**: monitora regolarmente KPI e trend per valutare le performance dei cinema
