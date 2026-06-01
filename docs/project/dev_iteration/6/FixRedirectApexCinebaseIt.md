# Risoluzione redirect apex `cinebase.it` → `www.cinebase.it`

Data: 2026-06-01

## Problema

Il dominio apex `cinebase.it` non reindirizza a `https://www.cinebase.it`. Chi digita `cinebase.it` nel browser non raggiunge il sito.

## Causa

### 1. Record A bloccato su Aruba

Nel pannello DNS Aruba è presente un record A per `@` con IP `62.149.189.55` che **non può essere eliminato** dal pannello di controllo. Il record mostra la dicitura "Nessuna operazione. Redirect attivo" come residuo di un redirect attivato e poi disattivato.

Quando il DNS risolve `cinebase.it`, restituisce **due** indirizzi IP:

| IP | Proprietario | Effetto |
|----|-------------|---------|
| `9.235.139.40` | Azure Container Apps (nostro) | Il traffico arriva al redirect container e funziona |
| `62.149.189.55` | Aruba (residuo bloccato) | Il traffico va a un server Aruba che non risponde correttamente |

Il risultato è intermittente: a seconda di quale IP viene scelto dal resolver DNS, il redirect funziona o fallisce.

### 2. Redirect Aruba non funzionante

Il pannello "Redirect e sottodomini" di Aruba non accetta `www.cinebase.it` come target, probabilmente perché è un sottodominio della stessa zona DNS gestita da Aruba. Il tentativo di creare un redirect produce l'errore "The URL provided is not valid". Tentativi effettuati:

- `https://` + `www.cinebase.it` → errore
- `http://` + `www.cinebase.it` → errore
- URL completo `https://www.cinebase.it` nel campo URL → errore
- Target esterno `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io` → funziona ma causa problemi CORS e URL visibile errato

Anche la conversione del record `www` da CNAME ad A non ha sbloccato il redirect.

## Cronologia dei tentativi

### Tentativo 1: Redirect Aruba verso FQDN Azure

- Aggiunto redirect Aruba `cinebase.it` → `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io`
- Risultato: reindirizzamento funzionante MA l'URL nel browser diventava l'FQDN Azure (brutto). Le chiamate API dal frontend venivano bloccate da CORS perché l'origin `cinebase-web.proudbeach...` non è nella whitelist.
- **Rimosso.**

### Tentativo 2: Certificato TLS gestito Azure (validazione TXT)

- Il certificato gestito Azure per `cinebase.it` richiede un token TXT ACME (`_aivqdfhryp54df1aoes9yp9d2j5tt66`)
- Record TXT aggiunto su Aruba e correttamente propagato (verificato con `nslookup -type=TXT`)
- Il certificato è rimasto in stato "Pending" per oltre 30 minuti
- Causa: il resolver DNS di Azure, risolvendo `cinebase.it`, otteneva a volte l'IP Aruba `62.149.189.55` e la validazione ACME falliva
- **Certificato eliminato.**

### Tentativo 3: Certificato TLS gestito Azure (validazione HTTP)

- Stesso problema: la validazione HTTP richiede che il dominio risolva all'ACA, ma il DNS dava entrambi gli IP
- **Certificato eliminato.**

### Tentativo 4: Riattivare/disattivare il redirect su Aruba

- Riattivato il redirect (verso un URL qualsiasi), salvato, poi disattivato
- Ripetuto più volte
- Il record A `62.149.189.55` persiste con la dicitura "Nessuna operazione. Redirect attivo"
- **Nessun effetto.**

## Soluzione adottata

### Container redirect su ACA

È stato creato un container app dedicato `cinebase-redirect` sull'ambiente ACA che risponde esclusivamente all'hostname `cinebase.it` con un redirect HTTP 301 permanente verso `https://www.cinebase.it`.

**Architettura:**

```
Browser digita "cinebase.it"
  → DNS: A record @ → 9.235.139.40 (o 62.149.189.55, intermittente)
  → Se 9.235.139.40: ACA → hostname "cinebase.it" → container "cinebase-redirect"
      → nginx risponde: 301 Location: https://www.cinebase.it
  → Se 62.149.189.55: il traffico va perso (problema del record bloccato)
```

**Tecnologia:** container `nginx:alpine` con configurazione minima:

```nginx
server {
    listen 8080;
    location = /healthz {
        default_type application/json;
        return 200 '{"status":"ok"}';
    }
    location / {
        return 301 https://www.cinebase.it$request_uri;
    }
}
```

**File creati:**
- `infra/azure/aca/redirect/Dockerfile` — Dockerfile nginx (2 righe)
- `infra/azure/aca/redirect/nginx.conf` — configurazione nginx
- `infra/azure/aca/51-deploy-redirect.ps1` — script di deploy

### Hostname senza TLS (`allowInsecure`)

A causa del record A bloccato, il certificato TLS gestito per `cinebase.it` non è stato possibile da provisionare. È stata quindi abilitata la modalità `allowInsecure` sul container app `cinebase-redirect`, accettando traffico HTTP sull'hostname `cinebase.it`.

Il redirect 301 invia il browser a `https://www.cinebase.it` che ha TLS attivo con certificato gestito Azure. L'utente finale vede sempre HTTPS nella barra degli indirizzi dopo il redirect.

**Comandi eseguiti:**

```powershell
# Creazione container app
az containerapp create `
  --name cinebase-redirect `
  --resource-group rg-cinebase-aca `
  --environment cae-cinebase `
  --image crcinebaseaca.azurecr.io/cinebase-redirect:latest `
  --registry-server crcinebaseaca.azurecr.io `
  --registry-username crcinebaseaca `
  --registry-password <password> `
  --target-port 8080 `
  --ingress external `
  --cpu 0.25 --memory 0.5Gi `
  --min-replicas 1 --max-replicas 1

# Aggiunta hostname
az containerapp hostname add `
  --name cinebase-redirect `
  --resource-group rg-cinebase-aca `
  --hostname cinebase.it

# Abilitazione HTTP (skip TLS)
az containerapp ingress update `
  --name cinebase-redirect `
  --resource-group rg-cinebase-aca `
  --type external --allow-insecure --target-port 8080
```

### Verifica

```powershell
# Test diretto (via IP ACA con header Host)
curl -I -s -H "Host: cinebase.it" http://9.235.139.40
# → HTTP/1.1 301 Moved Permanently
# → Location: https://www.cinebase.it/

# Test via DNS (funziona solo quando il resolver sceglie 9.235.139.40)
curl -I -s http://cinebase.it
# → HTTP/1.1 301 Moved Permanently (se risolve 9.235.139.40)
# → timeout/errore (se risolve 62.149.189.55)
```

## Cosa richiedere all'assistenza Aruba

Contattare il supporto Aruba (https://assistenza.aruba.it) con questo testo:

> Buongiorno,
>
> sul dominio `cinebase.it` è presente un record A per `@` con valore `62.149.189.55` che risulta bloccato. Nel pannello DNS mostra le diciture "Nessuna operazione" e "Redirect attivo", ma il redirect non è più configurato.
>
> Ho già provato più volte ad attivare e disattivare il redirect dal pannello di controllo, ma il record persiste e non mi è possibile eliminarlo manualmente.
>
> Questo record causa un conflitto DNS: `cinebase.it` risponde alternativamente con due IP — `62.149.189.55` (vostro redirect server) e `9.235.139.40` (il mio server su Azure). Il traffico che arriva al vostro IP non viene gestito correttamente perché il redirect non è più in uso, rendendo il dominio irraggiungibile in modo intermittente.
>
> Chiedo cortesemente la rimozione forzata del record A `@ → 62.149.189.55` e di ogni altro record A per `@` che non sia `9.235.139.40`, in modo che resti solo:
>
> ```
> A  @  9.235.139.40
> ```
>
> Grazie.

## Follow-up: azioni da eseguire dopo la rimozione del record bloccato

Quando Aruba conferma l'avvenuta rimozione del record `62.149.189.55`, eseguire i seguenti passi in ordine:

### 1. Verificare la pulizia DNS

```powershell
# Deve restituire SOLO 9.235.139.40
nslookup cinebase.it
```

### 2. Provisionare il certificato TLS gestito per l'apex

```powershell
# Creazione certificato gestito
az containerapp env certificate create `
  -g rg-cinebase-aca `
  --name cae-cinebase `
  --certificate-name mc-cinebase-it `
  --hostname cinebase.it `
  --validation-method CNAME

# Attendere che lo stato diventi "Succeeded"
az containerapp env certificate list `
  --name cae-cinebase `
  --resource-group rg-cinebase-aca `
  --query "[?name=='mc-cinebase-it'].properties.provisioningState" -o tsv
```

### 3. Bind del certificato all'hostname

```powershell
az containerapp hostname bind `
  --name cinebase-redirect `
  --resource-group rg-cinebase-aca `
  --hostname cinebase.it `
  --environment cae-cinebase `
  --validation-method CNAME
```

### 4. Disabilitare HTTP (allowInsecure → false)

```powershell
# Ora che TLS è attivo, possiamo forzare HTTPS
az containerapp ingress update `
  --name cinebase-redirect `
  --resource-group rg-cinebase-aca `
  --type external `
  --target-port 8080
# Nota: senza --allow-insecure, il default è HTTPS only
```

### 5. Verifica finale

```powershell
# Deve restituire 301 con Location: https://www.cinebase.it/
curl -I https://cinebase.it

# Deve funzionare (TLS valido, nessun warning)
curl -s -o NUL -w "%{http_code}" https://cinebase.it
# → 301

curl -s -o NUL -w "%{http_code}" https://www.cinebase.it/healthz
# → 200
```

### 6. Rimuovere i record TXT non più necessari

Dopo il provisioning TLS completato, i seguenti record TXT su Aruba possono essere eliminati:

- `asuid` → `1804D074...` (serviva solo per la verifica dominio iniziale)
- `_aivqdfhryp54df1aoes9yp9d2j5tt66` → `_aivqdfhryp...` (serviva solo per il tentativo TXT ACME)

I record `asuid.www` e `asuid.api` vanno **mantenuti** (servono per `www.cinebase.it` e `api.cinebase.it`).

## Stato attuale

| Dominio | TLS | Stato |
|---------|-----|-------|
| `www.cinebase.it` | Certificato gestito Azure | Funzionante |
| `api.cinebase.it` | Certificato gestito Azure | Funzionante |
| `cinebase.it` | HTTP only (`allowInsecure`) | Parzialmente funzionante (dipende da quale IP DNS risolve) |

## Riepilogo DNS Aruba (stato desiderato post-fix)

| Type | Hostname | Value |
|------|----------|-------|
| A | `@` | `9.235.139.40` |
| CNAME | `www` | `cinebase-web.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| CNAME | `api` | `filmapi.proudbeach-dad26b48.italynorth.azurecontainerapps.io` |
| TXT | `asuid.www` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |
| TXT | `asuid.api` | `1804D074555567C3ED14D0FDB76B46532DC588F2F5698CA7C9CA2998BAE3230F` |
| MX | `@` | `mx.cinebase.it` (priorità 10) |
| A | `mail` | *(record email Aruba — invariati)* |
| A | `mx` | *(record email Aruba — invariati)* |
