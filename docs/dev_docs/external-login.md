# Login con Provider Esterni (Google, Microsoft)

## Panoramica

CineBase supporta l'autenticazione tramite provider OAuth 2.0 / OpenID Connect: **Google** e **Microsoft** (Entra ID / Azure AD). Il flusso utilizza **PKCE** (Proof Key for Code Exchange) per la sicurezza, senza richiedere un client secret nel frontend.

## Provider implementati

| Provider | Classe | File |
|---|---|---|
| Google | `GoogleExternalAuthProvider` | `Services/GoogleExternalAuthProvider.cs` (189 righe) |
| Microsoft | `MicrosoftExternalAuthProvider` | `Services/MicrosoftExternalAuthProvider.cs` (240 righe) |

Entrambi implementano l'interfaccia `IExternalAuthProvider` e sono registrati come servizi scoped con `HttpClient` dedicato. Sono attivi solo se configurati (client ID e secret validi, non placeholder).

## Flusso OAuth completo

```mermaid

sequenceDiagram
    participant Browser
    participant API as FilmAPI
    participant Provider as Google/Microsoft
    participant DB as MariaDB

    Note over Browser: 1. Avvio
    Browser->>API: GET /api/auth/external/google/start?redirect=/
    API->>API: Genera state, nonce, PKCE verifier+challenge
    API->>DB: Salva ExternalAuthState
    API-->>Browser: 302 Redirect a Google (con state, challenge, nonce)

    Note over Browser: 2. Autenticazione presso il provider
    Browser->>Provider: Login e consenso
    Provider-->>Browser: 302 Redirect alla callback (code + state)

    Note over Browser: 3. Callback
    Browser->>API: GET /auth/external/google/callback (code + state)
    API->>DB: Cerca ExternalAuthState per state hash
    API->>API: Verifica state valido, non consumato, non scaduto
    API->>Provider: POST /token (code + code_verifier)
    Provider-->>API: ID token + access token
    API->>API: Valida id_token (firma, audience, nonce)
    API->>API: Estrae user info (sub, email, name)
    API->>DB: Cerca o crea User e UserExternalLogin
    API->>DB: Genera ExternalAuthExchangeCode
    API->>DB: Marca state come consumato
    API-->>Browser: 302 Redirect a /accesso/social/callback

    Note over Browser: 4. Scambio codice
    Browser->>API: POST /api/auth/external/exchange (code + deviceId)
    API->>DB: Cerca ExchangeCode per hash
    API->>API: Verifica valido, non consumato, non scaduto
    API->>API: Genera JWT access token + refresh token
    API->>DB: Salva refresh token, consuma exchange code
    API-->>Browser: 200 OK (accessToken, refreshToken, user)
    Note right of API: Set-Cookie: cinebase_refresh
    Browser->>Browser: Salva token e user, redirect alla pagina
```

## Dettagli di sicurezza

### PKCE

Ogni richiesta di autorizzazione genera:
- `code_verifier`: stringa random Base64URL (32 byte)
- `code_challenge`: `SHA256(code_verifier)` codificato Base64URL

Il code verifier viene salvato in `ExternalAuthState` e usato solo al momento dello scambio del codice, impedendo attacchi di authorization code interception.

### State e Nonce

- **State**: hash SHA256 salvato nel DB (10 minuti TTL), previene CSRF
- **Nonce**: incluso nell'ID token, previene replay attack

### Exchange Code

Dopo il callback OAuth, l'API non restituisce direttamente i token JWT. Genera invece un **codice di scambio temporaneo** (2 minuti TTL, monouso) e reindirizza il browser a una pagina frontend. Il frontend scambia questo codice con i veri token JWT via `POST /api/auth/external/exchange`.

Questo pattern evita di esporre token nell'URL (sicurezza) e permette al frontend di gestire il flusso di login in modo pulito.

### Vincoli

- **Account con ruoli elevati** (Admin, PowerUser, CinemaStaff) **non possono usare social login**. Se un utente con ruolo > User tenta il login social, riceve un errore e deve usare la password locale. Questo è verificato sia in `FindOrCreateUserAsync` per utenti esistenti, sia bloccando l'accesso se il ruolo non è `User`.

- **Email verification**: Google richiede il claim `email_verified: true`. Microsoft richiede il claim `email` presente e verificato.

### Account linking

Se un utente esiste già (stessa email) e tenta il login con un provider social:
1. Il provider esterno viene **linkato** all'account esistente (nuovo `UserExternalLogin`)
2. Se l'email del provider è verificata e l'account non lo è ancora, viene automaticamente verificata
3. Il login procede normalmente

### Account social-only

Un utente creato tramite social login ha `LocalCredentialsEnabled = false` e `PasswordHash = null`. Può successivamente impostare una password locale tramite `POST /api/auth/set-password/request` (richiede un link email).

## Configurazione

### Variabili d'ambiente

| Variabile | Descrizione |
|---|---|
| `GOOGLE_OAUTH_CLIENT_ID` | Client ID Google Cloud Console |
| `GOOGLE_OAUTH_CLIENT_SECRET` | Client Secret Google |
| `GOOGLE_OAUTH_REDIRECT_URI` | URI di callback (es. `https://api.cinebase.it/auth/external/google/callback`) |
| `MICROSOFT_OAUTH_CLIENT_ID` | Client ID Microsoft Entra |
| `MICROSOFT_OAUTH_CLIENT_SECRET` | Client Secret Microsoft |
| `MICROSOFT_OAUTH_REDIRECT_URI` | URI di callback Microsoft |
| `MICROSOFT_AUTHORITY` | Autority URL (es. `https://login.microsoftonline.com/common`) |
| `AUTH_EXTERNAL_STATE_TTL_MINUTES` | TTL state (default: 10) |
| `AUTH_EXTERNAL_EXCHANGE_TTL_MINUTES` | TTL exchange code (default: 2) |

### Provider visibility

L'endpoint `GET /api/auth/external/providers` restituisce solo i provider effettivamente configurati. Se le credenziali non sono impostate (valori vuoti o placeholder), il provider non appare nella UI di login.

## Endpoint

| Endpoint | Metodo | Descrizione |
|---|---|---|
| `/api/auth/external/providers` | GET | Lista provider configurati |
| `/api/auth/external/{google\|microsoft}/start` | GET | Avvia flusso OAuth |
| `/auth/external/{google\|microsoft}/callback` | GET | Callback dal provider (root-level) |
| `/api/auth/external/exchange` | POST | Scambia exchange code con JWT |
