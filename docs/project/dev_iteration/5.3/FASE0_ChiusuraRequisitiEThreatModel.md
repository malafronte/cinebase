# FASE 0 - Chiusura requisiti, topologie e threat model 5.3

Data: 2026-05-17
Stato: **Completata**

---

## 1. Scopo

Chiudere prima del codice le decisioni che rendono non ambiguo il perimetro della 5.3:

- topologia canonica di produzione per l'auth hardenizzata;
- topologia consentita per i preview che devono esercitare login, refresh e logout;
- compatibilità di `SameSite=Strict` con il modello target;
- regola operativa per lo sviluppo locale;
- threat model sintetico che fissi quali minacce la 5.3 deve effettivamente trattare.

Questa fase non introduce ancora cambi runtime.

---

## 2. Decisione di perimetro

La 5.3 resta vincolata allo standard 5.2 già formalizzato:

- frontend `static-first`;
- backend separato e browser-consumato sotto `/api` e `/media`;
- topologia canonica di prodotto `direct-backend`;
- topologia opzionale `edge-rewrite` solo come scelta infrastrutturale o per preview;
- nessun ritorno a proxy applicativo canonico in `frontend/CineBase.Web`;
- nessuna sessione server-side classica o BFF come soluzione primaria.

Poiché il repository non contiene ancora il dominio pubblico definitivo del progetto, la decisione chiusa in FASE 0 è sul **pattern obbligatorio di topologia**, non sulla stringa DNS finale del deploy reale.

Il pattern approvato per la 5.3 è:

- frontend produzione su origine HTTPS pubblica del sito, per esempio `https://www.cinebase.example`;
- backend produzione su origine HTTPS dedicata, per esempio `https://api.cinebase.example`;
- entrambe le origini devono appartenere allo stesso `site` registrabile.

Un deploy che non rispetta questo pattern same-site esce dal perimetro chiuso della 5.3 e richiede una decisione nuova, non implicita.

---

## 3. Topologie approvate

## 3.1 Produzione

La produzione resta fissata come:

- `deploymentMode = 'direct-backend'`;
- frontend su origine propria HTTPS;
- browser che chiama direttamente il backend HTTPS;
- `FRONTEND_PUBLIC_BASE_URL` allineato all'origine frontend pubblica;
- `CORS_ALLOWED_ORIGINS` limitato alle origini frontend reali, senza wildcard.

Esempio canonico coerente con la documentazione 5.2:

- frontend: `https://www.cinebase.example`
- backend: `https://api.cinebase.example`

## 3.2 Preview auth-sensitive

Per preview che devono verificare davvero login, bootstrap auth, refresh silenzioso, logout e route protette, la topologia approvata è:

- `deploymentMode = 'edge-rewrite'`;
- browser che parla same-origin con la preview;
- rewrite `/api/*` e `/media/*` verso il backend preview;
- preview `noindex` come già fissato in 5.2.

Esempio coerente con la recipe 5.2:

- host preview browser-visible: dominio preview del provider;
- backend preview reale: `https://api-preview.cinebase.example`;
- il browser non parla direttamente con `api-preview.cinebase.example`, ma con `/api` sulla preview.

Decisione vincolante:

- i preview su domini eterogenei del provider che parlano **direttamente** al backend non sono la topologia approvata per testare la cookie-auth della 5.3;
- per quei casi si usa `edge-rewrite`, oppure un eventuale custom preview domain same-site da documentare esplicitamente.

## 3.3 Sviluppo locale

Lo stato attuale del repository è ancora solo HTTP:

- backend `http://localhost:5000`;
- frontend `http://localhost:5001`.

Decisione operativa:

- questo assetto HTTP resta accettabile per lavoro documentale, FASE 1, FASE 2 e FASE 3;
- per chiudere FASE 4 e FASE 5 con refresh token `HttpOnly; Secure`, il progetto dovrà introdurre profili HTTPS locali sia per frontend sia per backend;
- un'eventuale eccezione temporanea solo `Development` senza `Secure` può servire come appoggio tecnico transitorio, ma non sarà considerata verifica finale sufficiente per chiudere la 5.3.

---

## 4. Decisione sul modello cookie-auth

Il target approvato per la 5.3 è:

- `access token` solo in memoria JavaScript;
- `refresh token` in cookie `HttpOnly`;
- produzione canonica `direct-backend`;
- preview auth-sensitive `edge-rewrite`.

Vincoli chiusi già in FASE 0:

- il refresh cookie deve essere `Secure` fuori da `Development`;
- il refresh cookie deve avere `SameSite=Strict` come target di default della 5.3;
- il refresh cookie deve restare **host-only**, quindi senza attributo `Domain` più ampio del necessario;
- il `Path` consigliato da portare in implementazione è `/api/auth`, così il cookie viene inviato solo dove serve davvero a refresh e logout.

La scelta host-only è deliberata:

- in produzione `direct-backend` il cookie resta legato a `api.<site>`;
- in preview `edge-rewrite` lo stesso backend può emettere un cookie host-only valido per l'host preview browser-visible;
- non serve allargare il cookie all'intero sito con `Domain=.cinebase.example`.

---

## 5. Compatibilità di `SameSite=Strict`

La risposta della FASE 0 è esplicita: **sì, `SameSite=Strict` è compatibile con la topologia target approvata**.

Motivazione:

- in produzione frontend e backend restano cross-origin ma same-site;
- in preview auth-sensitive il browser vede richieste same-origin alla preview grazie a `edge-rewrite`;
- nessuna delle due topologie richiede come regola di base `SameSite=None`.

Chiarimento importante:

- le callback OIDC esterne arrivano da un provider third-party al backend;
- questo non obbliga da solo a rinunciare a `SameSite=Strict`, perché il cookie refresh può essere **impostato** nella risposta del callback senza dover essere già inviato in quella richiesta di ritorno.

Decisione di perimetro:

- `SameSite=None` non è approvato come default della 5.3;
- un'eventuale eccezione futura richiederebbe motivazione architetturale esplicita e update documentale dedicato.

---

## 6. Threat model sintetico

| Minaccia | Scenario concreto in CineBase | Impatto principale | Trattamento richiesto nella 5.3 |
| --- | --- | --- | --- |
| XSS | Sink DOM, `innerHTML`, handler inline, script inline e script terzi possono eseguire JS nel browser | Furto sessione, azioni arbitrarie nella pagina, UI spoofing | FASE 1 e FASE 2 con bonifica DOM, riduzione inline script e introduzione CSP/header |
| CSRF su refresh/logout | Il refresh token passa in cookie e può colpire endpoint auth cookie-based | Refresh non desiderato, logout forzato, abuso del ciclo di vita sessione | `SameSite=Strict`, cookie host-only, `Path` ristretto e controllo `Origin`/`Referer` in FASE 3-4 |
| Leakage token lato browser | Token leggibili da JS o persistiti in storage browser | Takeover di sessione persistente | FASE 4 con `access token` in memoria e refresh token non leggibile da JavaScript |
| Leakage token da DB o log | Refresh token raw in DB o query/log sensibili | Esposizione immediata di bearer riutilizzabili | FASE 3 con hash a riposo e logging safe |
| Segreti mancanti o deboli | Fallback hardcoded su `JWT_SECRET` o configurazioni mancanti | Forgiatura token e integrità auth compromessa | FASE 3 con fail-fast sui segreti obbligatori |
| Drift di topologia preview | Preview esterne che testano auth via `direct-backend` con domini non same-site | Configurazioni più deboli, test ambigui, pressione verso `SameSite=None` e CORS troppo ampi | FASE 0 chiude il perimetro: auth-sensitive preview solo `edge-rewrite` |

---

## 7. Non obiettivi formalizzati

Per evitare regressioni concettuali, la FASE 0 chiude anche cosa **non** farà la 5.3:

- non riattivera il proxy `/api` e `/media` in `frontend/CineBase.Web` come regola di prodotto;
- non introdurra una sessione server-side come nuova baseline;
- non userà preview cross-site come motivo per aprire `SameSite=None` e `AllowCredentials()` in modo più ampio del necessario;
- non considerera sufficiente una verifica finale eseguita solo in HTTP locale.

---

## 8. Esito della FASE 0

I criteri di accettazione della fase risultano chiusi perché:

1. esiste una decisione documentata su produzione `direct-backend` e preview auth-sensitive `edge-rewrite`;
2. è chiaro che `SameSite=Strict` è compatibile con la topologia target approvata;
3. il perimetro 5.3 è chiuso: same-site in produzione, `edge-rewrite` nei preview auth-sensitive, HTTPS locale richiesto per la chiusura delle fasi cookie-based;
4. restano esplicitati anche i non obiettivi, così da evitare derive verso proxy applicativo, BFF o eccezioni CORS/cookie non deliberate.

---

## 9. Verifiche

- Nessuna nuova build o suite test eseguita: FASE 0 solo documentale.
- Decisioni basate sulla documentazione 5.2/5.3 esistente, sulla recipe edge corrente e sulla configurazione locale realmente presente nel repository.

---

## Riferimenti

- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`
- `docs/project/dev_iteration/5.3/TutorialHardeningAutenticazioneApiFirst.md`
- `docs/project/dev_iteration/5.2/FASE5_CorsFirstClassESeparazioneConfig.md`
- `docs/project/dev_iteration/5.2/GuidaOperativaDeployVercelCloudflare.md`
- `docs/project/dev_iteration/5.2/FASE10_ConsuntivoFinaleEStandardApiFirst.md`
- `frontend/CineBase.Web/edge/README.md`
- `frontend/CineBase.Web/Properties/launchSettings.json`
- `backend/FilmAPI/Properties/launchSettings.json`
- `backend/.env.example`
- `backend/FilmAPI/Program.cs`
