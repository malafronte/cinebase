# Tutorial: Capire Produzione e Preview nei Deploy Frontend su Vercel e Cloudflare

Data: 2026-05-17
Stato: **Documento di supporto**

---

## 1. Scopo

Questo tutorial è scritto per chi **non ha esperienza** con Vercel, Cloudflare Pages o deploy frontend edge/static.

L'obiettivo è chiarire in modo molto pratico:

- che differenza c'è tra **produzione** e **preview**;
- che cosa viene davvero deployato su Vercel/Cloudflare nel caso CineBase;
- che cosa significano parole come `build`, `output`, `edge`, `rewrite`, `runtime-config`, `direct-backend`, `edge-rewrite`, `noindex`;
- perché nella documentazione 5.3 la produzione è trattata in un modo e la preview in un altro.

Questo documento non sostituisce il runbook operativo della 5.2.

Lo affianca con una spiegazione più introduttiva e concettuale.

---

## 2. Idea Base in 30 Secondi

Se vuoi una sintesi velocissima, è questa.

### Produzione

La **produzione** è:

- il sito vero, quello destinato agli utenti reali;
- pubblicato sul dominio ufficiale, per esempio `https://www.cinebase.example`;
- stabile;
- indicizzabile dai motori di ricerca;
- configurato per il comportamento canonico del prodotto.

Nel modello 5.2/5.3 di CineBase, la produzione frontend su Vercel/Cloudflare è:

- frontend statico servito dal provider edge;
- browser che parla **direttamente** con il backend per `/api/*` e `/media/*`;
- topologia chiamata `direct-backend`.

### Preview

La **preview** è:

- una copia temporanea o semi-temporanea del frontend;
- usata per testare una branch, una pull request o un commit prima di mandarlo in produzione;
- pubblicata su un URL tecnico del provider o su un dominio preview dedicato;
- non canonica;
- marcata `noindex`, quindi non deve essere trattata come sito pubblico ufficiale.

Nel modello 5.2/5.3 di CineBase, la preview frontend usata per testare l'autenticazione è:

- frontend statico servito dal provider edge;
- browser che parla con la **stessa origine preview** su `/api` e `/media`;
- provider edge che inoltra poi queste richieste al backend preview;
- topologia chiamata `edge-rewrite`.

---

## 3. Prima Distinzione Fondamentale: Qui Non Stai Deployando un Frontend Server ASP.NET Core

Se vieni da un modello classico con server applicativo, la prima cosa da capire è questa:

su Vercel o Cloudflare Pages, nel caso CineBase, **non stai deployando il server frontend ASP.NET Core**.

Stai deployando invece un **pacchetto statico generato**.

Questo pacchetto contiene:

- file HTML;
- CSS;
- JavaScript;
- `runtime-config.js`;
- file di configurazione del provider, per esempio `vercel.json` oppure `_redirects` + `_headers`;
- eventuali artefatti SEO/prerender build-time.

Quindi la logica mentale corretta è:

1. il provider prende il repository;
2. esegue una build;
3. la build genera una cartella di output;
4. il provider pubblica quella cartella sulla propria rete edge.

Non è:

1. copio un'app ASP.NET Core sul provider;
2. il provider esegue il mio frontend come application server di prodotto.

---

## 4. Che Cosa Significa Davvero "Deploy" in Questo Scenario

Nel contesto CineBase, fare deploy frontend su Vercel/Cloudflare significa questo:

1. il provider clona il repository o riceve il commit da buildare;
2. esegue il comando di build configurato;
3. il comando lancia `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`;
4. questo script copia `wwwroot`, rigenera `runtime-config.js` e scrive i file provider-specifici;
5. il provider prende la cartella di output risultante;
6. distribuisce file e regole sulla propria infrastruttura edge;
7. da quel momento il browser riceve il frontend da lì.

### Diagramma mentale del deploy

```mermaid
flowchart LR
    Repo[Repository CineBase] --> Build[Build sul provider]
    Build --> Script[prepare-edge-deploy.mjs]
    Script --> Output[Cartella di output statica]
    Output --> Edge[Rete edge Vercel o Cloudflare]
    Edge --> Browser[Browser utente]
```

---

## 5. Locuzioni Chiave Spiegate da Zero

Questa è la sezione più importante se le parole usate nella documentazione ti sembrano ancora astratte.

| Locuzione | Significato pratico |
| --- | --- |
| `provider` | Il servizio che ospita e pubblica il frontend, per esempio Vercel o Cloudflare Pages. |
| `build` | Il processo che prende il codice sorgente e produce i file pronti per essere pubblicati. |
| `build command` | Il comando che il provider esegue per produrre l'output del sito. In CineBase è basato su `prepare-edge-deploy.mjs`. |
| `output directory` | La cartella finale che contiene i file da pubblicare. È il risultato della build. |
| `artifact` | Un altro modo per dire "output della build". È il pacchetto pronto da distribuire. |
| `edge` | La rete distribuita del provider, fatta di nodi che servono i file il più vicino possibile al browser. |
| `edge node` / `PoP` | Un nodo o punto di presenza del provider. Il browser può ricevere il frontend dal nodo più vicino. |
| `custom domain` | Il dominio tuo, per esempio `www.cinebase.example`, collegato al provider. |
| `preview deploy` | Una pubblicazione tecnica e temporanea usata per verifica, non per gli utenti finali. |
| `production deploy` | La pubblicazione ufficiale, quella che rappresenta il sito reale. |
| `runtime-config.js` | Il file che dice al frontend dove trovare backend API e media e quale topologia sta usando. |
| `redirect` | Regola che cambia URL e dice al browser di andare altrove. Tipicamente 301 o 302. |
| `rewrite` | Regola che cambia la destinazione interna della richiesta senza cambiare l'URL visibile nel browser. |
| `noindex` | Istruzione ai motori di ricerca per non indicizzare quella versione del sito. |
| `direct-backend` | Modalità in cui il browser chiama direttamente il backend usando URL assolute del backend. |
| `edge-rewrite` | Modalità in cui il browser chiama `/api` e `/media` sulla stessa origine frontend e il provider edge inoltra al backend vero. |
| `same-origin` | Stessa origine browser: stesso schema, host e porta. |
| `same-site` | Stesso sito registrabile per il browser ai fini dei cookie `SameSite`, anche se gli origin possono essere diversi. |

---

## 6. Produzione e Preview: Differenza Concettuale Prima Ancora che Tecnica

### Produzione = sito ufficiale

Quando diciamo "produzione" intendiamo:

- l'ambiente ufficiale;
- il dominio pubblico reale;
- il frontend che gli utenti veri devono usare;
- la versione che deve essere coerente con SEO, canonical, domini finali e comportamento standard del prodotto.

### Preview = copia di verifica

Quando diciamo "preview" intendiamo:

- una versione di prova;
- collegata in genere a una branch, una PR o un commit;
- utile per testare il comportamento prima del merge o del rilascio;
- non destinata a essere la URL canonica del prodotto;
- spesso effimera: può cambiare, essere rigenerata, essere sostituita.

### Analogia semplice

Pensa così:

- **produzione** = il negozio aperto al pubblico in centro città;
- **preview** = una sala prove interna dove controlli se il nuovo allestimento funziona prima di aprirlo ai clienti.

---

## 7. Che Cosa Succede in Produzione su Vercel/Cloudflare

Nel caso CineBase, la produzione su Vercel/Cloudflare usa il modello canonico `direct-backend`.

### 7.1 Passo per passo

1. fai merge o pubblichi la versione che vuoi promuovere a produzione;
2. il provider esegue la build del frontend;
3. lo script genera un output di produzione;
4. nell'output il `runtime-config.js` contiene URL backend assolute, per esempio:
   - `apiBaseUrl = 'https://api.cinebase.example/api'`
   - `mediaBaseUrl = 'https://api.cinebase.example/media'`
5. il provider distribuisce questo output sulla rete edge;
6. il browser apre `https://www.cinebase.example`;
7. HTML, CSS e JS arrivano dal provider edge;
8. quando il frontend deve chiamare il backend, il browser va direttamente a `https://api.cinebase.example/...`.

### 7.2 Che cosa significa in pratica

In produzione il provider edge:

- serve il frontend;
- non fa da ponte implicito per tutte le API;
- non nasconde il backend dietro `/api` o `/media` sulla stessa origine frontend;
- pubblica il sito reale con il comportamento standard deciso in 5.2.

### 7.3 Diagramma

```mermaid
flowchart LR
    Browser --> Edge[Edge Vercel o Cloudflare]
    Edge --> Frontend[HTML CSS JS]
    Browser --> Backend[https://api.cinebase.example]
    Backend --> DB[(DB)]
    Backend --> Media[(Storage media)]
```

### 7.4 Perché questa è la topologia di produzione

Perché è:

- la più esplicita;
- la più coerente con lo standard 5.2;
- quella che rende chiaro che il backend è un servizio separato;
- quella che non dipende dal provider frontend per instradare sempre tutto il traffico applicativo.

---

## 8. Che Cosa Succede in Preview su Vercel/Cloudflare

Nel caso CineBase, la preview usata per testare autenticazione e flussi protetti usa `edge-rewrite`.

### 8.1 Passo per passo

1. fai push di una branch o apri una pull request;
2. il provider crea una build di preview separata;
3. lo script genera un output di preview;
4. nell'output il `runtime-config.js` contiene:
   - `apiBaseUrl = '/api'`
   - `mediaBaseUrl = '/media'`
   - `deploymentMode = 'edge-rewrite'`
5. il provider genera anche regole che dicono, in sostanza:
   - `/api/*` -> backend preview vero;
   - `/media/*` -> backend preview vero;
6. il browser apre la URL tecnica della preview;
7. HTML, CSS e JS arrivano dal provider edge;
8. quando il frontend chiama `/api/...`, il browser pensa di stare parlando con la stessa origine preview;
9. il provider edge intercetta la richiesta e la inoltra al backend preview;
10. la risposta torna al browser sempre attraverso l'edge.

### 8.2 Che cosa significa in pratica

Dal punto di vista del browser, nella preview accade questo:

- la pagina è su `https://qualcosa.vercel.app` o `https://qualcosa.pages.dev`;
- le API sembrano stare su quella stessa origine, perché il browser chiama `/api/...`;
- i media sembrano stare su quella stessa origine, perché il browser chiama `/media/...`;
- in realtà il provider edge inoltra a un backend preview separato.

### 8.3 Diagramma

```mermaid
flowchart LR
    Browser --> Edge[Preview edge]
    Edge --> Frontend[HTML CSS JS]
    Browser -->|/api e /media| Edge
    Edge --> Backend[Backend preview]
    Backend --> DB[(DB preview o condiviso)]
    Backend --> Media[(Storage media)]
```

### 8.4 Perché usiamo una topologia diversa in preview

Perché la preview serve anche a testare l'autenticazione in un contesto più facile per cookie e browser:

- niente chiamate cross-origin dirette del browser verso un dominio preview non ufficiale;
- niente necessità di aprire CORS a una lista ampia di domini tecnici del provider;
- esperienza same-origin più pulita per login, refresh e logout.

### 8.5 Perché la preview non è trattata come produzione

Perché una preview:

- non è la URL ufficiale del sito;
- può nascere e morire spesso;
- può cambiare dominio tecnico a ogni branch o deploy;
- non deve essere indicizzata.

Per questo la preview viene marcata `noindex` e riceve `robots.txt` bloccante.

---

## 9. Produzione vs Preview a Confronto

| Aspetto | Produzione | Preview |
| --- | --- | --- |
| Scopo | sito ufficiale | ambiente di verifica |
| URL tipica | custom domain stabile | URL tecnica o branch URL |
| Indicizzazione | sì, se prevista dal progetto | no, `noindex` |
| Topologia CineBase | `direct-backend` | `edge-rewrite` |
| `runtime-config.js` | URL backend assolute | `/api` e `/media` relative |
| Traffico browser API | diretto al backend | verso la preview, poi rewrite edge |
| Traffico browser media | diretto al backend | verso la preview, poi rewrite edge |
| CORS browser verso backend | sì | in genere no per il browser, perché vede same-origin |
| Stabilità della URL | alta | bassa o media |
| Ruolo SEO | canonico | non canonico |

---

## 10. Che Cosa Cambia Tra Vercel e Cloudflare

Concettualmente, molto poco.

La logica generale è la stessa:

- entrambi prendono il repository;
- eseguono una build;
- pubblicano una cartella di output statica;
- distribuiscono file e regole sulla rete edge;
- possono avere produzione e preview.

Le differenze principali, per come sono modellate oggi in CineBase, sono queste.

### Vercel

Usa soprattutto:

- `vercel.json`

per definire:

- `headers`;
- `redirects`;
- `rewrites`.

### Cloudflare Pages

Usa soprattutto:

- `_redirects`
- `_headers`

per definire:

- redirect e rewrite;
- header HTTP.

### Ma il concetto resta identico

In entrambi i casi:

- produzione = output canonico `direct-backend`;
- preview = output di test `edge-rewrite` + `noindex`.

---

## 11. Che Cosa Significa Davvero "Avere Più Server Edge"

Questa è una domanda molto naturale quando si parte da zero.

La risposta breve è:

**non stai facendo un deploy manuale su tanti server diversi uno per uno**.

Il modello mentale corretto è questo:

1. il provider crea un artifact unico della build;
2. il provider distribuisce quell'artifact e le sue regole nella propria rete;
3. il browser viene servito dal nodo edge più adatto o più vicino;
4. un'altra richiesta può arrivare a un nodo diverso;
5. questo non rompe la sessione, perché lo stato auth non vive nell'edge.

### Che cosa vive nell'edge

- file statici;
- regole di rewrite/redirect;
- header di risposta;
- cache di contenuti statici.

### Che cosa non deve vivere nell'edge

- stato persistente della sessione utente CineBase;
- refresh token store applicativo;
- stato business nel DB.

### Dove vive davvero la sessione 5.3

- refresh token: cookie nel browser + record server-side nel backend/DB;
- access token: memoria JavaScript nel browser;
- stato utente: backend + DB.

Per questo il fatto che Vercel o Cloudflare abbiano molti nodi edge **non è un problema in sé** per il modello auth della 5.3.

---

## 12. Perché Usiamo Termini Come `direct-backend` e `edge-rewrite`

Queste locuzioni servono a distinguere **chi vede che cosa** dal punto di vista del browser.

### `direct-backend`

Vuol dire:

- il browser riceve il frontend dal provider o dal frontend host;
- poi chiama il backend direttamente con la sua URL reale.

Esempio:

- pagina su `https://www.cinebase.example`
- chiamata API a `https://api.cinebase.example/api/auth/login`

### `edge-rewrite`

Vuol dire:

- il browser pensa di chiamare `/api` e `/media` sulla stessa origine frontend;
- il provider edge intercetta e inoltra al backend vero.

Esempio:

- pagina su `https://preview-123.vercel.app`
- chiamata browser a `https://preview-123.vercel.app/api/auth/login`
- inoltro edge a `https://api-preview.cinebase.example/api/auth/login`

### Perché ci serve questa distinzione

Perché a livello di browser cambiano:

- CORS;
- percezione same-origin;
- gestione pratica dei cookie nelle preview;
- chiarezza architetturale tra ambiente ufficiale e ambiente di test.

---

## 13. Esempio Molto Concreto con i File di CineBase

Per collegare la teoria ai file reali del repository.

### Produzione Vercel o Cloudflare

Lo script genera un output in cui:

- `runtime-config.js` punta a URL backend assolute;
- i file committed di esempio non aggiungono rewrite `/api` e `/media` come default;
- il browser va direttamente al backend.

### Preview Vercel o Cloudflare

Lo script genera un output in cui:

- `runtime-config.js` usa `/api` e `/media`;
- Vercel riceve `rewrites` nel `vercel.json` generato;
- Cloudflare riceve regole equivalenti in `_redirects`;
- `_headers` o `headers` aggiungono `X-Robots-Tag: noindex, nofollow`;
- `robots.txt` blocca l'indicizzazione.

### Quindi il punto chiave non è il provider in sé

Il punto chiave è **quale output gli stai consegnando**:

- output produzione `direct-backend`;
- output preview `edge-rewrite`.

---

## 14. Attenzione: Preview Facile per Login/Password, Ma Non Sempre per Social Login

Questa è una sfumatura importante.

Una preview `edge-rewrite` aiuta molto per:

- login locale;
- refresh token in cookie;
- logout;
- test di API protette.

Ma non elimina automaticamente il problema del login con provider esterni, perché Google e Microsoft vogliono in genere:

- redirect URI pubbliche;
- stabili;
- registrate lato provider.

Quindi una preview può essere ottima per testare la cookie-auth applicativa, ma il social login spesso richiede anche:

- dominio preview stabile;
- custom preview domain;
- oppure uno staging dedicato.

---

## 15. Esempio Completo: Dalla Branch alla Preview, Poi al Merge e alla Produzione

Questa sezione prova a raccontarti il flusso più realistico possibile, dall'inizio alla fine.

Assumiamo questo setup:

- repository collegato a Vercel o Cloudflare Pages;
- backend produzione su `https://api.cinebase.example`;
- backend preview su `https://api-preview.cinebase.example`;
- dominio produzione frontend su `https://www.cinebase.example`;
- branch di lavoro chiamata `feature/auth-cookie`.

## 15.1 Parti da una branch di lavoro

Tu lavori localmente sulla branch:

```text
feature/auth-cookie
```

Modifichi il frontend e poi fai push.

Da qui in avanti, nel setup consigliato con repository collegato al provider, succede normalmente questo:

1. il provider vede che è arrivato un nuovo commit su una branch non di produzione;
2. avvia una build di preview;
3. genera una URL tecnica di preview;
4. pubblica l'output solo come ambiente di verifica.

## 15.2 Build di preview

Per la preview, il provider usa valori concettualmente simili a questi:

```text
CINEBASE_TOPOLOGY=edge-rewrite
CINEBASE_ENVIRONMENT=preview
CINEBASE_BACKEND_ORIGIN=https://api-preview.cinebase.example
```

Questo fa sì che il generator produca un output in cui:

- `runtime-config.js` usa `/api` e `/media`;
- il provider aggiunge rewrite verso il backend preview;
- la preview viene marcata `noindex`;
- `robots.txt` blocca l'indicizzazione.

### Esempio di URL preview

Potresti ottenere una URL tipo:

- Vercel: `https://feature-auth-cookie--cinebase.vercel.app`
- Cloudflare Pages: `https://feature-auth-cookie.cinebase.pages.dev`

Questa URL non è il sito ufficiale.

È la tua copia di verifica.

## 15.3 Che cosa controlli in preview

Apri la preview e fai verifiche come queste:

1. la pagina si apre correttamente;
2. il login chiama `/api/auth/login` sulla stessa origine preview;
3. le richieste autenticate funzionano;
4. i media passano da `/media/...` sulla stessa origine preview;
5. la preview risulta `noindex`.

In questa fase la preview è utile perché il browser vede un comportamento same-origin più semplice da testare.

## 15.4 Fai merge

Quando la branch è pronta, fai merge su `main` o sul branch di rilascio che il provider tratta come produzione.

Da questo momento il provider avvia una build di produzione.

## 15.5 Build di produzione

Per la produzione, il provider usa valori concettualmente simili a questi:

```text
CINEBASE_TOPOLOGY=direct-backend
CINEBASE_ENVIRONMENT=production
CINEBASE_BACKEND_ORIGIN=https://api.cinebase.example
```

Il generator produce un output diverso da quello preview.

In produzione infatti:

- `runtime-config.js` contiene URL backend assolute;
- il frontend non usa rewrite `/api` e `/media` come comportamento canonico;
- il sito non è marcato `noindex`;
- la URL ufficiale è quella pubblica, per esempio `https://www.cinebase.example`.

## 15.6 Che cosa cambia davvero tra i due deploy

Attenzione: il codice sorgente frontend può essere quasi lo stesso, ma l'**output finale** cambia perché cambiano i parametri di build.

Questa è una delle idee più importanti da capire.

Non hai necessariamente:

- un frontend scritto in un modo per la preview;
- e un frontend scritto in un altro modo per la produzione.

Hai invece:

- lo stesso progetto frontend;
- due build diverse;
- due output diversi;
- due comportamenti browser diversi.

## 15.7 Nota importante su `--frontend-origin`

Nel generator di CineBase esiste anche il concetto di origine frontend canonica, usata per metadata e URL assolute.

Questo significa che in preview possono coesistere due idee diverse:

- la **URL effettiva** che l'utente sta aprendo, per esempio `https://feature-auth-cookie--cinebase.vercel.app`;
- la **origine canonica** usata nei metadata, per esempio `https://www.cinebase.example`.

Perché?

Perché la preview non è canonica e non deve diventare il riferimento SEO del prodotto.

---

## 16. Esempio Comparativo con URL Complete e Flussi Riga per Riga

Questa sezione prova a mostrarti la stessa operazione nei due ambienti, usando URL complete e un confronto molto diretto.

## 16.1 Produzione `direct-backend` - Login e chiamate successive

Assumiamo:

- frontend produzione: `https://www.cinebase.example`
- backend produzione: `https://api.cinebase.example`

### Passi reali visti dal browser

1. Il browser apre:

```text
https://www.cinebase.example/accedi
```

2. Il provider edge restituisce la pagina login.

3. Il browser carica:

```text
https://www.cinebase.example/js/runtime-config.js
```

4. Dentro il file trova, concettualmente:

```js
window.CineBaseRuntimeConfig = {
  apiBaseUrl: 'https://api.cinebase.example/api',
  mediaBaseUrl: 'https://api.cinebase.example/media',
  deploymentMode: 'direct-backend'
}
```

5. L'utente invia il form login.

6. Il browser chiama:

```text
POST https://api.cinebase.example/api/auth/login
```

7. Il backend risponde con:

- body JSON con access token e dati utente;
- `Set-Cookie` del refresh token sul dominio backend.

8. Quando poi la pagina profilo chiede i dati utente, il browser chiama:

```text
GET https://api.cinebase.example/api/profilo
```

9. Quando la pagina deve caricare una copertina, il browser chiama:

```text
GET https://api.cinebase.example/media/covers/inception.jpg
```

### Da ricordare

In produzione `direct-backend`:

- il browser usa il provider edge per la UI;
- usa il backend vero per API e media;
- non usa la stessa origine frontend come ponte per tutto.

## 16.2 Preview `edge-rewrite` - Login e chiamate successive

Assumiamo:

- preview frontend: `https://feature-auth-cookie--cinebase.vercel.app`
- backend preview: `https://api-preview.cinebase.example`

### Passi reali visti dal browser

1. Il browser apre:

```text
https://feature-auth-cookie--cinebase.vercel.app/accedi
```

2. Il provider edge restituisce la pagina login.

3. Il browser carica:

```text
https://feature-auth-cookie--cinebase.vercel.app/js/runtime-config.js
```

4. Dentro il file trova, concettualmente:

```js
window.CineBaseRuntimeConfig = {
  apiBaseUrl: '/api',
  mediaBaseUrl: '/media',
  deploymentMode: 'edge-rewrite'
}
```

5. L'utente invia il form login.

6. Il browser chiama:

```text
POST https://feature-auth-cookie--cinebase.vercel.app/api/auth/login
```

7. Il provider edge fa rewrite interno verso:

```text
POST https://api-preview.cinebase.example/api/auth/login
```

8. Il backend preview risponde con JSON e `Set-Cookie`.

9. Il provider edge rimanda la risposta al browser come risposta della preview.

10. Quando poi la pagina profilo chiede i dati utente, il browser chiama:

```text
GET https://feature-auth-cookie--cinebase.vercel.app/api/profilo
```

11. L'edge la inoltra a:

```text
GET https://api-preview.cinebase.example/api/profilo
```

12. Quando la pagina deve caricare una copertina, il browser chiama:

```text
GET https://feature-auth-cookie--cinebase.vercel.app/media/covers/inception.jpg
```

13. L'edge la inoltra a:

```text
GET https://api-preview.cinebase.example/media/covers/inception.jpg
```

### Da ricordare

In preview `edge-rewrite`:

- il browser vede `/api` e `/media` sulla stessa origine preview;
- il provider edge fa il ponte verso il backend preview;
- il browser non chiama direttamente `api-preview.cinebase.example`.

## 16.3 Tabella Confronto Riga per Riga

| Operazione | Produzione: URL vista dal browser | Preview: URL vista dal browser | Dietro le quinte |
| --- | --- | --- | --- |
| Apertura login | `https://www.cinebase.example/accedi` | `https://feature-auth-cookie--cinebase.vercel.app/accedi` | In entrambi i casi la UI arriva dal provider edge |
| Caricamento config runtime | `https://www.cinebase.example/js/runtime-config.js` | `https://feature-auth-cookie--cinebase.vercel.app/js/runtime-config.js` | Il contenuto del file cambia tra produzione e preview |
| Login POST | `https://api.cinebase.example/api/auth/login` | `https://feature-auth-cookie--cinebase.vercel.app/api/auth/login` | In preview l'edge inoltra al backend preview |
| Profilo utente | `https://api.cinebase.example/api/profilo` | `https://feature-auth-cookie--cinebase.vercel.app/api/profilo` | In preview il browser resta same-origin rispetto alla preview |
| Immagine `/media` | `https://api.cinebase.example/media/covers/inception.jpg` | `https://feature-auth-cookie--cinebase.vercel.app/media/covers/inception.jpg` | In preview anche i media passano dall'edge |
| SEO | canonico | `noindex` | La preview non deve diventare il sito pubblico ufficiale |

## 16.4 Se Al Posto di Vercel Usi Cloudflare Pages

La logica mentale non cambia.

Basta sostituire la URL preview, per esempio:

```text
https://feature-auth-cookie.cinebase.pages.dev
```

e mantenere la stessa distinzione:

- produzione = `direct-backend`;
- preview auth-sensitive = `edge-rewrite`.

---

## 17. Se Devi Ricordare Solo 5 Cose

1. Su Vercel/Cloudflare, nel caso CineBase, deployi un **output statico generato**, non il frontend ASP.NET Core come application server di prodotto.
2. **Produzione** significa sito ufficiale, dominio stabile, topologia canonica `direct-backend`.
3. **Preview** significa copia di verifica, non canonica, `noindex`, usata per test e review.
4. In produzione il browser chiama il backend direttamente; in preview auth-sensitive il browser chiama la stessa origine preview e l'edge inoltra al backend.
5. La distinzione tra produzione e preview non è solo organizzativa: cambia davvero il modo in cui il browser vede `/api`, `/media`, CORS e cookie.

---

## 18. Riferimenti

- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md`
- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs`
- `frontend/CineBase.Web/edge/routes-manifest.json`
