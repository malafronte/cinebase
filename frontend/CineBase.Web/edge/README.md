# Edge Deploy Notes

Questa cartella contiene gli artefatti minimi per servire la stessa build frontend anche fuori da ASP.NET Core.

## File inclusi

- `_redirects`: template rewrite/redirect stile Cloudflare Pages o Netlify.
- `vercel.json`: template rewrites/redirects per Vercel.
- `routes-manifest.json`: manifest descrittivo delle route canoniche, dei redirect legacy e dei limiti residui del dual-mode.

## Flusso consigliato

1. Pubblicare il contenuto di `frontend/CineBase.Web/wwwroot` come root statica del sito.
2. Copiare uno tra `_redirects` o `vercel.json` nella root del deploy edge, in base alla piattaforma.
3. Sostituire `https://backend.example.com` con l'origine reale del backend in entrambe le regole `/api/*` e `/media/*`.
4. Sul backend impostare `FRONTEND_BASE_URL` al dominio pubblico del frontend.
5. Se servono piu origini browser consentite, impostare anche `FRONTEND_ALLOWED_ORIGINS` come lista separata da virgole o punto e virgola.

## Runtime config

Il frontend ora carica `js/runtime-config.js` su tutte le pagine. Per il caso standard non serve modificarlo: i default `apiBaseUrl = '/api'` e `mediaBaseUrl = '/media'` funzionano con i proxy/rewrite same-origin.

Se non si vuole usare il proxy same-origin, si puo sovrascrivere prima del load:

```html
<script>
  window.CineBaseRuntimeConfig = {
    apiBaseUrl: 'https://backend.example.com/api',
    mediaBaseUrl: 'https://backend.example.com/media',
    deploymentMode: 'separate-origins'
  };
</script>
<script src="/js/runtime-config.js"></script>
```

## Caching minimo consigliato

- HTML e `js/runtime-config.js`: `max-age=0, must-revalidate`.
- Asset statici non versionati: cache prudente, non `immutable`, finché i nomi file non diventano hashati.
- `/api/*` e `/media/*`: lasciare la strategia di cache all'origine backend o al proxy dedicato.

## Limitazioni note in questa fase

- `/film/{id}` e `/cinema/{id}` perdono l'enrichment SEO server-assisted quando il frontend viene servito come puro export statico; la pagina resta funzionale ma il primo HTML torna più generico.
- `robots.txt` e `sitemap.xml` sono ancora generati dal frontend hosted ASP.NET Core; per avere piena parità in static hosting serve una generazione dedicata in una fase successiva.
- I redirect legacy dinamici che in hosted mode promuovono `?id=...` o `?orderId=...` nel path vengono degradati, in edge statico, a redirect verso il path canonico base con query preservata.

## Decisione operativa FASE 10

- Cutover approvato a fine iterazione: frontend hosted su ASP.NET Core con proxy same-origin `/api/*` e `/media/*`.
- Deploy edge/static: supportato per preview o follow-up tecnico, ma non ancora approvato come cutover pubblico orientato all'indicizzazione o alla parità SEO.
- Redirect legacy attesi: in hosted mode resta la promozione completa query -> path sui flow detail/checkout; in edge mode il redirect degrada verso il path canonico base con query preservata.
- Strategia `robots.txt` / `sitemap.xml` per un futuro cutover edge: preferire generazione statica in pipeline come soluzione target; finché questa automazione non esiste, non considerare chiuso un cutover edge SEO-sensitive.

## Compat layer e rollback

- Mantenere alias API root e redirect `.html` per la prima finestra di stabilizzazione successiva al cutover hosted.
- Rimuovere per primi gli alias API root solo in una fase dedicata supportata da log/accessi; i redirect `.html` restano l'ultimo layer da rivalutare.
- In caso di rollback, riportare il traffico al frontend hosted, lasciare attivi alias API legacy e redirect `.html` e disattivare solo le regole più invasive che impattano i flow critici.
