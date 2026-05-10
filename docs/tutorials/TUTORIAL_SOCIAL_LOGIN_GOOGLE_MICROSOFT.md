# Tutorial: social login Google e Microsoft in CineBase

- **Autore:** OpenCode
- **Progetto di riferimento:** CineBase
- **Ambito:** configurazione provider OAuth/OIDC, flussi di autenticazione, confronto con login locale

---

## Quick reference — Creare credenziali in 5 minuti

| Passo | Google | Microsoft |
| ------- | -------- | ----------- |
| 1. Console | `https://console.cloud.google.com/` | `https://entra.microsoft.com/` |
| 2. Progetto/Registrazione | Create project → APIs & Services → Credentials → OAuth client ID (Web application) | App registrations → New registration (multitenant + personal accounts) |
| 3. Redirect URI | `http://localhost:5000/auth/external/google/callback` | `http://localhost:5000/auth/external/microsoft/callback` |
| 4. Copiare | **Client ID** + **Client secret** | **Application (client) ID** + **Client secret** (visibile una sola volta) |
| 5. File `backend/.env` | `GOOGLE_OAUTH_CLIENT_ID=...`<br>`GOOGLE_OAUTH_CLIENT_SECRET=...` | `MICROSOFT_OAUTH_CLIENT_ID=...`<br>`MICROSOFT_OAUTH_CLIENT_SECRET=...` |
| 6. Verifica | `http://localhost:5000/auth/external/google/start` | `http://localhost:5000/auth/external/microsoft/start` |

> **Attenzione**: il file `backend/.env` **non deve mai essere committato**. Contiene segreti. Usa `backend/.env.example` come template con placeholder.

---

## Indice

- [Tutorial: social login Google e Microsoft in CineBase](#tutorial-social-login-google-e-microsoft-in-cinebase)
  - [Quick reference — Creare credenziali in 5 minuti](#quick-reference--creare-credenziali-in-5-minuti)
  - [Indice](#indice)
  - [1. Obiettivo del tutorial](#1-obiettivo-del-tutorial)
  - [2. Contesto architetturale di CineBase](#2-contesto-architetturale-di-cinebase)
  - [3. Dati di configurazione da recuperare](#3-dati-di-configurazione-da-recuperare)
  - [4. Configurazione Google — Guida passo-passo](#4-configurazione-google--guida-passo-passo)
    - [4.1 Creare il progetto Google Cloud](#41-creare-il-progetto-google-cloud)
    - [4.2 Configurare la OAuth consent screen](#42-configurare-la-oauth-consent-screen)
    - [4.3 Creare le credenziali OAuth 2.0](#43-creare-le-credenziali-oauth-20)
    - [4.4 Inserire i valori in `backend/.env`](#44-inserire-i-valori-in-backendenv)
    - [4.5 Verifica rapida Google](#45-verifica-rapida-google)
    - [4.6 Regole di validazione Google applicate dal backend](#46-regole-di-validazione-google-applicate-dal-backend)
  - [5. Configurazione Microsoft — Guida passo-passo](#5-configurazione-microsoft--guida-passo-passo)
    - [5.1 Registrare l'applicazione in Microsoft Entra ID](#51-registrare-lapplicazione-in-microsoft-entra-id)
    - [5.2 Creare il Client secret](#52-creare-il-client-secret)
    - [5.3 Copiare l'Application (client) ID](#53-copiare-lapplication-client-id)
    - [5.4 Inserire i valori in `backend/.env`](#54-inserire-i-valori-in-backendenv)
    - [5.5 (Opzionale) Aggiungere redirect URI aggiuntivi](#55-opzionale-aggiungere-redirect-uri-aggiuntivi)
    - [5.6 Verifica rapida Microsoft](#56-verifica-rapida-microsoft)
    - [5.7 Supported account types](#57-supported-account-types)
    - [5.8 Authority Microsoft](#58-authority-microsoft)
    - [5.9 Scope Microsoft](#59-scope-microsoft)
    - [5.10 Publisher verification e consenso](#510-publisher-verification-e-consenso)
    - [5.11 Regole di validazione Microsoft applicate dal backend](#511-regole-di-validazione-microsoft-applicate-dal-backend)
  - [6. Variabili ambiente consigliate](#6-variabili-ambiente-consigliate)
  - [7. Flusso login locale con credenziali CineBase](#7-flusso-login-locale-con-credenziali-cinebase)
  - [8. Flusso social login Google](#8-flusso-social-login-google)
  - [9. Flusso social login Microsoft](#9-flusso-social-login-microsoft)
  - [10. Creazione, collegamento e blocco account elevati](#10-creazione-collegamento-e-blocco-account-elevati)
  - [11. Confronto tra login locale e social login](#11-confronto-tra-login-locale-e-social-login)
  - [12. Controlli tecnici obbligatori](#12-controlli-tecnici-obbligatori)
  - [12.1 Controlli comuni a Google e Microsoft](#121-controlli-comuni-a-google-e-microsoft)
  - [12.2 Controlli Google](#122-controlli-google)
  - [12.3 Controlli Microsoft](#123-controlli-microsoft)
  - [12.4 Controlli RBAC](#124-controlli-rbac)
  - [13. Errori tipici e troubleshooting](#13-errori-tipici-e-troubleshooting)
  - [14. Checklist operativa](#14-checklist-operativa)
  - [15. Riferimenti ufficiali](#15-riferimenti-ufficiali)

---

## 1. Obiettivo del tutorial

Questo tutorial spiega come deve funzionare l'accesso con Google e Microsoft in CineBase e dove il developer deve recuperare i parametri essenziali per configurare i provider OAuth/OpenID Connect.

Il documento ha tre obiettivi:

1. guidare il recupero di `client_id`, `client_secret`, redirect URI e impostazioni essenziali per Google e Microsoft;
2. spiegare in modo accessibile ma preciso i flussi di autenticazione locale e social;
3. chiarire quali controlli devono restare nel backend per evitare account takeover, open redirect, token replay e assegnazione impropria di ruoli elevati.

Il testo è scritto in terza persona perché il documento è pensato come guida tecnica consultabile dal team.

---

## 2. Contesto architetturale di CineBase

CineBase usa una separazione netta tra frontend e backend.

Componenti principali:

- **Browser**: esegue le pagine HTML e il JavaScript del frontend.
- **Frontend CineBase**: applicazione web statica servita da `frontend/CineBase.Web`, con pagine come `login.html`, `registrazione.html`, `profilo.html` e `social-login-complete.html`.
- **Backend FilmAPI**: API ASP.NET Minimal API in `backend/FilmAPI`, responsabile di autenticazione, token applicativi, ruoli e accesso al database.
- **Database CineBase**: conserva utenti, refresh token, external login, state OAuth, exchange code e audit log.
- **Provider esterni**: Google Identity Platform e Microsoft identity platform.

In questa architettura il provider esterno non diventa il sistema di autorizzazione applicativo. Google e Microsoft verificano l'identità dell'utente, mentre CineBase continua a decidere ruolo, sessione applicativa e permessi.

Regola fondamentale:

- il social login può creare o collegare solo account `User`;
- `PowerUser` e `Admin` devono accedere con credenziali locali CineBase;
- un account social-only non può essere promosso finché non imposta una password locale.

---

## 3. Dati di configurazione da recuperare

Per entrambi i provider servono alcuni dati comuni.

| Parametro | Dove viene usato | Significato |
| --- | --- | --- |
| `client_id` | Backend | Identifica l'app CineBase registrata presso il provider. |
| `client_secret` | Backend | Segreto applicativo usato dal backend per scambiare l'authorization code. |
| `redirect_uri` | Provider e backend | URL callback backend autorizzato a ricevere il ritorno del provider. |
| `authority`/metadata OIDC | Backend | Endpoint da cui leggere configurazione OIDC, issuer e chiavi pubbliche. |
| Scope | Richiesta OAuth/OIDC | Informazioni richieste al provider, in CineBase limitate al profilo base. |

Il developer non deve salvare `client_secret` nel repository. Il valore deve stare in `.env`, in variabili d'ambiente locali o in un secret manager dell'ambiente di deploy.

Redirect URI locali consigliati:

```text
Google:    http://localhost:5000/auth/external/google/callback
Microsoft: http://localhost:5000/auth/external/microsoft/callback
```

In produzione questi valori devono diventare HTTPS e devono puntare al backend pubblico reale.

---

## 4. Configurazione Google — Guida passo-passo

### 4.1 Creare il progetto Google Cloud

1. Apri il browser e vai a `https://console.cloud.google.com/`.
2. Effettua l'accesso con l'account Google che vuoi usare come proprietario del progetto.
3. Nella barra superiore, clicca sul nome del progetto corrente (o su "Seleziona un progetto").
4. Nella finestra modale che si apre, clicca su **NEW PROJECT** (in alto a destra).
5. Compila i campi:
   - **Project name**: `CineBase` (o un nome riconoscibile)
   - **Location**: lascia "No organization" se stai lavorando con un account personale
6. Clicca **CREATE**. Attendi qualche secondo che il progetto venga creato.
7. Assicurati che il progetto appena creato sia selezionato nella barra superiore.

### 4.2 Configurare la OAuth consent screen

Prima di creare le credenziali OAuth, Google richiede di configurare la schermata di consenso.

1. Nel menu laterale sinistro, vai su **APIs & Services** → **OAuth consent screen**.
2. Scegli il tipo di utente:
   - Scegli **External** per consentire l'accesso a qualunque account Google.
   - Clicca **CREATE**.
3. Compila la schermata di configurazione (passo 1 — OAuth consent screen):
   - **App name**: `CineBase`
   - **User support email**: la tua email Google
   - **App logo**: opzionale, puoi lasciare vuoto
   - **Application home page**: si può lasciare vuoto per sviluppo locale
   - **Authorized domains**: lascia vuoto per sviluppo locale (non necessario per `localhost`)
   - **Developer contact information**: la tua email
4. Clicca **SAVE AND CONTINUE**.
5. Passo 2 — Scopes: clicca **ADD OR REMOVE SCOPES**.
6. Nella finestra che si apre, cerca e seleziona questi tre scope (sono quelli OIDC minimi):
   - `openid` (Associate you with your personal info on Google)
   - `.../auth/userinfo.email` (View your email address)
   - `.../auth/userinfo.profile` (See your personal info)
7. Clicca **UPDATE**, poi **SAVE AND CONTINUE**.
8. Passo 3 — Test users: clicca **ADD USERS** e inserisci l'indirizzo email Google con cui vuoi testare (es. `tuo.nome@gmail.com`).
9. Clicca **SAVE AND CONTINUE**.
10. Rivedi il riepilogo e clicca **BACK TO DASHBOARD**.

### 4.3 Creare le credenziali OAuth 2.0

1. Nel menu laterale sinistro, vai su **APIs & Services** → **Credentials**.
2. In alto, clicca su **+ CREATE CREDENTIALS** → **OAuth client ID**.
3. Seleziona il tipo di applicazione:
   - **Application type**: `Web application`
4. Compila i campi:
   - **Name**: `CineBase Web`
   - **Authorized JavaScript origins**: clicca **ADD URI** e inserisci `http://localhost:5001`
   - **Authorized redirect URIs**: clicca **ADD URI** e inserisci `http://localhost:5000/auth/external/google/callback`
5. Clicca **CREATE**.
6. Si apre una finestra con le credenziali generate. **Copia subito i due valori**:
   - **Client ID** — una stringa lunga che termina con `.apps.googleusercontent.com`
   - **Client secret** — una stringa più corta (visibile solo ora)
7. Clicca **OK** per chiudere la finestra.

> **Nota importante**: il Client secret viene mostrato una sola volta. Se lo perdi, dovrai crearne uno nuovo dalla pagina delle credenziali cliccando sul nome del client e generando un nuovo secret.

### 4.4 Inserire i valori in `backend/.env`

Apri il file `backend/.env` (copialo da `backend/.env.example` se non esiste) e imposta:

```dotenv
# Google OIDC
GOOGLE_OAUTH_CLIENT_ID=123456789-abcdefg.apps.googleusercontent.com
GOOGLE_OAUTH_CLIENT_SECRET=GOCSPX-xxxxxxxxxxxxxxxxxxxx
GOOGLE_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/google/callback
GOOGLE_REQUIRE_EMAIL_VERIFIED=true
```

Sostituisci `123456789-abcdefg.apps.googleusercontent.com` con il **Client ID** copiato al passo 4.3.6.
Sostituisci `GOCSPX-xxxxxxxxxxxxxxxxxxxx` con il **Client secret** copiato al passo 4.3.6.

### 4.5 Verifica rapida Google

Per verificare che la configurazione funzioni:

```bash
cd backend/FilmAPI
dotnet run
```

Poi apri il browser e visita:

```text
http://localhost:5000/auth/external/google/start?redirect=/profilo.html
```

Dovresti essere reindirizzato alla pagina di login Google. Se vedi un errore, controlla che Client ID e Client secret siano corretti e che il redirect URI nel `.env` corrisponda esattamente a quello registrato in Google Cloud Console.

### 4.6 Regole di validazione Google applicate dal backend

Il backend di CineBase valida:

- firma del token tramite metadata/JWKS Google (`https://accounts.google.com/.well-known/openid-configuration`)
- `iss` = `https://accounts.google.com` o `accounts.google.com`
- `aud` = `GOOGLE_OAUTH_CLIENT_ID` configurato
- `exp` non scaduto
- `nonce` coerente con lo state salvato
- claim `email` presente
- claim `email_verified == true`

Nessun vincolo sul dominio email. Sono ammessi `gmail.com`, `issgreppi.it`, `outlook.com` o qualsiasi altro dominio, purché Google dichiari l'email verificata. Il claim `hd`, se presente, viene ignorato ai fini dell'accesso.

Il backend deve validare:

- firma del token tramite metadata/JWKS Google;
- `iss` atteso Google;
- `aud` uguale al `GOOGLE_OAUTH_CLIENT_ID`;
- `exp` non scaduto;
- `nonce` coerente con lo state salvato;
- claim `email` presente;
- claim `email_verified == true`.

Il claim `hd`, se presente, può essere registrato a scopo diagnostico, ma non deve diventare requisito di accesso.

---

## 5. Configurazione Microsoft — Guida passo-passo

### 5.1 Registrare l'applicazione in Microsoft Entra ID

1. Apri il browser e vai a `https://entra.microsoft.com/`.
2. Effettua l'accesso con un account Microsoft (personale o work/school).
3. Nel menu laterale sinistro, vai su **Identity** → **Applications** → **App registrations**.
   - *(In alternativa, puoi usare direttamente `https://portal.azure.com/` e cercare "App registrations")*.
4. Clicca su **+ New registration** in alto.
5. Compila il modulo di registrazione:
   - **Name**: `CineBase`
   - **Supported account types**: seleziona **Accounts in any organizational directory (Any Microsoft Entra ID tenant - Multitenant) and personal Microsoft accounts (e.g. Skype, Xbox)**
     - *Questa è l'opzione più ampia: consente l'accesso sia ad account personali (`outlook.com`, `hotmail.com`, `live.com`) sia ad account work/school di qualunque tenant.*
   - **Redirect URI (optional)**: seleziona `Web` come platform e inserisci `http://localhost:5000/auth/external/microsoft/callback`
6. Clicca **Register**. L'app viene creata e vieni reindirizzato alla pagina Overview.

### 5.2 Creare il Client secret

1. Nella pagina dell'app appena creata, vai su **Manage** → **Certificates & secrets**.
2. Nella sezione **Client secrets**, clicca su **+ New client secret**.
3. Compila:
   - **Description**: `Secret for local dev`
   - **Expires**: scegli `24 months` (o quello che preferisci)
4. Clicca **Add**.
5. **IMPORTANTE**: copia immediatamente il **Value** del secret che appare nella colonna "Value". Questo valore viene mostrato una sola volta. Se chiudi la pagina senza copiarlo, dovrai crearne uno nuovo.
6. Salva il valore copiato in un posto sicuro (lo userai per il file `.env`).

### 5.3 Copiare l'Application (client) ID

1. Nel menu laterale sinistro dell'app, vai su **Overview**.
2. Copia il valore di **Application (client) ID**. È una stringa nel formato `xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`.
3. Nella stessa pagina, copia anche il valore di **Directory (tenant) ID** — ti servirà come riferimento (anche se con l'authority `common` non viene usato direttamente).

### 5.4 Inserire i valori in `backend/.env`

Apri il file `backend/.env` e imposta:

```dotenv
# Microsoft OIDC / Entra ID
MICROSOFT_OAUTH_CLIENT_ID=xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx
MICROSOFT_OAUTH_CLIENT_SECRET=AbC8Q~xxxxxxxxxxxxxxxxxxxxxxxxxxxx
MICROSOFT_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/microsoft/callback
MICROSOFT_AUTHORITY=common
MICROSOFT_ACCEPT_PERSONAL_ACCOUNTS=true
MICROSOFT_ACCEPT_WORK_SCHOOL_ACCOUNTS=true
MICROSOFT_REQUIRE_EMAIL_CLAIM=true
```

Sostituzioni:

- `MICROSOFT_OAUTH_CLIENT_ID` → il valore copiato al passo 5.3.2 (l'Application client ID)
- `MICROSOFT_OAUTH_CLIENT_SECRET` → il valore copiato al passo 5.2.5 (il secret)
- `MICROSOFT_OAUTH_REDIRECT_URI` → deve corrispondere esattamente a quello inserito nella registrazione (passo 5.1.5)
- `MICROSOFT_AUTHORITY=common` → **non modificare**: `common` è l'unica authority che accetta sia account personali sia work/school

### 5.5 (Opzionale) Aggiungere redirect URI aggiuntivi

Se hai bisogno di testare con più URL (es. HTTPS locale, tunnel pubblico), puoi aggiungere altri redirect URI:

1. Vai su **Manage** → **Authentication** nella tua app.
2. Nella sezione **Web** → **Redirect URIs**, clicca su **Add URI**.
3. Inserisci un nuovo URI, ad esempio `https://localhost:5000/auth/external/microsoft/callback`.
4. Clicca **Save**.

### 5.6 Verifica rapida Microsoft

Per verificare che la configurazione funzioni:

```bash
cd backend/FilmAPI
dotnet run
```

Poi apri il browser e visita:

```test
http://localhost:5000/auth/external/microsoft/start?redirect=/profilo.html
```

Dovresti essere reindirizzato alla pagina di login Microsoft. Se usi un account personale, vedrai la schermata di login Microsoft account. Se usi un account work/school, potresti vedere la pagina di login del tuo tenant.

**Attenzione**: se il tenant work/school ha policy che impediscono il consenso utente per app non verificate, vedrai un messaggio di errore. Questo non è un problema di CineBase ma una policy del tenant. In quel caso puoi testare con un account personale Microsoft (`outlook.com`, `hotmail.com`) o chiedere all'amministratore IT del tenant di abilitare il consenso.

### 5.7 Supported account types

CineBase deve supportare sia account personali Microsoft sia account work/school.

L'opzione corretta nella registrazione Microsoft è:

```text
Accounts in any organizational directory and personal Microsoft accounts
```

Nel manifest Microsoft questa opzione corrisponde a:

```text
signInAudience = AzureADandPersonalMicrosoftAccount
```

Questa impostazione consente il login con:

- account personali Microsoft: `outlook.com`, `hotmail.com`, `live.com`, `live.it`
- account work/school Microsoft Entra ID, incluso `issgreppi.it`
- account work/school appartenenti ad altri tenant Microsoft Entra ID (salvo policy locali del tenant)

### 5.8 Authority Microsoft

Per accettare sia account personali sia account work/school, il backend usa l'authority:

```text
https://login.microsoftonline.com/common/v2.0
```

Nel file `.env` questa impostazione corrisponde a:

```dotenv
MICROSOFT_AUTHORITY=common
```

Non usare un tenant specifico (es. `issgreppi.it`): questo limiterebbe l'accesso ai soli account di quel tenant.

### 5.9 Scope Microsoft

Scope OIDC minimi richiesti:

```text
openid profile email
```

CineBase non richiede permessi Microsoft Graph estesi (lettura utenti, gruppi, directory). Questi non sono necessari per il login e possono introdurre consenso amministrativo non desiderato.

### 5.10 Publisher verification e consenso

La publisher verification è raccomandata da Microsoft per aumentare fiducia e ridurre attrito nelle app multitenant, ma **non è obbligatoria** per un login OIDC base con scope minimi (`openid`, `profile`, `email`).

Tuttavia:

- Un tenant work/school può applicare policy interne che bloccano il consenso utente per app non verificate.
- In tal caso il login Microsoft fallirà anche se CineBase è configurato correttamente.
- Il backend e il frontend mostreranno un messaggio di errore comprensibile ("consenso negato o policy tenant").

### 5.11 Regole di validazione Microsoft applicate dal backend

Il backend di CineBase valida:

- firma del token tramite metadata/JWKS Microsoft (`https://login.microsoftonline.com/{tenant}/v2.0/.well-known/openid-configuration`)
- `aud` = `MICROSOFT_OAUTH_CLIENT_ID` configurato
- `iss` coerente con il tenant indicato da `tid`
- `exp` non scaduto
- `nonce` coerente con lo state salvato
- `tid` presente e valido
- `oid` presente quando disponibile; `sub` come fallback se `oid` manca
- `email` oppure `preferred_username` in formato email se deve creare o collegare un account

Identità provider salvata in modo stabile:

```text
Provider = Microsoft
ProviderTenantId = tid
ProviderUserId = oid (se presente), altrimenti sub
```

Il backend **non** usa `email` o `preferred_username` come identificatore primario Microsoft (sono claim mutabili e non sempre presenti).

---

## 6. Variabili ambiente consigliate

Configurazione completa consigliata per lo sviluppo locale:

```dotenv
# Google OIDC
GOOGLE_OAUTH_CLIENT_ID=<google_client_id>
GOOGLE_OAUTH_CLIENT_SECRET=<google_client_secret>
GOOGLE_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/google/callback
GOOGLE_REQUIRE_EMAIL_VERIFIED=true

# Microsoft OIDC
MICROSOFT_OAUTH_CLIENT_ID=<microsoft_client_id>
MICROSOFT_OAUTH_CLIENT_SECRET=<microsoft_client_secret>
MICROSOFT_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/microsoft/callback
MICROSOFT_AUTHORITY=common
MICROSOFT_ACCEPT_PERSONAL_ACCOUNTS=true
MICROSOFT_ACCEPT_WORK_SCHOOL_ACCOUNTS=true
MICROSOFT_REQUIRE_EMAIL_CLAIM=true

# Frontend
FRONTEND_BASE_URL=http://localhost:5001
```

Regole operative:

1. `.env.example` può contenere solo placeholder.
2. `.env` locale può contenere valori reali ma non deve essere committato.
3. i redirect URI devono corrispondere esattamente a quelli registrati nei provider.
4. in produzione i redirect URI devono usare HTTPS.
5. non devono essere introdotte allowlist Microsoft di tenant o domini nell'Iterazione 5, perché il requisito è Microsoft generalista.

---

## 7. Flusso login locale con credenziali CineBase

Il login locale è il caso in cui l'utente inserisce email e password direttamente nella piattaforma CineBase.

Caratteristiche principali:

- l'identità viene verificata dal backend CineBase;
- la password viene confrontata con l'hash BCrypt salvato nel database;
- il backend genera access token JWT e refresh token applicativo;
- il provider esterno non interviene.

```mermaid
sequenceDiagram
    autonumber
    actor Utente
    participant Browser as Browser / frontend CineBase
    participant Backend as Backend FilmAPI
    participant DB as Database CineBase
    participant BCrypt as BCrypt verifier
    participant Token as Token service CineBase

    Utente->>Browser: Inserisce email e password in login.html
    Browser->>Backend: POST /auth/login
    Backend->>DB: Cerca utente per email normalizzata
    DB-->>Backend: Restituisce User con PasswordHash, Role, AuthVersion
    Backend->>BCrypt: Verifica password contro PasswordHash
    BCrypt-->>Backend: Password valida
    Backend->>Token: Genera JWT applicativo e refresh token opaco
    Token-->>Backend: AuthResponseDTO
    Backend->>DB: Salva refresh token, device, scadenza e rotazione iniziale
    Backend-->>Browser: 200 OK con access token, refresh token e profilo utente
    Browser->>Browser: Salva token applicativi e dati utente
    Browser-->>Utente: Reindirizza al path interno richiesto
```

Il login locale resta obbligatorio per `PowerUser` e `Admin`, perché i ruoli elevati non devono dipendere da provider social.

---

## 8. Flusso social login Google

Nel login Google il frontend non riceve direttamente i token Google. Il browser viene mandato al backend, il backend gestisce il flusso OIDC, valida il token Google e poi rilascia token applicativi CineBase.

Questo modello è detto backend-mediated perché il backend è il punto di controllo centrale.

```mermaid
sequenceDiagram
    autonumber
    actor Utente
    participant Browser as Browser / frontend CineBase
    participant Backend as Backend FilmAPI
    participant DB as Database CineBase
    participant Google as Google OAuth/OIDC
    participant JWKS as Google metadata / JWKS

    Utente->>Browser: Clicca "Continua con Google"
    Browser->>Backend: GET /auth/external/google/start?redirect=/profilo.html
    Backend->>Backend: Valida redirect come path interno
    Backend->>Backend: Genera state, nonce e PKCE verifier/challenge
    Backend->>DB: Salva ExternalAuthState hashato con scadenza
    Backend-->>Browser: 302 redirect verso Google /authorize
    Browser->>Google: Richiesta authorize con client_id, scope, state, nonce, PKCE
    Google-->>Utente: Mostra login e consenso se necessario
    Utente->>Google: Completa autenticazione Google
    Google-->>Browser: Redirect a /auth/external/google/callback con code e state
    Browser->>Backend: GET /auth/external/google/callback?code=...&state=...
    Backend->>DB: Recupera e consuma ExternalAuthState
    Backend->>Google: Scambia authorization code con token endpoint
    Google-->>Backend: Restituisce ID token Google
    Backend->>JWKS: Recupera metadata e chiavi pubbliche se non in cache
    JWKS-->>Backend: Metadata OIDC e chiavi firma
    Backend->>Backend: Valida firma, iss, aud, exp, nonce, email_verified
    alt Email Google verificata e account applicativo User valido
        Backend->>DB: Crea o collega UserExternalLogin Google
        Backend->>DB: Crea ExternalAuthExchangeCode one-time
        Backend-->>Browser: 302 a social-login-complete.html?code=...
        Browser->>Backend: POST /auth/external/exchange con exchange code
        Backend->>DB: Consuma exchange code e salva refresh token applicativo
        Backend-->>Browser: AuthResponseDTO CineBase
        Browser->>Browser: Salva token CineBase
        Browser-->>Utente: Reindirizza a /profilo.html
    else Email non verificata o account elevato
        Backend->>DB: Scrive audit di rifiuto
        Backend-->>Browser: Redirect frontend con errore gestibile
        Browser-->>Utente: Mostra messaggio chiaro
    end
```

Punti importanti:

- Google conferma che l'indirizzo email è verificato tramite `email_verified = true`.
- CineBase non filtra il dominio email Google.
- CineBase assegna sempre ruolo `User` agli account creati via social.
- Se l'email corrisponde a un account `PowerUser` o `Admin`, il social login viene rifiutato.

---

## 9. Flusso social login Microsoft

Il flusso Microsoft è simile al flusso Google, ma i claim da validare sono diversi. Microsoft supporta account personali e account work/school attraverso l'authority `common`.

```mermaid
sequenceDiagram
    autonumber
    actor Utente
    participant Browser as Browser / frontend CineBase
    participant Backend as Backend FilmAPI
    participant DB as Database CineBase
    participant Microsoft as Microsoft identity platform
    participant JWKS as Microsoft metadata / JWKS

    Utente->>Browser: Clicca "Continua con Microsoft"
    Browser->>Backend: GET /auth/external/microsoft/start?redirect=/profilo.html
    Backend->>Backend: Valida redirect come path interno
    Backend->>Backend: Genera state, nonce e PKCE verifier/challenge
    Backend->>DB: Salva ExternalAuthState hashato con scadenza
    Backend-->>Browser: 302 redirect verso Microsoft /common/oauth2/v2.0/authorize
    Browser->>Microsoft: Richiesta authorize con client_id, scope, state, nonce, PKCE
    Microsoft-->>Utente: Mostra login account personale o work/school
    Utente->>Microsoft: Completa login e consenso, se consentito dal tenant
    alt Consenso negato o policy tenant blocca l'app
        Microsoft-->>Browser: Redirect callback con error
        Browser->>Backend: GET /auth/external/microsoft/callback?error=...
        Backend->>DB: Scrive audit di rifiuto Microsoft
        Backend-->>Browser: Redirect frontend con errore gestibile
        Browser-->>Utente: Mostra messaggio su consenso o policy tenant
    else Login completato
        Microsoft-->>Browser: Redirect callback con code e state
        Browser->>Backend: GET /auth/external/microsoft/callback?code=...&state=...
        Backend->>DB: Recupera e consuma ExternalAuthState
        Backend->>Microsoft: Scambia authorization code con token endpoint
        Microsoft-->>Backend: Restituisce ID token Microsoft
        Backend->>JWKS: Recupera metadata e chiavi pubbliche se non in cache
        JWKS-->>Backend: Metadata OIDC e chiavi firma
        Backend->>Backend: Valida firma, aud, exp, nonce, iss, tid, oid/sub
        Backend->>Backend: Estrae email o preferred_username email-like
        alt Token valido e identità collegabile
            Backend->>DB: Crea o collega UserExternalLogin Microsoft con tid + oid/sub
            Backend->>DB: Crea ExternalAuthExchangeCode one-time
            Backend-->>Browser: 302 a social-login-complete.html?code=...
            Browser->>Backend: POST /auth/external/exchange con exchange code
            Backend->>DB: Consuma exchange code e salva refresh token applicativo
            Backend-->>Browser: AuthResponseDTO CineBase
            Browser->>Browser: Salva token CineBase
            Browser-->>Utente: Reindirizza al path interno richiesto
        else Token non valido, email assente o account elevato
            Backend->>DB: Scrive audit di rifiuto Microsoft
            Backend-->>Browser: Redirect frontend con errore gestibile
            Browser-->>Utente: Mostra messaggio chiaro
        end
    end
```

Punti importanti:

- Microsoft deve essere configurato con `AzureADandPersonalMicrosoftAccount`.
- L'authority deve essere `common`.
- Un account personale Microsoft ha `tid` consumer Microsoft.
- Un account work/school ha `tid` del tenant organizzativo.
- Il backend deve usare `tid + oid` oppure `tid + sub` come identità stabile provider.
- `email` e `preferred_username` non devono essere usati come identificatore primario.
- Se l'utente appartiene a un tenant work/school che blocca il consenso, CineBase deve mostrare un errore comprensibile.

---

## 10. Creazione, collegamento e blocco account elevati

Quando il provider esterno restituisce un'identità valida, CineBase deve decidere cosa fare con l'account locale.

Casi possibili:

| Caso | Comportamento |
| --- | --- |
| Provider già collegato | Il backend autentica lo stesso utente locale, se è ancora `User` e non disabilitato. |
| Email non presente nel database | Il backend crea un nuovo account `User` social-only. |
| Email presente e ruolo `User` | Il backend può collegare il provider all'account esistente, secondo le regole provider-specifiche. |
| Email presente e ruolo `PowerUser` o `Admin` | Il backend rifiuta il social login e richiede login locale. |
| Utente social-only da promuovere | L'admin deve prima far impostare una password locale tramite link email. |

```mermaid
sequenceDiagram
    autonumber
    participant Backend as Backend FilmAPI
    participant DB as Database CineBase
    participant Audit as UserSecurityAuditLog

    Backend->>DB: Cerca UserExternalLogin per provider + providerUserId
    alt Provider già collegato
        DB-->>Backend: Restituisce User locale
    else Provider non collegato
        Backend->>DB: Cerca User per email applicativa normalizzata
        alt Utente inesistente
            Backend->>DB: Crea nuovo User con ruolo User e password locale assente
            Backend->>DB: Crea UserExternalLogin
            Backend->>Audit: Registra ExternalLoginLinked e ExternalLoginSucceeded
        else Utente User esistente
            Backend->>DB: Collega provider all'utente User
            Backend->>Audit: Registra ExternalLoginLinked
        else Utente PowerUser o Admin
            Backend->>Audit: Registra ExternalLoginRejectedElevatedRole
            Backend-->>Backend: Rifiuta login social
        end
    end
```

Questa logica impedisce che un provider esterno diventi una scorciatoia per entrare come amministratore.

---

## 11. Confronto tra login locale e social login

| Aspetto | Login locale CineBase | Social login Google/Microsoft |
| --- | --- | --- |
| Chi verifica l'identità iniziale | Backend CineBase tramite password BCrypt | Provider esterno tramite OIDC |
| Chi assegna il ruolo applicativo | Backend CineBase | Backend CineBase |
| Dove nasce la sessione CineBase | Backend CineBase | Backend CineBase dopo validazione provider |
| Token usati dal frontend | Token applicativi CineBase | Solo token applicativi CineBase dopo exchange |
| Token provider salvati | Non applicabile | Non devono essere salvati |
| Account `PowerUser`/`Admin` | Ammessi | Rifiutati |
| Rischio principale | Password debole o rubata | Linking errato, token non validato, open redirect |
| Controllo critico | BCrypt, rate limit, revoca refresh token | State, nonce, PKCE, validazione ID token, exchange code single-use |

La differenza più importante è che il social login non sostituisce la sicurezza applicativa. Google e Microsoft dicono chi è l'utente presso il provider, ma CineBase deve ancora decidere se quell'identità può entrare, quale utente locale rappresenta e quale ruolo possiede.

---

## 12. Controlli tecnici obbligatori

## 12.1 Controlli comuni a Google e Microsoft

Il backend deve controllare:

- `state` presente, valido, non scaduto e non riutilizzato;
- `nonce` coerente con quello salvato nello state;
- PKCE `code_verifier` coerente con il `code_challenge` inviato al provider;
- redirect iniziale limitato a path relativi interni;
- authorization code scambiato solo dal backend;
- ID token validato con metadata OIDC ufficiali;
- `aud` uguale al client ID configurato;
- `exp` non scaduto;
- provider access token e provider refresh token non persistiti;
- exchange code CineBase hashato o comunque non riutilizzabile, breve e single-use;
- refresh token applicativo salvato e ruotato secondo il modello CineBase;
- audit per successi, linking e rifiuti.

## 12.2 Controlli Google

Il backend deve controllare:

- `email` presente;
- `email_verified == true`;
- nessun vincolo su dominio email;
- eventuale `hd` solo diagnostico.

## 12.3 Controlli Microsoft

Il backend deve controllare:

- app registration con `signInAudience = AzureADandPersonalMicrosoftAccount`;
- authority `common`;
- `tid` presente;
- issuer coerente con `tid`;
- `oid` o `sub` presente;
- identità provider salvata come `tid + oid/sub`;
- `email` o `preferred_username` email-like disponibile se serve creare o collegare account;
- nessun filtro hard-coded o configurabile su `issgreppi.it`, tenant specifici o altri domini nell'Iterazione 5;
- gestione esplicita di consenso negato e blocchi policy tenant.

## 12.4 Controlli RBAC

Il backend deve controllare:

- social login rifiutato se l'account locale collegato è `PowerUser`;
- social login rifiutato se l'account locale collegato è `Admin`;
- account creati via social sempre con ruolo `User`;
- promozione a `PowerUser` o `Admin` consentita solo ad admin;
- promozione di social-only bloccata finché non esiste password locale.

---

## 13. Errori tipici e troubleshooting

| Sintomo | Causa probabile | Controllo consigliato |
| --- | --- | --- |
| Redirect provider rifiutato | Redirect URI non registrato o diverso | Confrontare esattamente provider e `.env`. |
| `invalid_client` | `client_secret` errato o scaduto | Rigenerare il secret e aggiornare `.env`. |
| `invalid_grant` | Code scaduto, state riusato o PKCE errato | Verificare TTL state, code verifier e consumo single-use. |
| Google rifiuta email | `email_verified` assente o `false` | Controllare claim ID token e test fake. |
| Microsoft non restituisce email | Claim `email` assente e `preferred_username` non email-like | Rifiutare autocreazione/linking o introdurre flusso futuro di verifica email. |
| Microsoft blocca il login work/school | Policy tenant o consenso utente disabilitato | Mostrare errore chiaro e auditare il rifiuto. |
| Utente admin non entra con Google/Microsoft | Comportamento previsto | Usare login locale con password CineBase. |
| Browser viene reindirizzato a sito esterno | Open redirect | Validare sempre redirect come path relativo interno. |

---

## 14. Checklist operativa

Configurazione Google:

- [ ] progetto Google Cloud creato o selezionato;
- [ ] OAuth consent screen configurata;
- [ ] OAuth client `Web application` creato;
- [ ] redirect URI backend registrato;
- [ ] `GOOGLE_OAUTH_CLIENT_ID` configurato;
- [ ] `GOOGLE_OAUTH_CLIENT_SECRET` configurato;
- [ ] `GOOGLE_REQUIRE_EMAIL_VERIFIED=true`.

Configurazione Microsoft:

- [ ] app registration creata in Microsoft Entra;
- [ ] supported account types impostato su account personali e work/school;
- [ ] redirect URI backend registrato come piattaforma Web;
- [ ] client secret creato e copiato;
- [ ] `MICROSOFT_OAUTH_CLIENT_ID` configurato;
- [ ] `MICROSOFT_OAUTH_CLIENT_SECRET` configurato;
- [ ] `MICROSOFT_AUTHORITY=common`;
- [ ] `MICROSOFT_ACCEPT_PERSONAL_ACCOUNTS=true`;
- [ ] `MICROSOFT_ACCEPT_WORK_SCHOOL_ACCOUNTS=true`;
- [ ] nessuna allowlist Microsoft di tenant o domini introdotta.

Implementazione backend:

- [ ] state, nonce e PKCE implementati;
- [ ] ID token Google validato server-side;
- [ ] ID token Microsoft validato server-side;
- [ ] exchange code CineBase single-use;
- [ ] ruoli elevati rifiutati da social login;
- [ ] provider token non persistiti;
- [ ] audit log per successi e rifiuti;
- [ ] redirect esterni rifiutati.

Verifica manuale:

- [ ] login locale User funziona;
- [ ] login locale PowerUser funziona;
- [ ] login locale Admin funziona;
- [ ] login Google con account `gmail.com` funziona;
- [ ] login Google con account Google su dominio esterno funziona;
- [ ] login Microsoft con account personale funziona;
- [ ] login Microsoft con account work/school funziona, se disponibile;
- [ ] social login su account `PowerUser` o `Admin` viene rifiutato;
- [ ] consenso Microsoft negato produce messaggio chiaro;
- [ ] redirect malevolo non viene accettato.

---

## 15. Riferimenti ufficiali

Google:

- `https://developers.google.com/identity/protocols/oauth2`
- `https://developers.google.com/identity/openid-connect/openid-connect`
- `https://support.google.com/cloud/answer/10311615`

Microsoft:

- `https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app`
- `https://learn.microsoft.com/en-us/entra/identity-platform/single-and-multi-tenant-apps`
- `https://learn.microsoft.com/en-us/entra/identity-platform/v2-protocols-oidc`
- `https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-auth-code-flow`
- `https://learn.microsoft.com/en-us/entra/identity-platform/id-token-claims-reference`
- `https://learn.microsoft.com/en-us/entra/identity-platform/scopes-oidc`
- `https://learn.microsoft.com/en-us/entra/identity-platform/publisher-verification-overview`

Documentazione CineBase collegata:

- `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`
- `docs/project/dev_iteration/5/PianoDiLavoro.md`
