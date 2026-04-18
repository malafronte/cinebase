# Strategia di integrazione Stripe per CineBase

**Autore:** OpenCode  
**Progetto di riferimento:** CineBase  
**Ambito:** strategia tecnica e didattica per integrare Stripe in Iterazione 4  

---

## Indice

1. [Obiettivo del documento](#1-obiettivo-del-documento)
2. [Vincoli e contesto del progetto](#2-vincoli-e-contesto-del-progetto)
3. [Principi guida della strategia](#3-principi-guida-della-strategia)
4. [Scelta architetturale raccomandata](#4-scelta-architetturale-raccomandata)
5. [Flusso di pagamento raccomandato per la Fase 7](#5-flusso-di-pagamento-raccomandato-per-la-fase-7)
6. [Gestione del credito piattaforma](#6-gestione-del-credito-piattaforma)
7. [Ruolo dei webhook nel progetto](#7-ruolo-dei-webhook-nel-progetto)
8. [Decisione operativa su Stripe CLI](#8-decisione-operativa-su-stripe-cli)
9. [Configurazione guidata della dashboard Stripe per CineBase_Demo](#9-configurazione-guidata-della-dashboard-stripe-per-cinebase_demo)
10. [Configurazione ambienti e secrets](#10-configurazione-ambienti-e-secrets)
11. [Design dei metadati e idempotenza](#11-design-dei-metadati-e-idempotenza)
12. [Piano incrementale di implementazione](#12-piano-incrementale-di-implementazione)
13. [Cosa non implementare subito](#13-cosa-non-implementare-subito)
14. [Checklist di conformità alle best practices](#14-checklist-di-conformita-alle-best-practices)
15. [Procedura replicabile di collaudo automatico o assistito](#15-procedura-replicabile-di-collaudo-automatico-o-assistito)
16. [Conclusione operativa](#16-conclusione-operativa)

---

## 1. Obiettivo del documento

Questo documento definisce una strategia di integrazione Stripe per `CineBase` che soddisfi contemporaneamente due obiettivi:

- restare abbastanza semplice da essere implementata e compresa in un progetto didattico
- restare abbastanza corretta da non allontanarsi dalle pratiche consolidate usate in deployment reali

La strategia proposta evita sia l'eccessiva semplificazione sia l'eccesso di infrastruttura prematura.

---

## 2. Vincoli e contesto del progetto

Il progetto si trova nella `FASE 7 - Backend pagamento, credito piattaforma e finalizzazione checkout`.

Dal piano di lavoro emergono alcuni vincoli molto chiari:

- esiste già un `Ordine` in stato `Pending`
- esiste già un sistema di `hold` posti con TTL
- la finalizzazione deve convertire `Hold -> Sold`
- il sistema deve supportare carta, credito piattaforma e pagamento misto
- il totale deve essere sempre ricalcolato lato backend
- è richiesta idempotenza
- è richiesto un endpoint `POST /payments/stripe/webhook`

Questi vincoli sono corretti e vanno mantenuti.

---

## 3. Principi guida della strategia

### 3.1 Stripe gestisce il pagamento, CineBase gestisce il business

Stripe non deve diventare la source of truth dell'ordine applicativo.

La source of truth resta `CineBase` per:

- ordine
- posti venduti
- movimenti credito
- biglietti emessi

### 3.2 Il backend deve restare autorevole

Il backend decide:

- l'importo reale da pagare
- quale parte può essere coperta dal credito interno
- quando un ordine può essere considerato davvero pagato

### 3.3 La semplicità iniziale non deve rompere la strada verso il deployment

Per questo motivo è utile distinguere:

- trigger di finalizzazione immediata in locale
- webhook come consolidamento e meccanismo robusto di riconciliazione

### 3.4 L'idempotenza non è opzionale

Il progetto deve essere progettato fin dall'inizio per tollerare:

- retry frontend
- retry webhook
- doppio click utente
- riapertura pagina o refresh

---

## 4. Scelta architetturale raccomandata

La strategia raccomandata è un modello ibrido e progressivo.

### 4.1 Modello ibrido

1. Il frontend usa Stripe.js per confermare il pagamento carta.
2. Il backend verifica sempre il `PaymentIntent` tramite API Stripe.
3. Il backend finalizza l'ordine in modo idempotente.
4. Il webhook Stripe è implementato fin da subito.
5. In locale il progetto può funzionare anche prima di testare sistematicamente il webhook.
6. In deployment il webhook diventa parte pienamente operativa del flusso robusto.

### 4.2 Perché questa è la scelta giusta per CineBase

Questa soluzione è adeguata perché:

- non blocca la Fase 7 sull'infrastruttura di webhook locale
- permette comunque di scrivere codice corretto già allineato alla produzione
- separa bene pagamento esterno e finalizzazione del dominio interno

---

## 5. Flusso di pagamento raccomandato per la Fase 7

### 5.1 Caso solo credito piattaforma

Flusso:

1. il backend ricalcola il totale ordine
2. verifica saldo disponibile
3. esegue addebito credito con `MovimentoCredito`
4. finalizza l'ordine in transazione
5. converte i posti da `Hold` a `Sold`

In questo caso Stripe non entra nel flusso.

### 5.2 Caso solo carta

Flusso raccomandato:

1. l'ordine `Pending` esiste già
2. il backend ricalcola il totale carta dovuto
3. il backend crea un `PaymentIntent` Stripe
4. salva `StripePaymentIntentId` sull'ordine
5. il frontend riceve `client_secret`
6. il frontend conferma il pagamento con Stripe.js
7. il backend recupera il `PaymentIntent` da Stripe e verifica che sia in stato compatibile con il completamento
8. il backend finalizza in modo idempotente l'ordine

### 5.3 Caso pagamento misto credito più carta

Flusso raccomandato:

1. il backend ricalcola il totale
2. determina quanto credito usare
3. calcola il residuo carta
4. crea il `PaymentIntent` solo per la quota carta residua
5. al completamento valida di nuovo tutto lato backend
6. finalizza in una sola unità logica idempotente:
   - addebito credito
   - conferma ordine
   - conversione posti

### 5.4 Osservazione cruciale

L'addebito del credito interno non dovrebbe essere eseguito in modo irreversibile prima di avere certezza sulla parte carta, salvo un design più avanzato con riserva temporanea di credito.

Per mantenere la soluzione semplice ma corretta, il progetto dovrebbe:

- calcolare prima lo split
- confermare la carta
- finalizzare poi in modo atomico la parte interna

Questo minimizza i casi di compensazione.

---

## 6. Gestione del credito piattaforma

Il credito piattaforma è un sottosistema interno separato da Stripe.

### 6.1 Regole consigliate

- ogni modifica del saldo produce un `MovimentoCredito`
- nessun update silenzioso del saldo senza audit
- il saldo nel profilo utente è una vista utile, ma lo storico movimenti resta fondamentale

### 6.2 Tipi di movimento utili nella Fase 7

- `TopUp`
- `DebitOrder`
- eventuale `Refund` in evoluzioni future

### 6.3 Implicazione architetturale

La finalizzazione ordine non dovrebbe aggiornare solo `User.CreditoResiduo`, ma anche produrre il movimento coerente.

---

## 7. Ruolo dei webhook nel progetto

### 7.1 Cosa dovrebbero fare

Nel progetto `CineBase`, il webhook dovrebbe avere un ruolo pragmatico:

- consolidare il pagamento se l'evento arriva dopo o senza callback frontend utile
- fungere da meccanismo replay-safe di riconciliazione
- tracciare lo stato reale ricevuto da Stripe

### 7.2 Cosa non dovrebbe fare

Non dovrebbe introdurre una seconda business logic diversa da quella del servizio di pagamento principale.

Buona pratica:

- sia l'endpoint `POST /checkout/orders/{orderId}/pay`
- sia il webhook `POST /payments/stripe/webhook`

dovrebbero convergere sulla stessa logica applicativa di finalizzazione idempotente.

### 7.3 Eventi minimi

- `payment_intent.succeeded`
- `payment_intent.payment_failed`
- `payment_intent.canceled`

---

## 8. Decisione operativa su Stripe CLI

Questo punto va chiarito in modo esplicito: nel progetto `CineBase`, `Stripe CLI` verrà usata come **strumento di sviluppo locale per testare e debuggare i webhook**, non come parte necessaria del flusso applicativo normale.

### 8.1 Risposta breve

La decisione operativa è la seguente:

- il flusso utente principale sarà inizialmente **sincrono dal punto di vista applicativo**
- il webhook Stripe sarà comunque **implementato fin da subito**
- `Stripe CLI` sarà **raccomandata e usata in locale** per inoltrare, osservare e debuggare i webhook
- `Stripe CLI` **non sarà una dipendenza runtime dell'applicazione**
- in deployment `Stripe CLI` **non verrà usata**, perché Stripe chiamerà direttamente l'endpoint pubblico del backend

### 8.2 Cosa significa in pratica

Durante lo sviluppo locale esisteranno due livelli distinti.

Primo livello:

- il backend crea il `PaymentIntent`
- il frontend conferma il pagamento con Stripe.js
- il backend recupera il `PaymentIntent` da Stripe e verifica lo stato
- se lo stato è valido, il backend finalizza l'ordine

Questo è il flusso che consente di sviluppare la Fase 7 anche prima di avere un test webhook end-to-end completo.

Secondo livello:

- il backend espone comunque `POST /payments/stripe/webhook`
- in locale si usa `Stripe CLI` per inoltrare i webhook a `localhost`
- i webhook vengono usati per testare firma, replay safety, riconciliazione e casi in cui il frontend non basta

### 8.3 Quindi Stripe CLI è obbligatoria oppure no?

La risposta corretta è:

- **no**, non è obbligatoria per cominciare l'implementazione del flusso di pagamento sincrono
- **sì**, è lo strumento consigliato e previsto per testare seriamente il webhook in locale

In altri termini:

- senza `Stripe CLI` si può implementare e provare il pagamento base
- con `Stripe CLI` si completa il test locale della parte webhook

### 8.4 Ruolo di Stripe CLI nel percorso del progetto

Uso previsto in `CineBase`:

1. prima implementazione: pagamento sincrono con verifica backend del `PaymentIntent`
2. subito dopo: attivazione del webhook endpoint nel codice
3. fase di collaudo locale: uso di `Stripe CLI` per inoltro e debugging webhook
4. deployment: rimozione della dipendenza operativa dalla CLI, perché il webhook userà un URL pubblico reale

### 8.5 Conclusione pratica

La strategia non è:

- o solo flusso sincrono
- o solo webhook

La strategia è invece:

- flusso sincrono per semplicità, feedback immediato e sviluppo iniziale
- webhook implementato da subito per robustezza architetturale
- `Stripe CLI` come strumento locale di test e debugging del webhook

---

## 9. Configurazione guidata della dashboard Stripe per CineBase_Demo

Questa sezione descrive, passo dopo passo, che cosa un operatore umano deve configurare direttamente nella dashboard Stripe per preparare l'ambiente usato dal progetto `CineBase`.

Nel seguito si userà il riferimento applicativo `CineBase_Demo`.

Osservazione importante:

- per la `FASE 7` non serve costruire un catalogo prodotti Stripe
- non serve usare `Stripe Checkout` ospitato
- non serve attivare abbonamenti
- non servono chiavi ristrette nella prima implementazione
- ciò che serve davvero è preparare correttamente `test mode`, chiavi API, metodo carta e, quando necessario, il webhook

### 9.1 Risultato finale atteso

Al termine della configurazione manuale, l'operatore dovrebbe avere a disposizione:

- una `publishable key` di test `pk_test_...`
- una `secret key` di test `sk_test_...`
- il metodo di pagamento carta disponibile in `test mode`
- una decisione chiara sul webhook:
  - sviluppo locale iniziale -> pagamento sincrono, webhook implementato ma non ancora necessariamente testato end-to-end
  - test webhook locale serio -> uso di `Stripe CLI`
  - URL pubblico o deployment -> endpoint webhook configurato in dashboard con relativo `whsec_...`

### 9.2 Passo 1 - Accedere alla dashboard e verificare la modalità test

1. aprire `https://dashboard.stripe.com/`
2. effettuare l'accesso con l'account developer Stripe
3. verificare in modo esplicito che la dashboard sia in `test mode`
4. controllare che tutte le operazioni successive vengano svolte in modalità test e non in live mode

Regola pratica:

- se la dashboard mostra un selettore o indicatore `Test mode`, questo deve risultare attivo
- per tutta la Fase 7 è corretto lavorare solo con dati, chiavi ed eventi di test

### 9.3 Passo 2 - Verificare il riferimento applicativo `CineBase_Demo`

Nel caso in cui l'ambiente di lavoro sia già stato identificato come `CineBase_Demo`, questo passo è solo una verifica organizzativa.

Controlli consigliati:

1. verificare che il riferimento usato internamente sia proprio `CineBase_Demo`
2. verificare che tale riferimento corrisponda all'ambiente di test destinato al progetto `CineBase`
3. usare lo stesso nome in documentazione, note operative e convenzioni locali

Nota importante:

- il nome `CineBase_Demo` è utile per chiarezza organizzativa
- ciò che il codice userà davvero sono le chiavi e i segreti, non il nome descrittivo mostrato in dashboard

### 9.4 Passo 3 - Recuperare le chiavi API standard corrette

Per questa integrazione servono le **standard keys** già previste da Stripe.

Percorso operativo consigliato:

1. aprire la sezione `Developers`
2. aprire `API keys`
3. individuare la `Publishable key` di test, nel formato `pk_test_...`
4. copiare la `Publishable key` e conservarla per il frontend
5. individuare la `Secret key` di test, nel formato `sk_test_...`
6. usare il comando di visualizzazione della chiave segreta, se richiesto dalla dashboard
7. copiare la `Secret key` e conservarla per il backend

Conclusione pratica di questo passo:

- la `publishable key` standard va bene per `CineBase`
- la `secret key` standard va bene per `CineBase`
- non è necessario creare credenziali diverse nella prima implementazione
- non è necessario usare `restricted keys` in questa fase

### 9.5 Passo 4 - Verificare che il metodo di pagamento carta sia disponibile

Poiché `CineBase` userà Stripe per il pagamento carta con `PaymentIntent`, è opportuno verificare che il metodo carta sia disponibile nell'ambiente test.

Passi consigliati:

1. aprire la sezione `Payment methods` della dashboard
2. verificare che il metodo `Card` o equivalente sia attivo in `test mode`
3. se il metodo risultasse disattivato, abilitarlo

Per la Fase 7 non serve configurare subito altri metodi come:

- wallet aggiuntivi
- bonifici
- metodi locali complessi
- pagamenti ricorrenti

### 9.6 Passo 5 - Decidere come verrà gestito il webhook

Questo passo è importante perché il comportamento cambia in base allo scenario.

#### Scenario A - Sviluppo locale iniziale senza test webhook completo

In questo scenario:

- il pagamento viene sviluppato con flusso sincrono applicativo
- il backend verifica il `PaymentIntent` tramite API Stripe
- l'endpoint webhook viene implementato nel codice
- non è ancora obbligatorio creare subito un endpoint webhook nella dashboard

Questo è il percorso più semplice per iniziare.

#### Scenario B - Test webhook in locale con Stripe CLI

In questo scenario:

- il backend continua a usare il flusso sincrono per la finalizzazione immediata
- `Stripe CLI` viene usata per inoltrare gli eventi Stripe a `localhost`
- il valore `STRIPE_WEBHOOK_SECRET` proviene dal listener della CLI

Osservazione cruciale:

- in questo scenario il `whsec_...` usato dal backend è quello fornito da `Stripe CLI`
- non è obbligatorio creare prima un endpoint webhook nella dashboard solo per fare forwarding locale con la CLI

#### Scenario C - Test con URL pubblico o deployment

In questo scenario il webhook va configurato direttamente in dashboard.

Passi consigliati:

1. aprire `Developers`
2. aprire `Webhooks`
3. selezionare `Add endpoint`
4. inserire l'URL pubblico del backend, ad esempio:

```text
https://<dominio-pubblico>/payments/stripe/webhook
```

oppure, durante una prova con tunnel pubblico:

```text
https://<tunnel-domain>/payments/stripe/webhook
```

5. selezionare gli eventi minimi richiesti da `CineBase`:
   - `payment_intent.succeeded`
   - `payment_intent.payment_failed`
   - `payment_intent.canceled`
6. salvare l'endpoint
7. aprire il dettaglio dell'endpoint appena creato
8. visualizzare e copiare il relativo `signing secret` nel formato `whsec_...`

Conclusione pratica:

- se il webhook arriva tramite URL pubblico reale, il backend deve usare il `whsec_...` di quell'endpoint
- se il webhook arriva tramite `Stripe CLI`, il backend deve usare il `whsec_...` mostrato dalla CLI
- questi due valori non vanno confusi

### 9.7 Passo 6 - Mappare i valori nei file del progetto CineBase

Una volta recuperate le chiavi corrette, occorre riportarle nei file di configurazione locali del progetto.

Backend `backend/FilmAPI/.env`:

```text
STRIPE_API_KEY=sk_test_...
STRIPE_WEBHOOK_SECRET=whsec_...
```

Frontend `frontend/CineBase.Web/.env`:

```text
STRIPE_PUBLISHABLE_KEY=pk_test_...
```

Regola pratica:

- `pk_test_...` -> frontend
- `sk_test_...` -> backend
- `whsec_...` -> backend

### 9.8 Passo 7 - Verifica finale minima della configurazione

Prima di iniziare il coding o i test end-to-end, conviene controllare questa checklist minima:

- la dashboard è in `test mode`
- `CineBase_Demo` è il riferimento operativo corretto
- la `publishable key` è disponibile
- la `secret key` è disponibile
- il metodo carta è attivo
- il team sa già quale `whsec_...` userà:
  - quello di `Stripe CLI` per il test locale dei webhook
  - oppure quello dell'endpoint dashboard per URL pubblico o deployment

### 9.9 Cosa non serve configurare adesso nella dashboard

Per evitare complessità non necessaria, nella prima implementazione non occorre configurare:

- `Products`
- `Prices`
- `Payment Links`
- `Checkout` ospitato da Stripe
- `Subscriptions`
- `Billing` avanzato
- `restricted API keys`
- `live mode`

Questa scelta è coerente con l'architettura prevista per `CineBase`, che userà `PaymentIntent` + Stripe.js + finalizzazione business lato backend.

---

## 10. Configurazione ambienti e secrets

### 10.1 Backend

In `backend/FilmAPI/.env`:

```text
STRIPE_API_KEY=sk_test_...
STRIPE_WEBHOOK_SECRET=whsec_...
```

### 10.2 Frontend

In `frontend/CineBase.Web/.env`:

```text
STRIPE_PUBLISHABLE_KEY=pk_test_...
```

### 10.3 Regole di separazione

- `pk_test_...` nel frontend
- `sk_test_...` solo nel backend
- `whsec_...` solo nel backend
- in produzione usare equivalenti `live`

### 10.4 Regola operativa per locale

In sviluppo locale il progetto può partire anche se il webhook non è ancora testato end-to-end, ma il codice dell'endpoint deve comunque esistere e la configurazione deve essere già prevista.

Quando si passa al collaudo del webhook locale, il valore `STRIPE_WEBHOOK_SECRET` deve provenire dal listener di `Stripe CLI` oppure da un endpoint pubblico reale configurato in Stripe, non da un valore generico inventato.

---

## 11. Design dei metadati e idempotenza

### 11.1 Metadati consigliati sul PaymentIntent

Si raccomanda di includere almeno:

```text
orderId
orderCode
userId
showId
```

Questi metadati semplificano:

- debug
- riconciliazione via webhook
- audit tecnico

### 11.2 Idempotenza applicativa

L'endpoint di pagamento dovrebbe accettare `Idempotency-Key` client-generated, come previsto dal piano.

Inoltre la logica interna dovrebbe essere protetta da controlli come:

- se ordine è già `Paid`, non rieseguire finalizzazione
- se ticket esistono già, non riemetterli
- se i posti sono già `Sold` per quell'ordine, non duplicare la conversione

### 11.3 Idempotenza verso Stripe

Anche quando il backend crea il `PaymentIntent`, è utile usare una chiave di idempotenza lato Stripe o comunque un criterio che eviti la creazione accidentale di intent duplicati per lo stesso ordine.

---

## 12. Piano incrementale di implementazione

### 12.1 Step 1

Integrare `Stripe.net` e la configurazione opzioni nel backend.

### 12.2 Step 2

Implementare il servizio che:

- crea `PaymentIntent`
- recupera `PaymentIntent`
- verifica lo stato

### 12.3 Step 3

Implementare la finalizzazione ordine in una logica centralizzata e idempotente.

### 12.4 Step 4

Collegare l'endpoint `POST /checkout/orders/{orderId}/pay`.

### 12.5 Step 5

Implementare `GET /credito/me` e gli endpoint admin di ricarica credito.

### 12.6 Step 6

Implementare l'endpoint webhook Stripe con verifica firma e replay safety.

### 12.7 Step 7

Scrivere test per:

- solo credito
- solo carta
- misto
- saldo insufficiente
- doppia finalizzazione
- webhook duplicato

---

## 13. Cosa non implementare subito

Per mantenere il progetto didattico sotto controllo, conviene non introdurre nella prima iterazione della Fase 7:

- rimborsi automatici completi
- gestione avanzata di dispute
- workflow di cattura differita
- salvataggio carte per riuso futuro
- orchestrazioni complesse multi-step non richieste dal piano

Queste evoluzioni sono utili in sistemi reali, ma non sono necessarie per raggiungere un'integrazione corretta e formativa.

---

## 14. Checklist di conformità alle best practices

La strategia proposta è coerente con le best practices se risultano veri i seguenti punti:

- il frontend non possiede mai la secret key
- il backend ricalcola sempre il totale
- il backend verifica lo stato reale del `PaymentIntent`
- il webhook verifica la firma
- la finalizzazione è idempotente
- `Hold -> Sold` avviene solo in finalizzazione valida
- ogni movimento di credito è sottoposto a audit
- il codice locale non impedisce il passaggio futuro al deployment

---

## 15. Procedura replicabile di collaudo automatico o assistito

Questa sezione documenta una procedura concreta, adatta a un progetto didattico, per permettere a un docente, a uno studente o a un assistente automatico di eseguire davvero i test locali Stripe come fatto durante l'implementazione della `FASE 7`.

L'obiettivo non è simulare soltanto i test unitari o di integrazione con un fake gateway, ma arrivare fino a:

- creazione reale del `PaymentIntent` in `test mode`
- conferma reale del pagamento di test
- finalizzazione sincrona dell'ordine
- verifica reale del webhook con `Stripe CLI`

### 15.1 Prerequisiti minimi per consentire il collaudo automatico o assistito

Per permettere a un assistente automatico di eseguire il collaudo end-to-end servono tutte le seguenti condizioni:

1. chiavi Stripe presenti nei file locali:
   - backend: `STRIPE_SECRET_API_KEY`
   - backend: `STRIPE_WEBHOOK_SECRET`
   - frontend: `STRIPE_PUBLISHABLE_API_KEY`
2. `Stripe CLI` installata e autenticata con `stripe login`
3. backend avviabile localmente su `http://localhost:5000`
4. database locale funzionante e coerente con le migration
5. almeno uno `Show` con `SalaPosti` reali disponibili
6. almeno un utente con cui autenticarsi per fare hold, creare ordine e pagare

Se manca uno di questi prerequisiti, il collaudo reale non è completamente automatizzabile.

### 15.2 Verifiche iniziali raccomandate

Prima di iniziare il test, verificare in ordine:

```powershell
stripe --version
stripe whoami
curl http://localhost:5000/swagger
```

Poi verificare che almeno uno show abbia posti reali acquistabili:

- chiamare `GET /checkout/shows/{showId}/seat-map`
- controllare che `posti` non sia vuoto
- controllare che esistano almeno 2 posti in stato `Available`

### 15.3 Nota fondamentale sui dati di sviluppo

Nel collaudo reale svolto su `CineBase` è emerso un blocco pratico importante:

- alcuni show seedati esistevano nel database
- ma la relativa `seat-map` risultava vuota, perché la sala non aveva ancora `SalaPosti`

Quindi, prima del test reale, può essere necessario popolare una sala via endpoint admin:

- `PUT /sale/{salaId}/posti`

Questo non è un workaround improprio: è una precondizione reale del checkout. Senza posti reali, la Fase 7 non è collaudabile end-to-end.

### 15.4 Procedura pratica per testare il flusso sincrono reale

Sequenza raccomandata:

1. avviare il backend locale
2. autenticarsi con un utente reale del DB locale
3. leggere la `seat-map` di uno show con posti disponibili
4. creare un hold con `POST /checkout/holds`
5. creare un ordine pendente con `POST /checkout/orders`
6. chiamare `POST /checkout/orders/{orderId}/pay` per ottenere il `PaymentIntent`
7. confermare il `PaymentIntent` in `test mode`
8. richiamare `POST /checkout/orders/{orderId}/pay` per la finalizzazione sincrona
9. verificare che l'ordine sia `Paid`
10. verificare che i biglietti siano stati generati

### 15.5 Come confermare il PaymentIntent in un test locale assistito

Per un test automatico o semi-automatico senza frontend Stripe.js, evitare di inviare numeri carta grezzi alla CLI o direttamente alle API.

Usare invece un token di test Stripe, ad esempio `tok_visa`:

```powershell
stripe payment_intents confirm <PAYMENT_INTENT_ID> -d "payment_method_data[type]=card" -d "payment_method_data[card][token]=tok_visa"
```

Questa scelta è importante perché:

- evita il passaggio di PAN raw alle API Stripe
- evita warning o email da Stripe per uso di raw card data
- è più adatta a un contesto didattico e automatizzato

### 15.6 Procedura pratica per testare il webhook reale

Sequenza raccomandata:

1. avviare il backend su `http://localhost:5000`
2. avviare il listener:

```powershell
stripe listen --events payment_intent.succeeded,payment_intent.payment_failed,payment_intent.canceled --forward-to localhost:5000/payments/stripe/webhook
```

3. verificare o recuperare il secret con:

```powershell
stripe listen --events payment_intent.succeeded,payment_intent.payment_failed,payment_intent.canceled --forward-to localhost:5000/payments/stripe/webhook --print-secret
```

4. assicurarsi che `STRIPE_WEBHOOK_SECRET` nel backend coincida con il listener attivo
5. creare hold e ordine come nel test sincrono
6. chiamare `POST /checkout/orders/{orderId}/pay` per creare il `PaymentIntent`
7. confermare il `PaymentIntent` con `tok_visa`
8. non richiamare subito il secondo `pay`
9. attendere l'arrivo del webhook
10. verificare che l'ordine passi a `Paid` grazie al solo webhook

### 15.7 Cosa deve saper fare un assistente automatico

Per replicare il collaudo in autonomia, un assistente dovrebbe poter:

- leggere i file `.env` del backend e del frontend
- lanciare comandi shell locali
- leggere output della `Stripe CLI`
- avviare e fermare processi locali
- chiamare gli endpoint HTTP del backend
- verificare i dati restituiti da API e database locale

In pratica, la procedura è automatizzabile solo se l'assistente condivide davvero il workspace e ha accesso locale controllato alla macchina di sviluppo.

### 15.8 Problemi reali emersi durante il collaudo e come evitarli

#### A. Seat map vuota

Causa:

- lo show esiste, ma la sala non ha ancora posti reali

Soluzione:

- popolare `SalaPosti` prima del test reale

#### B. Warning Stripe su full card number

Causa:

- tentativo di usare raw card data in CLI o API

Soluzione:

- non usare numeri carta grezzi nei test assistiti
- usare `tok_visa` oppure il frontend con Stripe.js / Elements

#### C. Webhook ricevuto ma ordine non finalizzato

Causa reale emersa in `CineBase`:

- mismatch tra API version dell'evento webhook e API version attesa da `Stripe.net`

Soluzione applicata:

- mantenere la verifica firma
- usare parsing webhook con tolleranza al mismatch di versione quando necessario per lo scenario locale didattico

#### D. Build fallita dopo test manuale

Causa:

- backend locale ancora in esecuzione con lock sui binari

Soluzione:

- fermare i processi `dotnet` o `FilmAPI` prima di rilanciare `dotnet build` o `dotnet test`

### 15.9 Distinzione didattica tra test automatici e test reali

Nel progetto `CineBase` conviene mantenere entrambi i livelli:

1. test automatici repository-locali:
   - usano un fake gateway Stripe
   - sono stabili, veloci, offline e deterministici
2. test reali manuali o assistiti:
   - usano account Stripe `test mode`
   - verificano davvero API Stripe, CLI, firma webhook e integrazione end-to-end

Questa doppia strategia è la più adatta in un corso:

- i test automatici proteggono il codice a ogni commit
- i test reali insegnano cosa succede davvero nell'integrazione con un provider esterno

---

## 16. Conclusione operativa

La strategia più adatta per `CineBase` è quindi la seguente:

1. implementare subito un flusso carta semplice ma corretto basato su `PaymentIntent`
2. mantenere il backend come unica fonte autorevole per importi e finalizzazione
3. gestire il credito piattaforma come sottosistema interno auditato
4. implementare da subito il webhook, anche se il suo test end-to-end sistematico verrà completato dopo la fase iniziale locale
5. usare `Stripe CLI` in locale quando serve testare e debuggare seriamente i webhook
6. costruire tutta la finalizzazione in forma idempotente e riusabile

Questa soluzione è abbastanza semplice da essere insegnata con chiarezza e abbastanza robusta da non dover essere riscritta quando il progetto passerà dal laboratorio locale al deployment pubblico.
