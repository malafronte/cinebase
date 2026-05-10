# Tutorial completo: compliance GDPR in CineBase

- **Autore:** OpenCode
- **Progetto di riferimento:** CineBase
- **Ambito:** GDPR, ePrivacy, ruoli privacy, misure software, stato implementativo e completamento della FASE 7.4

> **Nota documentale**: i riferimenti a titolare del trattamento, ufficio privacy, DPO/RPD e responsabili esterni riportati in questo tutorial sono esempi documentali placeholder. Prima del rilascio reale devono essere sostituiti con i soggetti effettivi.

---

## Indice

1. [Obiettivo del tutorial](#1-obiettivo-del-tutorial)
2. [Perché la compliance GDPR non coincide con un solo documento](#2-perché-la-compliance-gdpr-non-coincide-con-un-solo-documento)
3. [Figure di riferimento e responsabilità](#3-figure-di-riferimento-e-responsabilità)
4. [Perimetro di funzionamento di CineBase](#4-perimetro-di-funzionamento-di-cinebase)
5. [Principi GDPR tradotti in requisiti software](#5-principi-gdpr-tradotti-in-requisiti-software)
6. [Stato attuale di CineBase: ciò che è già stato implementato](#6-stato-attuale-di-cinebase-ciò-che-è-già-stato-implementato)
7. [Cosa resta da implementare in CineBase](#7-cosa-resta-da-implementare-in-cinebase)
8. [Azioni tecniche da intraprendere sulla piattaforma](#8-azioni-tecniche-da-intraprendere-sulla-piattaforma)
9. [Flussi operativi con diagrammi Mermaid](#9-flussi-operativi-con-diagrammi-mermaid)
10. [Separazione tra obblighi software e obblighi organizzativi](#10-separazione-tra-obblighi-software-e-obblighi-organizzativi)
11. [Checklist tecnica di conformità per CineBase](#11-checklist-tecnica-di-conformità-per-cinebase)
12. [Glossario essenziale](#12-glossario-essenziale)
13. [Domande di ripasso e discussione](#13-domande-di-ripasso-e-discussione)
14. [Conclusione](#14-conclusione)

---

## 1. Obiettivo del tutorial

Questo tutorial ha lo scopo di spiegare in modo organico che cosa significhi rendere una piattaforma web come CineBase coerente con il GDPR.

L'obiettivo didattico è triplice:

1. chiarire le figure giuridiche di riferimento e distinguerle dai ruoli applicativi della piattaforma;
2. descrivere il perimetro tecnico di CineBase, i dati trattati e i punti in cui la privacy deve essere gestita in modo esplicito;
3. separare con precisione ciò che è già stato implementato da ciò che deve ancora essere completato, soprattutto nella FASE 7.4 dedicata alla compliance web.

Il documento è scritto in terza persona, con tono tutoriale e con attenzione alla precisione terminologica, perché è pensato come materiale di studio e di riferimento tecnico.

---

## 2. Perché la compliance GDPR non coincide con un solo documento

Una piattaforma non diventa conforme al GDPR soltanto perché pubblica una privacy policy.

La conformità reale nasce dall'integrazione di quattro livelli diversi:

| Livello | Contenuto tipico | Esempio in CineBase |
| --- | --- | --- |
| **Software applicativo** | autenticazione, autorizzazione, export dati, cancellazione, log, minimizzazione, schermate di consenso | endpoint auth, anonimizzazione account, route guard, gestione ruoli |
| **Documentazione pubblica** | privacy policy, cookie policy, termini e condizioni, contatti privacy | `privacy.html`, `cookie.html`, `termini-condizioni.html` |
| **Organizzazione interna** | procedure DSAR, gestione incidenti, formazione, politica retention, gestione accessi | processi del titolare del trattamento |
| **Contrattualistica e governance** | nomine a responsabile, sub-responsabili, registro trattamenti, DPO se necessario | accordi con hosting, provider email, gateway di pagamento |

Per CineBase questo significa che il software può supportare molto bene la conformità, ma non può esaurire da solo tutti gli adempimenti normativi.

---

## 3. Figure di riferimento e responsabilità

## 3.1 Ruoli applicativi e figure GDPR non coincidono

Uno degli errori concettuali più comuni consiste nel confondere i ruoli applicativi della piattaforma con le figure giuridiche del GDPR.

In CineBase esistono ruoli applicativi come:

- `User`
- `CinemaStaff`
- `PowerUser`
- `Admin`

Questi ruoli servono a controllare cosa può fare un account dentro il software, ma **non** identificano automaticamente una figura giuridica del GDPR.

Esempio chiave:

- il ruolo applicativo `Admin` è un profilo con privilegi elevati nella piattaforma;
- il **titolare del trattamento** è il soggetto che decide finalità e mezzi del trattamento;
- un utente `Admin` della piattaforma può operare come **persona autorizzata** dal titolare, ma non coincide per definizione con il titolare.

## 3.2 Tabella delle figure principali

| Figura | Definizione sintetica | Traduzione nel contesto CineBase |
| --- | --- | --- |
| **Interessato** | persona fisica cui si riferiscono i dati personali | cliente registrato, staff con account, amministratore con account nominativo |
| **Titolare del trattamento** | soggetto che determina finalità e mezzi del trattamento | `CineBase S.r.l.` (placeholder documentale) |
| **Responsabile del trattamento** | soggetto esterno che tratta dati per conto del titolare | provider hosting, provider email, gateway di pagamento, eventuali identity provider o fornitori esterni secondo il modello reale di deploy |
| **Sub-responsabile** | soggetto incaricato dal responsabile per una parte del trattamento | eventuali fornitori infrastrutturali del responsabile principale |
| **Persona autorizzata al trattamento** | persona interna o incaricata che opera sotto l'autorità del titolare o del responsabile | operatore backoffice, amministratore applicativo, addetto supporto |
| **Amministratore di sistema** | figura tecnica con accesso a sistemi, log e infrastruttura | ruolo organizzativo, non coincidente automaticamente con `Admin` applicativo |
| **DPO / RPD** | responsabile della protezione dei dati, se richiesto | figura eventuale, da mostrare solo se formalmente nominata |
| **Garante per la protezione dei dati personali** | autorità di controllo | riferimento esterno da indicare nelle informative |

## 3.3 Placeholder documentali coerenti con il progetto

Il seguente set di riferimenti può essere usato come base documentale tecnica finché i dati reali non sono disponibili:

| Ambito | Placeholder documentale |
| --- | --- |
| Titolare del trattamento | `CineBase S.r.l.` |
| Sede | `Via delle Arti 25, 20121 Milano (MI), Italia` |
| Email privacy | `privacy@cinebase.example` |
| PEC | `cinebase@pec.example` |
| Referente diritti interessato | `Dott.ssa Martina Rinaldi` |
| Email diritti | `diritti@cinebase.example` |
| DPO / RPD | `Avv. Luca Ferri` |
| Email DPO | `dpo@cinebase.example` |

## 3.4 Diagramma delle relazioni tra figure

```mermaid
flowchart TD
    Interessato[Interessato]
    Titolare[Titolare del trattamento]
    Responsabile[Responsabile del trattamento]
    SubResponsabile[Sub-responsabile]
    Autorizzati[Persone autorizzate]
    DPO[DPO / RPD]
    Garante[Garante Privacy]

    Interessato -->|esercita i diritti verso| Titolare
    Titolare -->|nomina o contrattualizza| Responsabile
    Responsabile -->|può usare| SubResponsabile
    Titolare -->|autorizza| Autorizzati
    Titolare -->|può nominare| DPO
    DPO -->|sorveglia e supporta| Titolare
    Interessato -->|può presentare reclamo a| Garante
```

---

## 4. Perimetro di funzionamento di CineBase

## 4.1 Architettura generale

CineBase è composta da frontend web, backend API, database e integrazioni esterne. Il perimetro privacy va quindi analizzato come un sistema distribuito, non come una singola pagina HTML.

```mermaid
flowchart LR
    Utente[Utente / Interessato]
    Frontend[Frontend CineBase\nHTML CSS JS]
    Backend[Backend FilmAPI\nMinimal API ASP.NET]
    DB[(Database CineBase)]
    Email[Provider email transazionale]
    Stripe[Stripe]
    Google[Google Identity]
    Microsoft[Microsoft Identity]
    CDN[CDN / Font / Media esterni]
    Geo[Geolocalizzazione browser]

    Utente --> Frontend
    Frontend --> Backend
    Backend --> DB
    Backend --> Email
    Frontend -. avvio social login .-> Google
    Frontend -. avvio social login .-> Microsoft
    Frontend -. pagamento su azione utente .-> Stripe
    Frontend -. risorse di presentazione .-> CDN
    Frontend -. posizione su opt-in .-> Geo
```

## 4.2 Aree di trattamento dati rilevanti

| Area | Dati trattati | Perché è rilevante per il GDPR |
| --- | --- | --- |
| Account e profilo | nome, cognome, email, telefono, ruolo, preferenze | dati identificativi e di contatto |
| Credenziali e sicurezza | password hash, refresh token, device id, audit log | integrità, riservatezza, accountability |
| Login social | identificatori provider, email di login, tenant/provider id | coinvolge terze parti e linking account |
| Ordini e biglietti | acquisti, cronologia, titoli d'accesso | dati personali legati a transazioni |
| Credito piattaforma | movimenti credito, operatore, cinema | storico economico e tracciabilità |
| Email transazionali | invio reset password, inviti, cancellazione account, ticket | coinvolgimento di provider esterni |
| Geolocalizzazione | coordinate browser usate per ordinare i cinema | dato personale potenzialmente sensibile al contesto |
| Browser storage | `localStorage`, preferenze, token | tecnologie assimilate ai cookie lato trasparenza |
| Risorse esterne di presentazione | font remoti, CDN, immagini remote | traffico verso terzi anche senza analytics |

## 4.3 Distinzione tra integrazioni user-triggered e passive

Dal punto di vista privacy è utile distinguere due famiglie di integrazioni:

| Tipo | Esempi CineBase | Conseguenza pratica |
| --- | --- | --- |
| **User-triggered** | `Stripe`, login `Google`, login `Microsoft`, geolocalizzazione corretta a opt-in | l'utente attiva consapevolmente il flusso |
| **Passive / automatiche** | `Google Fonts`, `cdnjs`, `Tailwind CDN`, `Unsplash`, `localStorage` tecnico/funzionale | richiedono trasparenza documentale immediata e wording prudente |

---

## 5. Principi GDPR tradotti in requisiti software

I principi del GDPR non sono concetti astratti: in una piattaforma si trasformano in decisioni tecniche concrete.

| Principio | Significato | Traduzione pratica in CineBase |
| --- | --- | --- |
| **Liceità, correttezza, trasparenza** | il trattamento deve essere comprensibile e fondato su una base giuridica | informative pubbliche, testi chiari, contatti privacy, spiegazione delle integrazioni esterne |
| **Limitazione della finalità** | i dati vanno usati per scopi determinati | separazione tra dati account, pagamento, audit, geolocalizzazione |
| **Minimizzazione** | raccogliere solo quanto necessario | niente analytics o marketing in FASE 7.4; geolocalizzazione solo se richiesta |
| **Esattezza** | i dati devono poter essere aggiornati | profilo utente modificabile, stato account coerente |
| **Limitazione della conservazione** | i dati non vanno tenuti indefinitamente senza motivo | anonimizzazione selettiva, retention distinta per transazioni e account |
| **Integrità e riservatezza** | i dati devono essere protetti | password hash, token temporanei hashati, revoca sessioni, route guard, audit |
| **Accountability** | il titolare deve poter dimostrare le scelte effettuate | audit log, versionamento documenti legali, tracciamento delle accettazioni |
| **Privacy by design / by default** | la privacy va progettata dall'inizio | social login limitato a `User`, minimizzazione su staff, geolocalizzazione opt-in, export e cancellazione integrati |

---

## 6. Stato attuale di CineBase: ciò che è già stato implementato

## 6.1 Quadro di riferimento

Secondo `docs/project/status.md` aggiornato al `2026-05-10`, CineBase ha già completato le fasi `1-7.3` dell'Iterazione 5. La parte più direttamente legata al GDPR è la `FASE 7.1`, integrata poi dalla `FASE 7.2` e supportata dalle fasi precedenti di sicurezza account.

## 6.2 Funzionalità già presenti con impatto privacy

| Ambito | Stato | Valore ai fini GDPR |
| --- | --- | --- |
| Cambio password e recupero password | **Implementato** | rafforza la sicurezza del trattamento |
| Audit sicurezza account | **Implementato** | supporta accountability e tracciabilità |
| Social login limitato a `User` | **Implementato** | riduce il rischio di accesso improprio a ruoli elevati |
| Export dati personali | **Implementato** | supporta il diritto alla portabilità |
| Cancellazione account con doppia conferma email | **Implementato** | supporta il diritto alla cancellazione |
| Anonimizzazione selettiva con conservazione delle transazioni | **Implementato** | bilancia diritto alla cancellazione e obblighi fiscali/contabili |
| Admin delete/export/disable/enable | **Implementato** | consente gestione amministrativa governata |
| Integrazione `CinemaStaff` con anonimizzazione e revoca assegnazioni | **Implementato** | evita che un account operativo resti attivo dopo cancellazione/disabilitazione |
| Hardening frontend pagine protette | **Implementato** | migliora confidenzialità e riduce esposizione non necessaria |

## 6.3 Endpoint già presenti e rilevanti per la compliance

| Endpoint | Stato | Significato privacy |
| --- | --- | --- |
| `POST /auth/change-password` | implementato | sicurezza credenziali |
| `POST /auth/forgot-password` | implementato | recupero credenziali con anti-enumerazione |
| `POST /auth/reset-password` | implementato | ripristino sicuro dell'accesso |
| `GET /auth/security/me` | implementato | trasparenza sullo stato sicurezza |
| `POST /auth/me/export` | implementato | portabilità dati |
| `POST /auth/me/delete/request` | implementato | avvio cancellazione account |
| `POST /auth/me/delete/confirm` | implementato | conferma cancellazione via token |
| `DELETE /admin/utenti/{id}` | implementato | anonimizzazione amministrativa |
| `POST /admin/utenti/{id}/export` | implementato | export amministrativo |
| `POST /admin/utenti/{id}/disable` | implementato | limitazione del trattamento lato admin |
| `POST /admin/utenti/{id}/enable` | implementato | riabilitazione account lato admin |

## 6.4 Dettagli chiave già realizzati nella FASE 7.1

La FASE 7.1 ha introdotto una scelta architetturale importante: invece di cancellare fisicamente l'utente, CineBase mantiene il record `User` e lo anonimizza quando esistono ordini, biglietti o movimenti credito che devono restare per ragioni fiscali o contabili.

Gli elementi già implementati sono i seguenti:

- `AccountDeletionService` con export, richiesta cancellazione, conferma cancellazione, anonimizzazione e gestione admin;
- campo `AnonymizedAtUtc` su `User`;
- enum `DeleteAccount` in `AccountActionTokenPurpose`;
- revoca refresh token e blocco login per account anonimizzati;
- cancellazione fisica dei login esterni associati per evitare conflitti in caso di futura ri-registrazione social;
- revoca delle assegnazioni operative `CinemaStaff` durante la cancellazione/anonimizzazione;
- colonna stato in `utenti.html` e pagina `conferma-cancellazione.html`.

## 6.5 Diagramma del flusso già implementato di cancellazione account

```mermaid
sequenceDiagram
    participant U as Utente autenticato
    participant F as Frontend CineBase
    participant B as Backend FilmAPI
    participant DB as Database
    participant M as Servizio Email

    U->>F: Richiede cancellazione account
    F->>B: POST /auth/me/delete/request
    B->>DB: Crea token DeleteAccount
    B->>M: Invia email di conferma
    M-->>U: Link a conferma-cancellazione.html
    U->>F: Apre il link ricevuto
    F->>B: POST /auth/me/delete/confirm
    B->>DB: Anonimizza utente, revoca sessioni,
    B->>DB: preserva ordini, biglietti e credito
    B-->>F: Conferma completamento
    F-->>U: Logout e messaggio finale
```

## 6.6 Limite attuale del perimetro già coperto

Nonostante la FASE 7.1 sia sostanziale, essa non esaurisce la compliance web. Restano ancora aperte le aree di trasparenza lato sito:

- pagine legali pubbliche mancanti;
- cookie policy e inventario `localStorage` mancanti;
- geolocalizzazione ancora richiesta in background;
- nessuna presa visione versionata di privacy e termini in registrazione/social login/checkout;
- footer con link legali placeholder;
- assenza di un notice leggero che descriva l'uso di risorse esterne di presentazione.

---

## 7. Cosa resta da implementare in CineBase

## 7.1 Obiettivo della FASE 7.4

La FASE 7.4 non serve a rifare ciò che la FASE 7.1 ha già fatto. Serve invece a completare il **livello web e documentale** della conformità.

Il modello scelto per CineBase è un modello intermedio e pragmatico:

- nessuna CMP completa in questa fase;
- nessun obbligo di rimuovere subito `Google Fonts`, `Tailwind CDN`, `cdnjs` o `Unsplash`;
- obbligo di documentare tali risorse e di introdurre un notice leggero;
- obbligo di rendere la geolocalizzazione esplicitamente opt-in;
- obbligo di aggiungere documenti legali pubblici e presa visione versionata dove serve.

## 7.2 Inventario browser storage da documentare

| Chiave `localStorage` | Finalità | Categoria |
| --- | --- | --- |
| `cb_access_token` | autenticazione applicativa | tecnica strettamente necessaria |
| `cb_refresh_token` | rinnovo sessione applicativa | tecnica strettamente necessaria |
| `cb_user` | cache profilo utente | tecnica/funzionale |
| `cb_device_id` | correlazione sessione/dispositivo | tecnica di sicurezza |
| `cb_selected_cinema` | preferenza cinema | funzionale |
| `cinebase-theme` | preferenza tema chiaro/scuro | funzionale |
| `cb_validation_mode` | modalità operativa di validazione biglietti | funzionale operativa |
| `cb_validation_cinema` | cinema operativo selezionato dallo staff | funzionale operativa |
| `cb_cookie_notice_dismissed` | persistenza del notice leggero | tecnica/funzionale pianificata |

## 7.3 Gap residui principali

| Gap | Perché è importante | Azione richiesta |
| --- | --- | --- |
| `privacy.html` assente | manca trasparenza ex artt. 13-14 GDPR | creare pagina pubblica e linkarla ovunque necessario |
| `cookie.html` assente | manca informativa su `localStorage` e tecnologie assimilate | creare pagina con inventario chiavi e risorse esterne |
| `termini-condizioni.html` assente | manca il livello contrattuale/condizioni d'uso e vendita | creare pagina pubblica |
| Footer con link `#` | le informazioni legali non sono raggiungibili | aggiornare footer e pagine auth/checkout |
| Geolocalizzazione in background | il prompt browser compare senza una scelta esplicita | passare a pulsante `Usa la mia posizione` |
| Registrazione senza presa visione documenti | manca tracciabilità minima | aggiungere checkbox e persistence versionata |
| Social login senza gate legale | un nuovo account può nascere senza presa visione | aggiungere interstitial o completamento guidato |
| Checkout senza presa visione | manca legame con termini di vendita e privacy | aggiungere box legale e checkbox |
| Risorse esterne passive non documentate | la piattaforma comunica con terzi di presentazione | dichiararle in privacy/cookie policy e nel notice leggero |
| Self-service limitazione non completo | lato utente la limitazione non è ancora un flusso pieno | documentare il canale privacy e valutare un completamento futuro |

## 7.4 Cosa non è richiesto nella FASE 7.4

Per evitare equivoci, la FASE 7.4 **non richiede**:

- una CMP enterprise con consenso granulare per categoria;
- il blocco preventivo di tutte le risorse esterne oggi usate per la presentazione del sito;
- la migrazione del modello auth da `localStorage` a cookie HttpOnly;
- l'introduzione di analytics, marketing, pixel o reCAPTCHA;
- il self-hosting immediato di font, asset e dipendenze CDN.

---

## 8. Azioni tecniche da intraprendere sulla piattaforma

## 8.1 Frontend pubblico e documentale

| Area | File / componente | Azione |
| --- | --- | --- |
| Privacy policy | `privacy.html` | creare pagina con finalità, basi giuridiche, destinatari, retention, diritti e contatti |
| Cookie policy | `cookie.html` | documentare cookie HTTP eventuali, `localStorage`, notice leggero e risorse esterne |
| Termini e condizioni | `termini-condizioni.html` | descrivere uso della piattaforma e condizioni di vendita biglietti |
| Footer landing | `components/footer-landing.html` | sostituire i link placeholder con link reali |
| Login / registrazione | `login.html`, `registrazione.html` | aggiungere collegamenti ai documenti legali |
| Profilo | `profilo.html`, `profilo.js` | collegare l'area privacy ai documenti pubblici e ai flussi self-service già presenti |
| Notice leggero | nuovo componente o snippet comune | mostrare testo sintetico su tecnologie tecniche/funzionali e risorse esterne |

## 8.2 Frontend auth e checkout

| Area | File / componente | Azione |
| --- | --- | --- |
| Registrazione locale | `registrazione.html`, `js/pages/registrazione.js` | aggiungere checkbox obbligatorie su privacy e termini |
| Social login | `social-login-complete.html` oppure nuova `accettazione-documenti-legali.html` | bloccare il completamento del primo accesso finché i documenti non vengono accettati |
| Checkout | `pagamento.html`, `js/pages/pagamento.js` | aggiungere box legale, link ai documenti e checkbox prima del submit |
| Utenti esistenti | interstitial post-login | riallineare chi non ha ancora accettato la versione corrente dei documenti |

## 8.3 Geolocalizzazione e minimizzazione

| Area | File / componente | Azione |
| --- | --- | --- |
| Programmazione | `js/pages/programmazione.js` | rimuovere richiesta automatica di posizione e aggiungere CTA esplicita |
| Scheda film | `js/pages/scheda-film.js` | stesso allineamento |
| I miei cinema | `js/pages/my-cinemas.js` | stesso allineamento |

Le coordinate non devono essere persistite in `localStorage`. Il dato può restare in memoria per la sola sessione di pagina.

## 8.4 Backend e configurazione

| Area | File / componente | Azione |
| --- | --- | --- |
| Acceptance documenti legali | `User.cs` + migration | aggiungere timestamp e versione di privacy/termini |
| Registrazione locale | `AuthService.cs`, DTO auth | rifiutare registrazioni senza acceptance valida |
| Social login | `ExternalAuthService.cs` | imporre acceptance per nuovi utenti o utenti non allineati |
| Endpoint dedicato | `AuthEndpoints.cs` | aggiungere endpoint di accettazione documenti se necessario |
| Config versioni | `Program.cs` o endpoint config | esporre `PRIVACY_POLICY_VERSION`, `TERMS_CONDITIONS_VERSION`, `COOKIE_POLICY_VERSION` |
| Audit | `UserSecurityAuditLog` / servizio audit | registrare acceptance documenti e acceptance checkout |

## 8.5 Configurazione legale centralizzata

Per evitare testi incoerenti in pagine diverse, i riferimenti documentali dovrebbero stare in una sola source of truth, ad esempio:

- `js/legal-config.js`
- oppure `GET /config/legal`

Il vantaggio didattico e tecnico è chiaro: il documento legale non diventa un insieme di stringhe duplicate sparse nel frontend.

---

## 9. Flussi operativi con diagrammi Mermaid

## 9.1 Flusso target di social login con acceptance legale

```mermaid
sequenceDiagram
    participant U as Utente
    participant F as Frontend CineBase
    participant B as Backend FilmAPI
    participant P as Provider OAuth/OIDC
    participant DB as Database

    U->>F: Clic su login Google o Microsoft
    F->>B: Avvio social login
    B->>P: Redirect verso provider
    P-->>B: Callback con authorization code
    B->>DB: Valida provider e trova/crea contesto utente
    alt Utente già allineato ai documenti correnti
        B-->>F: Completa login e rilascia exchange code/token
    else Nuovo utente o acceptance mancante
        B-->>F: Reindirizza alla schermata di acceptance legale
        F-->>U: Mostra privacy e termini con checkbox obbligatorie
        U->>F: Conferma la presa visione
        F->>B: Salva versioni e timestamp documenti
        B->>DB: Registra acceptance e audit
        B-->>F: Completa emissione token applicativi
    end
```

## 9.2 Flusso target del checkout con presa visione legale

```mermaid
sequenceDiagram
    participant U as Utente autenticato
    participant F as Frontend CineBase
    participant B as Backend FilmAPI
    participant S as Stripe
    participant DB as Database

    U->>F: Apre pagamento.html
    F-->>U: Mostra riepilogo ordine + box legale
    U->>F: Conferma checkbox su termini di vendita e privacy
    F->>B: Richiede avvio pagamento
    B->>DB: Registra acceptance checkout in audit
    B-->>F: Restituisce sessione di pagamento
    F->>S: Redirect verso Stripe su azione dell'utente
    S-->>B: Webhook / stato pagamento
    B->>DB: Aggiorna ordine e stato economico
```

## 9.3 Mappa concettuale: già fatto vs da fare

```mermaid
flowchart TB
    A[Già implementato] --> A1[Export dati]
    A --> A2[Cancellazione account]
    A --> A3[Anonimizzazione selettiva]
    A --> A4[Disable / Enable lato admin]
    A --> A5[Audit sicurezza]
    A --> A6[Hardening auth e ruoli]

    B[Da completare in 7.4] --> B1[Privacy policy pubblica]
    B --> B2[Cookie policy con localStorage]
    B --> B3[Termini e condizioni]
    B --> B4[Notice leggero su risorse esterne]
    B --> B5[Geolocalizzazione opt-in]
    B --> B6[Acceptance versionata registrazione/social/checkout]
```

---

## 10. Separazione tra obblighi software e obblighi organizzativi

Una piattaforma può essere progettata bene senza per questo sostituire il lavoro del titolare del trattamento.

| Ambito | Copribile dal software | Richiede organizzazione / governance |
| --- | --- | --- |
| Privacy policy pubblica | sì, come pagina e versioning | sì, per validazione del testo finale |
| Cookie policy / `localStorage` | sì | sì, per scelta giuridica finale sul wording |
| Export dati | sì | sì, per procedura interna DSAR |
| Cancellazione / anonimizzazione | sì | sì, per politica di retention e gestione richieste |
| Audit log | sì | sì, per gestione incidenti e controlli interni |
| DPO / RPD | sì, come esposizione documentale | sì, per nomina formale se necessaria |
| Responsabili esterni | sì, come documentazione nella privacy policy | sì, per contratti e nomine a responsabile |
| Registro dei trattamenti | no | sì |
| DPIA / valutazione d'impatto | no | sì |
| Formazione del personale | no | sì |

Questa distinzione è essenziale per evitare una conclusione errata: una piattaforma può essere molto avanzata sul piano tecnico e avere comunque bisogno di adempimenti organizzativi aggiuntivi.

---

## 11. Checklist tecnica di conformità per CineBase

| Voce | Stato attuale | Nota |
| --- | --- | --- |
| Export dati personali | **Fatto** | `POST /auth/me/export` |
| Cancellazione account con doppia conferma email | **Fatto** | `POST /auth/me/delete/request` + `confirm` |
| Anonimizzazione selettiva con conservazione transazioni | **Fatto** | strategia adottata in FASE 7.1 |
| Admin delete/export/disable/enable | **Fatto** | area admin utenti |
| Revoca assegnazioni `CinemaStaff` in anonimizzazione | **Fatto** | integrazione FASE 7.2 |
| Privacy policy pubblica | **Da fare** | FASE 7.4 |
| Cookie policy con `localStorage` | **Da fare** | FASE 7.4 |
| Termini e condizioni pubblici | **Da fare** | FASE 7.4 |
| Notice leggero su risorse esterne | **Da fare** | FASE 7.4 |
| Geolocalizzazione solo opt-in | **Da fare** | FASE 7.4 |
| Acceptance versionata in registrazione | **Da fare** | FASE 7.4 |
| Acceptance versionata nel social login | **Da fare** | FASE 7.4 |
| Acceptance prima del checkout | **Da fare** | FASE 7.4 |
| Self-service limitazione pieno lato utente | **Parziale / da chiarire** | oggi esiste soprattutto lato admin |
| CMP completo | **Non richiesto in 7.4** | non necessario nel modello scelto |
| Self-hosting immediato di font/CDN/media | **Non bloccante** | hardening futuro consigliato |

---

## 12. Glossario essenziale

| Termine | Significato |
| --- | --- |
| **GDPR** | regolamento europeo sulla protezione dei dati personali |
| **Interessato** | persona fisica cui si riferiscono i dati |
| **Titolare del trattamento** | soggetto che decide finalità e mezzi del trattamento |
| **Responsabile del trattamento** | soggetto che tratta dati per conto del titolare |
| **DPO / RPD** | figura di controllo e supporto sulla protezione dati, quando richiesta |
| **DSAR** | richiesta di esercizio dei diritti dell'interessato |
| **Anonimizzazione** | trasformazione dei dati in modo da non rendere più identificabile la persona |
| **Pseudonimizzazione** | sostituzione parziale di identificatori, ma con possibilità di re-identificazione controllata |
| **Cookie** | piccolo dato salvato dal browser e inviato al server |
| **Tecnologie assimilate** | strumenti lato browser con funzione simile ai cookie, come `localStorage` |
| **CMP** | Consent Management Platform, sistema strutturato di gestione del consenso |
| **Privacy by design** | progettazione del sistema con la privacy incorporata fin dall'inizio |

---

## 13. Domande di ripasso e discussione

1. Perché il ruolo applicativo `Admin` non coincide automaticamente con il titolare del trattamento?
2. Per quale motivo l'export dati e la cancellazione account non bastano, da soli, a dichiarare una piattaforma conforme al GDPR?
3. In che modo `localStorage` entra nel perimetro di trasparenza, pur non essendo un cookie HTTP classico?
4. Perché la geolocalizzazione richiesta in background è meno corretta, sul piano privacy, rispetto alla geolocalizzazione attivata da un pulsante esplicito?
5. Qual è la differenza tra risorsa esterna di presentazione e integrazione user-triggered come `Stripe` o social login?
6. Perché la FASE 7.4 di CineBase non richiede una CMP completa, pur introducendo comunque una `cookie.html` e un notice leggero?
7. Quali parti della compliance restano necessariamente fuori dal software e devono essere presidiate a livello organizzativo?

---

## 14. Conclusione

Il caso CineBase mostra bene un principio fondamentale: la compliance GDPR in una piattaforma non è un singolo bottone né un singolo documento, ma un insieme coordinato di scelte architetturali, funzionalità applicative, informative pubbliche e processi organizzativi.

Nel progetto sono già presenti elementi molto importanti:

- sicurezza credenziali;
- audit log;
- portabilità dati;
- cancellazione account con conferma email;
- anonimizzazione selettiva;
- gestione amministrativa di disable/enable e delete/export;
- protezione dei ruoli operativi e riduzione dello scope applicativo.

La FASE 7.4 serve a completare il livello di trasparenza web che ancora manca:

- pagine legali pubbliche;
- documentazione di `localStorage` e risorse esterne;
- geolocalizzazione opt-in;
- acceptance versionata di privacy e termini nei punti davvero sensibili del ciclo utente.

Da un punto di vista didattico, CineBase diventa così un esempio molto utile di distinzione tra:

- **sicurezza applicativa**;
- **trasparenza documentale**;
- **gestione dei diritti dell'interessato**;
- **obblighi organizzativi del titolare**.

Questa distinzione è il nucleo della comprensione corretta della compliance GDPR in un sistema software reale.
