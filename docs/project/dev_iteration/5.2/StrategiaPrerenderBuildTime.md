# Strategia Prerender Build-Time - Iterazione 5.2

Data: 2026-05-16

## Scopo

Definire una strategia concreta di prerender build-time per le superfici pubbliche ad alto valore SEO di CineBase, compatibile con:

- architettura API-first;
- frontend static-first;
- deploy su Vercel o Cloudflare;
- assenza di dipendenze strutturali dal rendering request-time di `frontend/CineBase.Web/Program.cs`.

## Obiettivo

Garantire che il primo HTML di produzione per le pagine pubbliche più rilevanti sia già SEO-utile senza richiedere:

- SSR obbligatorio;
- runtime .NET pubblico;
- edge rendering provider-specifico;
- same-origin proxy lato frontend hosted.

## Superfici target

## 1. Pagine static-first senza prerender dinamico dedicato

Queste pagine possono restare static-first con metadata curati direttamente nei file HTML o tramite generazione statica semplice:

- `/`
- `/programmazione`
- `/cinema`
- `/privacy`
- `/cookie`
- `/termini-e-condizioni`

## 2. Pagine detail da prerenderizzare

Queste pagine devono ricevere prerender build-time:

- `/film/{idSlug}`
- `/cinema/{idSlug}`

Motivazione:

- sono superfici condivisibili;
- hanno valore SEO diretto;
- oggi erano quelle che in 5.1 ricevevano arricchimento server-assisted lato hosted;
- sono le candidate più naturali per una generazione statica deterministica.

## Output atteso del prerender

Ogni pagina prerenderizzata deve includere nel primo HTML almeno:

- `<title>` specifico;
- `meta description` specifica;
- canonical coerente;
- metadata Open Graph e Twitter essenziali;
- `application/ld+json` coerente;
- preface HTML minimo utile al crawler e alla condivisione.

Il client-side JS resta responsabile di:

- completare o aggiornare i dati runtime;
- reagire a dati non più allineati al momento dell'apertura;
- mantenere il comportamento applicativo interattivo già esistente.

## Sorgenti dati build-time

Il prerender deve usare il backend canonico come sorgente dati di build.

Endpoint minimi coinvolti:

- film list o ID film pubblici: `/api/films?...`
- scheda film: `/api/films/{id}/scheda`
- cinema list o ID cinema pubblici: `/api/my-cinemas`
- schedule cinema/detail pubblico: `/api/my-cinemas/{id}/schedule?date=...`

## Principio di build

La pipeline non deve dipendere da route legacy o dal frontend hosted.

Il flusso target è:

1. ottenere la lista di risorse pubbliche da prerenderizzare;
2. calcolare i canonical slug;
3. generare file HTML statici già arricchiti;
4. generare anche `robots.txt` e `sitemap.xml`;
5. pubblicare il pacchetto statico finale.

### Diagramma del flusso build-time

```mermaid
flowchart TD
  A[Pipeline CI/CD] --> B[Fetch dati da backend /api]
  B --> C[Calcolo canonical routes e slug]
  C --> D[Generazione HTML prerenderizzati]
  D --> E[Generazione sitemap.xml e robots.txt]
  E --> F[Pacchetto statico finale]
  F --> G[Vercel / Cloudflare / static host]
```

## Strategia di generazione slug

Decisione consigliata:

- il path finale pubblico resta nella forma canonica già adottata in 5.1;
- lo slug non deve essere la chiave primaria di risoluzione lato backend;
- la pagina continua a derivare il record principalmente dall'ID;
- lo slug è SEO/UX-friendly ma non deve introdurre fragilità contrattuale.

Esempi:

- `/film/123-inception`
- `/cinema/45-cinebase-milano-centro`

## Strategia di rendering

## Opzione scelta

La soluzione canonica proposta è una generazione build-time deterministica tramite script dedicato.

Il generatore deve:

- partire dai template o dalle pagine statiche esistenti;
- applicare trasformazioni controllate su metadata, canonical e JSON-LD;
- iniettare un preface HTML minimo nelle superfici detail;
- non dipendere da `Program.cs` per fare le stesse trasformazioni a runtime.

## Cosa non deve fare il generatore

- non deve introdurre un motore SSR completo;
- non deve diventare un runtime di produzione;
- non deve consumare route legacy;
- non deve richiedere il proxy same-origin per funzionare.

## Perimetro iniziale del prerender

Per la 5.2 il perimetro consigliato è pragmatico.

### Film

- tutti i film pubblici attivi o comunque presenti nel catalogo indicizzabile;
- se il volume cresce troppo, possibile prima soglia controllata e documentata, ma l'obiettivo primario è coprire l'intero catalogo pubblico rilevante.

### Cinema

- tutti i cinema pubblici visibili nella rete.

### Programmazione

La pagina `/programmazione` resta static-first con enrichment non completamente prerender-specifico, perché il suo contenuto dipende da filtri, geolocalizzazione, selezione cinema e stato runtime più volatile.

## Gestione contenuti mancanti o non raggiungibili in build

Decisioni consigliate:

- se un film o cinema non è recuperabile in build, non si genera la relativa pagina prerenderizzata;
- la sitemap include solo le pagine generate con successo;
- la pipeline deve loggare in modo esplicito gli ID saltati;
- la build può fallire o degradare a warning in base a policy da definire, ma in modo esplicito e non silenzioso.

## Strategia `robots.txt`

In produzione:

- `User-agent: *`
- `Allow: /`
- `Disallow: /api/`
- eventuali esclusioni specifiche se necessarie
- `Sitemap: <frontend-public-base-url>/sitemap.xml`

In preview:

- `User-agent: *`
- `Disallow: /`

Questo è ciò che si intende con preview `noindex` operativo.

## Strategia `sitemap.xml`

La sitemap build-time deve includere almeno:

- home;
- programmazione;
- cinema list;
- pagine legali pubbliche;
- tutti i detail film prerenderizzati;
- tutti i detail cinema prerenderizzati.

Non devono comparire:

- pagine auth;
- account;
- checkout;
- admin/backoffice;
- preview URLs.

## Preview `noindex`: implicazioni pratiche

Le preview Vercel/Cloudflare non sono ambienti canonici pubblici.

Quindi devono:

- restituire `robots.txt` che blocca l'indicizzazione;
- evitare canonical verso sé stesse come ambienti canonici di produzione;
- non pubblicare la sitemap di produzione;
- essere considerate ambienti di verifica funzionale, non SEO.

## Compatibilità con Vercel e Cloudflare

Questa strategia è compatibile con entrambe le piattaforme perché:

- gli artefatti finali sono statici;
- non richiedono server .NET pubblico;
- non dipendono da SSR provider-specifico;
- i preview possono essere gestiti come varianti di build/configurazione;
- eventuali rewrites `/api` e `/media` restano opzionali e separati dalla strategia SEO.

## Verifiche richieste

La strategia si considera implementata correttamente quando:

1. i detail film/cinema hanno primo HTML con metadata coerenti in artefatti statici;
2. `robots.txt` e `sitemap.xml` esistono senza dipendere dal frontend hosted;
3. il deploy su Vercel/Cloudflare serve gli stessi artefatti SEO di produzione;
4. i preview deploy sono `noindex`;
5. il frontend continua a idratarsi correttamente dopo il prerender.

## Rischi principali

- aumento del tempo di build;
- necessità di script di generazione affidabili;
- rischio di drift tra template statici e contenuto prerenderizzato se non centralizzato bene;
- necessità di definire chiaramente quali dati sono "sufficientemente stabili" per il build-time.

## Raccomandazione implementativa

Per la 5.2 conviene:

1. costruire prima il generatore di `robots.txt` e `sitemap.xml`;
2. poi introdurre il prerender dei detail `/film/{idSlug}` e `/cinema/{idSlug}`;
3. solo dopo rimuovere del tutto la dipendenza SEO dal `Program.cs` hosted.

## Riferimenti

- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `frontend/CineBase.Web/Program.cs`
- `backend/FilmAPI/Program.cs`
