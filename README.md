# CineBase — Piattaforma di Ticketing Cinematografico

Laboratorio didattico per progettare, sviluppare e governare un'applicazione web full-stack con agenti AI, workflow Man-in-the-Loop e metodologia Iterativo-Incrementale.

[![.NET 10](https://img.shields.io/badge/.NET%2010-ASP.NET%20Core-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
[![MariaDB](https://img.shields.io/badge/MariaDB-10.11-003545?logo=mariadb&logoColor=white)](https://mariadb.org/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)](https://www.docker.com/)
[![Azure](https://img.shields.io/badge/Azure-Container%20Apps-0078D4?logo=microsoftazure&logoColor=white)](https://azure.microsoft.com/products/container-apps/)
[![Stripe](https://img.shields.io/badge/Stripe-Checkout-635BFF?logo=stripe&logoColor=white)](https://stripe.com/)
[![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-3.4-06B6D4?logo=tailwindcss&logoColor=white)](https://tailwindcss.com/)
[![Workflow](https://img.shields.io/badge/metodo-Iterativo--Incrementale%20%7C%20FDD%20%7C%20Man--in--the--Loop-0F766E)](docs/method/processo-di-sviluppo.md)
[![Test](https://img.shields.io/badge/test-639%20backend%20%2B%20~160%20frontend%20PASS-2e7d32)](docs/dev_notes/tests.md)
[![Docs](https://img.shields.io/badge/docs-specifiche%20%7C%20piani%20%7C%20manuali%20%7C%20metodo-7C3AED)](docs/)
[![AI Agents](https://img.shields.io/badge/AI%20Agents-pianificatore%20%2B%20sviluppatore-111827)](docs/method/processo-di-sviluppo.md)
[![Production](https://img.shields.io/badge/production-www.cinebase.it-0F766E)](https://www.cinebase.it)

[Panoramica](#panoramica) · [Perché Esiste](#perché-esiste) · [Workflow](#workflow) · [Funzionalità](#funzionalità) · [Documenti](#documenti) · [Valore Didattico](#valore-didattico) · [Avvio Rapido](#avvio-rapido) · [Struttura](#struttura) · [License](#-license)

---

## Panoramica

CineBase è un progetto didattico realizzato presso l'**Istituto Alessandro Greppi di Monticello Brianza** (corso di Informatica) come laboratorio di programmazione automatica assistita da agenti AI. L'obiettivo non è solo produrre un'applicazione funzionante, ma **mostrare come usare agenti AI senza perdere il controllo** su analisi, pianificazione, review, testing e documentazione.

La piattaforma implementa un sistema completo di ticketing per cinema multisala: catalogo film, programmazione, selezione posti, acquisto biglietti (Stripe + credito interno), validazione ingressi, dashboard amministrativa e gestione utenti con RBAC a quattro ruoli.

È in produzione su [www.cinebase.it](https://www.cinebase.it)

| Area | Contenuto | Link |
|---|---|---|
| **Prodotto** | Architettura, componenti, stack tecnologico, topologie di deploy | [`docs/dev_notes/architecture.md`](docs/dev_notes/architecture.md) |
| **Pianificazione** | Piani di lavoro iterativi (13 iterazioni), changelog, status | [`docs/project/dev_iteration/`](docs/project/dev_iteration/) |
| **Prompt Log** | Prompt originali usati per generare i Piani di Lavoro via AI | [`docs/project/prompt_log/`](docs/project/prompt_log/) |
| **Metodo** | Processo di sviluppo: Iterativo-Incrementale, Agile, FDD, GitHub Flow, ruolo AI | [`docs/method/processo-di-sviluppo.md`](docs/method/processo-di-sviluppo.md) |
| **Manuali Utente** | Manuali per utente standard, CinemaStaff, Admin/PowerUser | [`docs/user_manuals/`](docs/user_manuals/) |
| **Test** | Tipologie di test, harness, comandi per backend e frontend (639 backend + ~160 frontend) | [`docs/dev_notes/tests.md`](docs/dev_notes/tests.md) |
| **Note Tecniche** | Documentazione sintetica per sviluppatori (backend, DB, frontend, auth, Docker, deploy) | [`docs/dev_notes/`](docs/dev_notes/) |

---

## Perché Esiste

Nel contesto didattico del progetto, l'AI non viene trattata come un generatore automatico di codice già pronto. Viene usata come **collaboratore all'interno di un processo controllato**, dove lo studente mantiene piena responsabilità su ogni decisione.

Questo repository dimostra come:

- Trasformare un'idea applicativa in un **Piano di Lavoro strutturato** e verificabile
- Suddividere lo sviluppo in **iterazioni brevi** con scope, attività e criteri di accettazione chiari
- Usare **prompt ingegnerizzati** come surrogato di User Stories ed Epiche
- Delegare a un **Agente AI** l'implementazione meccanica, mantenendo allo studente le decisioni architetturali, la review e la validazione finale
- Applicare **metodologie software reali** (Agile, FDD, GitHub Flow) in un progetto concreto, non simulato
- Costruire una **suite di test crescente** (da 0 a 639 test backend xUnit + ~160 test frontend Playwright) come rete di sicurezza per refactoring e iterazioni successive
- Produrre **documentazione vivente** aggiornata a ogni iterazione (changelog, status, piani di lavoro, manualistica utente)
- Portare l'applicazione fino al **deploy in produzione** su cloud Azure con domini reali, TLS, autenticazione OAuth e pagamenti Stripe

---

## Workflow

Il progetto segue un ciclo operativo a cinque fasi, ispirato al modello **Man-in-the-Loop** e governato dal [`PianoDiLavoro.md`](docs/project/dev_iteration/1/PianoLavoro.md) di ogni iterazione:

```mermaid
flowchart LR
    subgraph Planning["1. Pianificazione"]
        Prompt["Prompt ingegnerizzato<br/>(User Story / Epic)"]
        Analisi["AI Pianificatore<br/>analizza contesto"]
        Piano["PianoDiLavoro.md<br/>(Sprint Backlog)"]
        Prompt --> Analisi --> Piano
    end

    subgraph Build["2. Sviluppo"]
        Agente["Agente AI<br/>implementa codice"]
        Test["Test automatici<br/>(xUnit + Playwright)"]
        Agente --> Test
    end

    subgraph Review["3. Review"]
        Umana["Validazione umana<br/>codice, stile, sicurezza"]
    end

    subgraph Docs["4. Documentazione"]
        Aggiorna["changelog.md<br/>status.md<br/>manuali"]
    end

    subgraph Git["5. Git"]
        Merge["Merge su main<br/>branch chiuso"]
    end

    Planning --> Build
    Build --> Review
    Review --> Docs
    Docs --> Git
    Git -->|"iterazione successiva"| Planning
```

### Le cinque fasi in dettaglio

1. **Pianificazione** — Un prompt narrativo descrive requisiti funzionali e non funzionali dal punto di vista dell'utente. Un AI Pianificatore analizza il contesto (codice esistente, changelog, status) e produce un `PianoDiLavoro.md` strutturato in fasi numerate, con attività, file da creare/modificare, test da scrivere e criteri di accettazione.

2. **Sviluppo** — Il Piano di Lavoro viene affidato a un Agente AI specializzato nel coding. L'agente esplora il codebase, implementa le modifiche, scrive i test, esegue la suite e corregge eventuali regressioni in ciclo chiuso.

3. **Review** — Lo studente revisiona il codice prodotto: correttezza funzionale, aderenza allo stile del progetto, sicurezza, performance. Le decisioni architetturali strategiche rimangono sempre in capo allo studente.

4. **Documentazione** — A iterazione completata, changelog e status del progetto vengono aggiornati. La documentazione tecnica e la manualistica utente evolvono insieme al codice.

5. **Git** — Il branch dell'iterazione viene mergiato su `main`, che rappresenta sempre lo stato stabile e testato del software.

### Definition of Done

Un'iterazione si considera completata solo quando:

- Tutti i test automatici passano (639 backend xUnit + ~160 frontend Playwright)
- La suite di test si espande (mai regressione nel conteggio)
- Il branch è mergiato su `main`
- La documentazione di progetto è aggiornata
- I flussi principali sono verificati manualmente

### Strategia Git

Il progetto segue **GitHub Flow** con `main` come unico branch stabile. Ogni iterazione è sviluppata in un feature branch e mergiata al termine. Non esistono branch `develop` o `release` di lunga durata. I commit usano messaggi strutturati che riepilogano modifiche, file e numero di test passanti.

---

## Funzionalità

### Per l'utente finale (senza login)

- **Home page** con carosello film in evidenza e accesso rapido alla programmazione
- **Programmazione film** con tab (In evidenza, In uscita, Tutti), ricerca, filtro per categoria, selezione cinema con geolocalizzazione
- **Scheda film** con copertina, trailer, cast, descrizione, date rail, orari raggruppati per tipo sala (2D, 3D, ISENSE, XL)
- **Lista cinema** con ricerca, ordinamento per distanza, programmazione giornaliera
- **Pagine legali** (Privacy, Cookie, Termini e Condizioni)

### Per l'utente registrato

- **Registrazione** con email e password (con validazione forza password) o social login (Google / Microsoft)
- **Login** con JWT (access token in memoria, refresh token in cookie HTTP-only `SameSite=Strict`)
- **Recupero password** via email con anti-enumerazione
- **Cambio password** con invalidazione massiva dei token esistenti
- **Profilo personale**: dati anagrafici, sicurezza, credito, storico ordini e biglietti
- **Acquisto biglietti**: selezione posti interattiva con hold temporizzato (10 min), pagamento via Stripe Checkout, credito interno, o misto
- **Biglietti digitali**: PDF multipagina con codice a barre, invio email automatico, download dal profilo
- **GDPR**: esportazione dati personali, cancellazione account con anonimizzazione selettiva, disabilitazione account

### Per il personale di sala (CinemaStaff)

- **Validazione biglietti** all'ingresso: ricerca per codice, scansione barcode, modalità auto-click per uso con scanner
- **Ricarica credito** utenti con audit trail
- **Gestione show** per i cinema di competenza: creazione, modifica, pianificazione batch

### Per l'amministrazione (PowerUser / Admin)

- **Dashboard** con KPI, grafici ricavi (Chart.js con zoom/export), classifica top film
- **Gestione film**: CRUD, import da TMDB, upload copertine
- **Gestione registi, categorie, sale** con editor visuale del layout posti
- **Gestione show** per tutti i cinema: CRUD, pianificazione batch, **annullamento con rimborsi automatici e revisione manuale**
- **Gestione utenti** (Admin): invito, cambio ruolo, assegnazione cinema per staff, disabilitazione, esportazione GDPR
- **Rimborsi**: dashboard revisioni manuali, approvazione/rifiuto/rimborso parziale
- **Impostazioni piattaforma** (Admin): prezzi base, percentuali VIP/Access, buffer show

### Stack tecnologico

| Layer | Tecnologia |
|---|---|
| Backend | ASP.NET Core 10 Minimal API, Entity Framework Core, Pomelo MySQL |
| Database | MariaDB 10.11 |
| Frontend | HTML5, CSS3, JavaScript vanilla, Tailwind CSS 3.4 |
| Autenticazione | JWT HS256, BCrypt, OAuth 2.0 + OIDC + PKCE (Google, Microsoft) |
| Pagamenti | Stripe Checkout (hosted), credito interno, pagamento misto |
| Testing | xUnit, FluentAssertions, Moq, Playwright (Chromium/Edge) |
| Container | Docker, Docker Compose, multi-stage builds |
| Cloud | Azure Container Apps, Azure Container Registry, Azure Files |
| Monitoraggio | Health checks, readiness probe, Log Analytics |

---

## Documenti

| Documento | Scopo |
|---|---|
| [`docs/method/processo-di-sviluppo.md`](docs/method/processo-di-sviluppo.md) | Metodo completo: Iterativo-Incrementale, Agile, FDD, GitHub Flow, ruolo AI |
| [`docs/project/changelog.md`](docs/project/changelog.md) | Cronologia dettagliata di tutte le modifiche per iterazione |
| [`docs/project/status.md`](docs/project/status.md) | Stato corrente del progetto, riepilogo sessioni completate |
| [`docs/project/dev_iteration/`](docs/project/dev_iteration/) | 13 Piani di Lavoro (IT1 → IT6 con sotto-iterazioni) |
| [`docs/project/prompt_log/`](docs/project/prompt_log/) | 6 prompt originali usati per generare i Piani di Lavoro |
| [`docs/dev_notes/architecture.md`](docs/dev_notes/architecture.md) | Architettura generale: componenti, diagrammi, stack |
| [`docs/dev_notes/backend.md`](docs/dev_notes/backend.md) | Backend: Program.cs, servizi, endpoint, autenticazione, rate limiting |
| [`docs/dev_notes/database.md`](docs/dev_notes/database.md) | Modello dati, entità, relazioni, seeding |
| [`docs/dev_notes/frontend.md`](docs/dev_notes/frontend.md) | Frontend: pagine, moduli JS, componenti, routing |
| [`docs/dev_notes/authentication.md`](docs/dev_notes/authentication.md) | Flussi di autenticazione: JWT, refresh, social login |
| [`docs/dev_notes/stripe-checkout.md`](docs/dev_notes/stripe-checkout.md) | Flussi di pagamento: hold, ordini, Stripe, credito |
| [`docs/dev_notes/docker.md`](docs/dev_notes/docker.md) | Containerizzazione: Dockerfile, Compose, multi-stage |
| [`docs/dev_notes/deployment-aca.md`](docs/dev_notes/deployment-aca.md) | Deploy su Azure Container Apps |
| [`docs/dev_notes/tests.md`](docs/dev_notes/tests.md) | Suite di test: tipologie, harness, comandi |
| [`docs/user_manuals/standard_user.md`](docs/user_manuals/standard_user.md) | Manuale per l'utente standard (pubblico + registrato) |
| [`docs/user_manuals/cinema_staff.md`](docs/user_manuals/cinema_staff.md) | Manuale per il personale di sala |
| [`docs/user_manuals/admin_power_user.md`](docs/user_manuals/admin_power_user.md) | Manuale per amministratori e power user |

---

## Valore Didattico

### In ambito Formazione Scuola-Lavoro (FSL)

Il progetto costituisce un **ponte concreto tra formazione scolastica e mondo professionale**. Gli studenti che lavorano su CineBase sperimentano:

| Competenza | Come viene esercitata |
|---|---|
| **Lavoro in cicli iterativi** | 13 iterazioni con scope, stima, esecuzione e verifica — lo stesso ritmo di uno Sprint aziendale |
| **Uso professionale dell'AI** | L'AI non è un sostituto ma un acceleratore: lo studente impara a delegare, verificare e integrare |
| **Code review e qualità** | 639 test backend + ~160 test frontend come rete di sicurezza; Definition of Done rigorosa; refactoring senza paura |
| **DevOps e Cloud** | Docker, Azure Container Apps, domini reali, TLS, CI implicito via test |
| **Sicurezza applicativa** | JWT, BCrypt, OAuth 2.0 PKCE, CSP, XSS prevention, RBAC, rate limiting, GDPR |
| **Documentazione professionale** | Piani di lavoro, changelog, manuali utente, documentazione tecnica — tutto in italiano corretto e strutturato |
| **Gestione del debito tecnico** | Iterazioni dedicate alla pulizia (4.1, 5.1) invece di accumulare complessità |
| ** Full-stack reale** | Non un toy project: database, API, frontend, pagamenti, container, cloud |

### In ambito Orientamento

CineBase offre agli studenti delle scuole superiori una **finestra privilegiata sulle professioni digitali**:

- **Software Developer**: esposizione all'intero stack di sviluppo — backend, frontend, database, API design, test automation
- **DevOps Engineer**: containerizzazione, orchestrazione, deploy cloud, monitoraggio, health checks
- **Product Manager / Business Analyst**: traduzione di requisiti di business in piani di lavoro, stima, prioritizzazione
- **UX/UI Designer**: design system, temi chiaro/scuro, componenti riusabili, responsive design
- **Security Specialist**: autenticazione, autorizzazione, crittografia, penetration testing (CSP, XSS), GDPR

Il progetto dimostra che **lo sviluppo software moderno è una disciplina integrata**: non basta saper scrivere codice, occorre padroneggiare metodo, strumenti, processo e comunicazione.

### Numeri del progetto

| Metrica | Valore |
|---|---|
| Iterazioni completate | 13 (6 principali + 7 sotto-iterazioni) |
| Test automatici | **~800** (639 backend xUnit + ~160 frontend Playwright) |
| Endpoint API | ~105 |
| Entità database | 30+ |
| Ruoli utente RBAC | 4 (User, CinemaStaff, PowerUser, Admin) |
| Pagine frontend | 31 |
| Fasi di implementazione totali | 120+ |
| Tecnologie utilizzate | 15+ |

---

## Avvio Rapido

### Prerequisiti

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Windows/macOS) o Docker Engine (Linux)
- [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (per sviluppo backend)
- [Node.js 22+](https://nodejs.org/) (per sviluppo frontend e test Playwright)

### Esecuzione completa con Docker

```bash
# Clona il repository
git clone https://github.com/GreppiDev/CineBase.git
cd CineBase

# Avvia lo stack completo (MariaDB, API, frontend, seeder, Mailpit)
docker compose --env-file .env.docker.example up -d --build

# L'app sarà disponibile su:
# Frontend: http://localhost:5001
# Backend:  http://localhost:5000/swagger
# Mailpit:  http://localhost:8025
```

### Sviluppo locale

```bash
# Backend
cd backend/FilmAPI
cp .env.example .env
dotnet run

# Frontend (in un altro terminale)
cd frontend/CineBase.Web
dotnet run
```

### Esecuzione test

```bash
# Tutti i test backend (639 test xUnit)
dotnet test tests/backend/FilmAPI.Tests.csproj

# Test frontend Playwright (browser installato, ~160 test)
cd frontend/CineBase.Web
npm run test:browser

# Test E2E in container Docker
docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example --profile e2e run --rm --build playwright
```

---

## Struttura del Repository

```text
.
├── backend/
│   ├── FilmAPI/                  # Backend ASP.NET Core Minimal API
│   │   ├── Data/                 # DbContext, entità, migrazioni, seeder
│   │   ├── Endpoints/            # Gruppi di endpoint per dominio
│   │   ├── Services/             # Logica di business (~30 servizi)
│   │   ├── Models/               # DTO, request/response
│   │   ├── Program.cs            # Bootstrap, middleware, rate limiter, auth
│   │   └── Dockerfile            # Multi-stage build per container
│   └── scripts/FilmApiSeeder/    # Seeder standalone per Docker
├── frontend/
│   └── CineBase.Web/             # Frontend ASP.NET Core (host statico)
│       ├── wwwroot/              # HTML, JS, CSS, asset
│       │   ├── js/               # Moduli JavaScript (auth, api, navbar, pagine)
│       │   └── css/              # Tailwind CSS compilato
│       └── Program.cs            # Host minimale, security headers
├── tests/
│   ├── backend/                  # Test xUnit (639 test backend)
│   │   ├── Unit/                 # Test di logica pura (5 classi)
│   │   └── Integration/          # Test pipeline completa (31 classi)
│   └── frontend/                 # Test Playwright (~160 test frontend)
│       ├── playwright.config.cjs # Configurazione browser
│       ├── browser-audit.spec.cjs # Suite audit con mock API
│       └── docker-compose.smoke.spec.cjs # Smoke test contro stack reale
├── docs/
│   ├── dev_notes/                # Documentazione tecnica sintetica
│   ├── method/                   # Metodologia di sviluppo
│   ├── project/                  # Changelog, status, piani di lavoro, prompt
│   ├── tutorials/                # Tutorial passo-passo
│   └── user_manuals/             # Manuali utente per tutti i ruoli
├── infra/azure/aca/              # Definizioni YAML per Azure Container Apps
├── docker-compose.yml            # Stack di sviluppo
├── docker-compose.e2e.yml        # Override per test E2E
└── .env.docker.example           # Variabili d'ambiente per Docker
```

---

## Come Leggere

Percorso consigliato per comprendere il progetto:

1. **[`docs/method/processo-di-sviluppo.md`](docs/method/processo-di-sviluppo.md)** — Il metodo: come è stato costruito, perché, con quali pratiche
2. **[`docs/project/changelog.md`](docs/project/changelog.md)** — La cronologia completa per vedere l'evoluzione
3. **[`docs/project/dev_iteration/`](docs/project/dev_iteration/)** — I Piani di Lavoro originali di ogni iterazione
4. **[`docs/project/prompt_log/`](docs/project/prompt_log/)** — I prompt che hanno generato i Piani di Lavoro
5. **[`docs/dev_notes/architecture.md`](docs/dev_notes/architecture.md)** — L'architettura del prodotto
6. **[`docs/dev_notes/tests.md`](docs/dev_notes/tests.md)** — La strategia di test
7. **[`docs/user_manuals/`](docs/user_manuals/)** — I manuali per gli utenti finali

---

## Riferimenti

- [Azure Container Apps documentation](https://learn.microsoft.com/azure/container-apps/)
- [Stripe Checkout documentation](https://docs.stripe.com/payments/checkout)
- [Playwright documentation](https://playwright.dev/)

---

## 🔒 License

This project is released under the **Cinebase Source Available License (CSAL) v1.0**. See [`LICENSE.txt`](LICENSE.txt) for the full text.

### ✅ Allowed Uses

- Educational use (schools, courses, training)
- Personal projects
- Academic research
- Study, modification, and experimentation

### ❌ Restricted Uses

- Commercial use of any kind
- Selling the software or derivatives
- Offering it as a SaaS or hosted service
- Running a ticketing or booking business using this software
- Integrating it into commercial platforms

### 💼 Commercial Licensing

Commercial use is **not permitted by default**.

If you are interested in:

- deploying this software in a business context
- offering ticketing services
- integrating it into a commercial product

you must obtain a separate commercial license.

📬 Contact: [github.com/malafronte](https://github.com/malafronte)  
🌐 Demo: [www.cinebase.it](https://www.cinebase.it/)

### ⚠️ Important Note

This is a **source-available license**, not an OSI-approved open source license,
because it restricts commercial usage.

---

*CineBase è un progetto didattico. Non è un prodotto commerciale. Il suo valore risiede nel processo, nella documentazione e nella metodologia che dimostra.*
