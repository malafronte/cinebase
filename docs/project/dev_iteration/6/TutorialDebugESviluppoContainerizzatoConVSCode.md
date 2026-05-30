# Tutorial Debug E Sviluppo Containerizzato Con VS Code

## Scopo

Questo tutorial spiega come proseguire lo sviluppo di CineBase dopo il passaggio a una topologia locale containerizzata, mantenendo `docker compose` e gli script versionati come percorso standard, ma chiarendo anche come usare VS Code in modo efficace per debug e sviluppo ibrido host + container.

## Principio guida

La scelta predefinita resta:

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

Questo è il percorso più coerente con la documentazione esistente, con gli smoke FASE 6/7 e con la compatibilità verso ambienti diversi dalla macchina dello sviluppatore.

VS Code e le estensioni container/debug vanno usati come supporto operativo, non come sostituzione del flusso standard.

## Stato reale del repository oggi

- il backend gira in container come `filmapi` e pubblica `http://localhost:5000`.
- il frontend gira in container come `cinebase-web` e pubblica `http://localhost:5001`.
- il database MariaDB gira in container interno e non è esposto di default sull'host.
- Mailpit espone la UI su `http://localhost:8025`, ma la porta SMTP `1025` non è esposta di default verso l'host.
- il repository non contiene oggi una configurazione `.vscode/launch.json`, `.vscode/tasks.json` o `.devcontainer/` già pronta.

Questo significa che:

- il flusso standard è già coperto bene da `docker compose`.
- il debug passo-passo dal solo host richiede una piccola topologia di supporto quando il processo host deve parlare con servizi che nel compose non sono pubblicati.

## Strumenti consigliati in VS Code

- C# Dev Kit oppure estensione C# ufficiale.
- Docker o Container Tools.
- Dev Containers solo se vuoi esplorare i container dall'interno; non è una dipendenza del flusso standard.
- debugger JavaScript integrato di VS Code per browser Edge/Chrome.

## Flussi di lavoro consigliati

## 1. Modalità standard: tutto in container

Usala quando vuoi:

- riprodurre il comportamento reale documentato.
- verificare bootstrap completo, seed, email locale, persistenza media.
- fare smoke o troubleshooting di primo livello.

Comandi consigliati:

```bash
docker compose --env-file ".env.docker.example" up -d --build
docker compose ps --all
docker compose logs -f filmapi seeder cinebase-web
```

Per lo smoke completo FASE 7:

```bash
bash scripts/docker/compose-smoke.sh
```

oppure:

```powershell
pwsh -File "scripts/docker/compose-smoke.ps1"
```

## 2. Debug frontend: frontend su host, backend e servizi in container

Questa è la modalità più semplice per lavorare sul frontend con breakpoint JavaScript o con il debugger browser di VS Code.

### Quando usarla

- stai modificando HTML, JavaScript o il piccolo host ASP.NET del frontend.
- vuoi usare breakpoint JS nel browser senza rebuild immagine a ogni modifica.
- vuoi lasciare backend, DB e Mailpit nel loro contesto containerizzato standard.

### Procedura consigliata

1. avvia lo stack standard.

```bash
docker compose --env-file ".env.docker.example" up -d --build
```

2. ferma solo il container frontend.

```bash
docker compose stop cinebase-web
```

3. se hai toccato Tailwind, vendor o asset statici derivati, rigenera gli asset.

```bash
cd frontend/CineBase.Web
npm run build:assets
```

4. esegui il frontend sull'host alla porta standard `5001`.

```bash
dotnet run --project frontend/CineBase.Web/CineBase.Web.csproj --no-launch-profile --urls http://localhost:5001
```

### Variabili ambiente da usare sul frontend host

Il frontend host deve continuare a puntare al backend pubblicato sull'host da Docker:

```text
ASPNETCORE_URLS=http://localhost:5001
API_BASE_URL=http://localhost:5000/api
MEDIA_BASE_URL=http://localhost:5000/media
DEPLOYMENT_MODE=direct-backend
```

### Perché questo flusso funziona bene

- `filmapi` resta nel container e continua a pubblicare `5000` verso il browser host.
- `runtime-config.js` del frontend host viene generato da `frontend/CineBase.Web/Program.cs` con le URL corrette.
- puoi usare breakpoint in VS Code sul codice del frontend servito localmente, senza rebuild del container frontend per ogni modifica.

### Quando devi riavviare il frontend host

- se cambi `Program.cs` del frontend.
- se cambi le env che alimentano `runtime-config.js`.

### Quando basta un refresh del browser

- se cambi file HTML in `wwwroot`.
- se cambi JavaScript in `wwwroot/js/...`.

### Quando devi rigenerare gli asset

- se cambi `tailwind.input.css`.
- se cambi `tailwind.config.cjs`.
- se cambi la pipeline vendor/asset.

In quel caso il comando minimo resta:

```bash
cd frontend/CineBase.Web
npm run build:assets
```

## 3. Debug backend: backend su host, frontend e servizi di supporto in container

Questo è il flusso più utile quando vuoi breakpoint C# veri nel backend con VS Code, ma senza rinunciare a frontend, MariaDB e Mailpit containerizzati.

## Problema da conoscere prima

Di default:

- MariaDB non espone una porta host.
- Mailpit non espone la porta SMTP `1025` sull'host.

Quindi un backend avviato sull'host non può collegarsi direttamente a `mariadb` o a `mailpit` senza un piccolo override locale.

## Soluzione consigliata

Crea un file locale non tracciato, per esempio `docker-compose.debug.host-backend.yml`, con questo contenuto:

```yaml
services:
  mariadb:
    ports:
      - "3307:3306"

  mailpit:
    ports:
      - "1025:1025"
      - "8025:8025"
```

Questo override non sostituisce `docker-compose.yml`: serve solo al tuo debug host.

## Procedura consigliata

1. avvia stack + override.

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.host-backend.yml --env-file ".env.docker.example" up -d --build
```

2. ferma il backend containerizzato.

```bash
docker compose stop filmapi
```

3. lascia attivo il frontend containerizzato, che continuerà a servire pagine al browser su `http://localhost:5001`.

4. esegui il backend sull'host da VS Code o terminale.

### Variabili ambiente da adattare quando il backend gira sull'host

La regola pratica è: parti dai valori di `.env.docker.example` e cambia solo i servizi che, da host, non possono usare i nomi Docker interni.

Valori da cambiare rispetto alla baseline containerizzata:

```text
ASPNETCORE_URLS=http://localhost:5000
DB_HOST=127.0.0.1
DB_PORT=3307
SMTP_HOST=127.0.0.1
SMTP_PORT=1025
FRONTEND_PUBLIC_BASE_URL=http://localhost:5001
CORS_ALLOWED_ORIGINS=http://localhost:5001,http://127.0.0.1:5001
GOOGLE_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/google/callback
MICROSOFT_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/microsoft/callback
```

Gli altri valori possono restare quelli di `.env.docker.example`.

### Avvio host del backend

```bash
dotnet run --project backend/FilmAPI/FilmAPI.csproj --no-launch-profile --urls http://localhost:5000
```

### Perché questo flusso è comodo

- il browser continua a usare il frontend su `5001`.
- il frontend, tramite `runtime-config.js`, punta a `http://localhost:5000/api` dal punto di vista del browser, quindi può parlare con il backend host senza cambiare HTML.
- puoi mettere breakpoint C# nel backend con il debugger di VS Code.

### Quando hai finito

Ferma il backend host e riporta il backend nel compose standard:

```bash
docker compose start filmapi
```

Se non ti serve più la topologia di debug, spegni tutto:

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.host-backend.yml down
```

## 4. Debug del seeder

Il seeder è un job one-shot, quindi il debug tipico è diverso da backend e frontend.

## Flusso standard

Per rieseguire il job nel contesto containerizzato reale:

```bash
docker compose run --rm seeder --reset-shows --force
```

Per leggere l'ultima esecuzione:

```bash
docker compose logs --no-color seeder
```

## Flusso host per breakpoint C#

Se vuoi breakpoint nel progetto `backend/scripts/FilmApiSeeder`, usa la stessa strategia del backend host: MariaDB deve essere esposto verso l'host con un override locale.

Variabili minime tipiche:

```text
DB_HOST=127.0.0.1
DB_PORT=3307
DB_NAME=film-api-db
DB_USER=cinebase
DB_PASSWORD=cinebase
DB_USE_AUTODETECT=false
DB_SERVER_VERSION=10.11.0-mariadb
SEED_SOURCE_MODE=snapshot
SEED_SNAPSHOT_FILE=<percorso assoluto o relativo valido>
```

Esecuzione host:

```bash
dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-shows --force
```

## 5. Debug interamente dentro i container

Questa modalità è possibile, ma oggi non è il percorso più semplice né quello già preparato dal repository.

Motivi pratici:

- le immagini runtime attuali di backend e frontend sono slim e non includono configurazioni VS Code già pronte.
- il repository non contiene una `.devcontainer` o un `launch.json` dedicato all'attach in-container.

### Quando ha senso farlo davvero

- vuoi ispezionare filesystem, env e processi reali dentro l'immagine finale.
- vuoi confermare differenze tra host run e runtime container reale.

### Cosa conviene fare in pratica oggi

- usare il terminale integrato di VS Code con `docker compose exec`.
- usare il pannello Docker/Containers di VS Code per aprire una shell nel container.
- usare soprattutto questa modalità per osservabilità, non come default per il breakpoint applicativo.

Comandi utili:

```bash
docker compose exec filmapi sh
docker compose exec cinebase-web sh
docker compose exec mariadb sh
```

## 6. Come lavorare su una nuova feature senza perdere tempo

## Caso A: feature solo backend

Flusso consigliato:

1. avvia stack standard o topologia host-backend se ti servono breakpoint.
2. implementa la modifica nel backend.
3. verifica subito i test backend rilevanti.
4. se hai cambiato contratti API usati dal browser, riesegui almeno il Playwright pertinente o lo smoke compose.

Comando backend completo tipico:

```bash
dotnet test tests/backend/FilmAPI.Tests.csproj --no-restore
```

## Caso B: feature solo frontend

Flusso consigliato:

1. lascia backend e servizi in container.
2. ferma `cinebase-web` container.
3. esegui frontend host su `5001`.
4. modifica HTML/JS e fai refresh del browser.
5. se tocchi Tailwind o asset, rigenera con `npm run build:assets`.
6. prima di chiudere, ricostruisci il container frontend per verificare che l'immagine finale resti coerente.

Rebuild mirata del frontend containerizzato:

```bash
docker compose --env-file ".env.docker.example" up -d --build cinebase-web
```

## Caso C: feature full-stack

Flusso consigliato:

1. tieni uno dei due lati in host debug, non entrambi, salvo necessità reale.
2. se il lavoro è soprattutto backend, usa backend host + frontend container.
3. se il lavoro è soprattutto UI, usa frontend host + backend container.
4. quando il feature slice è stabile, torna al flusso standard tutto-container e riesegui smoke/test principali.

## 7. Come capire subito se il problema è di container, runtime config o codice applicativo

## Checklist minima

1. stato servizi:

```bash
docker compose ps --all
```

2. log principali:

```bash
docker compose logs -f filmapi seeder cinebase-web
```

3. backend ready:

```bash
curl -i http://localhost:5000/api/health/ready
```

4. frontend health:

```bash
curl -i http://localhost:5001/healthz
```

5. runtime config servita davvero al browser:

```bash
curl -s http://localhost:5001/js/runtime-config.js
```

6. provider OAuth realmente esposti:

```bash
curl -s http://localhost:5000/api/auth/external/providers
```

7. catalogo seedato:

```bash
curl -s http://localhost:5000/api/films
```

## Interpretazione rapida

- se `runtime-config.js` punta alla URL sbagliata, il problema è di configurazione del frontend host/container, non della pagina singola.
- se `/api/auth/external/providers` restituisce `[]`, login e registrazione non devono mostrare provider esterni.
- se il frontend è su ma `runtime-config.js` è corretta e le chiamate API falliscono comunque, il problema è più probabilmente nel backend o nel networking host/container scelto.
- se il backend host non raggiunge DB o SMTP, quasi sempre manca l'override locale che espone le porte verso l'host.

## 8. VS Code: organizzazione pratica consigliata

Poiché il repository non include oggi file `.vscode` versionati, la scelta più pragmatica è tenerli locali e non tracciati.

Puoi mantenere localmente:

- un `launch.json` per il backend host su `5000`.
- un `launch.json` per il frontend host su `5001`.
- un task che richiama `docker compose --env-file .env.docker.example up -d --build`.
- un task che richiama `bash scripts/docker/compose-smoke.sh` oppure `pwsh -File scripts/docker/compose-smoke.ps1`.

## Suggerimento operativo

Mantieni separate le configurazioni locali di debug dal repository condiviso finché non emerge un bisogno stabile del team. In questo momento il flusso condiviso è già ben definito da `docker compose` e dagli script versionati; le configurazioni VS Code possono restare ottimizzazioni personali.

## 9. Flusso giornaliero consigliato

Se non hai un problema speciale di debug, la sequenza più solida resta questa:

1. avvio standard stack.
2. controllo rapido con `docker compose ps --all`.
3. sviluppo del feature slice, usando frontend host oppure backend host solo se servono breakpoint.
4. verifica dei test più vicini alla modifica.
5. ritorno al flusso tutto-container.
6. smoke finale con `compose-smoke` quando la modifica tocca bootstrap, auth, media, email o journey principali.

## Riassunto finale

Da ora in poi il modo più robusto di lavorare su CineBase è:

- usare `docker compose` come baseline sempre riproducibile.
- spostare su host solo il processo che devi debuggare davvero.
- lasciare il resto dello stack containerizzato, salvo necessità particolari.
- usare VS Code come acceleratore di debug, non come sorgente di verità per il bootstrap.

Questa combinazione mantiene coerenza con gli smoke già verificati, evita divergenze tra sviluppatori e rende più semplice capire se un problema nasce dal codice, dalla configurazione runtime o dalla topologia scelta per il debug.
