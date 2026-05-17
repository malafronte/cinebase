# Audit Sicurezza Autenticazione e Strategia di Hardening - Iterazione 5.3

Autore: OpenCode  
Data: 2026-05-17

## Scopo

Questo documento raccoglie la review di sicurezza dell'applicazione CineBase con focus su:

- autenticazione web attuale (`access token` + `refresh token` in `localStorage`);
- valutazione dello schema production-grade descritto in `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`, paragrafo `5.6.3.1`;
- rischi concreti oggi presenti nel codice;
- strategia di hardening compatibile con l'architettura 5.2, che resta `API-first`, `static-first` e con `browser -> backend diretto` come modello canonico.

## Sintesi Esecutiva

La conclusione principale è netta:

- la scelta didattica `JWT + refresh token in localStorage` era ragionevole solo sotto l'assunzione di una buona protezione software contro XSS e vettori equivalenti;
- nello stato attuale del codice questa assunzione non è soddisfatta;
- il rischio non è teorico: esistono sink DOM concreti che permettono `stored XSS` o `DOM XSS` in più pagine, mentre i token sono leggibili da JavaScript;
- di conseguenza oggi il modello attuale non può essere considerato hardenizzato, neppure nel contesto didattico, se l'obiettivo è sostenere che la protezione software compensa l'uso di `localStorage`.

Lo schema del tutorial `5.6.3.1` (`access token` in memoria + `refresh token` in cookie `HttpOnly`) è invece:

- tecnicamente fattibile senza cambiare l'architettura 5.2;
- compatibile con frontend statico e backend separato;
- molto più robusto contro il furto di sessione via XSS;
- consigliabile come target di hardening, a condizione di trattare bene il tema topologie `direct-backend`/`edge-rewrite`, CORS, HTTPS e `SameSite`.

La raccomandazione quindi non è introdurre più complessità architetturale del necessario.

La raccomandazione è:

1. correggere subito i gap di base indipendenti dal modello di storage;
2. poi migrare verso `access token in memoria + refresh token HttpOnly` come target 5.3;
3. evitare invece un salto a BFF, proxy applicativo o sessione server-side, perché non necessario per il profilo del progetto.

## Perimetro e Fonti

La review è stata svolta leggendo:

- `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`;
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`;
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`;
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`;
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`;
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`;
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`;
- il codice reale di frontend, backend, host statico ASP.NET e recipe edge Vercel/Cloudflare.

Questa è una review statica del codice e dell'architettura.

Non include:

- penetration test dinamico su ambiente deployato;
- DAST automatico;
- scansione dipendenze lato supply chain con strumenti dedicati;
- verifica di configurazioni reali di cloud, DNS, reverse proxy o segreti fuori repository.

## Contesto Architetturale 5.2

Le decisioni 5.2 rilevanti per questa audit sono:

- frontend `static-first`;
- backend API separato;
- topologia canonica: `browser -> backend diretto`;
- topologia opzionale: `edge-rewrite` per preview o casi infrastrutturali specifici;
- CORS trattati come requisito esplicito di primo livello;
- `frontend/CineBase.Web` non più proxy applicativo canonico, ma host minimale locale / smoke host.

Questo vincola la strategia di hardening: la 5.3 non dovrebbe riportare il progetto al modello hosted/proxy della 5.1.

## Findings

## F1 - Critico

**Combinazione di token leggibili da JavaScript e sink XSS concreti in più pagine.**

Evidenze principali:

- `frontend/CineBase.Web/wwwroot/js/auth.js:17-23,45-50,74-87` memorizza `access token`, `refresh token`, profilo utente e `deviceId` in `localStorage`.
- `frontend/CineBase.Web/wwwroot/js/api.js:144-148` legge l'access token da JavaScript e lo allega nell'header `Authorization`.
- `frontend/CineBase.Web/wwwroot/js/route-guard.js:49-50,90-100` legge anch'esso i token da `localStorage`.
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js:449-503` costruisce HTML con `film.titolo`, `categorie`, `copertinaPath` e altri dati senza escaping.
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js:94-123` costruisce HTML con `cinema.nome`, `cinema.citta`, `cinema.indirizzo` senza escaping.
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js:352-389,413-439` renderizza ordini e biglietti via `innerHTML` usando campi backend come `filmTitolo`, `cinemaNome`, `salaNome`.
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js:141-171` renderizza email, nome, cognome e altre proprietà utente tramite concatenazione HTML senza escaping.

Impatto:

- un payload `stored XSS` inserito in dati catalogo, anagrafiche o messaggi può leggere direttamente `access token` e `refresh token`;
- il refresh token, essendo persistente, consente takeover di sessione oltre la durata del solo access token;
- questa è la ragione principale per cui l'argomento "`localStorage` è accettabile con adeguata protezione software" oggi non regge più.

## F2 - Alto

**Mancano CSP e security headers, e il frontend attuale è strutturalmente poco pronto a una CSP forte.**

Evidenze principali:

- `frontend/CineBase.Web/Program.cs:37-84` serve le pagine ma non applica header come `Content-Security-Policy`, `X-Frame-Options` o `Referrer-Policy`.
- `frontend/CineBase.Web/edge/_headers:1-2` imposta solo `Cache-Control` su `runtime-config.js`.
- `frontend/CineBase.Web/edge/prepare-edge-deploy.mjs:776-900` genera header edge solo per cache e `X-Robots-Tag`, non per sicurezza browser.
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js:481`, `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js:103,106` e molte altre pagine generano `onclick="..."` inline.
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html:107,117-179` e `frontend/CineBase.Web/wwwroot/components/footer-landing.html:66-116` contengono script inline nei componenti HTML.
- `frontend/CineBase.Web/wwwroot/js/template-loader.js:15-21,38-39` rilegge ed esegue script inline dai fragment caricati.

Impatto:

- oggi non esiste una difesa browser che contenga un'iniezione XSS;
- introdurre una CSP `strict` non è impossibile, ma richiede prima la rimozione di handler inline e script inline nei componenti;
- finché questa base non viene corretta, il rischio XSS resta elevato anche se si migliora lo storage dei token.

## F3 - Alto

**Uso diffuso di JavaScript e asset terzi da CDN senza SRI, con pieno accesso al contesto applicativo.**

Evidenze principali:

- `frontend/CineBase.Web/wwwroot/index.html:24-30` carica `https://cdn.tailwindcss.com`, Google Fonts e Font Awesome da CDN esterni.
- lo stesso pattern è ripetuto su molte pagine HTML pubbliche e backoffice, per esempio `programmazione.html:24-30`, `my-cinemas.html:24-30`, `login.html:12-18`, `utenti.html:12-15`.
- non risultano attributi `integrity=` negli HTML.

Impatto:

- qualsiasi script terzo eseguito nella pagina ha gli stessi privilegi del codice dell'app, quindi può leggere i token in `localStorage`;
- questo aumenta il rischio supply-chain e rende più difficile definire una CSP restrittiva;
- il caso più sensibile è `cdn.tailwindcss.com`, che è JavaScript eseguibile, non solo CSS.

## F4 - Alto

**`JWT_SECRET` ha un fallback hardcoded e prevedibile in più punti del backend.**

Evidenze principali:

- `backend/FilmAPI/Program.cs:167-169`;
- `backend/FilmAPI/Services/AuthService.cs:33-37`;
- `backend/FilmAPI/Services/ExternalAuthService.cs:39-45`.

Impatto:

- se un ambiente reale parte senza segreto configurato correttamente, l'app non fallisce in avvio ma usa una chiave nota e replicabile;
- in tale scenario la firma JWT diventa forgiabile da chi conosce il repository o la convenzione di fallback.

Questo finding da solo è sufficiente a richiedere hardening immediato lato backend.

## F5 - Alto

**Sensitive data logging attivo su EF Core, con rischio di leakage di token e dati personali nei log.**

Evidenze principali:

- `backend/FilmAPI/Program.cs:58-64` usa `.LogTo(Console.WriteLine, LogLevel.Information)`, `.EnableSensitiveDataLogging()` e `.EnableDetailedErrors()` senza guardia di ambiente.
- `backend/FilmAPI/Services/AuthService.cs:123-125,157-158` cerca refresh token in chiaro nel database.

Impatto:

- in produzione o staging i log possono contenere query con parametri sensibili;
- dato che i refresh token sono bearer token e sono trattati in chiaro, un loro leakage nei log equivale a leakage di sessione.

## F6 - Alto

**I refresh token sono memorizzati in chiaro nel database.**

Evidenze principali:

- `backend/FilmAPI/Model/RefreshToken.cs:11-14` definisce `Token` come stringa persistita;
- `backend/FilmAPI/Services/AuthService.cs:213-223` salva il refresh token raw;
- `backend/FilmAPI/Services/ExternalAuthService.cs:396-405` fa lo stesso per login esterno.

Impatto:

- compromissione DB, dump, backup non cifrato o log applicativi espongono token riutilizzabili immediatamente;
- questo è un rischio distinto da XSS: anche se il frontend fosse perfetto, i refresh token restano più esposti del necessario lato server.

## F7 - Medio

**`logout` frontend/backend non sono perfettamente coerenti e la revoca server-side del refresh token può non avvenire.**

Evidenze principali:

- `backend/FilmAPI/Endpoints/AuthEndpoints.cs:54-58` richiede autorizzazione per `POST /auth/logout`;
- `frontend/CineBase.Web/wwwroot/js/auth.js:249-258` chiama `logout` senza header `Authorization`.

Impatto:

- il logout locale pulisce i token nel browser, ma la revoca lato server può fallire silenziosamente;
- non è il finding più grave, ma indebolisce il controllo del ciclo di vita dei refresh token.

## F8 - Medio

**Validazione JWT non allineata all'intento documentato: `ClockSkew` non è esplicito.**

Evidenze principali:

- il tutorial propone `ClockSkew = TimeSpan.Zero`, ma `backend/FilmAPI/Program.cs:178-188` non lo imposta.
- `frontend/CineBase.Web/wwwroot/js/auth.js:99-106` e `route-guard.js:235-240` considerano invece il token scaduto esattamente a `exp`.

Impatto:

- lato server la finestra reale di accettazione del token può essere più ampia del previsto;
- lato client e lato server hanno oggi una semantica di scadenza non perfettamente allineata.

## Osservazioni Positive

Sono già presenti alcuni elementi utili, che rendono una 5.3 di hardening credibile e non eccessivamente invasiva:

- il frontend ha punti centrali chiari per auth e retry: `auth.js`, `api.js`, `route-guard.js`;
- il backend ruota già i refresh token;
- la 5.2 ha già chiarito bene topologie, CORS e differenza tra `direct-backend` ed `edge-rewrite`;
- esiste già una recipe build-time/edge che può diventare il punto unico per emettere security headers su Vercel/Cloudflare.

## Valutazione dello Schema Production-Grade del Tutorial 5.6.3.1

## Valutazione complessiva

Lo schema del tutorial:

- `access token` solo in memoria;
- `refresh token` in cookie `HttpOnly; Secure`;
- `silent refresh` al bootstrap;

è **fattibile e raccomandabile** per CineBase, purché venga adottato come estensione dell'architettura 5.2, non come sua negazione.

## Perché è compatibile con la 5.2

- non richiede SSR;
- non richiede sessione server-side classica;
- non richiede che `frontend/CineBase.Web` torni a fare da proxy applicativo canonico;
- preserva il modello `API-first`;
- si innesta in punti di codice già centralizzati.

I punti tecnici principali da toccare sarebbero infatti soprattutto:

- `frontend/CineBase.Web/wwwroot/js/auth.js`;
- `frontend/CineBase.Web/wwwroot/js/api.js`;
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`;
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`;
- `backend/FilmAPI/Services/AuthService.cs`;
- `backend/FilmAPI/Program.cs` per la parte CORS/cookie/security.

## Dove lo schema è semplice

È relativamente semplice perché:

- il refresh esiste già e viene già ruotato;
- il frontend ha già un meccanismo di refresh automatico su `401`;
- `route-guard.js:222-229` mostra che esiste già la logica concettuale di refresh proattivo al bootstrap.

## Dove lo schema richiede attenzione

Richiede invece attenzione su questi punti.

### 1. Topologia dominio / sito

Il modello è molto più pulito se frontend e backend sono su **sottodomini dello stesso sito** in produzione, ad esempio:

- frontend: `https://app.cinebase.example`
- backend: `https://api.cinebase.example`

In questa configurazione:

- il browser continua a vedere richieste `cross-origin`;
- i CORS restano necessari;
- ma il cookie può ancora essere `same-site`, quindi `SameSite=Strict` o `Lax` restano praticabili.

Se invece il frontend è servito da un dominio provider eterogeneo, per esempio preview `*.vercel.app` o `*.pages.dev`, il cookie `SameSite=Strict` non è più un percorso pulito.

In tal caso le opzioni sane sono:

- usare `edge-rewrite` per i preview che devono esercitare anche i flussi auth;
- oppure usare custom preview domains sotto lo stesso `site` dell'API.

### 2. CORS con cookie

Il modello attuale bearer-only non usa credenziali browser.

Lo si vede in:

- `backend/FilmAPI/Program.cs:105-113`, che non abilita `AllowCredentials()`;
- `frontend/CineBase.Web/wwwroot/js/auth.js` e `api.js`, che non usano `credentials: 'include'`.

Per passare al refresh cookie occorre quindi:

- abilitare credenziali browser almeno per i flussi auth che usano il cookie;
- mantenere origins esplicite e mai wildcard;
- verificare il comportamento sia in `direct-backend` sia in `edge-rewrite`.

### 3. CSRF

Con il refresh token in cookie il CSRF torna rilevante almeno per `/auth/refresh` e `/auth/logout`.

Però, nel caso CineBase, è un problema gestibile senza sovrastrutture pesanti se si combinano:

- `HttpOnly`;
- `Secure`;
- `SameSite=Strict` quando la topologia lo consente;
- `Path` limitato al minimo necessario;
- validazione `Origin` o `Referer` sugli endpoint sensibili come misura low-cost aggiuntiva.

### 4. Local development

Lo schema production-grade richiede HTTPS reale in produzione.

Per sviluppo locale servirà scegliere una di queste due strade:

- abilitare HTTPS locale anche per backend e frontend;
- oppure prevedere una piccola eccezione solo per `Development`, ben circoscritta e non propagabile a staging/prod.

## Giudizio Finale sullo Schema 5.6.3.1

Giudizio finale:

- **sì, è applicabile a CineBase**;
- **sì, migliorerebbe sensibilmente il profilo di sicurezza**;
- **no, non richiede di complicare troppo la struttura** se si resta disciplinati e non si introduce un BFF o una sessione server-side non necessaria;
- **ma non deve essere l'unico intervento**: prima o in parallelo va ridotta la superficie XSS e vanno introdotti header di sicurezza seri.

## Strategia di Hardening Raccomandata

## Principio 1

**Non usare il cambio di storage come sostituto del fixing XSS.**

Anche con token non leggibili, un XSS resta pericoloso perché può:

- agire nel browser della vittima;
- eseguire azioni applicative per conto dell'utente durante la sessione attiva;
- manipolare UI e flussi sensibili.

Il passaggio a cookie `HttpOnly` migliora moltissimo il rischio di esfiltrazione sessione, ma non rende XSS "accettabile".

## Principio 2

**La 5.3 deve restare coerente con la 5.2.**

Quindi:

- niente ritorno al proxy applicativo come standard;
- niente sessione server-side come soluzione primaria;
- niente eccezioni ad hoc che rompano `direct-backend` come topologia canonica.

## Principio 3

**Usare la topologia a vantaggio della sicurezza.**

La 5.2 già offre uno strumento utile:

- produzione canonica `direct-backend`;
- preview opzionale `edge-rewrite`.

Questo suggerisce una strategia molto pulita:

- in produzione, usare domini frontend/backend `same-site` e refresh cookie `HttpOnly`;
- in preview che devono validare auth end-to-end, usare `edge-rewrite` same-origin invece di aprire cookie cross-site più complessi.

## Principio 4

**Hardening prima sui fondamentali, poi sui raffinamenti.**

Ordine consigliato:

1. eliminare XSS facili e grossolani;
2. introdurre header e CSP;
3. chiudere gap backend su segreti, log e refresh token;
4. migrare lo storage auth.

## Posizionamento Raccomandato del Modello Attuale

Nel suo stato attuale il modello con token in `localStorage` può essere considerato al massimo:

- una soluzione didattica transitoria;
- non una base già abbastanza hardenizzata da mantenere senza ulteriori interventi.

Il problema non è che `localStorage` sia sempre sbagliato in assoluto.

Il problema è che, nel codice attuale, `localStorage` è combinato con:

- troppi sink XSS;
- assenza di CSP;
- script terzi privilegiati;
- policy header troppo deboli.

## Decisione Raccomandata

La decisione che emerge da questa audit è:

1. approvare una sessione 5.3 di hardening;
2. considerare il modello attuale non sufficiente come stato finale;
3. adottare come target architetturale di sicurezza lo schema `access token in memoria + refresh token HttpOnly`, rimanendo dentro la 5.2;
4. far precedere o accompagnare la migrazione auth da una bonifica reale della superficie XSS e dall'introduzione di security headers.

## Riferimenti

- `docs/tutorials/TUTORIAL_AUTENTICAZIONE_WEB.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- `docs/project/dev_iteration/5.2/FASE6_RuntimeConfigApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE7_DeployRecipeVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/utils.js`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html`
- `frontend/CineBase.Web/wwwroot/components/footer-landing.html`
- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`
- `backend/FilmAPI/Services/AuthService.cs`
- `backend/FilmAPI/Services/ExternalAuthService.cs`
- `backend/FilmAPI/Model/RefreshToken.cs`
