# Processo di Sviluppo — CineBase

## 1. Contesto del Progetto

### 1.1 Natura didattica

Il progetto CineBase è stato concepito e realizzato come **progetto didattico** finalizzato al consolidamento delle competenze acquisite negli ultimi anni del corso di studi in **Informatica** presso l'**Istituto Alessandro Greppi di Monticello Brianza**. L'obiettivo primario non è stato la mera produzione di un'applicazione funzionante, bensì l'applicazione pratica e integrata di un ampio spettro di conoscenze teoriche e tecnologiche in un contesto realistico di sviluppo software professionale.

Le aree di competenza consolidate durante il progetto includono:

| Area | Competenze applicate |
|---|---|
| **Basi di dati** | Progettazione di schemi relazionali, normalizzazione, migrazioni EF Core, seeding dati, viste e query complesse |
| **Linguaggio SQL** | MariaDB, query ottimizzate, vincoli UNIQUE e FK, gestione transazionale |
| **Programmazione backend** | C#, ASP.NET Core Minimal API, Dependency Injection, Entity Framework Core, pattern Repository/Service |
| **Programmazione frontend** | HTML5, CSS3, JavaScript vanilla, Web Components, Tailwind CSS, Fetch API, JWT management |
| **Cloud computing** | Azure Container Apps, Azure Container Registry, Azure Files, Managed Identity, Log Analytics |
| **Containerizzazione** | Docker, multi-stage builds, Docker Compose, reti e volumi, utenti non-root |
| **Versionamento** | Git, GitHub, GitHub Flow, branching strategico, conventional commits |
| **Metodologie software** | Iterativo e Incrementale, Agile, Feature-Driven Development, Scrum-like Sprint |
| **Sicurezza** | JWT HS256, BCrypt, OAuth 2.0/OIDC, PKCE, CSP, XSS prevention, rate limiting, RBAC, refresh token rotation |
| **DevOps** | CI/CD implicito via Docker, health checks, secret management, configurazione per ambiente |
| **Intelligenza Artificiale** | Utilizzo professionale di Agenti AI per lo sviluppo automatizzato del codice e la generazione di piani di lavoro |

### 1.2 Visione del prodotto

CineBase è una piattaforma completa per la gestione di multisala cinematografici distribuiti sul territorio italiano. L'applicazione copre l'intero flusso operativo: dalla gestione del catalogo film e della programmazione, alla vendita di biglietti con pagamento elettronico (Stripe e credito interno), alla validazione degli ingressi, fino agli strumenti amministrativi di backoffice (dashboard, gestione utenti, reportistica).

La piattaforma è in produzione all'indirizzo [www.cinebase.it](https://www.cinebase.it) ed espone l'API su `api.cinebase.it` con CORS configurato per accettare richieste solo da www.cinebase.it.

---

## 2. Metodologia di Sviluppo

Il processo di sviluppo di CineBase è stato guidato da un approccio metodologico ibrido che combina in modo sinergico diverse metodologie consolidate dell'ingegneria del software. Non si è trattato di un'applicazione dogmatica di un singolo framework, bensì di un'integrazione pragmatica di principi e pratiche tratte da:

- **Sviluppo Iterativo e Incrementale**
- **Agile (Scrum / Kanban)**
- **Feature-Driven Development (FDD)**
- **GitHub Flow (Feature Branching)**

A queste si aggiunge un elemento distintivo e innovativo: l'utilizzo intensivo di **Agenti AI** come acceleratore del processo di sviluppo, inserito in un flusso di lavoro strutturato e verificabile.

### 2.1 Sviluppo Iterativo e Incrementale

Lo sviluppo iterativo e incrementale costituisce l'anima del progetto. In luogo di un approccio waterfall (analisi → progettazione → implementazione → test → deploy lineari), il sistema è stato costruito attraverso **cicli chiusi** (iterazioni), ciascuno dei quali ha prodotto un incremento di valore funzionante e verificabile.

```mermaid
graph TD
    I1[Iterazione 1: Backend API] --> I2[Iterazione 2: Frontend statico]
    I2 --> I2.1[Iterazione 2.1: Media Upload]
    I2.1 --> I2.2[Iterazione 2.2: UI Cinema Graphite]
    I2.2 --> I3[Iterazione 3: Sicurezza e RBAC]
    I3 --> I4[Iterazione 4: Multisala e Ticketing]
    I4 --> I4.1[Iterazione 4.1: Pulizia Legacy]
    I4.1 --> I5[Iterazione 5: Social Login e GDPR]
    I5 --> I5.1[Iterazione 5.1: Clean URL e SEO]
    I5.1 --> I5.2[Iterazione 5.2: API-First]
    I5.2 --> I5.3[Iterazione 5.3: Hardening e .NET 10]
    I5.3 --> I5.4[Iterazione 5.4: Performance]
    I5.4 --> I6[Iterazione 6: Container e Cloud]
    
    style I1 fill:#D4AF37,color:#121212
    style I6 fill:#D4AF37,color:#121212
```

#### Dimensione iterativa

Ad ogni ciclo il sistema è stato **rivisto e raffinato**. Esempi concreti:

- L'iterazione 3 ha aggiunto autenticazione JWT e RBAC a un backend che in origine (iterazione 1) era completamente aperto
- L'iterazione 4.1 ha rimosso le entità legacy `Proiezione` e `Prenotazione`, rimpiazzate dal dominio `Show`/`Ordine`/`Biglietto` introdotto nell'iterazione 4
- L'iterazione 5.1 ha trasformato l'URL scheme da `.html` a clean URL, ridefinendo l'intera strategia di routing
- L'iterazione 5.3 ha migrato l'intero stack da .NET 9 a .NET 10, convalidando la suite completa di test
- L'iterazione 2.2 ha ridisegnato completamente l'interfaccia utente senza modificare la logica funzionale

#### Dimensione incrementale

Ad ogni ciclo è stato aggiunto un **pezzo di valore funzionante**:

- Iterazione 1: Backend API — lo "scheletro funzionante" (Walking Skeleton)
- Iterazione 2: Frontend statico — interfaccia utente collegata alle API
- Iterazione 3: Sicurezza — autenticazione e autorizzazione
- Iterazione 4: Ticketing — acquisto biglietti e pagamenti
- Iterazione 5: Identità — social login, gestione credenziali, GDPR
- Iterazione 6: Deploy — containerizzazione e messa in produzione su cloud

#### Il Walking Skeleton

L'iterazione 1 ha prodotto quello che in gergo viene chiamato **Walking Skeleton**: un'API minima ma funzionante, con database, endpoint CRUD, Swagger e test automatici. Questo scheletro è stato poi "vestito" nelle iterazioni successive con interfaccia utente, sicurezza, logiche di business complesse e infrastruttura cloud.

### 2.2 Agile (Scrum / Kanban)

Il progetto ha adottato pratiche di chiara ispirazione Agile, pur non avendo un team distribuito né cerimonie formali. L'elemento centrale è stata la gestione dei requisiti come un **Product Backlog** da cui estrarre **Sprint Backlog** per ogni iterazione.

#### Product Backlog e requisiti utente

I requisiti non sono stati definiti in un documento monolitico iniziale, ma sono emersi in modo incrementale attraverso **prompt narrativi** che descrivevano i bisogni del cliente. Ogni prompt — conservato nella cartella [`docs/project/prompt_log/`](../project/prompt_log/) — rappresenta una o più **User Story** o **Epic** che articolano una necessità di business dal punto di vista dell'utente finale.

Ad esempio, il prompt dell'iterazione 4 esprime il bisogno:

> *"Vorrei che l'applicazione gestisse cinema multisala su tutto il territorio italiano, con mappe dei posti, acquisto biglietti, pagamento con Stripe e validazione all'ingresso."*

Questo bisogno è stato tradotto in un piano di lavoro strutturato (`PianoDiLavoro.md`), che ha fatto da **Sprint Backlog**: un perimetro isolato, con obiettivi chiari, attività stimate e criteri di accettazione, da completare prima di passare al gruppo di funzionalità successivo.

#### Sprint e iterazioni

Ogni iterazione ha funzionato come uno **Sprint** di durata variabile (da alcune ore a diversi giorni di lavoro), con:

- **Sprint Goal**: l'obiettivo dichiarato nel Piano di Lavoro (es. "Creare un frontend MPA con Tailwind CSS collegato al backend")
- **Sprint Backlog**: le fasi in cui è suddiviso il Piano di Lavoro (da 2 a 18+ fasi per iterazione)
- **Definition of Done**: criteri espliciti di completamento, quasi sempre includenti il superamento dell'intera suite di test

#### Definition of Done (DoD)

Un criterio rigoroso ha stabilito quando un'iterazione poteva considerarsi completata. La DoD di CineBase ha incluso sistematicamente:

1. **Tutti i test automatici passano** (backend xUnit + frontend Playwright)
2. **Nessuna regressione**: la suite di test si espande ad ogni iterazione (da 0 test iniziali a 639 test finali)
3. **Funzionalità verificata manualmente** sui flussi principali
4. **Branch chiuso sul main** tramite merge
5. **Documentazione aggiornata** (status.md, changelog.md)

Questo criterio è stato applicato con rigore: in diverse occasioni, bug scoperti durante i test hanno richiesto cicli di fix prima che l'iterazione potesse considerarsi chiusa.

### 2.3 Feature-Driven Development (FDD)

Il progetto mostra una fortissima aderenza ai principi del **Feature-Driven Development**, una metodologia agile che organizza lo sviluppo attorno a feature concrete e misurabili. Le cinque fasi canoniche di FDD sono state replicate quasi alla perfezione:

#### Fase 1 — Sviluppo di un modello globale

All'inizio del progetto (iterazione 1) è stato definito il modello dati iniziale: `Regista`, `Film`, `Cinema`, `Proiezione`. Questo modello è stato poi esteso nelle iterazioni successive con `User`, `RefreshToken`, `Categoria`, `Sala`, `SalaPosto`, `Show`, `Ordine`, `Biglietto`, `MovimentoCredito`, e tutte le entità di supporto.

La cartella [`docs/project/dev_iteration/1/`](../project/dev_iteration/1/) contiene il `PianoLavoro.md` che definisce il modello dati iniziale e le relazioni.

#### Fase 2 — Costruzione di una lista di feature

Ad ogni iterazione, il Piano di Lavoro ha enumerato esplicitamente le feature da implementare. Ad esempio, l'iterazione 4 ha elencato:

- Gestione sale con mappa posti
- Programmazione film con tre tab (In evidenza, In uscita, Tutti)
- Scheda film con date rail e orari per tipologia sala
- Acquisto con hold temporizzato
- Pagamento con Stripe, credito e misto
- Biglietti PDF con QR code e validazione
- Dashboard admin, gestione show, ricarica credito

Ogni feature nella lista è stata poi scomposta in fasi implementative.

#### Fase 3 — Pianificazione per feature

Il `PianoDiLavoro.md` di ogni iterazione rappresenta l'equivalente di un piano FDD. Ogni documento è strutturato con:

- **Obiettivi e scope** (il "cosa" e il "perché")
- **Analisi dello stato corrente** (il punto di partenza)
- **Fasi di implementazione** numerate (il "come", attività per attività)
- **Criteri di accettazione** (condizioni oggettive di completamento)
- **Test richiesti** (spesso con tipologia e copertura attesa)

I Piani di Lavoro sono accessibili nella cartella [`docs/project/dev_iteration/`](../project/dev_iteration/) e sono organizzati in modo incrementale: il Piano dell'iterazione 2.1 presuppone completata l'iterazione 2, il Piano 4.1 presuppone completata l'iterazione 4, e così via.

#### Fase 4 — Progettazione per feature

Prima dell'implementazione, ogni iterazione ha prodotto un design dettagliato. Esempi:

- L'iterazione 2.2 ha prodotto un intero design system ("Cinema Graphite") documentato nel `PRD_UI_Style.md` (Product Requirements Document per lo stile UI)
- L'iterazione 5.2 ha prodotto documenti di decisioni architetturali (ADR) nella sottocartella `5.2/`
- L'iterazione 5.3 ha incluso un threat model e un audit XSS nella sottocartella `5.3/`
- Le iterazioni 3, 4 e 5 hanno incluso matrici RBAC e diagrammi di flusso

#### Fase 5 — Costruzione per feature

L'implementazione è avvenuta all'interno di branch Git dedicati, seguendo il GitHub Flow. Ogni feature è stata sviluppata, testata e integrata nel ramo principale prima di passare alla successiva.

### 2.4 GitHub Flow e Strategia di Branching

Il progetto ha adottato una strategia di branching basata sul **GitHub Flow**, una delle pratiche più diffuse nel moderno sviluppo software. I principi applicati sono stati:

#### Un branch principale sempre stabile

Il branch `main` ha sempre rappresentato lo stato stabile, testato e potenzialmente rilasciabile del software. Non sono mai stati aperti branch di lunga durata (come `develop` o `release`). Ogni modifica è partita da `main` ed è tornata su `main`.

#### Feature branch per ogni iterazione

Ogni iterazione (e sotto-iterazione) è stata sviluppata in un branch dedicato, con un nome descrittivo. Al termine del lavoro, il branch è stato chiuso con un merge su `main`, portando con sé:

- Il codice implementato
- I test automatici
- La documentazione aggiornata
- Un commit message descrittivo che sintetizza il lavoro svolto

```mermaid
gitGraph
    commit id: "Inizio"
    branch it-1
    checkout it-1
    commit id: "Backend API CRUD"
    checkout main
    merge it-1
    branch it-2
    checkout it-2
    commit id: "Frontend MPA"
    checkout main
    merge it-2
    branch it-2.1
    checkout it-2.1
    commit id: "Media Upload"
    checkout main
    merge it-2.1
    branch it-2.2
    checkout it-2.2
    commit id: "UI Cinema Graphite"
    checkout main
    merge it-2.2
    branch it-3
    checkout it-3
    commit id: "JWT + RBAC"
    checkout main
    merge it-3
    branch it-4
    checkout it-4
    commit id: "Multisala + Ticketing"
    checkout main
    merge it-4
    branch it-4.1
    checkout it-4.1
    commit id: "Pulizia Legacy"
    checkout main
    merge it-4.1
    branch it-5
    checkout it-5
    commit id: "Social Login + GDPR"
    checkout main
    merge it-5
    branch it-5.1
    checkout it-5.1
    commit id: "Clean URL + SEO"
    checkout main
    merge it-5.1
    branch it-5.2
    checkout it-5.2
    commit id: "API-First"
    checkout main
    merge it-5.2
    branch it-5.3
    checkout it-5.3
    commit id: "Hardening + .NET 10"
    checkout main
    merge it-5.3
    branch it-6
    checkout it-6
    commit id: "Docker + Azure ACA"
    checkout main
    merge it-6
    commit id: "v1.0 - In produzione"
```

#### Integrazione continua (CI implicito)

Pur non avendo una pipeline CI/CD formale (GitHub Actions non è stato configurato), il progetto ha praticato un'integrazione continua implicita:

- La suite di test completa veniva eseguita localmente prima di ogni merge
- La Definizione di Fatto (DoD) richiedeva esplicitamente test 100% PASS
- La copertura dei test cresceva ad ogni iterazione (da 0 a 639 test)
- I test includevano sia unit test che test di integrazione e test end-to-end

#### Conventional Commits

I messaggi di commit hanno seguito una convenzione strutturata che riflette la natura iterativa del progetto. Ogni commit importante riporta:

- Una sintesi del lavoro svolto
- I file modificati/creati
- Il numero di test passati (quando rilevante)

---

## 3. Il Ruolo dell'Intelligenza Artificiale

L'elemento più innovativo del processo di sviluppo di CineBase è stato l'utilizzo **professionale e strutturato di Agenti AI** come strumento di accelerazione dello sviluppo. Questo non è stato un uso occasionale o superficiale, ma un'integrazione metodica in ogni fase del ciclo di vita del software.

### 3.1 Architettura del flusso di lavoro AI-assistito

Il flusso di lavoro ha seguito un pattern a tre livelli:

```
┌─────────────────────────────────────────────────┐
│          PROMPT ENGINEER / SVILUPPATORE          │
│  (definisce requisiti, valida output, decide)    │
├─────────────────────────────────────────────────┤
│                    │                             │
│    Prompt narrativo con requisiti utente         │
│                    ▼                             │
│          AI PIANIFICATORE                        │
│  (analizza contesto, crea PianoDiLavoro.md)      │
│                    │                             │
│    Piano di Lavoro strutturato per fasi          │
│                    ▼                             │
│          AI SVILUPPATORE (Agente)                │
│  (implementa codice, scrive test, documenta)      │
│                    │                             │
│    Codice, test, documentazione                  │
│                    ▼                             │
│          PROMPT ENGINEER / SVILUPPATORE          │
│  (verifica, testa, valida, itera, committa)      │
└─────────────────────────────────────────────────┘
```

### 3.2 Fase 1: Il Prompt come requisito utente

Il processo iniziava con un **prompt dettagliato** che descriveva i bisogni funzionali e non funzionali dell'iterazione successiva. Questi prompt, conservati in [`docs/project/prompt_log/`](../project/prompt_log/), fungevano da **User Stories** o **Epic** e seguivano un formato che mescolava narrazione descrittiva e specifiche tecniche.

L'evoluzione dello stile dei prompt mostra una crescente sofisticazione:

| Iterazione | Stile del prompt | Caratteristiche |
|---|---|---|
| IT 1 | Specifica tecnica pura | Elenco di entità, relazioni, stack tecnologico. Nessuna user story |
| IT 2 | Contesto + specifica | Riepilogo stato corrente + direttiva + specifiche di cartelle e componenti |
| IT 3 | Narrativo con RBAC | Premessa "leggi lo stato attuale", requisiti di ruolo, regole di reindirizzamento |
| IT 4 | Narrativa UX molto lunga | Specifiche UX dettagliate (tipo UCI), marcatori "Importante:", vincoli tecnici |
| IT 5 | Bullet-point + valutazione | Lista puntata di feature, richiesta di valutazione opzioni di sicurezza |
| IT 6 | Obiettivo bipartito + riferimento | Setup locale containerizzato + deploy cloud, riferimento a progetto esterno |

La tendenza mostra prompt sempre più ricchi di contesto, con più riferimenti allo stato corrente del progetto e richieste di granularità crescente nel piano risultante.

### 3.3 Fase 2: L'AI Pianificatore

Un'AI con capacità di ragionamento avanzato analizzava il prompt, leggeva lo stato corrente del progetto (changelog, status, codice esistente) e produceva un **Piano di Lavoro** (`PianoDiLavoro.md`) strutturato in fasi.

Il Piano di Lavoro fungeva da:
- **Analisi dei requisiti**: traduzione del prompt in specifiche tecniche verificabili
- **Progettazione**: scomposizione in fasi implementative con dipendenze
- **Stima**: ogni fase con attività, file da creare/modificare, test da scrivere
- **Criteri di accettazione**: condizioni oggettive di completamento per ogni fase

La qualità di questi piani è documentata nella loro complessità crescente:

- Il piano dell'iterazione 1 è relativamente compatto (~11 sezioni)
- Il piano dell'iterazione 4 è molto esteso (13 fasi principali + 2 sotto-fasi, centinaia di righe)
- Il piano dell'iterazione 6 supera le 2000 righe con 13+ fasi, ognuna con test specifici

### 3.4 Fase 3: L'AI Sviluppatore (Agente)

Il Piano di Lavoro veniva poi affidato a un **Agente AI specializzato nel coding**. L'agente:

1. Leggeva il Piano di Lavoro per comprendere gli obiettivi della fase
2. Esplorava il codebase esistente per comprendere convenzioni, pattern architetturali, stile
3. Implementava il codice necessario (backend, frontend, test)
4. Eseguiva la suite di test per verificare la non regressione
5. Correggeva eventuali bug scoperti dai test
6. Aggiornava la documentazione di progetto (changelog, status)

Questo approccio ha permesso di mantenere una **velocità di sviluppo elevata** pur preservando la qualità, grazie al feedback immediato dei test automatici.

### 3.5 Fase 4: Validazione umana

Il ruolo dello sviluppatore umano non è stato sostituito, ma **elevato**: da esecutore di codice a **supervisore e validatore**. Le responsabilità umane includevano:

- Definire i requisiti di alto livello (i prompt)
- Validare i Piani di Lavoro prodotti dall'AI pianificatore
- Revisionare il codice prodotto dall'agente (correttezza, stile, sicurezza)
- Eseguire test manuali sui flussi critici
- Prendere decisioni architetturali strategiche
- Gestire il versionamento e i merge

Questo modello di collaborazione uomo-AI rappresenta un esempio concreto di come l'intelligenza artificiale possa fungere da **acceleratore di produttività** in un contesto di sviluppo software professionale, senza sostituire il giudizio e la responsabilità umana.

---

## 4. Le Iterazioni in Dettaglio

### 4.1 Iterazione 1 — Backend API (FilmAPI)

**Piano di Lavoro**: [`docs/project/dev_iteration/1/PianoLavoro.md`](../project/dev_iteration/1/PianoLavoro.md)  
**Prompt**: [`docs/project/prompt_log/prompt_it_1.txt`](../project/prompt_log/prompt_it_1.txt)

**Obiettivo**: Costruire lo scheletro funzionante (Walking Skeleton) del backend.

L'iterazione 1 ha prodotto un'API RESTful completa con ASP.NET Core Minimal API, Entity Framework Core e database MariaDB. Le entità iniziali erano `Regista`, `Film`, `Cinema` e `Proiezione`, con operazioni CRUD complete.

**Pratiche metodologiche applicate**:
- **Walking Skeleton**: minima API funzionante su cui costruire
- **Separation of Concerns**: MapGroup per organizzare gli endpoint
- **DTO pattern**: separazione tra modello di dominio e modello di trasferimento
- **Test-Driven Development**: test di unità e integrazione creati contestualmente al codice

**Definition of Done**: API funzionante con Swagger, CRUD testabile, migrazione EF Core applicata.

### 4.2 Iterazione 2 — Frontend MPA

**Piano di Lavoro**: [`docs/project/dev_iteration/2/PianoLavoro.md`](../project/dev_iteration/2/PianoLavoro.md)  
**Prompt**: [`docs/project/prompt_log/prompt_it_2.txt`](../project/prompt_log/prompt_it_2.txt)

**Obiettivo**: Creare un'interfaccia utente multi-pagina (MPA) in HTML, CSS e JavaScript vanilla.

L'iterazione 2 ha introdotto il progetto `CineBase.Web`, un'applicazione ASP.NET Core che serve file statici. Sono state create 6 pagine HTML con moduli JavaScript, componenti riutilizzabili (navbar, footer), sistema di notifiche toast, e client API via Fetch.

**Pratiche metodologiche applicate**:
- **Component-Based Architecture**: navbar e footer come componenti riutilizzabili
- **Separation of Concerns**: ogni pagina ha il proprio modulo JS
- **Design System**: palette colori, tipografia, classi di utilità coerenti
- **Mock-driven development**: design iniziale basato su mock HTML generati con Stitch

**Definition of Done**: 6 pagine funzionanti, CRUD via API, navbar dinamica, design responsive.

#### 4.2.1 Sotto-iterazione 2.1 — Media Upload

**Piano di Lavoro**: [`docs/project/dev_iteration/2.1/PianoLavoro.md`](../project/dev_iteration/2.1/PianoLavoro.md)

Aggiunta la funzionalità di upload delle copertine dei film (`POST /media/covers`) con validazione MIME, limite dimensione, e aggiornamento del frontend. Il trailer rimane un URL esterno (YouTube/Vimeo). **4 fasi** con test di integrazione.

#### 4.2.2 Sotto-iterazione 2.2 — UI "Cinema Graphite"

**Piano di Lavoro**: [`docs/project/dev_iteration/2.2/PianoDiLavoro.md`](../project/dev_iteration/2.2/PianoDiLavoro.md)

Ridisegno completo dell'interfaccia utente basato sul design system "Cinema Graphite" generato con Stitch. **Principio chiave**: nessuna modifica alla logica funzionale (JavaScript), solo CSS e classi HTML. Introdotto il tema duale chiaro/scuro con toggle. **7 fasi** con 71 test PASS.

**Pratiche metodologiche applicate**:
- **Design System**: token CSS personalizzati, palette "Cinema Graphite"
- **Progressive Enhancement**: glassmorphism, ombre ambientali, ghost inputs
- **Separation of Concerns**: CSS e JS rigorosamente separati

### 4.3 Iterazione 3 — Sicurezza, Autenticazione e RBAC

**Piano di Lavoro**: [`docs/project/dev_iteration/3/PianoDiLavoro.md`](../project/dev_iteration/3/PianoDiLavoro.md)  
**Prompt**: [`docs/project/prompt_log/prompt_it_3.txt`](../project/prompt_log/prompt_it_3.txt)

**Obiettivo**: Proteggere il backend e completare il flusso di autenticazione end-to-end.

L'iterazione 3 ha introdotto JWT con access token (15 min) e refresh token (7 giorni), RBAC con quattro ruoli (`Admin`, `PowerUser`, `User`, anonimo), protezione delle pagine frontend con redirect automatici, e categorie film con relazione many-to-many. **11 fasi**, 103 test PASS.

**Pratiche metodologiche applicate**:
- **Security by Design**: autenticazione e autorizzazione progettate prima dell'implementazione
- **Principio del minimo privilegio**: ogni ruolo ha accesso solo alle risorse necessarie
- **Defense in Depth**: JWT + refresh token + protezione route frontend + CORS
- **BCrypt** per hashing password, **HS256** per firma JWT

**Matrice RBAC** (documentata nel Piano di Lavoro):

| Ruolo | Valore | Accesso |
|---|---|---|
| Admin | 2 | CRUD completo, gestione utenti/ruoli, backoffice totale |
| PowerUser | 1 | CRUD Film/Show/Registi/Categorie, READ Cinema, no gestione utenti |
| User | 0 | Programmazione, profilo, prenotazioni, no area admin |
| Anonimo | — | Solo lettura pagine pubbliche |

### 4.4 Iterazione 4 — Multisala, Ticketing e Pagamenti

**Piano di Lavoro**: [`docs/project/dev_iteration/4/PianoDiLavoro.md`](../project/dev_iteration/4/PianoDiLavoro.md)  
**Prompt**: [`docs/project/prompt_log/prompt_it_4.txt`](../project/prompt_log/prompt_it_4.txt)

**Obiettivo**: Trasformare CineBase da semplice catalogo film a piattaforma operativa di gestione cinema multisala.

Questa è stata l'iterazione più corposa. Ha introdotto un nuovo modello di dominio (`Sala`, `SalaPosto`, `Show`, `ShowPostoStato`, `Ordine`, `Biglietto`, `MovimentoCredito`), un flusso di acquisto completo (selezione posti → hold temporizzato → pagamento → biglietti PDF), integrazione con Stripe per pagamenti reali, credito interno, validazione biglietti all'ingresso, e dashboard amministrativa. **13 fasi principali + 2 sotto-fasi**, 231 test PASS.

**Pratiche metodologiche applicate**:
- **Domain-Driven Design (DDD)**: nuovo dominio modellato attorno a concetti di business (Show, Ordine, Biglietto)
- **Event Sourcing implicito**: `MovimentoCredito` come audit log di tutti i movimenti
- **Strategia anti race-condition**: `ShowPostoStato` con vincolo UNIQUE e cleanup asincrono
- **Idempotenza**: chiave di idempotenza su ordini e pagamenti, webhook Stripe replay-safe
- **Pricing lato server**: il frontend non calcola mai il totale finale

#### 4.4.1 Sotto-iterazione 4.1 — Pulizia Legacy

**Piano di Lavoro**: [`docs/project/dev_iteration/4.1/PianoDiLavoro.md`](../project/dev_iteration/4.1/PianoDiLavoro.md)

Rimozione completa del dominio legacy `Proiezione`/`Prenotazione`, sostituito dal nuovo dominio `Show`/`Ordine`/`Biglietto`. **11 fasi** di verifica rigorosa con grep, migrazione EF Core dedicata, pulizia di backend, frontend, seeder e test. 198 test PASS, 0 FAIL, 0 SKIP.

**Pratiche metodologiche applicate**:
- **Technical Debt Management**: debito tecnico identificato e risolto in un'iterazione dedicata
- **Rimozione pulita**: non commentato, non deprecato — rimosso completamente e verificato

### 4.5 Iterazione 5 — Identità, Social Login, CinemaStaff e GDPR

**Piano di Lavoro**: [`docs/project/dev_iteration/5/PianoDiLavoro.md`](../project/dev_iteration/5/PianoDiLavoro.md)  
**Prompt**: [`docs/project/prompt_log/prompt_it_5.txt`](../project/prompt_log/prompt_it_5.txt)

**Obiettivo**: Consolidare la gestione dell'identità con social login, gestione credenziali, ruolo CinemaStaff e conformità GDPR.

L'iterazione 5 ha introdotto login con Google e Microsoft (OAuth 2.0 + OIDC + PKCE), cambio e recupero password, ruolo `CinemaStaff` con permessi scoped per cinema, gestione utenti amministrativa, GDPR (esportazione dati, cancellazione con anonimizzazione, disabilitazione account). **8 fasi principali + 4 sotto-fasi**, 398 test PASS.

**Pratiche metodologiche applicate**:
- **OAuth 2.0 con PKCE**: flusso sicuro per applicazioni single-page
- **Difesa anti-enumerazione**: risposte generiche ("Se l'email esiste...") per forgot password
- **Token monouso**: `AccountActionToken` con consumo singolo e scadenza
- **Anonimizzazione selettiva**: dati personali rimossi, dati transazionali conservati (obblighi fiscali 10 anni)
- **Auth Version**: invalidazione massiva dei token dopo cambio password/ruolo
- **Least Privilege**: `CinemaStaff` limitato ai soli cinema assegnati con permessi granulari

#### 4.5.1 Sotto-iterazione 5.1 — Clean URL e SEO

**Piano di Lavoro**: [`docs/project/dev_iteration/5.1/PianoDiLavoro.md`](../project/dev_iteration/5.1/PianoDiLavoro.md)

Trasformazione da URL `.html` a URL puliti (`/programmazione` invece di `/programmazione.html`), namespace `/api` per tutti gli endpoint, manifest centralizzato delle route (`routes.js`), redirect 301 da legacy URL, SEO (meta tag, Open Graph, sitemap, robots.txt). **10 fasi**, 427 test PASS.

**Pratiche metodologiche applicate**:
- **URL Design canonico**: separazione netta tra URL pagina e URL API
- **SEO tecnica**: metadata, structured data (JSON-LD), sitemap, canonical URL
- **301 redirect**: mantenimento della compatibilità con URL legacy

#### 4.5.2 Sotto-iterazione 5.2 — Architettura API-First

**Piano di Lavoro**: [`docs/project/dev_iteration/5.2/PianoDiLavoro.md`](../project/dev_iteration/5.2/PianoDiLavoro.md)

Migrazione dall'architettura ibrida hosted+proxy a un'architettura API-first pulita: frontend statico deployabile su edge, backend su origine API separata, CORS come requisito di primo livello, rimozione di tutti i layer di compatibilità e proxy. **10 fasi**, 447 test PASS.

**Pratiche metodologiche applicate**:
- **API-First Design**: il backend è l'unica fonte di verità, il frontend è un client come qualsiasi altro
- **Static-First**: il frontend può essere servito da CDN senza backend
- **Decisioni architetturali documentate (ADR)**: documenti di decisione nella sottocartella 5.2

#### 4.5.3 Sotto-iterazione 5.3 — Hardening Sicurezza, Prezzi e .NET 10

**Piano di Lavoro**: [`docs/project/dev_iteration/5.3/PianoDiLavoro.md`](../project/dev_iteration/5.3/PianoDiLavoro.md)

Hardening completo della piattaforma: riduzione superficie XSS (innerHTML → DOM API), Content Security Policy, asset self-hosted (nessuna dipendenza CDN), access token in memoria + refresh token in cookie HTTP-only, hashing dei refresh token nel database, prezzi per categoria posto (Platea/Galleria/VIP/Access), ciclo di vita film (InArrivo → InCartellone → FuoriCartellone), import da TMDB, dashboard con grafici Chart.js, migrazione .NET 9 → .NET 10. **18+ fasi**, 566 test PASS + 47 test browser audit PASS.

**Pratiche metodologiche applicate**:
- **XSS Prevention**: sostituzione sistematica di innerHTML con DOM API e textContent
- **CSP (Content Security Policy)**: header di sicurezza con direttive restrittive
- **Difesa in profondità**: token in memoria + cookie HTTP-only SameSite=Strict
- **Pricing engine**: prezzi calcolati lato server con percentuali configurabili
- **Data lifecycle**: stato film gestito con transizioni e regole di business

#### 4.5.4 Sotto-iterazione 5.4 — Ottimizzazione Performance Frontend

**Piano di Lavoro**: [`docs/project/dev_iteration/5.4/PianoDiLavoro.md`](../project/dev_iteration/5.4/PianoDiLavoro.md)

L'iterazione più piccola del progetto. Due miglioramenti mirati: caricamento non bloccante della pagina cinema (geolocalizzazione e lista cinema in parallelo invece che sequenziale, eliminando blocchi fino a 5 secondi) e descrizione espandibile nelle card cinema. **2 fasi**, nessuna modifica a route-guard o auth.

### 4.6 Iterazione 6 — Containerizzazione e Deploy su Azure ACA

**Piano di Lavoro**: [`docs/project/dev_iteration/6/PianoDiLavoro.md`](../project/dev_iteration/6/PianoDiLavoro.md)  
**Prompt**: [`docs/project/prompt_log/prompt_it_6.txt`](../project/prompt_log/prompt_it_6.txt)

**Obiettivo**: Containerizzare l'intera applicazione per ambiente di sviluppo riproducibile e deployare su Azure Container Apps in produzione.

L'iterazione finale ha prodotto Dockerfile multi-stage per tutti i componenti, un ambiente Docker Compose con 5 servizi (MariaDB, API, frontend, seeder, Mailpit), bootstrap automatico del database (migrazioni + seed), health check per readiness, e infrastruttura Azure Container Apps completa con domini `www.cinebase.it` e `api.cinebase.it`, TLS, OAuth configurato, Stripe in modalità test, SMTP Aruba. **13+ fasi**, 632 test PASS.

**Pratiche metodologiche applicate**:
- **Infrastructure as Code (IaC)**: file YAML per Container Apps, script Azure CLI
- **12-Factor App**: configurazione via variabili d'ambiente, processi stateless, porta binding, disposability
- **Self-bootstrapping**: il backend esegue `MigrateAsync()` → `SeedAsync()` all'avvio
- **Health checks**: endpoint `/api/health/ready` per readiness probe
- **Non-root container**: utente `APP_UID` in tutti i Docker runtime
- **Multi-stage builds**: separazione build/runtime per immagini minime

---

## 5. Mappatura delle Pratiche Metodologiche

### 5.1 Tabella di mappatura completa

| Pratica metodologica | Framework di riferimento | Come è stata applicata in CineBase | Evidenza |
|---|---|---|---|
| **Piano di Lavoro per fase** | Iteration Planning / Sprint Backlog | Ogni iterazione ha un `PianoDiLavoro.md` strutturato in fasi con scope, attività, criteri | [`dev_iteration/`](../project/dev_iteration/) |
| **Test passano prima di procedere** | Definition of Done (DoD) | Suite test in crescita: 0→103→208→398→447→566→632→639 | changelog, commit messages |
| **Branch chiuso sul main a fine fase** | GitHub Flow / Feature Branching | Feature branch per iterazione, merge su main, main sempre stabile | Git history |
| **Fasi separate (DB, API, UI, Sicurezza)** | Separation of Concerns / N-Tier | Iterazione 1 (DB+API), 2 (UI), 3 (Sicurezza), 4 (Business), 5 (Identità), 6 (Infra) | `PianoDiLavoro.md` per ogni iterazione |
| **Prompt narrativi con requisiti utente** | User Stories / Epics | 6 prompt conservati, da specifica tecnica a narrativa UX | [`prompt_log/`](../project/prompt_log/) |
| **Modello dati e relazioni** | Domain Modeling (FDD Fase 1) | Modello iniziale in IT1, esteso in IT3-4-5 | `PianoLavoro.md` IT1, IT3, IT4 |
| **Lista di feature** | Feature List (FDD Fase 2) | Ogni Piano elenca esplicitamente le feature | Tutti i `PianoDiLavoro.md` |
| **Pianificazione per feature** | Plan by Feature (FDD Fase 3) | Piani di Lavoro con fasi numerate, dipendenze, stime | Tutti i `PianoDiLavoro.md` |
| **Progettazione per feature** | Design by Feature (FDD Fase 4) | Design system IT2.2, ADR IT5.2, threat model IT5.3 | Sottocartelle iterazioni |
| **Costruzione per feature** | Build by Feature (FDD Fase 5) | Implementazione nei feature branch, merge su main | Git history |
| **Walking Skeleton** | Agile / Iterative | IT1: API minima funzionante | [`dev_iteration/1/`](../project/dev_iteration/1/) |
| **Refactoring continuo** | Agile / XP | IT4.1 (rimozione legacy), IT5.1 (clean URL), IT5.2 (API-first) | `PianoDiLavoro.md` IT4.1, 5.1, 5.2 |
| **Testing continuo** | Agile / XP / CI | Suite test crescente eseguita ad ogni fase | Commit messages |
| **Integrazione continua** | CI (implicito) | Test locali prima di ogni merge, DoD con 100% PASS | Definition of Done |
| **Conventional Commits** | Git best practice | Messaggi strutturati con riepilogo modifiche | Git history |
| **Documentazione vivente** | Agile | `changelog.md` e `status.md` aggiornati ad ogni iterazione | [`docs/project/`](../project/) |
| **Infrastructure as Code** | DevOps | Docker Compose, YAML Container Apps, script Azure CLI | [`dev_iteration/6/`](../project/dev_iteration/6/) |
| **12-Factor App** | Cloud-native | Config via env vars, processi stateless, health checks, porta binding | IT6 |
| **AI-Assisted Development** | Innovazione metodologica | Pianificatore AI + Agente AI + validazione umana | Tutto il progetto |

### 5.2 Diagramma di flusso del processo

```mermaid
graph TD
    A[Prompt: requisiti utente] --> B[AI Pianificatore: analizza contesto]
    B --> C[PianoDiLavoro.md: Sprint Backlog]
    C --> D[Agente AI: implementa fase]
    D --> E[Test automatici]
    E --> F{Test passano?}
    F -->|No| D
    F -->|Sì| G[Validazione umana]
    G --> H{DoD soddisfatta?}
    H -->|No| D
    H -->|Sì| I[Merge su main]
    I --> J[Aggiorna documentazione]
    J --> K[Prossima iterazione]
    K --> A

    style A fill:#D4AF37,color:#121212
    style C fill:#5c5c73,color:#fff
    style E fill:#2e7d32,color:#fff
    style I fill:#1565c0,color:#fff
```

---

## 6. La Suite di Test come Barometro di Qualità

La crescita della suite di test nel corso delle iterazioni testimonia l'aderenza al principio Agile del **testing continuo** e alla Definition of Done:

```mermaid
xychart-beta
    title "Crescita della Suite di Test"
    x-axis ["IT1", "IT3", "IT4", "IT4.1", "IT5", "IT5.1", "IT5.2", "IT5.3", "IT6"]
    y-axis "Numero di Test" 0 --> 700
    bar [0, 103, 231, 198, 398, 427, 447, 566, 639]
```

| Iterazione | Test backend | Test frontend | Totale | Note |
|---|---|---|---|---|
| IT 1 | ~20 | — | ~20 | Test iniziali su CRUD API |
| IT 3 | 103 | — | 103 | +auth, RBAC, categorie |
| IT 4 | 231 | — | 231 | +multisala, ticketing, pagamenti |
| IT 4.1 | 198 | — | 198 | Rimozione legacy, -33 test obsoleti |
| IT 5 | 398 | — | 398 | +social login, password, GDPR |
| IT 5.1 | 427 | — | 427 | +namespace /api, clean URL |
| IT 5.2 | 447 | — | 447 | +API-first, CORS |
| IT 5.3 | 566 | 47 | 613 | +hardening, prezzi, .NET 10, Playwright |
| IT 6 | 632 | 47 | 679 | +containerizzazione, Docker, Azure |
| Post-IT6 | 639 | 47 | 686 | +rate limiter tests, suite completa |

La suite include tre livelli di test:

| Livello | Tecnologia | Descrizione |
|---|---|---|
| **Unit test** | xUnit + EF Core InMemory | Logica di business dei servizi, senza pipeline ASP.NET |
| **Integration test** | xUnit + SQLite + `CustomWebApplicationFactory` | Pipeline ASP.NET completa, endpoint HTTP, DB, servizi fittizi |
| **Browser audit** | Playwright (Chromium/Edge) | Rendering frontend in browser reale, API mockate via `page.route()` |
| **E2E smoke** | Playwright (Docker) + stack reale | Stack Docker completo con richieste HTTP reali |

---

## 7. Lezioni Apprese e Considerazioni Finali

### 7.1 Punti di forza del processo

1. **Iterazioni brevi e focalizzate**: ogni iterazione aveva un perimetro chiaro e obiettivi misurabili, riducendo il rischio di scope creep
2. **Test come rete di sicurezza**: la suite di test crescente ha permesso refactoring aggressivi (IT 4.1, 5.1, 5.2) con la certezza di non introdurre regressioni
3. **Documentazione vivente**: `changelog.md` e `status.md` aggiornati ad ogni iterazione hanno mantenuto tracciabilità completa
4. **AI come acceleratore, non come sostituto**: il giudizio umano è rimasto centrale nelle decisioni architetturali e nella validazione finale
5. **Debito tecnico gestito**: iterazioni dedicate (4.1, 5.1) hanno permesso di ripulire in modo controllato
6. **Evoluzione architetturale graduale**: da monolita hosted a API-first statica in 4 iterazioni (5.1→5.2)

### 7.2 Sfide affrontate

1. **Complessità crescente dei Piani di Lavoro**: i piani sono passati da ~100 righe (IT1) a oltre 2000 righe (IT6), richiedendo capacità di analisi sempre maggiori
2. **Gestione delle dipendenze tra iterazioni**: le sotto-iterazioni (2.1, 2.2, 4.1, 5.1-5.4) richiedevano che l'iterazione padre fosse completa e stabile
3. **Testing in ambiente Docker**: l'iterazione 6 ha richiesto l'adattamento dei test a un ambiente containerizzato con servizi multipli
4. **Rate limiting e test isolati**: la migrazione a `builder.Configuration` è stata necessaria per permettere test paralleli senza interferenze

### 7.3 Metriche finali

| Metrica | Valore |
|---|---|
| Iterazioni totali | 13 (6 principali + 7 sotto-iterazioni) |
| Fasi di implementazione | 120+ (somma di tutte le fasi nei Piani di Lavoro) |
| Test automatici | 686 (639 backend + 47 frontend) |
| Commit | 80+ |
| Righe di codice | ~40.000 (backend + frontend + test + infrastruttura) |
| Ruoli utente | 4 (User, CinemaStaff, PowerUser, Admin) |
| Endpoint API | ~105 |
| Entità database | 30+ |
| Pagine frontend | 31 |
| Tecnologie utilizzate | 15+ (C#, EF Core, MariaDB, Docker, Azure, Stripe, OAuth, Playwright, Chart.js, Tailwind, etc.) |

---

## 8. Riferimenti

### Piani di Lavoro

| Iterazione | Documento |
|---|---|
| 1 — Backend API | [`docs/project/dev_iteration/1/PianoLavoro.md`](../project/dev_iteration/1/PianoLavoro.md) |
| 2 — Frontend MPA | [`docs/project/dev_iteration/2/PianoLavoro.md`](../project/dev_iteration/2/PianoLavoro.md) |
| 2.1 — Media Upload | [`docs/project/dev_iteration/2.1/PianoLavoro.md`](../project/dev_iteration/2.1/PianoLavoro.md) |
| 2.2 — UI Cinema Graphite | [`docs/project/dev_iteration/2.2/PianoDiLavoro.md`](../project/dev_iteration/2.2/PianoDiLavoro.md) |
| 3 — Sicurezza e RBAC | [`docs/project/dev_iteration/3/PianoDiLavoro.md`](../project/dev_iteration/3/PianoDiLavoro.md) |
| 4 — Multisala e Ticketing | [`docs/project/dev_iteration/4/PianoDiLavoro.md`](../project/dev_iteration/4/PianoDiLavoro.md) |
| 4.1 — Pulizia Legacy | [`docs/project/dev_iteration/4.1/PianoDiLavoro.md`](../project/dev_iteration/4.1/PianoDiLavoro.md) |
| 5 — Social Login e GDPR | [`docs/project/dev_iteration/5/PianoDiLavoro.md`](../project/dev_iteration/5/PianoDiLavoro.md) |
| 5.1 — Clean URL e SEO | [`docs/project/dev_iteration/5.1/PianoDiLavoro.md`](../project/dev_iteration/5.1/PianoDiLavoro.md) |
| 5.2 — API-First | [`docs/project/dev_iteration/5.2/PianoDiLavoro.md`](../project/dev_iteration/5.2/PianoDiLavoro.md) |
| 5.3 — Hardening e .NET 10 | [`docs/project/dev_iteration/5.3/PianoDiLavoro.md`](../project/dev_iteration/5.3/PianoDiLavoro.md) |
| 5.4 — Performance Frontend | [`docs/project/dev_iteration/5.4/PianoDiLavoro.md`](../project/dev_iteration/5.4/PianoDiLavoro.md) |
| 6 — Container e Cloud | [`docs/project/dev_iteration/6/PianoDiLavoro.md`](../project/dev_iteration/6/PianoDiLavoro.md) |

### Prompt originali

| Iterazione | Prompt |
|---|---|
| IT 1 | [`docs/project/prompt_log/prompt_it_1.txt`](../project/prompt_log/prompt_it_1.txt) |
| IT 2 | [`docs/project/prompt_log/prompt_it_2.txt`](../project/prompt_log/prompt_it_2.txt) |
| IT 3 | [`docs/project/prompt_log/prompt_it_3.txt`](../project/prompt_log/prompt_it_3.txt) |
| IT 4 | [`docs/project/prompt_log/prompt_it_4.txt`](../project/prompt_log/prompt_it_4.txt) |
| IT 5 | [`docs/project/prompt_log/prompt_it_5.txt`](../project/prompt_log/prompt_it_5.txt) |
| IT 6 | [`docs/project/prompt_log/prompt_it_6.txt`](../project/prompt_log/prompt_it_6.txt) |

### Documentazione di progetto

| Documento | Percorso |
|---|---|
| Changelog | [`docs/project/changelog.md`](../project/changelog.md) |
| Status | [`docs/project/status.md`](../project/status.md) |
| Documentazione tecnica | [`docs/dev_notes/`](../dev_notes/) |
| Manuali utente | [`docs/user_manuals/`](../user_manuals/) |
