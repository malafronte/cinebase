# Tutorial: Frontend ASP.NET Core, Reverse Proxy e Container - Concetti e Flussi

Data: 2026-05-17
Stato: **Documento di supporto**

---

## 1. Scopo

Questo tutorial serve a chiarire lo scenario in cui il frontend viene servito da ASP.NET Core, mentre l'applicazione gira dentro container e un reverse proxy decide come esporre i servizi al browser.

L'obiettivo è spiegare in modo semplice ma accurato:

- quali attori esistono in questo scenario;
- quali topologie sono possibili;
- che giro fanno login, API e `/media`;
- che differenza c'è tra esporre frontend e backend su host separati o dietro lo stesso host pubblico;
- perché questo scenario è importante per il percorso didattico che poi proseguirà in iterazione 6.

---

## 2. Nota di Perimetro: Cosa Copre e Cosa Non Copre Questo Documento

Questo documento **non** è un runbook di containerizzazione.

Non contiene ancora:

- file `Dockerfile`;
- file `docker compose`;
- manifest o template Azure Container Apps;
- passaggi operativi Azure CLI o portale.

Motivo:

- nel repository attuale questi artefatti non sono ancora presenti;
- il percorso didattico reale dichiarato è:
  1. containerizzazione locale con `docker compose`;
  2. deployment vero su Azure con `Azure Container Apps (ACA)`;
- questo filone sarà oggetto della futura **iterazione 6**, non della 5.3.

Quindi qui fissiamo i **concetti architetturali** che serviranno poi nella 6.

---

## 3. Gli Attori dello Scenario

Nel caso "frontend ASP.NET Core + reverse proxy + container" conviene immaginare questi attori:

- `Browser`
- `Reverse proxy pubblico`
- `Container frontend ASP.NET Core`
- `Container backend FilmAPI`
- `DB`
- `Storage media`

### Ruolo di ciascuno

#### Browser

È il client reale dell'utente.

Vede solo:

- URL pubbliche;
- HTML, CSS, JS;
- cookie;
- risposte HTTP.

#### Reverse proxy pubblico

È il punto di ingresso pubblico.

Può decidere, per esempio:

- che le richieste verso `/` vadano al frontend;
- che `/api/*` vada al backend;
- che `/media/*` vada al backend;
- oppure che `www.cinebase.example` e `api.cinebase.example` vadano a due servizi diversi.

#### Container frontend ASP.NET Core

Nel modello 5.2/5.3 deve restare un host minimale di pagine e asset.

Non deve diventare di nuovo il proxy applicativo implicito del prodotto.

#### Container backend FilmAPI

Espone:

- `/api/*`
- `/media/*`
- callback tecniche esterne come `/auth/external/.../callback`

#### DB

Contiene:

- utenti;
- refresh token;
- stati di auth esterna;
- exchange code;
- dati applicativi.

#### Storage media

Contiene i file serviti poi dal backend sotto `/media/*`.

---

## 4. Le Due Topologie da Capire Bene

In questo scenario le topologie che devi distinguere bene sono soprattutto due.

## 4.1 Topologia A - `direct-backend` con host pubblici separati

Esempio:

- frontend pubblico: `https://www.cinebase.example`
- backend pubblico: `https://api.cinebase.example`

Dietro le quinte potresti avere comunque:

- reverse proxy o load balancer davanti ai container;
- container frontend ASP.NET Core;
- container backend;
- DB e storage media.

Ma dal punto di vista del browser succede questo:

1. il browser chiede la UI a `https://www.cinebase.example`;
2. il browser chiama API e media su `https://api.cinebase.example`.

Questa è la topologia **canonica** della 5.2/5.3.

### Diagramma mentale

```mermaid
flowchart LR
    Browser --> Proxy[Reverse proxy pubblico]
    Proxy --> Frontend[Container frontend ASP.NET Core]
    Browser --> ProxyApi[Host pubblico backend]
    ProxyApi --> Backend[Container backend FilmAPI]
    Backend --> DB[(DB)]
    Backend --> Media[(Storage media)]
```

## 4.2 Topologia B - same-origin tramite reverse proxy

Esempio:

- unico host pubblico: `https://app.cinebase.example`

e il reverse proxy decide:

- `/` -> frontend ASP.NET Core;
- `/api/*` -> backend;
- `/media/*` -> backend.

Dal punto di vista del browser succede questo:

1. apre `https://app.cinebase.example/...`;
2. chiama `https://app.cinebase.example/api/...`;
3. chiama `https://app.cinebase.example/media/...`.

Il browser vede tutto come same-origin.

Questa topologia non è il modello canonico della 5.2, ma è concettualmente equivalente a un `edge-rewrite` fatto dal reverse proxy invece che da Vercel/Cloudflare.

### Diagramma mentale

```mermaid
flowchart LR
    Browser --> Proxy[Reverse proxy pubblico unico]
    Proxy --> Frontend[Container frontend ASP.NET Core]
    Proxy --> Backend[Container backend FilmAPI]
    Backend --> DB[(DB)]
    Backend --> Media[(Storage media)]
```

---

## 5. Flusso di Caricamento Pagina nelle Due Topologie

## 5.1 In `direct-backend`

1. Browser -> `https://www.cinebase.example/accedi`
2. Reverse proxy -> container frontend
3. Frontend ASP.NET Core -> browser con HTML/JS/CSS
4. `runtime-config.js` contiene URL backend assolute

Esempio concettuale:

```js
window.CineBaseRuntimeConfig = {
  apiBaseUrl: 'https://api.cinebase.example/api',
  mediaBaseUrl: 'https://api.cinebase.example/media',
  deploymentMode: 'direct-backend'
}
```

## 5.2 In same-origin via reverse proxy

1. Browser -> `https://app.cinebase.example/accedi`
2. Reverse proxy -> container frontend
3. Frontend ASP.NET Core -> browser con HTML/JS/CSS
4. `runtime-config.js` contiene URL relative `/api` e `/media`

Esempio concettuale:

```js
window.CineBaseRuntimeConfig = {
  apiBaseUrl: '/api',
  mediaBaseUrl: '/media',
  deploymentMode: 'edge-rewrite'
}
```

---

## 6. Flusso Login nelle Due Topologie

## 6.1 Login in `direct-backend`

Assumiamo:

- frontend pubblico `https://www.cinebase.example`
- backend pubblico `https://api.cinebase.example`

### Giro reale

1. browser apre la pagina login dal frontend;
2. il frontend JS legge `apiBaseUrl = 'https://api.cinebase.example/api'`;
3. il browser chiama:

```text
POST https://api.cinebase.example/api/auth/login
```

4. il backend valida le credenziali e scrive su DB;
5. il backend risponde con access token nel body e refresh cookie sul dominio backend.

### Che cosa vede il browser

- pagina su `www...`
- login su `api...`

Quindi:

- cross-origin;
- tipicamente same-site, se i due host sono sotto lo stesso dominio registrabile;
- CORS necessari.

## 6.2 Login in same-origin via reverse proxy

Assumiamo:

- host unico pubblico `https://app.cinebase.example`

### Giro reale

1. browser apre la pagina login su `https://app.cinebase.example/accedi`;
2. il frontend JS legge `apiBaseUrl = '/api'`;
3. il browser chiama:

```text
POST https://app.cinebase.example/api/auth/login
```

4. il reverse proxy inoltra al container backend;
5. il backend risponde con JSON e `Set-Cookie`;
6. il browser associa il cookie all'host pubblico unico.

### Che cosa vede il browser

- pagina su `app...`
- login su `app.../api/...`

Quindi:

- same-origin;
- CORS browser non necessari;
- esperienza browser più semplice per cookie e refresh.

---

## 7. Flusso delle Normali API

## 7.1 In `direct-backend`

Esempio richiesta profilo:

```text
GET https://api.cinebase.example/api/profilo
```

Il browser:

- riceve la UI da `www...`;
- chiama l'API su `api...`.

Il frontend ASP.NET Core non vede questa richiesta, salvo casi particolari fuori modello.

## 7.2 In same-origin via reverse proxy

Esempio richiesta profilo:

```text
GET https://app.cinebase.example/api/profilo
```

Il browser parla con lo stesso host pubblico, ma il reverse proxy inoltra al backend.

Quindi la distinzione importante è:

- il browser vede same-origin;
- il backend resta comunque un servizio separato dietro il proxy.

---

## 8. Flusso di `/media`

## 8.1 In `direct-backend`

Esempio copertina:

```text
GET https://api.cinebase.example/media/covers/inception.jpg
```

Il browser scarica il file direttamente dal backend.

## 8.2 In same-origin via reverse proxy

Esempio copertina:

```text
GET https://app.cinebase.example/media/covers/inception.jpg
```

Il reverse proxy inoltra al backend che serve il file.

## 8.3 Nota fondamentale se hai più container backend

Se hai più repliche backend, lo storage media deve essere condiviso.

Altrimenti:

1. un upload può finire sull'istanza A;
2. una GET `/media/...` può arrivare all'istanza B;
3. l'istanza B può non trovare il file se il disco non è condiviso.

Questa regola vale sia in locale sia nel cloud.

---

## 9. HTTPS: Che Cosa Conta Davvero in Questo Scenario

## 9.1 Caso problematico

Se il browser vede solo HTTP pubblico, per esempio:

- `http://app.cinebase.local`
- `http://api.cinebase.local`

allora il modello cookie `Secure` della 5.3 non è adatto come deployment finale serio.

## 9.2 Caso compatibile con la 5.3

Se il browser vede HTTPS pubblico, per esempio:

- `https://app.cinebase.example`
- oppure `https://www.cinebase.example` + `https://api.cinebase.example`

e solo dietro il reverse proxy il traffico va in HTTP interno verso i container, allora il modello 5.3 resta compatibile.

Per il browser conta infatti:

- l'URL pubblica che vede;
- il dominio pubblico;
- lo schema `https` pubblico;
- non il dettaglio del collegamento interno tra proxy e container.

---

## 10. Dove Si Colloca Questo Scenario nel Percorso Didattico Reale

Hai chiarito che il percorso con gli studenti sarà:

1. containerizzazione locale con `docker compose`;
2. deployment reale su `Azure Container Apps (ACA)`.

Questa informazione è molto importante.

### Che cosa significa per la 5.3

Significa che in 5.3 ha senso fissare solo:

- i concetti architetturali;
- il significato delle topologie;
- i giri di rete;
- le implicazioni per cookie, CORS, same-origin e same-site.

### Che cosa resta alla 6

Resta all'iterazione 6 il lato operativo:

- creare i `Dockerfile`;
- creare `docker compose`;
- decidere la topologia concreta locale da far usare agli studenti;
- creare il deployment reale su ACA;
- tradurre questi concetti in file, manifest e runbook.

Quindi questo tutorial è da leggere come **base concettuale** della futura 6.

---

## 11. Come Ragionare Già Ora su `docker compose` Locale

Senza ancora scrivere il runbook, puoi già capire che in locale ci saranno due strade principali.

### Strada A - Local API-first / `direct-backend`

Esempio concettuale:

- frontend su `http://localhost:5001`
- backend su `http://localhost:5000`

Vantaggi:

- coerente col modello canonico 5.2;
- facile da collegare mentalmente alla produzione `direct-backend`.

Svantaggi per la 5.3:

- meno comodo per testare davvero i cookie `Secure`;
- obbliga a ragionare prima su HTTPS locale e CORS.

### Strada B - Local same-origin via reverse proxy

Esempio concettuale:

- host unico locale `https://app.cinebase.local`
- reverse proxy che manda `/` al frontend e `/api`, `/media` al backend.

Vantaggi:

- più semplice da spiegare per i cookie;
- più vicino alla logica `edge-rewrite` dal punto di vista del browser.

Svantaggi:

- non coincide col modello canonico di produzione `direct-backend`;
- va presentato chiaramente come scelta infrastrutturale didattica o locale.

Il punto non è decidere ora il runbook definitivo, ma capire bene queste due opzioni prima dell'iterazione 6.

---

## 12. Come Ragionare Già Ora su Azure Container Apps

Anche senza scrivere ancora il deploy reale, ci sono già due idee da tenere ferme.

## 12.1 ACA non cambia da sola il modello architetturale

Portare frontend e backend su ACA non decide automaticamente se sei in:

- `direct-backend`;
- same-origin via reverse proxy/gateway.

Quella resta una decisione di topologia pubblica.

## 12.2 Le domande giuste da portare in iterazione 6

Quando arriverai alla 6, le domande corrette saranno queste:

1. il browser vedrà due host pubblici distinti oppure uno solo?
2. chi farà da entry point pubblico: un reverse proxy dedicato, un gateway o host separati?
3. i media e le repliche backend useranno storage condiviso?
4. i cookie refresh saranno same-site o same-origin rispetto al browser?
5. per il corso conviene privilegiare fedeltà al modello canonico o semplicità didattica iniziale?

Questo tutorial non chiude ancora queste scelte operative.

Le prepara.

---

## 13. Se Devi Ricordare Solo 5 Cose

1. In uno scenario containerizzato con reverse proxy, il browser vede solo l'architettura pubblica, non i dettagli interni tra container.
2. `direct-backend` e same-origin via reverse proxy sono due topologie diverse anche se dietro usi gli stessi container.
3. Il frontend ASP.NET Core in 5.2/5.3 deve restare host minimale di pagine e asset, non proxy applicativo implicito del prodotto.
4. Il percorso `docker compose locale -> Azure Container Apps` è coerente con il progetto, ma il runbook operativo appartiene alla futura iterazione 6.
5. La 5.3 deve lasciarti con le idee chiare su flussi, cookie, CORS, HTTPS e topologie, così la 6 potrà concentrarsi sulla parte operativa.

---

## 14. Riferimenti

- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md`
- `docs/project/dev_iteration/5.3/TutorialDeployFrontendVercelCloudflare_ProduzioneVsPreview.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
- `frontend/CineBase.Web/Program.cs`
- `frontend/CineBase.Web/wwwroot/js/runtime-config.js`
