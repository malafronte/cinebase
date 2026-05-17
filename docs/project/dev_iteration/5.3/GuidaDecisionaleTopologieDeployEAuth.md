# Guida Decisionale: Quale Topologia Scegliere per Deploy e Autenticazione

Data: 2026-05-17
Stato: **Documento di supporto**

---

## 1. Scopo

Questa guida serve a rispondere a una domanda pratica:

**dato uno scenario concreto, quale topologia conviene scegliere?**

La guida non sostituisce i tutorial dettagliati.

Serve piuttosto come mappa decisionale rapida per capire:

- quando usare `direct-backend`;
- quando usare `edge-rewrite`;
- quando hai in realtà un same-origin via reverse proxy;
- quali scenari restano nel perimetro della 5.3;
- quali scenari vengono invece rimandati all'iterazione 6.

---

## 2. Premessa Importante

La 5.3 non sta ancora implementando il runbook finale di deploy.

Sta soprattutto chiarendo:

- il modello auth target;
- i vincoli su cookie e HTTPS;
- il significato delle topologie;
- il modo corretto di leggere i giri `browser -> frontend -> backend`.

Il percorso didattico reale dichiarato è:

1. `docker compose` locale;
2. deploy reale su `Azure Container Apps (ACA)`.

Questo percorso viene quindi trattato qui come:

- **direzione futura da rispettare**;
- ma **oggetto operativo dell'iterazione 6**, non della 5.3.

---

## 3. Le Domande da Farsi Prima di Scegliere la Topologia

Prima di scegliere, fatti queste cinque domande.

### Domanda 1

Il browser chiama il backend con la sua URL reale oppure chiama `/api` sulla stessa origine frontend?

Se:

- chiama la URL reale backend -> stai andando verso `direct-backend`;
- chiama `/api` same-origin -> stai andando verso `edge-rewrite` o reverse proxy same-origin.

### Domanda 2

Sei in produzione o in preview?

Se:

- sei nel sito ufficiale -> la topologia canonica è `direct-backend`;
- sei in una preview tecnica auth-sensitive -> la topologia raccomandata è `edge-rewrite`.

### Domanda 3

Frontend e backend hanno host pubblici separati o un unico host pubblico?

Se:

- due host pubblici separati -> tipicamente `direct-backend`;
- un host pubblico unico con `/api` e `/media` inoltrati -> same-origin via reverse proxy.

### Domanda 4

Devi testare login con cookie in un ambiente tecnico instabile?

Se sì, un same-origin tecnico (`edge-rewrite` o reverse proxy) è spesso più semplice del `direct-backend` puro su domini preview eterogenei.

### Domanda 5

Stai scegliendo una topologia di prodotto oppure solo una topologia infrastrutturale di supporto?

Questa distinzione è fondamentale.

Una topologia può essere:

- **canonica di prodotto**;
- oppure solo **strumentale** per preview, locale o esigenze didattiche.

---

## 4. Regola Sintetica della 5.3

Se vuoi la regola più breve possibile, è questa:

- produzione ufficiale -> `direct-backend`;
- preview auth-sensitive su Vercel/Cloudflare -> `edge-rewrite`;
- same-origin via reverse proxy -> scelta infrastrutturale esplicita, non default canonico di prodotto;
- `docker compose` locale e ACA -> percorso reale della futura iterazione 6.

---

## 5. Tabella Decisionale Principale

| Scenario | Topologia consigliata | Perché | Nota |
| --- | --- | --- | --- |
| Frontend Vercel/Cloudflare ufficiale in produzione | `direct-backend` | È la topologia canonica 5.2/5.3 | Browser -> backend diretto con CORS espliciti |
| Preview Vercel/Cloudflare che deve testare login/refresh/logout | `edge-rewrite` | Il browser vede same-origin e non devi aprire CORS preview ampi | Preview `noindex` |
| Frontend ASP.NET Core su host pubblico separato dal backend | `direct-backend` | Resta coerente con il modello canonico | Il frontend hosta la UI, non fa da proxy applicativo di default |
| Frontend ASP.NET Core + reverse proxy unico host con `/api` e `/media` instradati al backend | same-origin via reverse proxy | Semplifica browser e cookie | È concettualmente simile a `edge-rewrite`, ma non è il default canonico di prodotto |
| Social login su preview tecnica con URL provider instabili | staging o preview con dominio stabile | I provider esterni vogliono redirect URI registrate e stabili | `edge-rewrite` da solo non basta |
| Local development attuale del repository | `direct-backend` locale | È coerente con la 5.2 | Non è ancora la chiusura finale del modello cookie-based |
| Futuro laboratorio locale con `docker compose` | da decidere in iterazione 6 | Può essere API-first o same-origin via reverse proxy | La 5.3 chiarisce i criteri, non il runbook |
| Futuro deploy reale su ACA | da decidere in iterazione 6 | ACA può ospitare entrambe le strategie pubbliche | La piattaforma non decide da sola la topologia |

---

## 6. Quando Scegliere `direct-backend`

Scegli `direct-backend` quando vuoi che il browser:

- veda chiaramente il backend come servizio separato;
- usi URL backend esplicite per `/api` e `/media`;
- resti coerente con il modello canonico del progetto;
- lavori in una produzione con host frontend e backend stabili e same-site.

### Esempi tipici

- `https://www.cinebase.example` per il frontend;
- `https://api.cinebase.example` per il backend;
- produzione ufficiale;
- staging stabile con host separati e ben controllati.

### Segnali che sei in `direct-backend`

- `runtime-config.js` contiene URL assolute backend;
- il browser chiama `https://api.../api/...`;
- i media arrivano da `https://api.../media/...`.

---

## 7. Quando Scegliere `edge-rewrite`

Scegli `edge-rewrite` quando vuoi che il browser:

- chiami `/api` e `/media` sulla stessa origine frontend;
- non debba parlare direttamente a un backend preview cross-site;
- abbia un ambiente di preview più semplice per cookie e login;
- usi il provider edge come ponte infrastrutturale verso il backend.

### Esempi tipici

- preview Vercel;
- preview Cloudflare Pages;
- ambiente tecnico non canonico usato solo per review e test.

### Segnali che sei in `edge-rewrite`

- `runtime-config.js` contiene `/api` e `/media`;
- il browser non chiama direttamente l'host backend reale;
- il provider edge fa rewrite o forward delle richieste.

---

## 8. Quando Hai in Realtà un Same-Origin via Reverse Proxy

Questo caso è molto importante per capire il futuro percorso con container.

Hai un same-origin via reverse proxy quando:

- il browser vede un solo host pubblico;
- il reverse proxy smista internamente:
  - `/` al frontend;
  - `/api/*` al backend;
  - `/media/*` al backend.

Dal punto di vista del browser assomiglia molto a `edge-rewrite`.

Dal punto di vista dell'infrastruttura, però, non stai usando Vercel/Cloudflare edge ma un tuo entry point reverse proxy o gateway.

### Quando può avere senso

- laboratorio locale con container;
- staging didattico;
- casi in cui vuoi semplificare l'esperienza browser per i cookie.

### Cosa non devi dimenticare

- non è automaticamente la topologia canonica del prodotto;
- va dichiarata come scelta infrastrutturale esplicita;
- non deve essere scambiata per il comportamento standard 5.2/5.3 se la produzione ufficiale resta `direct-backend`.

---

## 9. Come Leggere il Percorso Didattico Reale

Hai già fissato che con gli studenti farai:

1. locale containerizzato con `docker compose`;
2. deploy reale su `Azure Container Apps`.

Questa è una scelta importante e molto sensata per motivi didattici e di budget.

### Come si collega alla 5.3

La 5.3 deve lasciare chiaro:

- quali topologie esistono;
- come funzionano auth, API, `/media`, cookie e HTTPS;
- quali compromessi comporta ogni topologia.

### Come si collega alla 6

La 6 potrà invece decidere e implementare:

- se in locale usare host separati o host unico con reverse proxy;
- se in ACA esporre frontend e backend come due ingress separati o come un host unico davanti;
- quali file Docker e manifest Azure produrre davvero.

In breve:

- 5.3 = capire e scegliere;
- 6 = containerizzare e deployare davvero.

---

## 10. Decisione Rapida in Forma di Albero

Se vuoi una forma ancora più rapida, usa questo schema.

### Caso A

**Sto pubblicando il sito ufficiale?**

- Sì -> parti da `direct-backend`.
- No -> vai al caso B.

### Caso B

**Sto creando una preview tecnica per testare login e refresh?**

- Sì, su Vercel/Cloudflare -> parti da `edge-rewrite`.
- Sì, ma con un mio reverse proxy -> sei in same-origin via reverse proxy.
- No -> vai al caso C.

### Caso C

**Sto preparando il laboratorio containerizzato locale o il futuro deploy ACA?**

- Sì -> usa la 5.3 per chiarire i concetti, ma rinvia la scelta operativa all'iterazione 6.

### Caso D

**Devo far funzionare il social login su URL preview instabili?**

- Sì -> non basta scegliere `edge-rewrite`; serve anche una strategia di domini stabili o staging.

---

## 11. Raccomandazione Pratica per il Tuo Caso Didattico

Dato quello che hai scritto, la raccomandazione documentale corretta è questa.

### In 5.3

Chiudere bene:

- il modello auth target;
- il significato di `direct-backend`, `edge-rewrite` e same-origin reverse proxy;
- il ruolo di HTTPS, `SameSite`, CORS e cookie.

### In 6

Tradurre questi concetti in due ambienti reali:

1. `docker compose` locale per laboratorio;
2. `Azure Container Apps` per deployment reale entro il budget didattico.

Questa separazione è sana perché evita di mischiare:

- decisioni architetturali;
- dettagli pratici di containerizzazione e cloud deployment.

---

## 12. Se Devi Ricordare Solo 5 Cose

1. La topologia canonica di prodotto resta `direct-backend`.
2. `edge-rewrite` è la risposta giusta per preview auth-sensitive su provider edge.
3. Un reverse proxy con host unico ti mette in uno scenario same-origin, molto utile da capire per il futuro laboratorio containerizzato.
4. `docker compose` locale e `Azure Container Apps` sono il tuo vero percorso operativo, ma appartengono alla futura iterazione 6.
5. La 5.3 deve lasciarti con una bussola decisionale chiara, così la 6 potrà concentrarsi sull'esecuzione tecnica.

---

## 13. Riferimenti

- `docs/project/dev_iteration/5.3/ApprofondimentoFlussiAuthApiMediaETopologie.md`
- `docs/project/dev_iteration/5.3/TutorialDeployFrontendVercelCloudflare_ProduzioneVsPreview.md`
- `docs/project/dev_iteration/5.3/TutorialFrontendAspNetCoreReverseProxyEContainer_ConcettiEFlussi.md`
- `docs/project/dev_iteration/5.3/FASE0_ChiusuraRequisitiEThreatModel.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
