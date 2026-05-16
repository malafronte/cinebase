# FASE 3 - Frontend Canonical-only e Rimozione Compat Layer

Data: 2026-05-16
Stato: **Completata**

---

## Scopo

Rendere il frontend coerente con la direzione API-first della 5.2 anche sul piano del routing pubblico:

- nessun mapping runtime delle vecchie page route `.html`;
- nessuna promozione query -> path per compatibilità storica;
- nessun redirect applicativo legacy nel frontend hosted;
- solo URL canoniche come contratto pubblico del sito.

Questa fase non sposta ancora proxy `/api` e `/media`, CORS o SEO hosted-only: quei temi restano nel perimetro delle FASI 4-8.

---

## Modifiche applicate

## 1. `routes.js` ora riconosce solo route canoniche

Da `frontend/CineBase.Web/wwwroot/js/routes.js` sono stati rimossi:

- `LEGACY_TO_NAME`;
- `NAME_TO_LEGACY`;
- `toCanonicalUrl(...)`;
- la risoluzione dinamica delle route incomplete senza identificativo (`/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito`).

Conseguenza:

- `Routes.resolveName(...)` e `Routes.getParams(...)` lavorano solo su path canonici;
- le vecchie page route `.html` non fanno più parte del runtime frontend;
- i fallback di redirect non possono più "ripulire" URL legacy invece di segnalarle come non supportate.

## 2. Redirect interni e social/auth non accettano più page route legacy

`frontend/CineBase.Web/wwwroot/js/auth.js` e `frontend/CineBase.Web/wwwroot/js/route-guard.js` non canonicalizzano più redirect verso pagine legacy.

In più, `Routes.isValidInternalPath(...)` e i fallback locali rifiutano ora esplicitamente target che terminano con `.html`.

Conseguenza:

- un `redirect=/login.html` o simile non viene più promosso silenziosamente a route canonica;
- il frontend resta coerente con il modello canonical-only anche nei flussi login/social e nella route guard.

## 3. Rimossi i parsing query legacy nei page script dinamici

Sono stati riallineati ai soli segmenti canonici di path:

- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`;
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`;
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`;
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`;
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`.

Conseguenza:

- `/film/{idSlug}` e `/cinema/{idSlug}` sono le sole forme supportate per i detail pubblici;
- `/prenotazione/posti/{showId}`, `/prenotazione/pagamento/{orderId}` e `/prenotazione/esito/{orderId}` sono le sole forme supportate per i flow checkout;
- i vecchi query param route-based `id`, `IdCinema`, `showId`, `orderId` non sono più parte del contratto di navigazione del frontend.

## 4. Il frontend hosted non redirige più le vecchie page route

In `frontend/CineBase.Web/Program.cs`:

- rimosso il middleware `TryGetLegacyPageRedirect(...)` e tutta la logica di promozione query -> path;
- introdotto invece un blocco esplicito delle vecchie page route `.html`, che ora rispondono `404 Not Found`;
- rimossi anche i fallback senza identificativo per:
  - `/film`;
  - `/prenotazione/posti`;
  - `/prenotazione/pagamento`;
  - `/prenotazione/esito`.

Nota importante:

- i file HTML fisici restano dettaglio implementativo del serving canonico;
- i partial `components/*.html` non rientrano nel compat layer pagina e continuano a essere usati da `template-loader.js`.

## 5. Smoke test hosted riallineati alla nuova politica

`tests/backend/Integration/FrontendHostedSmokeTests.cs` ora verifica esplicitamente che:

- le vecchie page route `.html` restituiscano `404`;
- le vecchie varianti dinamiche query-based restituiscano `404`;
- i path incompleti senza identificativo (`/film`, `/prenotazione/posti`, `/prenotazione/pagamento`, `/prenotazione/esito`) restituiscano `404`;
- le route canoniche e le responsabilità hosted residue della 5.1/5.2 ancora fuori fase restino funzionanti.

---

## Verifiche eseguite

| Comando | Esito |
| --- | --- |
| `node --check frontend/CineBase.Web/wwwroot/js/routes.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/auth.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/route-guard.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/acquista.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/pagamento.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js` | **OK** |
| `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **438/438 PASS, 0 FAIL, 0 SKIP** |

Grep strutturali finali sul runtime JS pubblico:

- nessun riferimento residuo alle vecchie page route `.html`;
- nessun `LEGACY_TO_NAME`, `NAME_TO_LEGACY` o `toCanonicalUrl(...)` residuo;
- nessun parsing dei vecchi query param route-based `id`, `IdCinema`, `showId`, `orderId` nei page script interessati.

---

## Esito FASE 3

La FASE 3 è completata perché il frontend espone ora solo il contratto canonico di navigazione:

- route pubbliche canoniche;
- detail pubblici e checkout basati solo su segmenti di path canonici;
- nessun redirect o mapping runtime per le vecchie page route `.html`.

Il proxy hosted, le recipe edge, la separazione CORS/configurazione e l'uscita della SEO dal runtime hosted restano intenzionalmente demandati alle fasi successive.

---

## Riferimenti

- `frontend/CineBase.Web/wwwroot/js/routes.js`
- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`
- `frontend/CineBase.Web/Program.cs`
- `tests/backend/Integration/FrontendHostedSmokeTests.cs`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
