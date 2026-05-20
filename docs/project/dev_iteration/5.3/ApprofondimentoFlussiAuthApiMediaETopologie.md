# Approfondimento Flussi Auth, API, Media e Topologie Deploy - Iterazione 5.3

Data: 2026-05-20
Stato: **Documento di supporto**

---

## 1. Scopo

Questo documento chiarisce in modo operativo e dettagliato:

- come girano i flussi di login nella 5.3 target;
- che cosa viene scambiato tra browser, frontend, backend e provider esterno;
- quale giro fanno le normali chiamate `/api/*`;
- quale giro fanno le richieste `/media/*`;
- che cosa cambia tra frontend servito da `frontend/CineBase.Web` e frontend deployato su Vercel/Cloudflare;
- perché `HTTPS`, `same-origin`, `same-site`, `direct-backend` ed `edge-rewrite` contano davvero per la cookie-auth della 5.3.

Il focus non è sul codice attuale "così com'è", ma sull'architettura che la 5.3 vuole portare a regime, restando dentro il perimetro 5.2.

---

## 2. Premessa Importante

La 5.3 **non** cambia il modello architetturale di base fissato in 5.2.

Le regole restano:

- frontend `static-first`;
- backend separato e canonico sotto `/api/*` e `/media/*`;
- produzione standard `direct-backend`;
- preview auth-sensitive su `edge-rewrite` quando serve evitare topologie cross-site più deboli;
- `frontend/CineBase.Web` host minimale, non proxy applicativo canonico.

Quello che cambia davvero nella 5.3 è soprattutto la **gestione della sessione**:

| Aspetto | Stato attuale nel codice | Target 5.3 |
| --- | --- | --- |
| Access token | salvato in `localStorage` | tenuto solo in memoria JavaScript |
| Refresh token | salvato in `localStorage` | cookie `HttpOnly` |
| Login locale | risposta JSON con `access token` e `refresh token` solo dopo email verificata | body JSON con access token + `Set-Cookie` del refresh token |
| Register locale | crea account non verificato, invia email di attivazione e non apre sessione | può restare separato dal login anche nel modello con refresh cookie `HttpOnly` |
| Refresh | body JSON con refresh token raw | cookie inviato automaticamente dal browser |
| Logout | body con refresh token raw | revoca server-side guidata dal cookie refresh |
| Bootstrap dopo reload | legge storage locale | chiama refresh silenzioso per rigenerare l'access token in memoria |

Quindi il **giro di rete** resta in larga parte quello della 5.2, ma cambia **dove vivono i token** e **quali richieste devono usare `credentials: 'include'`**.

---

## 3. Attori Coinvolti

Per leggere bene i flussi conviene distinguere questi attori:

- `Browser`: riceve HTML, CSS, JS, mantiene cookie e memoria runtime.
- `Frontend host`: o `frontend/CineBase.Web` su ASP.NET Core, oppure il deploy statico/edge Vercel/Cloudflare.
- `Backend FilmAPI`: espone `/api/*`, `/media/*` e le callback tecniche `/auth/external/*/callback`.
- `Provider esterno`: Google o Microsoft/Entra ID.
- `Reverse proxy / load balancer`: eventuale Nginx, Traefik, HAProxy, ALB, ecc.
- `DB`: persiste utenti, refresh token, stato login esterno, codici di exchange e altri dati applicativi.
- `Storage media`: filesystem condiviso, volume o object storage da cui il backend serve `/media/*`.

Il browser **non** parla mai direttamente con DB o storage interno.

---

## 4. Scenario A - Frontend Servito da ASP.NET Core

## 4.1 Che cosa significa davvero in 5.2/5.3

Nel modello 5.2/5.3 `frontend/CineBase.Web`:

- serve HTML, CSS, JS e route canoniche frontend;
- non fa più da proxy applicativo di default per `/api` o `/media`;
- non è il posto in cui vive la sessione;
- è solo il server che consegna il pacchetto frontend al browser.

Quindi, nel caso standard `direct-backend`, il giro reale è:

1. browser -> frontend ASP.NET Core per le pagine e gli asset statici;
2. browser -> backend per `/api/*`;
3. browser -> backend per `/media/*`.

Il frontend ASP.NET Core non vede le normali chiamate API o media, a meno che non sia il **reverse proxy esterno** a fare routing same-origin per conto suo.

---

## 4.2 Flusso di Attivazione Account Locale - Stato attuale 5.3

Prima ancora della migrazione completa a `access token` in memoria + cookie `HttpOnly`, il progetto ora separa già in modo esplicito:

- registrazione locale;
- attivazione account via email;
- primo login locale.

### Sequenza attuale

1. Il browser carica `/registrati` dal frontend.
2. Il frontend chiama `POST /api/auth/register`.
3. Il backend crea l'utente locale in stato non verificato e genera un token monouso `EmailVerification`.
4. Il backend invia una mail con link frontend `/account/verifica-email?token=...`.
5. Il browser non riceve token di sessione in risposta alla registrazione.
6. Quando l'utente apre il link, la pagina pubblica chiama `POST /api/auth/email-verification/confirm`.
7. Solo dopo la conferma dell'email il login locale può emettere i token applicativi.

### Nota operativa

Se l'utente prova ad accedere con password corretta ma email non ancora verificata, il backend risponde con un errore strutturato `email_verification_required` e il frontend offre il reinvio del link tramite `POST /api/auth/email-verification/resend`.

## 4.3 Flusso di Login Locale con Credenziali - Target 5.3

Caso canonico: frontend `https://www.cinebase.example`, backend `https://api.cinebase.example`.

### Sequenza

1. Il browser chiede `/accedi` al frontend ASP.NET Core.
2. Il frontend ASP.NET Core restituisce `login.html`, JS, CSS e `runtime-config.js`.
3. Il JS frontend legge `apiBaseUrl` assoluta, per esempio `https://api.cinebase.example/api`.
4. L'utente invia email e password.
5. Il browser esegue `POST https://api.cinebase.example/api/auth/login`.
6. La richiesta deve usare `credentials: 'include'`, anche se il cookie refresh ancora non esiste, perché la risposta deve poter impostare `Set-Cookie`.
7. Il backend valida le credenziali, legge/scrive sul DB e crea:
   - access token JWT;
   - refresh token persistito lato server;
   - eventuali record di audit/security.
8. Il backend risponde con:
   - body JSON con `accessToken`, `user`, `expiresAt`;
   - header `Set-Cookie` del refresh token `HttpOnly`.
9. Il browser:
   - salva l'access token solo in memoria JS;
   - salva il refresh token come cookie del dominio backend;
   - non rende il refresh token leggibile a JavaScript.

### Che cosa si scambia davvero

- browser -> backend: credenziali utente e, se mantenuto, `deviceId`;
- backend -> browser: access token JSON, metadata utente e `Set-Cookie` del refresh token;
- backend -> DB: lookup utente, scrittura refresh token, audit login.

### Diagramma

```mermaid
sequenceDiagram
    participant Browser
    participant Frontend as Frontend ASP.NET Core
    participant Backend as Backend FilmAPI
    participant DB

    Browser->>Frontend: GET /accedi
    Frontend-->>Browser: HTML + JS + runtime-config
    Browser->>Backend: POST https://api.../api/auth/login\ncredentials: include
    Backend->>DB: verifica utente + crea refresh token
    Backend-->>Browser: 200 JSON(access token, user)\nSet-Cookie refresh token
    Note over Browser: access token solo in memoria\nrefresh token solo come cookie HttpOnly
```

---

## 4.3 Bootstrap Auth Dopo Reload Pagina

Questo è il pezzo più importante da capire quando l'access token non è più persistito.

Dopo un reload della pagina:

1. il browser ricarica HTML e JS dal frontend ASP.NET Core;
2. la memoria JS è vuota, quindi l'access token non c'è più;
3. il frontend chiama il backend per fare refresh silenzioso;
4. il browser invia automaticamente il refresh cookie al backend;
5. il backend valida il cookie, ruota il refresh token e restituisce un nuovo access token nel body;
6. il frontend rimette l'access token in memoria e continua il bootstrap della pagina.

Nel target 5.3 questo flusso sostituisce il vecchio comportamento "leggi subito i token da `localStorage`".

### Scambio reale

- browser -> backend: `POST /api/auth/refresh` con `credentials: 'include'`;
- backend -> DB: lookup refresh token, verifica expiry/revoca/device, rotazione refresh token;
- backend -> browser: nuovo access token nel body + nuovo `Set-Cookie` del refresh token.

---

## 4.4 Login con Provider Esterno - Target 5.3

Il login esterno ha un giro più lungo e coinvolge due redirect browser e uno scambio server-to-server con il provider.

Nel codice attuale il backend usa già il pattern:

1. `start`;
2. callback backend;
3. redirect al frontend con exchange code;
4. `POST /api/auth/external/exchange` per ottenere i token.

Questo pattern può restare valido anche in 5.3. Cambia il fatto che il refresh token non verrà più restituito come stringa leggibile dal frontend, ma come cookie.

### Sequenza completa

1. L'utente clicca "Accedi con Google" o "Accedi con Microsoft" nella pagina frontend.
2. Il browser viene rediretto a `GET https://api.cinebase.example/api/auth/external/google/start?redirect=...`.
3. Il backend genera e persiste nel DB:
   - `state` hashato;
   - `nonce`;
   - `codeVerifier` PKCE;
   - path di redirect frontend finale.
4. Il backend risponde con `302` verso il provider esterno.
5. Il browser va sul provider esterno e l'utente si autentica lì.
6. Il provider redirige il browser al callback backend, per esempio `https://api.cinebase.example/auth/external/google/callback`.
7. Il backend:
   - valida `state`;
   - scambia il `code` con il provider in server-to-server;
   - trova o crea l'utente locale;
   - crea un exchange code corto e monouso nel DB;
   - redirige il browser al frontend, per esempio `https://www.cinebase.example/accesso/social/callback?code=...`.
8. Il browser carica la pagina frontend `/accesso/social/callback`.
9. Il JS della pagina chiama `POST https://api.cinebase.example/api/auth/external/exchange` con l'exchange code.
10. Il backend consuma l'exchange code, genera sessione applicativa e risponde con:
    - body JSON con access token e user info;
    - `Set-Cookie` del refresh token.
11. Il frontend salva l'access token solo in memoria e prosegue.

### Che cosa si scambia davvero

- browser -> provider: interazione utente e autorizzazione;
- backend -> provider: token exchange server-to-server;
- backend -> DB: stato auth esterna, exchange code, utente, refresh token;
- backend -> browser: redirect e poi risposta JSON + cookie.

### Diagramma

```mermaid
sequenceDiagram
    participant Browser
    participant Frontend as Frontend ASP.NET Core
    participant Backend as Backend FilmAPI
    participant Provider as Google/Microsoft
    participant DB

    Browser->>Frontend: GET /accedi
    Frontend-->>Browser: pagina login
    Browser->>Backend: GET /api/auth/external/google/start
    Backend->>DB: salva state + PKCE + redirectPath
    Backend-->>Browser: 302 al provider
    Browser->>Provider: login esterno
    Provider-->>Browser: 302 a /auth/external/google/callback
    Browser->>Backend: GET callback con code + state
    Backend->>Provider: token exchange server-to-server
    Backend->>DB: valida state, trova/crea utente, crea exchange code
    Backend-->>Browser: 302 a /accesso/social/callback?code=...
    Browser->>Frontend: GET /accesso/social/callback
    Frontend-->>Browser: pagina callback frontend
    Browser->>Backend: POST /api/auth/external/exchange\ncredentials: include
    Backend->>DB: consuma exchange code + crea refresh token
    Backend-->>Browser: 200 JSON(access token, user)\nSet-Cookie refresh token
```

### Nota cruciale

Il provider esterno non parla con il frontend ASP.NET Core.

Il provider parla con il **backend callback endpoint**, perché:

- il backend deve validare `state` e PKCE;
- il backend deve fare lo scambio server-to-server del codice OAuth/OIDC;
- il frontend non deve conoscere client secret o dettagli sensibili del provider.

---

## 4.5 Altre Chiamate API nel Caso Frontend ASP.NET Core

Nel caso standard `direct-backend` il giro delle normali API è semplice:

1. browser -> frontend ASP.NET Core solo per HTML/JS/CSS;
2. browser -> backend direttamente per `GET/POST/PUT/DELETE /api/*`;
3. backend -> DB/storage interno;
4. backend -> browser con JSON.

### Esempi concreti

- `GET /api/programmazione/films`
- `GET /api/profilo`
- `POST /api/checkout/...`
- `PUT /api/profilo`
- `POST /api/auth/me/legal-acceptance`
- `POST /api/media/covers` per upload copertine amministrative

### Che cosa cambia in 5.3

Per la maggior parte delle API applicative non cambia il giro fisico.

Cambia solo che:

- le richieste protette continueranno a portare `Authorization: Bearer <access token>`;
- quando l'access token non c'è o scade, il frontend dovrà fare refresh silenzioso prima o al primo `401`;
- gli endpoint auth cookie-based dovranno usare `credentials: 'include'`.

---

## 4.6 Flusso di `/media` nel Caso Frontend ASP.NET Core

Le richieste `/media/*` sono diverse dalle API JSON.

Di norma il browser chiede direttamente al backend:

1. il frontend costruisce la URL finale tramite `mediaBaseUrl`;
2. il browser richiede l'immagine o il file al backend;
3. il backend legge il file dallo storage media;
4. il backend restituisce i byte al browser.

Quindi, nel caso canonico:

- browser -> backend `/media/...`
- non browser -> frontend ASP.NET Core -> backend

### Distinzione utile

- `GET /media/...` = recupero file/immagine pubblica;
- `POST /api/media/covers` = operazione applicativa di upload, quindi passa dal namespace API e non da `/media`.

### Nota operativa se hai più container backend

Se il reverse proxy bilancia più istanze backend, lo storage media deve essere condiviso.

Altrimenti può succedere questo:

1. l'upload va sull'istanza backend A;
2. la GET `/media/...` finisce sull'istanza backend B;
3. l'istanza B non trova il file, se il file era solo sul disco locale di A.

Quindi in multi-istanza servono volume condiviso o object storage.

---

## 4.7 Variante: Reverse Proxy Same-Origin Davanti ai Container

Se il tuo reverse proxy espone un solo host pubblico e instrada:

- `/` al frontend ASP.NET Core;
- `/api/*` al backend;
- `/media/*` al backend;

allora **dal punto di vista del browser** stai facendo una topologia same-origin.

Questa topologia non è il `direct-backend` canonico della 5.2, ma è concettualmente equivalente a un `edge-rewrite` fatto dal tuo reverse proxy invece che da Vercel/Cloudflare.

In quel caso:

- il browser vede un solo origin;
- CORS browser non servono;
- il cookie refresh può essere scoped all'host pubblico unico;
- il frontend runtime deve essere coerente con URL relative `/api` e `/media`.

Questa è una scelta infrastrutturale possibile, ma va trattata come eccezione deliberata, non come comportamento implicito del frontend ASP.NET Core.

---

## 5. Scenario B - Frontend Deployato su Vercel o Cloudflare

## 5.1 Che cosa viene deployato davvero

Con Vercel/Cloudflare non stai deployando un server frontend applicativo classico.

Stai deployando un **pacchetto statico generato** da `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs` che contiene:

- HTML, CSS e JS del frontend;
- `js/runtime-config.js` riscritto per la topologia scelta;
- `vercel.json` oppure `_redirects` + `_headers`;
- `robots.txt` e `sitemap.xml` dove previsto;
- eventuali prerender build-time in `/_prerender/`.

Il provider poi distribuisce questi artefatti sulla propria rete edge.

### Implicazione reale

Sì: puoi avere più edge node / PoP / server distribuiti.

Però in questa architettura:

- l'edge non deve custodire stato di sessione applicativa;
- i file statici e le regole di rewrite/header vengono replicate/distribuite;
- ogni richiesta può essere servita da un edge node diverso;
- l'autenticazione vera resta tra browser e backend, con stato persistito nel DB backend.

Questa è proprio una ragione per cui il modello 5.3 è sensato:

- access token stateless nel browser;
- refresh token verificato dal backend su storage condiviso;
- nessuna dipendenza da session affinity edge.

---

## 5.2 Produzione Vercel/Cloudflare in `direct-backend`

Caso tipico:

- frontend: `https://www.cinebase.example` su Vercel/Cloudflare;
- backend: `https://api.cinebase.example` su infrastruttura backend separata.

### Caricamento pagina

1. Il browser chiede `https://www.cinebase.example/...`.
2. Il provider edge restituisce HTML/JS/CSS dal nodo più vicino o da cache valida.
3. `runtime-config.js` contiene `apiBaseUrl = 'https://api.cinebase.example/api'` e `mediaBaseUrl = 'https://api.cinebase.example/media'`.

### Login locale

1. L'utente invia credenziali dalla pagina servita dall'edge.
2. Il browser chiama direttamente `https://api.cinebase.example/api/auth/login`.
3. Il backend risponde con access token nel body e refresh cookie sul dominio `api.cinebase.example`.
4. Le future chiamate API protette vanno direttamente al backend.

### API normali

Il giro è:

1. browser -> edge per HTML/JS/CSS;
2. browser -> backend per `/api/*`.

L'edge non tocca le API in produzione `direct-backend`.

### `/media`

Anche qui il giro è diretto:

1. il frontend genera URL tipo `https://api.cinebase.example/media/...`;
2. il browser scarica il file dal backend.

---

## 5.3 Preview Vercel/Cloudflare in `edge-rewrite`

Qui il punto chiave è che il browser non parla direttamente con il backend preview.

`runtime-config.js` viene generato con:

- `apiBaseUrl = '/api'`
- `mediaBaseUrl = '/media'`
- `deploymentMode = 'edge-rewrite'`

e il provider genera regole globali di rewrite:

- `/api/*` -> backend preview `/api/*`
- `/media/*` -> backend preview `/media/*`

### Flusso login locale

1. Il browser carica `https://preview-branch.vercel.app/...` oppure l'host preview Cloudflare.
2. Il JS frontend chiama `POST /api/auth/login` sulla **stessa origine preview**.
3. L'edge node riceve la richiesta e la inoltra al backend preview configurato.
4. Il backend preview risponde con JSON + `Set-Cookie` del refresh token.
5. Il browser associa il cookie all'host preview visibile al browser, perché la risposta gli arriva come risposta della preview same-origin.
6. Da quel momento refresh e logout possono passare sempre da `/api/auth/...` same-origin, senza CORS browser.

### Diagramma

```mermaid
sequenceDiagram
    participant Browser
    participant Edge as Vercel/Cloudflare Edge
    participant Backend as Backend Preview
    participant DB

    Browser->>Edge: GET /accedi
    Edge-->>Browser: HTML + JS + runtime-config (/api, /media)
    Browser->>Edge: POST /api/auth/login
    Edge->>Backend: forward /api/auth/login
    Backend->>DB: verifica utente + crea refresh token
    Backend-->>Edge: 200 JSON + Set-Cookie
    Edge-->>Browser: 200 JSON + Set-Cookie
    Note over Browser: cookie associato all'host preview\naccess token solo in memoria JS
```

### API normali in preview

Il giro è:

1. browser -> preview host `/api/...`;
2. edge -> backend preview `/api/...`;
3. backend preview -> DB;
4. backend preview -> edge -> browser.

### `/media` in preview

Il giro è simile:

1. browser -> preview host `/media/...`;
2. edge -> backend preview `/media/...`;
3. backend -> storage media;
4. backend -> edge -> browser.

Quindi, in preview `edge-rewrite`, il browser vede tutto same-origin, ma dietro c'è un hop in più edge -> backend.

---

## 5.4 Login con Provider Esterno su Vercel/Cloudflare

Qui serve distinguere tra **produzione** e **preview**, perché il problema non è solo il cookie ma anche la registrazione delle callback presso Google/Microsoft.

## Produzione `direct-backend`

Il flusso è sostanzialmente identico al caso frontend ASP.NET Core:

1. pagina login servita dall'edge;
2. browser -> backend `https://api.cinebase.example/api/auth/external/.../start`;
3. backend -> provider;
4. provider -> backend callback `https://api.cinebase.example/auth/external/.../callback`;
5. backend -> redirect al frontend `https://www.cinebase.example/accesso/social/callback?...`;
6. frontend -> backend `/api/auth/external/exchange`;
7. backend -> browser con access token + refresh cookie.

## Preview `edge-rewrite`

Per login/password normale il preview `edge-rewrite` è pulito.

Per provider esterno, invece, c'è un vincolo reale in più:

1. il provider richiede redirect URI pubbliche e pre-registrate;
2. il backend deve sapere a quale URL frontend ritornare dopo il callback;
3. gli URL preview casuali `*.vercel.app` o `*.pages.dev` cambiano spesso e non sono ideali per Google/Microsoft.

### In pratica

Per testare davvero il social login in preview hai bisogno di almeno una di queste condizioni:

1. dominio preview stabile e già registrato nel provider;
2. custom preview domain sotto un dominio controllato da te;
3. staging auth dedicato, più stabile di una preview effimera per commit.

Quindi `edge-rewrite` risolve bene il problema cookie/CORS della preview, ma **non elimina da solo** il problema pratico delle callback OIDC/OAuth su URL dinamiche.

---

## 6. HTTPS, Origin, Site e SameSite

## 6.1 Definizioni da non confondere

### Origin

Un `origin` è dato da:

- schema;
- host;
- porta.

Esempi:

- `https://www.cinebase.example`
- `https://api.cinebase.example`
- `https://preview-123.vercel.app`

Sono origin diversi perché cambia almeno l'host.

### Site

Nel senso dei cookie `SameSite`, conta il `site` registrabile visto dal browser, in modo ormai tipicamente **schemeful**:

- `https://www.cinebase.example` e `https://api.cinebase.example` = cross-origin ma same-site;
- `https://preview-123.vercel.app` e `https://api-preview.cinebase.example` = cross-origin e cross-site;
- `https://preview-123.vercel.app/api` = same-origin e same-site rispetto alla preview.

Questa distinzione è il cuore della FASE 0 della 5.3.

---

## 6.2 Scenario Richiesto 1 - Reverse Proxy + Container Docker + Nessun HTTPS

Qui bisogna distinguere due casi diversi, perché spesso si mescolano.

### Caso 1A - Nessun HTTPS visto dal browser

Esempio:

- browser -> `http://frontend.example.local`
- browser -> `http://api.example.local`

In questo caso:

- `same-site` può anche risultare vero se host e schema sono coerenti;
- ma il cookie `Secure` non può essere usato in modo serio;
- quindi il modello target 5.3 **non è adatto come deploy finale di produzione**.

In altre parole:

- il problema non è solo `SameSite`;
- il problema è che la 5.3 vuole un refresh cookie `HttpOnly; Secure`;
- senza HTTPS pubblico, quel requisito non è davvero soddisfatto.

### Caso 1B - HTTPS al reverse proxy, HTTP solo tra proxy e container interni

Esempio:

- browser -> `https://www.cinebase.example` sul reverse proxy;
- reverse proxy -> frontend container via HTTP interno;
- reverse proxy -> backend container via HTTP interno.

Questo caso è molto diverso dal precedente ed è normalmente accettabile.

Per il browser infatti conta l'URL pubblica che vede:

- se il browser vede `https://...`, il cookie `Secure` funziona;
- `SameSite` viene deciso sul dominio pubblico visto dal browser;
- il fatto che tra proxy e container ci sia HTTP interno non cambia il calcolo `same-site` lato browser.

### Quindi il punto chiave è

`SameSite` e `Secure` si valutano sul traffico **browser -> endpoint pubblico**, non sul traffico interno Docker.

Il DB in container non ha nessun ruolo nel calcolo `same-site`.

### Effetto del load balancer

Se hai più backend dietro il bilanciatore, per la 5.3 devono essere condivisi:

- `JWT_SECRET`, issuer e audience;
- DB con refresh token, external auth state ed exchange code;
- storage media;
- configurazioni cookie coerenti su tutte le istanze.

Se queste condizioni tengono, non ti serve session affinity stretta sul backend.

---

## 6.3 Scenario Richiesto 2 - Deploy su Vercel/Cloudflare

Qui il provider edge pubblica il frontend su HTTPS e distribuisce i file statici e le regole di routing sulla propria rete.

### Produzione

Caso raccomandato:

- frontend custom domain: `https://www.cinebase.example`;
- backend custom domain: `https://api.cinebase.example`.

In questa configurazione:

- il browser vede due origin diversi;
- ma i due host restano same-site;
- `SameSite=Strict` è praticabile;
- CORS restano necessari perché è cross-origin;
- il refresh cookie resta host-only sul dominio backend.

### Preview

Se la preview è, per esempio:

- `https://branch-123.vercel.app`
- backend preview `https://api-preview.cinebase.example`

allora siamo in un caso cross-site.

Qui `direct-backend` con cookie `SameSite=Strict` non è la strada pulita, perché:

- il browser sarebbe su `vercel.app`;
- il cookie refresh apparterrebbe a `cinebase.example`;
- il contesto non sarebbe più same-site.

Per questo la FASE 0 ha chiuso la decisione:

- preview auth-sensitive -> `edge-rewrite`.

### Che cosa significa davvero avere più edge server

Vuol dire che:

1. la richiesta del browser può arrivare al nodo edge A oggi e al nodo edge B domani;
2. le regole `rewrites`, `headers`, `redirects` e gli asset statici sono distribuiti globalmente;
3. l'edge non deve contenere lo stato login del tuo utente;
4. il vero stato auth sta in:
   - cookie nel browser;
   - refresh token store nel backend/DB;
   - access token in memoria nella pagina attuale.

Quindi avere molti edge node non rompe il modello 5.3, proprio perché il modello non si basa su stato applicativo salvato nell'edge.

---

## 7. Matrice Riassuntiva dei Giri di Rete

| Scenario | HTML/JS/CSS | Login/API protette | `/media/*` | CORS browser | Cookie refresh | Nota principale |
| --- | --- | --- | --- | --- | --- | --- |
| Frontend ASP.NET Core + produzione `direct-backend` | browser -> frontend ASP.NET Core | browser -> backend diretto | browser -> backend diretto | Sì | host-only sul backend | È il modello canonico se il reverse proxy pubblica frontend e backend su host distinti same-site |
| Frontend ASP.NET Core + reverse proxy same-origin | browser -> reverse proxy -> frontend | browser -> reverse proxy `/api` -> backend | browser -> reverse proxy `/media` -> backend | No | host unico pubblico | È concettualmente un `edge-rewrite` fatto dal tuo reverse proxy |
| Vercel/Cloudflare produzione `direct-backend` | browser -> edge | browser -> backend diretto | browser -> backend diretto | Sì | host-only sul backend | Edge serve solo frontend e regole statiche |
| Vercel/Cloudflare preview `edge-rewrite` | browser -> edge | browser -> edge `/api` -> backend preview | browser -> edge `/media` -> backend preview | No | host-only sull'origine preview visibile al browser | È la strada raccomandata per test auth in preview |

---

## 8. Conclusione Operativa

La chiave per leggere correttamente la 5.3 è questa:

1. il frontend, sia ASP.NET Core sia Vercel/Cloudflare, consegna la UI al browser;
2. il backend resta l'unico punto che crea, ruota, revoca e verifica davvero la sessione;
3. in `direct-backend` il browser parla direttamente al backend per API e media;
4. in `edge-rewrite` il browser parla all'origin frontend e l'edge inoltra verso il backend;
5. `HTTPS` e `same-site` si valutano sempre dal punto di vista del browser, non dalla topologia interna Docker;
6. i preview edge risolvono bene il problema cookie/CORS, ma il login con provider esterni richiede comunque URL pubbliche stabili e registrate.

Se si tiene ferma questa mappa mentale, la 5.3 diventa molto più leggibile:

- non stiamo introducendo una nuova architettura complessa;
- stiamo rendendo più sicura la stessa architettura 5.2, spostando il refresh token fuori da JavaScript e chiarendo bene dove passano richieste, cookie e redirect.

---

## Riferimenti

- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js`
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `frontend/CineBase.Web/edge/routes-manifest.json`
- `frontend/CineBase.Web/edge/vercel.json`
- `frontend/CineBase.Web/edge/_redirects`
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`
- `backend/FilmAPI/Services/AuthService.cs`
- `backend/FilmAPI/Services/ExternalAuthService.cs`
- `backend/FilmAPI/Services/FrontendEnvironment.cs`
