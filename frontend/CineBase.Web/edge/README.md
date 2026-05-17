# Edge Deploy Notes

Questa cartella contiene gli artefatti minimi per servire la stessa build frontend anche fuori da ASP.NET Core.

In 5.2 il frontend hosted ASP.NET Core non è più la front door applicativa del sistema: è solo un host minimale per sviluppo locale e smoke test.

## File inclusi

- `_redirects`: template rewrite/redirect stile Cloudflare Pages o Netlify.
- `vercel.json`: template rewrites/redirects per Vercel.
- `routes-manifest.json`: manifest descrittivo delle route canoniche, delle rewrites edge opzionali e dei follow-up ancora aperti su runtime/SEO.

## Flusso consigliato

1. Pubblicare il contenuto di `frontend/CineBase.Web/wwwroot` come root statica del sito.
2. Copiare uno tra `_redirects` o `vercel.json` nella root del deploy edge, in base alla piattaforma.
3. Sostituire `https://backend.example.com` con l'origine reale del backend in entrambe le regole `/api/*` e `/media/*`.
4. Sul backend impostare `FRONTEND_PUBLIC_BASE_URL` al dominio pubblico del frontend.
5. Se il browser chiama direttamente il backend, impostare `CORS_ALLOWED_ORIGINS` con le origini frontend reali consentite.
6. In preview edge same-origin con rewrite `/api` e `/media`, il backend può non dover conoscere l'origine preview nel CORS.

## Runtime config

Il frontend carica `js/runtime-config.js` su tutte le pagine.

Dopo la FASE 6 il file condiviso `wwwroot/js/runtime-config.js` parte con default locali API-first:

- `apiBaseUrl = 'http://localhost:5000/api'`
- `mediaBaseUrl = 'http://localhost:5000/media'`
- `deploymentMode = 'direct-backend'`

Questo rende il browser -> backend diretto il comportamento normale già in sviluppo, senza proxy locale.

Per la topologia opzionale edge same-origin, `/api` e `/media` non sono più impliciti nel runtime condiviso: vanno dichiarati come override di topologia.

Esempio preview/edge rewrite:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: '/api',
    mediaBaseUrl: '/media',
    deploymentMode: 'edge-rewrite'
  };
</script>
<script src="/js/runtime-config.js"></script>
```

Esempio produzione static-first + backend diretto:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'https://backend.example.com/api',
    mediaBaseUrl: 'https://backend.example.com/media',
    deploymentMode: 'direct-backend'
  };
</script>
<script src="/js/runtime-config.js"></script>
```

## Ruolo del frontend hosted locale

- il frontend hosted ASP.NET Core è ora solo un host minimale per sviluppo e smoke test;
- non espone più proxy `/api/*` e `/media/*`;
- non genera più `robots.txt` o `sitemap.xml` a runtime;
- non fa più enrichment SEO request-time per `/film/{idSlug}` e `/cinema/{idSlug}`.

## Caching minimo consigliato

- HTML e `js/runtime-config.js`: `max-age=0, must-revalidate`.
- Asset statici non versionati: cache prudente, non `immutable`, finché i nomi file non diventano hashati.
- `/api/*` e `/media/*`: lasciare la strategia di cache all'origine backend o al proxy dedicato.

## Limitazioni note in questa fase

- le recipe edge saranno riallineate in modo completo nella FASE 7; questa cartella resta una base opzionale, non la descrizione finale della topologia canonica 5.2;
- `robots.txt`, `sitemap.xml` e il prerender detail devono arrivare da artefatti statici/build-time della FASE 8, non dal host .NET;
- finché FASE 7 e FASE 8 non sono chiuse, questi template non garantiscono ancora parità completa con il target API-first + SEO edge-compatible.

## Stato rispetto alle fasi 5.2

- FASE 4: completata sul host ASP.NET Core, ora minimale.
- FASE 6: completata sul runtime condiviso, che usa `direct-backend` come semantica primaria e `edge-rewrite` solo come override esplicito.
- FASE 7: riallineerà `_redirects`, `vercel.json` e il manifest edge alla topologia canonica con rewrite opzionale.
- FASE 8: introdurrà `robots.txt`, `sitemap.xml` e prerender build-time come artefatti statici reali.
