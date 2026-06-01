# Risoluzione redirect apex `cinebase.it` → `www.cinebase.it`

Data: 2026-06-01

## Problema

Il dominio apex `cinebase.it` non reindirizza a `https://www.cinebase.it`. Chi digita `cinebase.it` nel browser non raggiunge il sito.

## Causa

### 1. Record A bloccato su Aruba

Nel pannello DNS Aruba è presente un record A per `@` con IP `62.149.189.55` che **non può essere eliminato** dal pannello di controllo. Il record mostra la dicitura "No action. Redirect enabled" come residuo di un redirect attivato e poi disattivato.

Quando il DNS risolve `cinebase.it`, restituisce **due** indirizzi IP:

| IP | Proprietario | Effetto |
|----|-------------|---------|
| `9.235.139.40` | Azure Container Apps (nostro) | Il traffico arriva al redirect container e funziona |
| `62.149.189.55` | Aruba (residuo bloccato) | Il traffico va a un server Aruba che non risponde correttamente |

Il risultato è intermittente: a seconda di quale IP viene scelto dal resolver DNS, il redirect funziona o fallisce.

### 2. Redirect Aruba non funzionante

Il pannello "Redirect e sottodomini" di Aruba non accetta `www.cinebase.it` come target, probabilmente perché è un sottodominio della stessa zona DNS gestita da Aruba. Il tentativo di creare un redirect produce l'errore "The URL provided is not valid".

Anche l'alternativa di usare un record A per `www` invece di un CNAME non ha risolto il problema di attivazione del redirect.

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

**File rilevanti:**
- `infra/azure/aca/redirect/Dockerfile` — Dockerfile nginx
- `infra/azure/aca/redirect/nginx.conf` — configurazione nginx
- `infra/azure/aca/51-deploy-redirect.ps1` — script di deploy

### Hostname senza TLS

A causa del record A bloccato, il certificato TLS gestito per `cinebase.it` non è stato possibile da provisionare (la validazione ACME fallisce quando il DNS risolve l'IP Aruba). È stata quindi abilitata la modalità `allowInsecure` sul container app, accettando traffico HTTP sull'hostname `cinebase.it`. Il redirect 301 invia il browser a `https://www.cinebase.it` che ha TLS attivo.

## Cosa richiedere all'assistenza Aruba

Contattare il supporto Aruba (https://assistenza.aruba.it) e richiedere:

> Buongiorno, ho un problema con il record A del dominio `cinebase.it`. Nel pannello DNS è presente un record A per `@` con IP `62.149.189.55` che non riesco a eliminare. Mostra la dicitura "No action. Redirect enabled" anche se il redirect è stato disattivato.
>
> Chiedo la rimozione forzata di questo record A `@ → 62.149.189.55`. Deve rimanere solo il record A `@ → 9.235.139.40`.
>
> Ho già provato a riattivare e disattivare il redirect più volte senza successo: il record rimane bloccato.

### Dopo la rimozione del record bloccato

Una volta che Aruba rimuove `62.149.189.55`, sarà possibile:

1. Provisionare il certificato TLS gestito per `cinebase.it`
2. Abilitare HTTPS anche sull'apex
3. Il redirect funzionerà in modo affidabile al 100%

Comando per il bind del certificato (da eseguire dopo la pulizia DNS):

```powershell
az containerapp hostname bind `
  --name cinebase-redirect `
  --resource-group rg-cinebase-aca `
  --hostname cinebase.it `
  --environment cae-cinebase
```

## Stato attuale

| Dominio | TLS | Stato |
|---------|-----|-------|
| `www.cinebase.it` | Certificato gestito Azure | Funzionante |
| `api.cinebase.it` | Certificato gestito Azure | Funzionante |
| `cinebase.it` | HTTP only (allowInsecure) | Parzialmente funzionante (dipende da quale IP DNS risolve) |
