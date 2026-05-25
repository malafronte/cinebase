# Piano di Lavoro - Iterazione 5.4

Autore: OpenCode

## Obiettivo

Migliorare le performance percepite e la reattività dell'applicazione, partendo dalle pagine pubbliche a più alto traffico e risolvendo i colli di bottiglia lato frontend senza alterare la funzionalità esistente.

## Decisioni Guida della 5.4

- non modificare il comportamento di `route-guard.js` e `auth.js`, già condivisi da tutte le pagine e stabili;
- concentrarsi su ottimizzazioni mirate al caricamento pagina, parallelizzando operazioni bloccanti senza cambiare la UX;
- preservare l'ordinamento per distanza dei cinema quando la geolocalizzazione è disponibile;
- mantenere compatibilità con il modello 5.2 `API-first`, `static-first`, `direct-backend`.

## Stato Avanzamento Fasi

| Fase | Stato | Note |
| --- | --- | --- |
| FASE 1 - Caricamento non bloccante pagina /cinema | **Completata** | Caricamento cinema e geolocalizzazione ora in parallelo; i cinema appaiono subito, l'ordinamento per distanza arriva in un secondo momento |

---

## FASE 1 - Caricamento non bloccante pagina /cinema

## Scopo

Ridurre il tempo di caricamento percepito della pagina `/cinema` (lista cinema), che impiegava anche 5 secondi a causa del blocco della geolocalizzazione.

## Analisi

La pagina `/cinema` (lista) eseguiva le seguenti operazioni in sequenza all'avvio:

1. `restoreUserLocationFromPreference()` — chiama `navigator.permissions.query({ name: 'geolocation' })` (1-3 secondi) e, se il permesso è `granted`, `navigator.geolocation.getCurrentPosition()` (timeout 10 secondi)
2. `loadCinemaList()` — chiama `API.getMyCinemas()` e renderizza la griglia cinema

Poiché il passo 1 era eseguito con `await` prima del passo 2, la lista cinema restava bloccata in attesa della geolocalizzazione anche quando l'utente non aveva mai attivato l'ordinamento per distanza.

## Attività

- parallelizzare `restoreUserLocationFromPreference()` e `loadCinemaList()`: avviare il caricamento cinema immediatamente e la geolocalizzazione in background;
- se la geolocalizzazione restituisce la posizione, ricaricare la lista cinema con i parametri `lat`/`lng` per ottenere l'ordinamento per distanza;
- se la geolocalizzazione fallisce o non è abilitata, la lista caricata inizialmente resta valida.

## Criteri di accettazione

- la pagina `/cinema` mostra i cinema in meno di 2 secondi (tempo della sola chiamata API);
- se l'utente ha l'ordinamento per distanza attivo, la lista si aggiorna con le distanze non appena la geolocalizzazione risponde;
- il pulsante "Usa la mia posizione per ordinare i cinema per distanza" continua a funzionare;
- il pulsante "Disattiva" ordinamento per distanza continua a funzionare;
- nessuna regressione sulla vista dettaglio cinema (`/cinema/{id}`).

## File modificati

| File | Modifica |
| --- | --- |
| `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` | `DOMContentLoaded`: `restoreUserLocationFromPreference()` e `loadCinemaList()` eseguiti in parallelo; se geolocalizzazione ripristinata, secondo `loadCinemaList()` con parametri distanza |

## Esito

- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` (righe 92-101): `restoreUserLocationFromPreference()` e `loadCinemaList()` ora partono in parallelo invece che in sequenza. Il caricamento iniziale dei cinema non aspetta più la geolocalizzazione. Se la geolocalizzazione è disponibile e restituisce la posizione, viene eseguito un secondo `loadCinemaList()` con i parametri `lat`/`lng` per popolare le distanze.
- Il flusso manuale "Usa la mia posizione" e "Disattiva" resta invariato.
- La vista dettaglio cinema (`/cinema/{id}`) non è stata modificata.
