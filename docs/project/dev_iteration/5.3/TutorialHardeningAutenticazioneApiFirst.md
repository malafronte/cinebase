# Tutorial: Hardening dell'Autenticazione Web in CineBase - Iterazione 5.3

Autore: OpenCode  
Data: 2026-05-20, aggiornato 2026-05-28

## Indice

1. [Obiettivo del tutorial](#1-obiettivo-del-tutorial)
2. [Punto di partenza: come funziona oggi CineBase](#2-punto-di-partenza-come-funziona-oggi-cinebase)
3. [Perché l'hardening è necessario ora](#3-perché-lhardening-è-necessario-ora)
4. [Obiettivi di sicurezza della 5.3](#4-obiettivi-di-sicurezza-della-53)
5. [Architettura target di sicurezza](#5-architettura-target-di-sicurezza)
6. [Strategia di lavoro per fasi](#6-strategia-di-lavoro-per-fasi)
7. [Come cambieranno i flussi di autenticazione](#7-come-cambieranno-i-flussi-di-autenticazione)
8. [Topologie di deploy: produzione e preview](#8-topologie-di-deploy-produzione-e-preview)
9. [Controlli trasversali di hardening](#9-controlli-trasversali-di-hardening)
10. [Che cosa non fare](#10-che-cosa-non-fare)
11. [Criteri di completamento della 5.3](#11-criteri-di-completamento-della-53)
12. [Conclusione](#12-conclusione)
13. [Glossario essenziale](#13-glossario-essenziale)

---

## 1. Obiettivo del tutorial

Questo tutorial spiega in modo operativo come verrà eseguito l'hardening della sicurezza in CineBase durante una ipotetica iterazione 5.3.

L'obiettivo non è implementare subito il codice, ma chiarire:

1. quali problemi di sicurezza esistono oggi;
2. quale assetto finale si vuole raggiungere;
3. perché il lavoro è suddiviso in fasi;
4. come mantenere la coerenza con l'architettura 5.2 `API-first` e `static-first`;
5. quali diagrammi di flusso aiutano a capire login, refresh, logout, XSS, cookie e topologie di deploy.

---

## 2. Punto di partenza: come funziona oggi CineBase

Al termine della 5.2 l'architettura canonica del progetto è:

- frontend statico o static-first;
- browser che carica pagine e asset dal frontend;
- browser che chiama direttamente il backend sulle API canoniche `/api/*`;
- topologia opzionale `edge-rewrite` per preview o casi infrastrutturali specifici.

Sul piano auth, il comportamento attuale è:

- login e registrazione su `/api/auth/*`, ma con semantica diversa tra accesso e attivazione account;
- il login locale continua a restituire [`access token`](#gl-access-token) e [`refresh token`](#gl-refresh-token) nel body JSON;
- la registrazione locale crea invece un account non verificato, invia un link di attivazione via email e non apre subito una sessione autenticata;
- il frontend salva i token in `localStorage` dopo login/refresh, non più dopo la registrazione;
- richieste protette con header `Authorization: Bearer <accessToken>`;
- refresh automatico quando l'access token scade.

### 2.1 Nota aggiornata sul flusso locale

Il progetto ora richiede già la verifica email per i nuovi account locali:

1. `POST /api/auth/register` crea l'utente in stato pending e invia una mail di attivazione;
2. la pagina pubblica `/account/verifica-email` consuma il token monouso;
3. `POST /api/auth/login` emette i token solo dopo password valida e `EmailVerifiedAtUtc` valorizzata.

Questo passo riduce il rischio di attivazione immediata di account locali con email non confermata anche prima della futura migrazione completa del refresh token verso cookie `HttpOnly`.

### 2.1 Diagramma dell'assetto attuale

```mermaid
flowchart LR
    B[Browser] --> F[Frontend statico]
    B --> API[Backend API]

    subgraph BrowserState[Stato nel browser]
        JS[auth.js / api.js / route-guard.js]
        LS[localStorage\naccess token\nrefresh token\nuser\ndeviceId]
    end

    JS --> LS
    JS -->|Authorization: Bearer| API

    XSS[XSS riuscito] --> JS
    XSS --> LS
```

Questo modello è semplice e didatticamente chiaro, ma ha un punto debole centrale: se uno script malevolo riesce a eseguire codice nel browser, può leggere i token.

---

## 3. Perché l'hardening è necessario ora

Nel tutorial di autenticazione il modello con token in `localStorage` veniva descritto come accettabile in un contesto didattico solo con adeguata protezione software.

La review 5.3 ha però mostrato che oggi esistono contemporaneamente:

- token leggibili da JavaScript;
- più punti di rendering HTML non sufficientemente protetti;
- assenza di [`CSP`](#gl-csp) e [`security headers`](#gl-security-headers) robusti;
- presenza di script terzi eseguiti nel contesto dell'app;
- fallback deboli lato backend su segreti e logging.

### 3.1 Catena di rischio attuale

```mermaid
flowchart TD
    A[Dati non sanificati o errore HTMLizzato] --> B[XSS nel browser]
    B --> C[Lettura token da localStorage]
    C --> D[Esfiltrazione access token]
    C --> E[Esfiltrazione refresh token]
    E --> F[Takeover sessione prolungato]
```

Il punto importante è che qui il problema non è solo `localStorage` in astratto.

Il problema è la combinazione:

- token persistenti accessibili a JS;
- superficie XSS concreta;
- assenza di difese browser aggiuntive.

---

## 4. Obiettivi di sicurezza della 5.3

La 5.3 dovrebbe perseguire questi obiettivi.

## 4.1 Obiettivi principali

1. ridurre drasticamente il rischio di furto token lato browser;
2. abbassare in modo reale la superficie XSS;
3. introdurre security headers coerenti su tutte le topologie supportate;
4. eliminare i punti deboli backend più evidenti su segreti, log e refresh token;
5. farlo senza cambiare la direzione architetturale della 5.2.

## 4.2 Non obiettivi

La 5.3 non dovrebbe:

- reintrodurre il proxy applicativo di `frontend/CineBase.Web` come target di prodotto;
- migrare a sessione server-side classica solo per motivi di sicurezza percepita;
- introdurre un BFF se non c'è un bisogno funzionale reale;
- complicare il runtime con eccezioni non documentate tra produzione e preview.

---

## 5. Architettura target di sicurezza

L'assetto target consigliato è quello descritto nel tutorial auth, paragrafo `5.6.3.1`:

- [`access token`](#gl-access-token) tenuto solo in memoria JavaScript;
- [`refresh token`](#gl-refresh-token) tenuto in [`cookie HttpOnly`](#gl-httponly-cookie);
- refresh silenzioso al bootstrap della pagina;
- rotazione del refresh token già esistente mantenuta;
- nessun ritorno a sessione server-side come modello principale.

### 5.1 Diagramma dell'assetto target

```mermaid
flowchart LR
    B[Browser] --> F[Frontend statico]
    B --> API[Backend API]

    subgraph BrowserState[Stato nel browser hardenizzato]
        JS[auth.js / api.js / route-guard.js]
        MEM[Memoria JS\naccess token]
        CK[Cookie HttpOnly Secure\nrefresh token]
    end

    JS --> MEM
    JS -->|Authorization: Bearer| API
    API -->|Set-Cookie refresh token| CK
    CK -.inviato automaticamente solo quando serve.-> API

    XSS[XSS riuscito] --> JS
    XSS -.non legge.-> CK
    XSS -.non trova token persistenti.-> MEM
```

### 5.2 Che cosa migliora davvero

Con questo schema:

- il refresh token non è più leggibile da JavaScript;
- l'access token non è più persistito in `localStorage`;
- un reload pulisce l'access token dalla memoria;
- un [`XSS`](#gl-xss) non può più rubare in modo banale una sessione completa e persistente.

### 5.3 Che cosa non migliora da solo

Questo schema non elimina da solo tutti i rischi.

Se esiste un XSS attivo nella pagina, lo script malevolo può ancora:

- invocare funzioni dell'app mentre la pagina è aperta;
- cliccare flussi logici per conto dell'utente;
- alterare il DOM e mostrare UI ingannevoli.

Per questo il lavoro sulla superficie XSS resta prioritario.

### 5.4 Diagramma del rischio residuo dopo la migrazione auth

```mermaid
flowchart TD
    A[XSS nel browser] --> B[Può agire nella pagina corrente]
    A -.non legge.-> C[Refresh token HttpOnly]
    A -.non persiste dopo reload.-> D[Access token solo in memoria]
    B --> E[Serve comunque hardening DOM + CSP]
```

---

## 6. Strategia di lavoro per fasi

La 5.3 proposta è divisa in cinque fasi operative più una fase iniziale di chiusura requisiti.

### 6.1 Roadmap complessiva

```mermaid
flowchart LR
    F0[FASE 0\nThreat model\nTopologie e domini] --> F1[FASE 1\nRiduzione XSS\ne sink DOM]
    F1 --> F2[FASE 2\nSecurity headers\nCSP e asset terzi]
    F1 --> F3[FASE 3\nHardening backend\nsegreti, log, token]
    F2 --> F4[FASE 4\nMigrazione auth\nmemoria + cookie HttpOnly]
    F3 --> F4
    F4 --> F5[FASE 5\nTest, smoke\nchecklist finale]
```

### 6.2 Perché questa sequenza

L'ordine è intenzionale.

Se si facesse subito la migrazione a cookie `HttpOnly` ma si lasciassero invariati:

- sink XSS grossolani;
- script inline;
- assenza di header;
- segreti deboli lato backend;

si otterrebbe un miglioramento utile, ma non una base davvero difendibile.

L'idea corretta è invece:

1. togliere prima i problemi strutturali più semplici e più pericolosi;
2. solo dopo spostare la sessione su un modello più robusto.

---

## 6.3 FASE 0 - Chiusura threat model e vincoli di topologia

## Scopo

Prima di toccare il codice va deciso in quali topologie il nuovo modello auth dovrà funzionare.

## Decisioni da fissare

- dominio frontend di produzione;
- dominio backend di produzione;
- conferma che produzione usi sottodomini dello stesso sito, per esempio `app.cinebase.example` e `api.cinebase.example`;
- regola per i preview che devono esercitare il login: preferibilmente `edge-rewrite`;
- regola per sviluppo locale: HTTPS sì/no e con quali eccezioni.

## Perché è importante

La scelta [`SameSite`](#gl-samesite) `=Strict` o `=Lax` dipende dal concetto di `site`, non solo di `origin`.

Se frontend e backend sono due sottodomini dello stesso sito:

- i CORS restano necessari perché l'origine è diversa;
- ma il cookie può comunque restare in un contesto `same-site`, che è l'opzione più pulita.

Se invece il frontend gira su domini preview eterogenei:

- il modello cookie si complica;
- conviene usare `edge-rewrite` sui preview auth-sensitive.

### 6.3.1 Diagramma delle decisioni iniziali

```mermaid
flowchart TD
    A[Definizione dominio frontend] --> B{Frontend e backend\nsono same-site?}
    B -- Sì --> C[Cookie HttpOnly con SameSite rigoroso\nstrada pulita]
    B -- No --> D[Preferire preview edge-rewrite\no custom preview domains]
```

---

## 6.4 FASE 1 - Riduzione superficie XSS e rimozione sink DOM pericolosi

## Scopo

Questa è la fase più importante prima della migrazione auth.

Bisogna ridurre il numero di punti in cui dati backend, errori o input utente finiscono nel DOM come HTML.

## Tipi di intervento attesi

- sostituire `innerHTML` con rendering via `textContent` o `createElement` dove possibile;
- introdurre escaping centralizzato e affidabile dove il markup dinamico è inevitabile;
- eliminare injection via `insertAdjacentHTML` nei toast globali;
- ridurre concatenazioni HTML nel backoffice;
- rimuovere `onclick="..."` generati dinamicamente;
- evitare l'esecuzione di script inline nei componenti caricati con `template-loader.js`.

## File che saranno tipicamente coinvolti

- `frontend/CineBase.Web/wwwroot/js/utils.js`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js`
- altre pagine che oggi renderizzano stringhe HTML con dati backend.

### 6.4.1 Diagramma della bonifica DOM

```mermaid
flowchart LR
    Dati[Dati backend / input / messaggi errore] --> Sink1[innerHTML]
    Dati --> Sink2[insertAdjacentHTML]
    Dati --> Sink3[onclick inline]

    Sink1 --> XSS[XSS]
    Sink2 --> XSS
    Sink3 --> XSS

    Dati --> Safe1[textContent]
    Dati --> Safe2[createElement]
    Dati --> Safe3[escaping centralizzato]
```

### 6.4.2 Risultato atteso

Alla fine di questa fase la probabilità di [`stored XSS`](#gl-stored-xss) e [`DOM XSS`](#gl-dom-xss) deve essere significativamente più bassa, soprattutto nelle superfici pubbliche e account.

---

## 6.5 FASE 2 - Security headers, CSP e dipendenze terze

## Scopo

Dopo avere ridotto i sink principali, il browser deve iniziare a difendersi anche tramite policy esplicite come [`CSP`](#gl-csp) e altri [`security headers`](#gl-security-headers).

### 6.5.1 Che cosa si intende per CSP

`CSP` significa `Content Security Policy`.

È una policy di sicurezza che il server invia al browser tramite header HTTP, tipicamente `Content-Security-Policy`.

Questa policy dice al browser **quali risorse sono autorizzate** a essere caricate o eseguite dalla pagina, per esempio:

- da dove possono arrivare gli script;
- da dove possono arrivare gli stylesheet;
- da dove possono arrivare immagini, font e frame;
- se sono consentiti script inline;
- se sono consentiti `eval()`, `new Function(...)` o pattern simili.

In pratica, la CSP è una lista di regole che limita il comportamento del browser anche se qualcuno riesce a iniettare markup o script nella pagina.

### 6.5.2 Esempio concreto di CSP

Una policy semplice potrebbe assomigliare a questa:

```http
Content-Security-Policy:
  default-src 'self';
  script-src 'self';
  style-src 'self' https://fonts.googleapis.com;
  font-src 'self' https://fonts.gstatic.com;
  img-src 'self' data: https:;
  connect-src 'self' https://api.cinebase.example;
  object-src 'none';
  base-uri 'self';
  frame-ancestors 'none'
```

Il significato sintetico è:

- `default-src 'self'`: per default la pagina si fida solo della propria origine;
- `script-src 'self'`: solo gli script serviti dall'app sono eseguibili;
- `style-src` e `font-src`: gli stili e i font possono arrivare solo dalle origini autorizzate;
- `connect-src`: le chiamate `fetch`, `XHR`, WebSocket e simili possono andare solo verso backend esplicitamente ammessi;
- `object-src 'none'`: blocca plugin e oggetti embedded legacy;
- `base-uri 'self'`: impedisce manipolazioni del tag `<base>`;
- `frame-ancestors 'none'`: impedisce di embeddare il sito dentro iframe esterni, riducendo il rischio di clickjacking.

### 6.5.3 Perché la CSP aiuta contro XSS

La CSP non sostituisce la sanificazione del DOM, ma aggiunge una difesa molto importante.

Se un attaccante riesce a iniettare questo HTML:

```html
<script>alert('xss')</script>
```

e la pagina ha una CSP che permette solo `script-src 'self'`, il browser in molti casi blocca lo script inline invece di eseguirlo.

Questo significa che la CSP:

- non elimina il bug applicativo;
- ma riduce la probabilità che il bug si trasformi in esecuzione arbitraria di JavaScript.

### 6.5.4 Perché oggi CineBase non è ancora pronto a una CSP forte

Nel codice attuale ci sono ancora alcuni elementi che rendono difficile introdurre subito una CSP rigorosa:

- handler inline come `onclick="..."`;
- script inline nei componenti HTML;
- esecuzione dinamica di script nei fragment caricati dal `template-loader`;
- dipendenze da script terzi remoti come `cdn.tailwindcss.com`.

Questi pattern richiedono eccezioni nella policy, e più eccezioni si aggiungono più la CSP perde efficacia.

Per questo la 5.3 non parte dalla CSP come unico intervento: prima si riduce la superficie che costringerebbe a una policy permissiva.

### 6.5.5 Report-Only vs Enforced

Esistono due modi principali di introdurre una CSP.

**`Content-Security-Policy-Report-Only`**

- il browser non blocca ancora;
- registra però quali risorse o script violerebbero la policy;
- è utile per capire che cosa si romperebbe prima di attivare il blocco reale.

**`Content-Security-Policy`**

- la policy è attiva davvero;
- il browser blocca ciò che non è consentito.

Per CineBase la strategia più prudente è:

1. ridurre prima script inline, handler inline e dipendenze pericolose;
2. introdurre una CSP `Report-Only`;
3. passare poi a una CSP enforced quando il frontend è pronto.

## Header attesi

- `Content-Security-Policy`
- `X-Content-Type-Options: nosniff`
- `Referrer-Policy`
- `Permissions-Policy`
- `frame-ancestors 'none'` dentro la CSP, oppure misura equivalente per clickjacking

## Lavoro necessario

- aggiungere header al frontend hosted ASP.NET per sviluppo e smoke test;
- aggiungere header ai deploy edge/static tramite `prepare-edge-deploy.mjs`, `vercel.json` e `_headers`;
- iniziare con una CSP `Report-Only` se serve osservare cosa romperebbe;
- convergere poi a una CSP enforced.

## Perché non si parte subito dalla CSP enforced

Perché oggi esistono ancora blocker tecnici:

- handler inline;
- script inline nei componenti;
- `cdn.tailwindcss.com` come script remoto;
- dipendenze esterne non ancora riallineate.

### 6.5.6 Diagramma del ruolo della CSP

```mermaid
flowchart TD
    A[Payload malevolo iniettato] --> B{CSP presente e coerente?}
    B -- No --> C[Il browser prova a eseguire lo script]
    B -- Sì --> D[Il browser blocca script non ammessi]
    D --> E[Riduzione impatto XSS]
```

### 6.5.7 Evoluzione attesa degli asset frontend

In questa fase è ragionevole aspettarsi:

- meno script inline;
- meno `onclick` inline;
- meno dipendenze da CDN eseguibili in produzione;
- maggiore uso di asset locali o self-hosted.

---

## 6.6 FASE 3 - Hardening backend: segreti, log e refresh token

## Scopo

In parallelo alla messa in sicurezza del frontend va corretta la parte backend che oggi espone rischi evitabili.

## Interventi principali

### 6.6.1 Segreti obbligatori

Il backend non dovrebbe più partire con un `JWT_SECRET` di fallback prevedibile.

Il comportamento target è:

- secret obbligatorio;
- validazione all'avvio;
- fail-fast se manca o è invalido.

### 6.6.2 Logging sicuro

Il logging attuale di EF con sensitive data deve essere limitato almeno a `Development`.

L'obiettivo è evitare che query e parametri sensibili finiscano in console, file o log centralizzati.

### 6.6.3 Refresh token hashed a riposo

Il [`refresh token`](#gl-refresh-token) nel progetto è ora persistito hashed a riposo; il punto resta comunque centrale come requisito strutturale della fase.

Il modello più robusto è:

- generare token raw;
- restituire il raw token solo al client una volta;
- persistere nel DB solo hash o digest sicuro;
- confrontare gli hash nelle operazioni di refresh/revoca.

### 6.6.4 Logout e ciclo di vita coerente

La semantica di logout deve diventare chiara:

- revoca lato server davvero eseguita;
- pulizia cookie davvero eseguita;
- pulizia stato frontend davvero eseguita.

### 6.6.5 Clock skew esplicito

La validazione JWT deve rendere esplicita la politica di scadenza, in coerenza con il tutorial e con il comportamento client.

### 6.6.6 Diagramma del backend hardenizzato

```mermaid
flowchart TD
    A[App startup] --> B[Valida segreti obbligatori]
    B --> C[Configura JWT validation esplicita]
    C --> D[Configura log safe per ambiente]
    D --> E[Persisti refresh token hashed]
    E --> F[Revoca e cleanup coerenti]
```

---

## 6.7 FASE 4 - Migrazione auth a memoria + cookie HttpOnly

## Scopo

Questa è la fase in cui il modello auth cambia davvero, ma resta interno alla logica `API-first`.

## Principio generale

- [`access token`](#gl-access-token) nel body JSON e solo in memoria frontend;
- [`refresh token`](#gl-refresh-token) in [`cookie HttpOnly`](#gl-httponly-cookie) impostato dal backend;
- [`silent refresh`](#gl-silent-refresh) al bootstrap;
- richieste business ancora con `Authorization: Bearer`;
- cookie usato per `refresh` e, in base alla scelta finale, anche per `logout`.

## File che saranno tipicamente coinvolti

- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`
- `backend/FilmAPI/Services/AuthService.cs`
- `backend/FilmAPI/Services/ExternalAuthService.cs`
- `backend/FilmAPI/Program.cs`

## Aspetti da preservare

- rotazione refresh token;
- binding per device dove serve;
- flussi di login esterno;
- topologia 5.2 [`direct-backend`](#gl-direct-backend) come canonica.

### 6.7.1 Diagramma della migrazione logica

```mermaid
flowchart LR
    Old[Oggi\naccess token in localStorage\nrefresh token in localStorage] --> New[Domani\naccess token in memoria\nrefresh token in cookie HttpOnly]
```

### 6.7.2 Effetto pratico sul frontend

Il frontend non dovrà più:

- leggere il refresh token da `localStorage`;
- persistere l'access token tra reload;
- usare `localStorage` come fonte primaria per la sessione.

Il frontend dovrà invece:

- mantenere un piccolo stato auth in memoria;
- tentare un refresh silenzioso all'avvio;
- usare `credentials: 'include'` solo dove necessario;
- restare esplicito nei fallback e negli errori.

---

## 6.8 FASE 5 - Test, smoke e checklist finale

## Scopo

La 5.3 deve chiudersi con verifiche ripetibili, non con sola documentazione.

## Test attesi

- test backend su cookie flags, refresh rotation, revoca, logout e [`CORS`](#gl-cors) con credenziali;
- smoke frontend su login, refresh silenzioso, reload pagina e logout;
- verifiche automatiche sui security headers;
- guardrail su regressioni `innerHTML`, handler inline e deploy edge/header.

### 6.8.1 Diagramma della verifica finale

```mermaid
flowchart TD
    A[Build frontend/backend] --> B[Test backend auth]
    A --> C[Smoke frontend auth]
    A --> D[Verifica header e CSP]
    B --> E[Esito finale 5.3]
    C --> E
    D --> E
```

---

## 7. Come cambieranno i flussi di autenticazione

Questa sezione descrive i flussi applicativi dopo l'hardening.

## 7.1 Login

### 7.1.1 Comportamento target

Al login:

- il backend valida le credenziali;
- genera [`access token`](#gl-access-token) e [`refresh token`](#gl-refresh-token);
- restituisce l'access token nel body;
- imposta il refresh token nel [`cookie HttpOnly`](#gl-httponly-cookie);
- il frontend salva solo l'access token in memoria.

### 7.1.2 Diagramma login target

```mermaid
sequenceDiagram
    actor U as Utente
    participant FE as Frontend
    participant API as Backend API
    participant DB as Database

    U->>FE: Inserisce email/password
    FE->>API: POST /api/auth/login
    API->>DB: Verifica credenziali
    DB-->>API: OK
    API-->>FE: 200 access token + user
    Note right of FE: Salva l'access token solo in memoria
    API-->>FE: Set-Cookie refresh_token
    Note right of FE: Il browser conserva il cookie HttpOnly
    FE-->>U: UI autenticata
```

## 7.2 Richiesta protetta con sessione valida

Il comportamento delle richieste business cambia poco.

Il frontend continua a usare l'header `Authorization`, ma legge il token dalla memoria invece che da `localStorage`.

```mermaid
sequenceDiagram
    participant FE as api.js
    participant MEM as Memoria JS
    participant API as Backend API

    FE->>MEM: Legge access token
    FE->>API: GET /api/... + Authorization: Bearer token
    API->>API: Valida JWT
    API-->>FE: 200 Risposta business
```

## 7.3 Refresh silenzioso al bootstrap

Questo è il flusso di [`silent refresh`](#gl-silent-refresh) più importante dal punto di vista UX.

Quando la pagina viene ricaricata:

- la memoria JavaScript è vuota;
- il frontend non trova un access token persistito;
- prova a chiamare `/api/auth/refresh`;
- il browser invia automaticamente il cookie;
- se il refresh va bene, il frontend recupera un nuovo access token e prosegue.

### 7.3.1 Diagramma silent refresh al boot

```mermaid
sequenceDiagram
    participant B as Browser
    participant RG as route-guard.js
    participant API as Backend API

    note over B,RG: Reload pagina
    RG->>RG: access token in memoria assente
    RG->>API: POST /api/auth/refresh
    note over B,API: Il browser allega automaticamente il cookie HttpOnly

    alt Refresh valido
        API-->>B: 200 { accessToken, user? }
        API-->>B: Set-Cookie nuovo refresh token
        RG->>RG: salva access token in memoria
        RG-->>B: consente il rendering pagina
    else Refresh non valido
        API-->>B: 401 Unauthorized
        RG-->>B: redirect a /accedi
    end
```

## 7.4 Refresh durante una richiesta business

Se una richiesta API riceve `401`:

- `api.js` tenta un refresh;
- se il refresh riesce, ritenta la richiesta originaria;
- se fallisce, svuota lo stato locale e manda al login.

```mermaid
sequenceDiagram
    participant FE as api.js
    participant API as Backend API

    FE->>API: GET /api/protetto + Authorization
    API-->>FE: 401
    FE->>API: POST /api/auth/refresh
    alt Refresh riuscito
        API-->>FE: 200 nuovo accessToken
        FE->>API: Retry GET /api/protetto + nuovo Authorization
        API-->>FE: 200 OK
    else Refresh fallito
        API-->>FE: 401
        FE-->>FE: Pulisce stato memoria
        FE-->>FE: Redirect login
    end
```

## 7.5 Logout

Il logout hardenizzato deve fare tre cose insieme:

1. revocare il refresh token lato server;
2. far scadere il cookie nel browser;
3. cancellare l'access token dalla memoria frontend.

### 7.5.1 Diagramma logout target

```mermaid
sequenceDiagram
    actor U as Utente
    participant FE as Frontend
    participant API as Backend API
    participant DB as Database

    U->>FE: Click Logout
    FE->>API: POST /api/auth/logout
    API->>DB: Revoca refresh token
    DB-->>API: OK
    API-->>FE: 204 No Content
    API-->>FE: Set-Cookie refresh_token scaduto
    Note right of FE: Cancella l'access token dalla memoria
    FE-->>U: Redirect a /accedi o /
```

## 7.6 Nota su multi-container, `Data Protection`, session affinity e antiforgery

L'approfondimento dedicato e aggiornato su questi temi è stato estratto in:

- `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`

Quel documento spiega in dettaglio:

- perché il modello auth attuale non richiede `Data Protection` condivisa;
- perché non richiede `session affinity`;
- come funzionano login, chiamata API, refresh e logout in uno scenario con 2 repliche backend;
- perché oggi CineBase non usa una pipeline antiforgery globale e quando avrebbe senso introdurla.

---

## 8. Topologie di deploy: produzione e preview

La migrazione auth deve rispettare la differenza già fissata in 5.2 tra topologia canonica e topologia opzionale.

## 8.1 Produzione canonica

La topologia di produzione consigliata è la [`direct-backend`](#gl-direct-backend):

- frontend statico su origine pubblica propria;
- backend API su origine separata ma same-site;
- browser che parla direttamente al backend;
- cookie `HttpOnly` usato sui soli endpoint auth interessati.

### 8.1.1 Diagramma produzione canonica

```mermaid
graph LR
    B[Browser] --> APP[https://app.cinebase.example]
    B --> API[https://api.cinebase.example]
    APP -->|JS runtime| B
    B -->|fetch /api con CORS esplicito| API
    API -->|Set-Cookie HttpOnly| B
```

## 8.2 Preview auth-sensitive

Per i preview che devono esercitare bene login, refresh e logout con cookie, la soluzione più pulita è usare [`edge-rewrite`](#gl-edge-rewrite).

In questo modello:

- il browser parla same-origin alla preview;
- l'edge riscrive `/api` verso il backend preview;
- si evita di dover aprire configurazioni cross-site più deboli solo per preview effimere.

### 8.2.1 Diagramma preview con edge-rewrite

```mermaid
graph LR
    B[Browser] --> PREV[Preview frontend same-origin]
    PREV -->|/api rewrite| EDGE[Edge rewrite]
    EDGE --> API[Backend preview]
    API --> EDGE
    EDGE --> B
```

## 8.3 Perché evitare complessità inutile sui preview

Se ogni preview gira su un dominio provider esterno indipendente, forzare cookie cross-site completi può portare a:

- `SameSite=None` dove non necessario;
- policy CORS più larghe;
- comportamento più fragile e meno allineato alla produzione.

Per questo `edge-rewrite` sui preview è una scelta di semplificazione, non un ritorno alla 5.1.

---

## 9. Controlli trasversali di hardening

Oltre alle fasi principali, esistono controlli trasversali che dovrebbero restare sempre attivi nel ragionamento 5.3.

## 9.1 XSS

Misure chiave contro [`XSS`](#gl-xss):

- riduzione di `innerHTML` e `insertAdjacentHTML`;
- rimozione handler inline;
- CSP;
- minor dipendenza da script terzi eseguibili.

## 9.2 CSRF

Con il refresh token in cookie il [`CSRF`](#gl-csrf) torna rilevante soprattutto per:

- `/api/auth/refresh`
- `/api/auth/logout`

Le difese più naturali sono:

- [`SameSite`](#gl-samesite) `=Strict` o `=Lax` quando la topologia lo consente;
- `Secure`;
- [`cookie HttpOnly`](#gl-httponly-cookie);
- controllo `Origin` o `Referer` sugli endpoint sensibili;
- scope del cookie limitato al minimo utile.

### 9.2.1 Nota su antiforgery

Il dettaglio completo su bearer token, refresh cookie, `Origin/Referer`, `Data Protection` e motivi per cui CineBase oggi non usa una pipeline antiforgery globale è stato estratto in:

- `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`

In questo tutorial 5.3 basta ricordare che:

- le API business protette usano bearer token esplicito;
- `refresh` e `logout` sono gli endpoint auth più sensibili al CSRF classico;
- la mitigazione corrente è la combinazione di `SameSite=Strict`, cookie host-only con `Path=/api/auth` e guard `Origin/Referer`.

## 9.3 Leak di segreti e token

Misure chiave:

- nessun fallback hardcoded per `JWT_SECRET`;
- log safe fuori da `Development`;
- [`refresh token`](#gl-refresh-token) hashed a riposo;
- revisione di backup, export e dump quando il lavoro arriverà alla parte operativa.

## 9.4 Coerenza produzione / preview / locale

Un hardening ben fatto non deve funzionare solo in una topologia ideale.

Deve essere coerente almeno in:

- sviluppo locale;
- produzione [`direct-backend`](#gl-direct-backend);
- preview [`edge-rewrite`](#gl-edge-rewrite).

---

## 10. Che cosa non fare

Per non perdere coerenza architetturale, la 5.3 dovrebbe evitare questi errori.

1. usare il [`cookie HttpOnly`](#gl-httponly-cookie) come scusa per non correggere i sink [`XSS`](#gl-xss);
2. introdurre un proxy applicativo permanente solo per semplificare i cookie;
3. allargare i CORS senza motivazione precisa e documentata;
4. usare [`SameSite`](#gl-samesite) `=None` come default generale se la topologia `same-site` è ottenibile;
5. lasciare i preview auth-sensitive su domini che costringono policy più deboli quando `edge-rewrite` può evitarlo;
6. mantenere logging sensibile attivo in ambienti non di sviluppo.

---

## 11. Criteri di completamento della 5.3

La 5.3 può dirsi davvero chiusa quando risultano soddisfatti questi criteri.

1. I sink XSS più critici identificati in audit sono stati rimossi o bonificati.
2. Produzione e preview emettono [`security headers`](#gl-security-headers) verificabili.
3. Il backend non accetta più `JWT_SECRET` di fallback prevedibili.
4. I refresh token non sono più persistiti in chiaro.
5. Il frontend non memorizza più i token auth in `localStorage`.
6. Il [`silent refresh`](#gl-silent-refresh) al bootstrap funziona nelle topologie supportate.
7. Login, refresh e logout hanno test e smoke credibili.
8. La soluzione finale resta coerente con la 5.2: `API-first`, `static-first`, `direct-backend` come modello canonico.

### 11.1 Diagramma del risultato finale atteso

```mermaid
flowchart TD
    A[Superficie XSS ridotta] --> Z[Profilo security 5.3 migliorato]
    B[Security headers e CSP] --> Z
    C[Backend hardenizzato] --> Z
    D[Auth memoria + cookie HttpOnly] --> Z
    E[Test e smoke multi-topologia] --> Z
```

---

## 12. Conclusione

Il messaggio centrale di questo tutorial è il seguente.

L'hardening 5.3 non richiede di cambiare natura al progetto.

Non serve trasformare CineBase in un sistema server-rendered, né introdurre un BFF, né abbandonare l'impostazione `API-first`.

Serve invece:

- ridurre la superficie [`XSS`](#gl-xss);
- aggiungere difese browser reali;
- correggere i punti deboli backend più evidenti;
- poi migrare a un modello auth più robusto, con [`access token`](#gl-access-token) in memoria e [`refresh token`](#gl-refresh-token) in [`cookie HttpOnly`](#gl-httponly-cookie).

Questo è il percorso più coerente con la 5.2 e il più equilibrato tra:

- aumento della sicurezza;
- semplicità strutturale;
- portabilità su frontend statico, Vercel, Cloudflare e host locali.

## 13. Glossario essenziale

<a id="gl-access-token"></a>
- **Access token**: token a vita breve usato dal frontend per autenticare le richieste protette verso il backend, tipicamente nell'header `Authorization: Bearer ...`.

<a id="gl-refresh-token"></a>
- **Refresh token**: token a vita più lunga usato per ottenere un nuovo access token senza chiedere di nuovo login all'utente.

<a id="gl-jwt"></a>
- **JWT**: `JSON Web Token`, formato molto usato per rappresentare access token firmati con claim come `sub`, `role` ed `exp`.

<a id="gl-xss"></a>
- **XSS**: `Cross-Site Scripting`, vulnerabilità che consente a un attaccante di eseguire JavaScript nel browser della vittima nel contesto dell'applicazione.

<a id="gl-csrf"></a>
- **CSRF**: `Cross-Site Request Forgery`, attacco in cui il browser di un utente autenticato invia richieste non volute verso il sito legittimo, di solito sfruttando cookie inviati automaticamente.

<a id="gl-csp"></a>
- **CSP**: `Content Security Policy`, policy inviata dal server al browser per limitare quali script, stili, immagini, font e connessioni sono autorizzati.

<a id="gl-cors"></a>
- **CORS**: `Cross-Origin Resource Sharing`, meccanismo con cui il backend dichiara quali origini browser possono chiamare le sue API quando frontend e backend sono su origini diverse.

<a id="gl-httponly-cookie"></a>
- **HttpOnly cookie**: cookie non leggibile da JavaScript, utile per impedire che un XSS rubi direttamente il token contenuto nel cookie.

<a id="gl-samesite"></a>
- **SameSite**: attributo del cookie che regola quando il browser deve inviarlo in contesti cross-site; è importante soprattutto per mitigare CSRF.

<a id="gl-secure-cookie"></a>
- **Secure cookie**: cookie inviato solo su HTTPS.

<a id="gl-direct-backend"></a>
- **`direct-backend`**: topologia 5.2 canonica in cui il browser chiama direttamente il backend API.

<a id="gl-edge-rewrite"></a>
- **`edge-rewrite`**: topologia opzionale in cui il browser parla same-origin con il frontend/edge e quest'ultimo riscrive le richieste `/api` verso il backend reale.

<a id="gl-security-headers"></a>
- **Security headers**: header HTTP che rafforzano la sicurezza lato browser, per esempio `Content-Security-Policy`, `Referrer-Policy` e `X-Content-Type-Options`.

<a id="gl-silent-refresh"></a>
- **Silent refresh**: rinnovo trasparente dell'access token senza interazione dell'utente, tipicamente al bootstrap della pagina o dopo un `401`.

<a id="gl-stored-xss"></a>
- **Stored XSS**: XSS in cui il payload malevolo viene salvato nel database o in un contenuto persistente e poi eseguito da altri utenti.

<a id="gl-dom-xss"></a>
- **DOM XSS**: XSS che nasce da manipolazioni insicure del DOM lato client, anche senza che il server generi HTML malevolo.

## Riferimenti

- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- `docs/project/dev_iteration/6/TutorialAuthMultiContainerCookieRefreshEAntiforgery.md`
- `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
