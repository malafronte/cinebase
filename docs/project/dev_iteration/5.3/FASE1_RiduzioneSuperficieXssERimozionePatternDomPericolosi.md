# FASE 1 - Riduzione superficie XSS e rimozione pattern DOM pericolosi

Data: 2026-05-17
Stato: **Completata**

---

## 1. Scopo

Chiudere i sink XSS più pericolosi del frontend prima di intervenire su cookie auth, CORS e storage dei token.

L'obiettivo della fase era ridurre in modo concreto la possibilità che dati backend o messaggi errore finissero nel DOM come HTML eseguibile, mantenendo intatta la direzione 5.2 `API-first`, `static-first` e `direct-backend`.

---

## 2. Modifiche applicate

## 2.1 Shared UI e componenti caricati dinamicamente

- `frontend/CineBase.Web/wwwroot/js/template-loader.js` rimuove i tag `<script>` e gli attributi `on*` dai fragment HTML caricati dinamicamente.
- `frontend/CineBase.Web/wwwroot/components/navbar-landing.html` e `frontend/CineBase.Web/wwwroot/components/footer-landing.html` non contengono più script inline.
- `frontend/CineBase.Web/wwwroot/js/navbar.js` gestisce ora il comportamento della navbar con binding espliciti invece di dipendere da script presenti nei componenti.
- `frontend/CineBase.Web/wwwroot/js/utils.js` mantiene `showToast()` su rendering DOM-safe.

## 2.2 Superfici pubbliche e account

Sono stati bonificati i render più esposti delle superfici pubbliche e account, sostituendo i punti più critici basati su concatenazione HTML o handler inline con DOM API, `textContent`, escaping centralizzato e binding espliciti.

File principali riallineati:

- `frontend/CineBase.Web/wwwroot/js/pages/home.js`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/pagamento.js`
- `frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js`
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`

Le pagine HTML dei flussi principali non dipendono più da handler inline:

- `frontend/CineBase.Web/wwwroot/scheda-film.html`
- `frontend/CineBase.Web/wwwroot/my-cinemas.html`
- `frontend/CineBase.Web/wwwroot/acquista.html`
- `frontend/CineBase.Web/wwwroot/profilo.html`

## 2.3 Superfici admin

Anche i render admin più esposti sono stati riallineati allo stesso standard, con eliminazione progressiva degli handler inline e passaggio a `data-*` + event delegation o listener espliciti.

File principali riallineati:

- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js`
- `frontend/CineBase.Web/wwwroot/js/pages/films.js`
- `frontend/CineBase.Web/wwwroot/js/pages/registi.js`
- `frontend/CineBase.Web/wwwroot/js/pages/cinemas.js`
- `frontend/CineBase.Web/wwwroot/js/pages/categorie.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `frontend/CineBase.Web/wwwroot/js/pages/sale.js`
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`
- `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`
- `frontend/CineBase.Web/wwwroot/js/pages/ricarica-credito.js`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`

Pagine HTML admin ripulite dagli handler statici dei flussi principali:

- `frontend/CineBase.Web/wwwroot/films.html`
- `frontend/CineBase.Web/wwwroot/registi.html`
- `frontend/CineBase.Web/wwwroot/cinemas.html`
- `frontend/CineBase.Web/wwwroot/categorie.html`
- `frontend/CineBase.Web/wwwroot/shows.html`
- `frontend/CineBase.Web/wwwroot/sale.html`
- `frontend/CineBase.Web/wwwroot/validazione-biglietti.html`
- `frontend/CineBase.Web/wwwroot/refund-review.html`
- `frontend/CineBase.Web/wwwroot/ricarica-credito.html`

## 2.4 Messaggi errore e residui finali

- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js` non inietta più `err.message` come HTML.
- Gli ultimi render errore residui in `frontend/CineBase.Web/wwwroot/js/pages/shows.js` e `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js` sono stati convertiti a helper DOM-safe basati su `textContent`.
- In chiusura della fase non risultano più match repo-wide per `innerHTML` associato a `error.message` o `err.message` nel runtime JS pubblico.

---

## 3. Verifiche eseguite

| Verifica | Esito |
| --- | --- |
| grep `onclick=|onchange=` su `frontend/CineBase.Web/wwwroot` | nessun match |
| grep `\.onclick\s*=|onclick\s*=|insertAdjacentHTML\(` su `frontend/CineBase.Web/wwwroot/js` | nessun match |
| grep `innerHTML\s*=.*(error\.message|err\.message)` su `frontend/CineBase.Web/wwwroot/js` | nessun match |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/shows.js` | **OK** |
| `node --check frontend/CineBase.Web/wwwroot/js/pages/refund-review.js` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FrontendHostedSmokeTests" --verbosity minimal` | **30/30 PASS, 0 FAIL, 0 SKIP** |

---

## 4. Limiti espliciti

- In questa fase non è stato ancora eseguito uno smoke test browser manuale/E2E completo dei flussi principali.
- `frontend/CineBase.Web/wwwroot/js/auth.js` continua a usare `localStorage`: la migrazione a `access token` in memoria + `refresh token` `HttpOnly` resta nel perimetro della FASE 4.
- I finding backend su segreti, log, refresh token e logout restano aperti per la FASE 3.
- Security headers e CSP restano nel perimetro della FASE 2.

Questi punti non bloccano la chiusura della FASE 1, perché non appartengono ai suoi criteri di accettazione, ma restano lavoro ancora aperto nella 5.3.

---

## 5. Esito della fase

La FASE 1 si considera completata rispetto ai criteri di `docs/project/dev_iteration/5.3/PianoDiLavoro.md` perché:

1. i sink più critici evidenziati nell'audit non usano più `innerHTML` con dati backend grezzi sulle superfici prioritarie pubbliche, account e admin;
2. i messaggi errore non vengono più iniettati come HTML nei punti critici chiusi dalla fase;
3. le superfici pubbliche e account dei flussi principali non richiedono più handler inline;
4. i componenti HTML caricati dinamicamente non dipendono più da script inline eseguiti dal loader.

---

## 6. Riferimenti

- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.3/AuditSicurezzaAutenticazioneEHardening.md`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`
- `frontend/CineBase.Web/wwwroot/js/navbar.js`
- `frontend/CineBase.Web/wwwroot/js/utils.js`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js`
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js`
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `frontend/CineBase.Web/wwwroot/js/pages/refund-review.js`
