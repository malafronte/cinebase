# FASE 1 - Contratto Runtime API-first e Topologie Supportate

Data: 2026-05-16
Stato: **Completata**

---

## 1. Scopo

Tradurre la direzione architetturale della 5.2 in un contratto runtime esplicito e in un set limitato di topologie supportate.

Questa fase non modifica ancora il codice runtime del frontend o del backend.

Fissa però in modo vincolante:

- il significato target di `apiBaseUrl`, `mediaBaseUrl` e `deploymentMode`;
- la separazione tra configurazione pubblica del frontend e allowlist CORS del backend;
- le tre topologie documentate da supportare come standard della 5.2.

L'allineamento implementativo del codice esistente resta distribuito nelle fasi successive:

- FASE 5 per la separazione CORS/configurazione backend;
- FASE 6 per il riallineamento di `runtime-config.js`;
- FASE 7 per le recipe edge/static;
- FASE 8 per la strategia SEO build-time.

---

## 2. Decisione sintetica

La 5.2 fissa come modello canonico di prodotto:

- frontend static-first su origine propria;
- backend API/media su origine stabile separata;
- browser -> backend diretto come comportamento normale;
- edge rewrite same-origin come opzione infrastrutturale esplicita, non come default semantico;
- frontend hosted ASP.NET Core come host minimale o dev host, non come proxy applicativo canonico.

Conseguenza:

- la configurazione runtime non deve più raccontare il same-origin proxy come identità del prodotto;
- la documentazione di deploy deve partire dal direct-to-backend;
- i preview edge devono restare funzionali ma `noindex`.

---

## 3. Contratto runtime frontend target

## 3.1 Chiavi canoniche

| Chiave | Obbligatoria | Significato target | Forma attesa |
| --- | --- | --- | --- |
| `apiBaseUrl` | sì | base URL usata dal browser per tutte le API applicative | URL assoluta nel modello canonico; `/api` solo con rewrite edge esplicito |
| `mediaBaseUrl` | sì | base URL usata dal browser per gli asset pubblici sotto `/media` | URL assoluta nel modello canonico; `/media` solo con rewrite edge esplicito |
| `deploymentMode` | sì | etichetta descrittiva della topologia attiva | `direct-backend` oppure `edge-rewrite` |

## 3.2 Regole vincolanti

- `apiBaseUrl` e `mediaBaseUrl` sono parte del contratto pubblico del frontend e non devono più dipendere da assunzioni implicite di same-origin.
- `deploymentMode` è descrittivo e non deve essere usato per reintrodurre fallback nascosti o autodetection fragile dell'ambiente.
- `deploymentMode = 'same-origin-proxy'` non fa più parte del contratto semantico target della 5.2, anche se il codice attuale lo mantiene ancora temporaneamente fino alla FASE 6.
- Il fatto che una topologia usi path relativi non la rende automaticamente canonica: i path relativi sono ammessi solo quando esiste una rewrite edge dichiarata e documentata.

## 3.3 Esempio di forma target

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'https://api.cinebase.example/api',
    mediaBaseUrl: 'https://api.cinebase.example/media',
    deploymentMode: 'direct-backend'
  };
</script>
```

---

## 4. Contratto configurazione backend target

## 4.1 Variabili concettuali

| Chiave | Responsabilità | Non deve governare |
| --- | --- | --- |
| `FRONTEND_PUBLIC_BASE_URL` | URL pubblica del frontend usata per link, email, ticket, redirect utente e ritorni browser | allowlist CORS |
| `CORS_ALLOWED_ORIGINS` | origini browser autorizzate a chiamare il backend direttamente | canonical URL frontend, link generation, SEO |

## 4.2 Regole vincolanti

- `FRONTEND_PUBLIC_BASE_URL` e `CORS_ALLOWED_ORIGINS` devono rappresentare due decisioni diverse, anche quando in un ambiente semplice finiscono per avere valori compatibili tra loro.
- In produzione direct-to-backend, `CORS_ALLOWED_ORIGINS` deve contenere le origini frontend reali che chiamano il backend via browser.
- In topologie edge-rewrite same-origin, il backend può non avere bisogno di conoscere l'origine browser preview nel CORS, perché il browser non parla direttamente al backend.
- Eventuali override tecnici distinti dal frontend canonico devono restare variabili separate e non diventare scorciatoie per ridefinire CORS o topologia prodotto.

## 4.3 Nota di migrazione

Oggi il repository usa ancora `FRONTEND_BASE_URL` e `FRONTEND_ALLOWED_ORIGINS`.

La FASE 1 non cambia ancora il codice, ma fissa il target architetturale verso cui convergere:

- `FRONTEND_BASE_URL` -> `FRONTEND_PUBLIC_BASE_URL`;
- `FRONTEND_ALLOWED_ORIGINS` -> `CORS_ALLOWED_ORIGINS`.

---

## 5. Topologie supportate

## 5.1 Locale sviluppo API-first

Questa è la topologia locale raccomandata.

Caratteristiche:

- frontend servito localmente su un'origine dedicata;
- backend servito localmente su un'origine separata;
- browser che chiama il backend direttamente;
- CORS espliciti già attivi anche in sviluppo.

Runtime frontend target:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'http://localhost:5000/api',
    mediaBaseUrl: 'http://localhost:5000/media',
    deploymentMode: 'direct-backend'
  };
</script>
```

Configurazione backend target:

```dotenv
FRONTEND_PUBLIC_BASE_URL=http://localhost:5001
CORS_ALLOWED_ORIGINS=http://localhost:5001,http://127.0.0.1:5001
```

Nota:

- se `frontend/CineBase.Web` viene usato in locale, il suo ruolo resta serving/test host e non proxy applicativo canonico.

## 5.2 Produzione static-first + backend diretto

Questa è la topologia canonica di prodotto.

Caratteristiche:

- frontend statico o static-first su dominio pubblico dedicato;
- backend API/media su dominio pubblico separato e stabile;
- browser che usa URL assolute del backend;
- SEO servita da artefatti statici e prerender build-time.

Runtime frontend target:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'https://api.cinebase.example/api',
    mediaBaseUrl: 'https://api.cinebase.example/media',
    deploymentMode: 'direct-backend'
  };
</script>
```

Configurazione backend target:

```dotenv
FRONTEND_PUBLIC_BASE_URL=https://app.cinebase.example
CORS_ALLOWED_ORIGINS=https://app.cinebase.example
```

Regole aggiuntive:

- la pipeline SEO usa il dominio frontend canonico di produzione;
- `robots.txt` e `sitemap.xml` non dipendono dal runtime ASP.NET Core;
- `apiBaseUrl` e `mediaBaseUrl` relative non sono il formato canonico di questa topologia.

## 5.3 Preview edge con rewrite opzionale

Questa è la topologia preview opzionale raccomandata quando si vogliono evitare aperture CORS non-prod lato backend.

Caratteristiche:

- frontend preview pubblicato su Vercel o Cloudflare;
- browser che chiama `/api` e `/media` sulla stessa origine preview;
- rewrite edge verso il backend reale o preview backend;
- preview esplicitamente `noindex`.

Runtime frontend target:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: '/api',
    mediaBaseUrl: '/media',
    deploymentMode: 'edge-rewrite'
  };
</script>
```

Configurazione backend target minima:

```dotenv
FRONTEND_PUBLIC_BASE_URL=https://feature-x.cinebase.pages.dev
CORS_ALLOWED_ORIGINS=https://app.cinebase.example
```

Regole aggiuntive:

- in questa topologia il backend non dipende dal CORS della preview, perché il browser parla con l'edge e non direttamente con l'origine API;
- il preview deve emettere `robots.txt` con `Disallow: /` e protezioni `noindex, nofollow` coerenti;
- la rewrite edge è una scelta infrastrutturale di preview, non la definizione architetturale del prodotto.

---

## 6. Topologie non canoniche da non promuovere

Queste configurazioni possono esistere ancora temporaneamente nel codice o nella storia documentale, ma non sono più il target della 5.2:

- frontend hosted ASP.NET Core come front door applicativa con proxy same-origin strutturale;
- browser che dipende dai root alias legacy del backend invece di `/api/*` e `/media/*`;
- preview deploy trattati come ambienti indicizzabili;
- runtime frontend che si presenta come same-origin-proxy by default senza dichiarare la topologia reale.

---

## 7. Esito FASE 1

La FASE 1 si considera completata perché ora esistono in forma esplicita:

- una decisione architetturale aggiornata e coerente con il target API-first;
- un contratto runtime target separato dal codice legacy ancora da riallineare;
- esempi di configurazione per:
  - locale sviluppo API-first;
  - produzione frontend statico + backend diretto;
  - preview edge con rewrite opzionale.

---

## Riferimenti

- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE0_BaselineInventarioResidui.md`
- `docs/project/dev_iteration/5.2/StrategiaPrerenderBuildTime.md`
- `docs/project/dev_iteration/5.2/PreviewNoIndex.md`
