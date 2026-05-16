# Tutorial Confronto Architetturale: CineBase 5.1, CineBase 5.2 API-first e SPA React classica

**Autore:** OpenCode  
**Data:** Maggio 2026  
**Progetto di riferimento:** CineBase  
**Ambito:** confronto architetturale, deploy, SEO, CORS, routing e topologia frontend/backend

---

## 1. Obiettivo del tutorial

Questo tutorial spiega in modo chiaro come si confrontano tre modelli diversi:

1. `CineBase 5.1` nello stato hosted/proxy emerso a fine iterazione;
2. `CineBase 5.2` nella direzione API-first attualmente pianificata;
3. una `SPA React classica` deployata su hosting statico con backend API separato.

L'obiettivo non e decidere quale modello sia "migliore in assoluto", ma chiarire:

- in cosa la direzione 5.2 assomiglia a una SPA React dal punto di vista infrastrutturale;
- in cosa invece se ne differenzia dal punto di vista della resa delle pagine e della SEO;
- quale sia la posizione intermedia di CineBase tra sito static-first prerenderizzato e frontend API-first moderno.

---

## 2. Le tre architetture in una frase

### 2.1 CineBase 5.1

Frontend hosted da ASP.NET Core con route canoniche, compat layer legacy ancora attivo, SEO parzialmente server-assisted e proxy same-origin verso backend e media.

### 2.2 CineBase 5.2

Frontend static-first e API-first, browser che chiama direttamente il backend, compat layer eliminato, SEO gestita via pipeline e prerender build-time.

### 2.3 SPA React classica

Frontend statico con routing client-side, backend API separato, browser che parla direttamente alle API e primo HTML spesso minimale salvo SSR o prerender esplicito.

---

## 3. Vista d'insieme rapida

| Aspetto | CineBase 5.1 | CineBase 5.2 | SPA React classica |
| --- | --- | --- | --- |
| Frontend pubblico | hosted ASP.NET Core | static-first | statico |
| Browser -> API | via proxy hosted | diretto | diretto |
| Compat layer legacy | sì | no | no, normalmente |
| SEO detail | server-assisted request-time | prerender build-time | spesso debole senza SSR/prerender |
| Routing pagina | canonico lato host + JS | canonico static-first | client-side dominante |
| CORS | secondari nel modello hosted | primari | primari |
| Vercel/Cloudflare | opzione secondaria | opzione reale | opzione naturale |

---

## 4. CineBase 5.1: come funziona davvero

Nella 5.1 il frontend `CineBase.Web` non e un semplice contenitore statico.

`frontend/CineBase.Web/Program.cs` oggi svolge piu ruoli insieme:

- serve le route pagina canoniche;
- gestisce redirect legacy `.html` -> canonical;
- espone `robots.txt` e `sitemap.xml`;
- fa proxy `/api/*` e `/media/*`;
- arricchisce il primo HTML dei detail pubblici con metadata SEO e JSON-LD.

### Diagramma 5.1 hosted/proxy

```mermaid
flowchart LR
  B[Browser] --> F[Frontend ASP.NET Core]
  F --> P[Route pagine canoniche]
  F --> X[Proxy /api e /media]
  X --> A[Backend FilmAPI]
```

### Conseguenze pratiche della 5.1

- il browser vede `/api` e `/media` come same-origin;
- il backend e dietro al frontend hosted;
- il runtime hosted concentra molte responsabilita;
- il progetto e funzionale ma ancora ibrido;
- la SEO detail dipende in parte dal server frontend.

---

## 5. CineBase 5.2: verso cosa stiamo andando

La 5.2 cambia intenzionalmente il modello.

La direzione documentata e:

- browser -> backend diretto come comportamento canonico;
- frontend static-first;
- backend canonical-only su `/api` e `/media`;
- rimozione completa del compat layer legacy;
- SEO di produzione gestita con pipeline e prerender build-time.

Riferimenti:

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`

### Diagramma 5.2 API-first

```mermaid
flowchart LR
  B[Browser] --> F[Frontend statico]
  B --> A[Backend API /api]
  B --> M[Backend media /media]
```

### Conseguenze pratiche della 5.2

- il frontend non deve piu fare da proxy applicativo;
- CORS diventano parte esplicita del contratto di sistema;
- il frontend puo essere pubblicato su Vercel, Cloudflare o static host equivalente;
- la SEO non dipende piu da `Program.cs` del frontend hosted;
- il primo HTML dei detail pubblici viene prodotto in build, non a request-time.

---

## 6. SPA React classica: il confronto corretto

Quando si parla di "architettura simile a una SPA React", bisogna distinguere due livelli:

- infrastruttura di deploy;
- modello di rendering e routing dell'applicazione.

## 6.1 A livello infrastrutturale

La 5.2 somiglia molto a una SPA React classica.

Elementi in comune:

- frontend servito come asset statici;
- backend su origine separata;
- browser che chiama direttamente le API;
- CORS configurati esplicitamente;
- deploy naturale su Vercel/Cloudflare/CDN;
- preview deploy separati dalla produzione.

### Diagramma infrastrutturale comune

```mermaid
flowchart LR
  B[Browser] --> S[Static frontend host]
  B --> A[API origin separata]
```

Da questo punto di vista, la 5.2 e molto piu vicina a una SPA React classica di quanto non lo fosse la 5.1.

## 6.2 A livello di modello UI e SEO

Qui invece la differenza resta importante.

Una SPA React classica spesso ha:

- una sola HTML shell iniziale;
- routing client-side come autorita primaria;
- contenuto pubblico iniziale spesso povero senza SSR o prerender dedicato;
- pagina costruita soprattutto a runtime nel browser.

La direzione 5.2 di CineBase invece vuole:

- route canoniche reali e stabili;
- pagine pubbliche con primo HTML utile;
- prerender build-time per i detail SEO;
- separazione piu netta tra superfici indicizzabili e superfici operative.

Quindi la 5.2 non coincide con una SPA React pura, ma con un modello ibrido piu vicino a:

- sito static-first prerenderizzato;
- frontend API-first;
- esperienza client-side arricchita da JavaScript.

---

## 7. Confronto dettagliato per area

## 7.1 Deploy e hosting

### CineBase 5.1

- il frontend hosted ASP.NET Core e parte attiva dell'architettura runtime;
- Vercel/Cloudflare erano ancora una destinazione possibile ma non primaria.

### CineBase 5.2

- il frontend deve essere deployabile come artefatto statico;
- Vercel/Cloudflare diventano opzioni reali, non un "secondo tempo" architetturale.

### SPA React classica

- il deploy su static host/edge e quasi sempre il caso standard.

## 7.2 Comunicazione col backend

### CineBase 5.1

- il browser chiama il frontend hosted;
- il frontend hosted inoltra al backend.

### CineBase 5.2

- il browser chiama direttamente il backend;
- il proxy same-origin puo esistere come opzione infrastrutturale, ma non e il modello canonico.

### SPA React classica

- il browser chiama direttamente il backend nella maggior parte dei casi.

## 7.3 CORS

### CineBase 5.1

- i CORS esistono gia, ma il modello hosted li rende meno centrali per il browser in condizioni standard.

### CineBase 5.2

- i CORS diventano primari;
- vanno progettati in modo esplicito per dev, produzione e preview.

### SPA React classica

- i CORS sono quasi sempre parte fondamentale della topologia frontend/backend.

## 7.4 SEO

### CineBase 5.1

- parte della SEO pubblica dipende dal frontend hosted;
- detail film/cinema arricchiti a request-time dal `Program.cs` frontend.

### CineBase 5.2

- SEO di produzione spostata su pipeline build/deploy;
- `robots.txt` e `sitemap.xml` generati staticamente;
- detail prerenderizzati build-time.

### SPA React classica

- senza SSR o prerender esplicito, il primo HTML puo essere SEO-povero;
- molte SPA devono aggiungere in un secondo momento SSR, SSG o prerender per colmare questo gap.

Questa e una delle differenze piu importanti: CineBase 5.2 non vuole essere una SPA "HTML shell + tutto client-side".

## 7.5 Routing

### CineBase 5.1

- routing canonico assistito dal frontend hosted;
- legacy ancora presente.

### CineBase 5.2

- routing canonical-only;
- nessun layer legacy da preservare;
- la struttura delle pagine deve funzionare anche su host statico.

### SPA React classica

- routing client-side dominante;
- spesso il server fa solo fallback alla stessa entry HTML.

---

## 8. Dove la 5.2 e simile a React SPA e dove no

## 8.1 Simile a una SPA React dal punto di vista infrastrutturale

La 5.2 e simile perche usa o vuole usare:

- frontend statico;
- backend separato;
- fetch dirette browser -> API;
- CORS come contratto reale;
- deploy Vercel/Cloudflare naturali;
- preview environment separati.

## 8.2 Diversa da una SPA React dal punto di vista del prodotto web

La 5.2 resta diversa perche vuole mantenere:

- pagine pubbliche realmente SEO-friendly;
- prerender build-time dei detail pubblici;
- una struttura piu vicina a una MPA moderna/static-first che a una SPA pura.

### Sintesi breve

La formula piu corretta e:

- **simile a una SPA React nella topologia di deploy**;
- **diversa da una SPA React pura nella strategia di rendering e SEO**.

---

## 9. Preview deploy e produzione: un'altra differenza importante

Nella strategia 5.2 i preview deploy su Vercel/Cloudflare devono essere `noindex` di default.

Questo significa che:

- sono ambienti di test, non di pubblicazione SEO;
- possono essere visitati ma non devono entrare nell'indice dei motori di ricerca;
- la produzione e l'unico ambiente indicizzabile canonico.

Riferimento:

- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`

Una SPA React classica spesso non formalizza questo aspetto nella documentazione di base, mentre in CineBase 5.2 diventa parte esplicita della strategia SEO.

---

## 10. Conclusione finale

Se la domanda e:

- "la direzione 5.2 somiglia a una SPA React dal punto di vista infrastrutturale?"

la risposta e:

- **si**.

Se la domanda e:

- "stiamo trasformando CineBase in una SPA React pura?"

la risposta e:

- **no**.

La direzione 5.2 e meglio descritta come:

- **frontend static-first**;
- **architettura API-first**;
- **SEO build-time/prerender-aware**;
- **deploy edge-compatible**;
- **non dipendente da un server frontend che faccia da proxy applicativo**.

In altre parole:

- dal lato infrastruttura, CineBase 5.2 entra nello stesso mondo delle SPA moderne;
- dal lato delivery del contenuto pubblico, resta piu vicino a un sito prerenderizzato SEO-friendly che a una SPA pura.

---

## 11. Riferimenti

- `docs/project/dev_iteration/5.1/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.1/Q_A_Program_CompatLayer_Proxy_Edge.md`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
- `frontend/CineBase.Web/Program.cs`
- `backend/FilmAPI/Program.cs`
