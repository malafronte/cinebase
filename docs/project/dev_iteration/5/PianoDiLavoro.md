# Piano di Lavoro - Iterazione 5

Autore: OpenCode

Documento operativo per l'evoluzione dell'autenticazione CineBase dopo il completamento dell'Iterazione 4.1.

Branch target suggerito: `dev_iteration_5`

---

## Stato Avanzamento Fasi

| Fase | Stato | Data | Note |
| --- | --- | --- | --- |
| FASE 0 - Preflight auth e mappa superfici di sicurezza | **Completata** | 2026-05-09 | Inventario completato; baseline test 198/198 PASS; trovati 3 open redirect (HIGH) in `auth.js:220`, `login.js:25`, `login.js:89-90` |
| FASE 1 - Modello dati credenziali, provider esterni e audit | **Completata** | 2026-05-09 | Migration `AddAccountSecurityAndExternalLogins`; User esteso (PasswordHash nullable, NormalizedEmail, AuthVersion, IsDisabled); 5 nuove entità; 2 nuovi enum; 198/198 PASS |
| FASE 2 - Infrastruttura email account e token temporanei | **Completata** | 2026-05-09 | `AccountTokenService` SHA-256, `AccountEmailService` SMTP, `UserSecurityAuditService`, `RedirectUrlValidator`, 29 nuovi test; 227/227 PASS |
| FASE 3 - Backend cambio password e recupero password | **Completata** | 2026-05-09 | `change-password`, `forgot-password`, `reset-password`, `set-password/request`, `security/me`; rate limiting; revoca sessioni e incremento AuthVersion; 28 nuovi test; 255/255 PASS |
| FASE 4 - Backend social login Google/Microsoft per utenti `User` | **Completata** | 2026-05-10 | OIDC Authorization Code + PKCE; Google aperto a email verificate senza vincolo dominio; Microsoft aperto ad account personali e work/school (authority `common`, `tid`/`oid`/`sub`); exchange code one-time; 20 nuovi test; 275/275 PASS; smoke test reale OK |
| FASE 5 - Backend admin utenti: creazione, invito, elevazione e hardening ruoli | **Completata** | 2026-05-10 | `IUserAdminService` esteso; `UserAdminService` con listing paginato/filtrato, inviti, cambio ruolo hardenizzato e invio setup password; `AdminInvite` supportato in `ResetPasswordAsync`; 5 endpoint admin; 30 nuovi test; 305/305 PASS |
| FASE 6 - Frontend login, recupero password e sicurezza profilo | **Completata** | 2026-05-10 | Bottoni social login/registrazione, pagine recupero/reset/social complete, sezione sicurezza account in profilo, redirect frontend sicuri; fix OIDC reali Google/Microsoft; backend 305/305 PASS; frontend build OK |
| FASE 6.1 - Fix e miglioramenti profilo, cinema preferito e UX account | **Completata** | 2026-05-10 | Recupero password anti-enumerazione rifinito; cinema preferito persistente da `my-cinemas`; profilo riorganizzato in dashboard con accordion chiusi di default; ordini/biglietti paginati; navbar Biglietti apre la sezione dedicata; backend 305/305 PASS; frontend build OK |
| FASE 7 - Frontend admin gestione utenti elevati | **Completata** | 2026-05-10 | `utenti.html` + `utenti.js` creati; tabella paginata/filtrata; modali invito PowerUser/Admin, cambio ruolo, dettaglio sicurezza; sidebar link Admin-only; route guard AdminOnly; UI theme-aware con brand token; 305/305 PASS; frontend build OK |
| FASE 7.1 - GDPR: cancellazione account, portabilità dati e anonimizzazione | **Completata** | 2026-05-10 | `AccountDeletionService` con anonimizzazione selettiva; 7 nuovi endpoint; export JSON; `AnonymizedAtUtc`; colonna Stato in `utenti.html`; pagina `conferma-cancellazione.html`; fix ExternalLogins delete + ExternalAuthService hardening; 22 nuovi test; 327/327 PASS; smoke test ri-registrazione Microsoft OK |
| FASE 7.2 - CinemaStaff scoped per cinema e permessi operativi | **Completata** | 2026-05-10 | Nuovo ruolo operativo `CinemaStaff` con `UserCinemaAssignment`; `ICinemaAccessService` per enforcement scoped; policy `CinemaStaffOrPowerUserOrAdmin`; validazione ticket, ricarica credito e show scoped per cinema; UI admin assegnazioni; route guard aggiornato; fix runtime/UX post-smoke su inviti, ruoli dinamici, redirect staff, navbar, dropdown cinema e filtro sala show; 11 nuovi test; 338/338 PASS |
| FASE 7.3 - Hardening frontend pagine protette e UX route guard | **Completata** | 2026-05-10 | `route-guard-pending`, `auth:ready`, `RouteGuard.whenReady()` e bootstrap differito di shell/API/template fino all'autorizzazione; modello template statico accettato; frontend build OK |
| FASE 8 - Test automatici estesi auth/security | **Pianificata** | - | Integration test per password, social, admin utenti, CinemaStaff scoped, RBAC, audit, token replay e validazione Microsoft multi-audience |
| FASE 9 - Smoke test runtime e verifica manuale sicurezza | **Pianificata** | - | Verifica browser completa Admin/Power/CinemaStaff/User/anonimo, provider reali dove possibile, email reale opzionale |
| FASE 10 - Documentazione finale | **Pianificata** | - | Aggiornamento `status.md`, `changelog.md`, `.env.example`, tutorial social login e checklist piano |

---

## Aggiornamenti post-FASE 7.2 - Smoke runtime CinemaStaff

Data: 2026-05-10

- Applicata la migration reale `AddCinemaStaffAssignments` al database locale `film-api-db`.
- Corretto il listing utenti admin: `GetUsersPagedAsync` non usa più `string.Join` o proiezioni EF non traducibili nella query SQL; i nomi cinema assegnati allo staff vengono composti in memoria.
- Migliorato `apiFetch`: gli errori JSON `{ error }` restituiti dal backend vengono mostrati correttamente nel frontend, evitando messaggi generici tipo "Errore di rete".
- Rafforzato il flusso invito `CinemaStaff`: se l'email esiste già come account social-only, il backend restituisce un messaggio operativo per inviare prima il link setup password, poi assegnare cinema e cambiare ruolo.
- Rifatto il modale invito utenti: i ruoli arrivano da `GET /admin/utenti/roles`; i cinema arrivano dall'API; la UI permette prima la selezione compatta di uno o più cinema tramite ricerca/dropdown e poi la scelta delle capability solo per i cinema selezionati.
- Aggiunto endpoint `GET /admin/utenti/roles` come source of truth backend per i ruoli assegnabili, con metadati `RequiresCinemaAssignments`, `CanInvite`, `CanAssignExisting`.
- Corretto il redirect post-login `CinemaStaff`: l'utente operativo atterra su `dashboard.html`; `route-guard.js`, `auth.js`, `login.js` e `api.js` sono stati allineati per evitare loop su `index.html?forbidden=true`.
- Il pulsante `Area Admin` in navbar/footer è ora visibile anche a `CinemaStaff`; nel footer lo staff vede solo l'accesso all'area admin e non i link globali non autorizzati.
- `shows.html` carica per `CinemaStaff` solo i cinema in cui l'utente ha `CanManageShows`; `validazione-biglietti.html` carica solo i cinema in cui ha `CanValidateTickets`; entrambi usano `GET /staff/me/cinemas`.
- La lookup biglietto passa `cinemaId` a `GET /admin/tickets/validate/{code}` per rispettare lo scope staff richiesto dal backend.
- Corretto il filtro sala in `shows.html`: il frontend ora invia `salaId` a `API.getShows`; `GET /shows` e `ShowService.GetPagedAsync` supportano il filtro `salaId` server-side.
- Verifiche finali: `node --check` sui file JS modificati, build frontend OK, build backend OK (con possibile warning MSB3026 se il runtime backend è già acceso), test backend `338/338 PASS`.

---

## 1) Obiettivo Iterazione

L'Iterazione 5 consolida la gestione dell'identità e delle credenziali di CineBase introducendo:

- accesso social per utenti normali `User` tramite Google e Microsoft, con Google aperto agli account Google con email verificata e Microsoft aperto sia ad account personali Microsoft sia ad account work/school, incluso `issgreppi.it`;
- gestione completa delle credenziali locali per tutti gli utenti, inclusi `CinemaStaff`, `PowerUser` e `Admin`;
- cambio password autenticato;
- recupero password tramite email con link e token temporaneo single-use;
- strumenti amministrativi per creare o promuovere `CinemaStaff`, `PowerUser` e `Admin` senza consentire autoregistrazioni privilegiate;
- profilo operativo `CinemaStaff` per i dipendenti CineBase, con permessi espliciti per uno o più cinema senza concedere privilegi globali;
- hardening di sessioni, token, redirect, audit, cambio ruolo e cambio assegnazioni operative per cinema.

L'obiettivo non è sostituire l'RBAC esistente, ma renderlo più robusto nel momento in cui vengono aggiunti provider esterni e flussi di recupero credenziali.

## 1.1 Stato reale di partenza

Da `docs/project/status.md` e `docs/project/changelog.md`:

- Iterazione 4.1 completata al 100%.
- Backend stabile con `198/198 PASS`, `0 FAIL`, `0 SKIP`.
- Dominio legacy `Proiezione`/`Prenotazione` rimosso da runtime backend, frontend, seeder, test, snapshot EF e DB locale.
- Autenticazione attuale basata su JWT access token + refresh token opaco, con rotazione refresh token e `DeviceId`.
- Ruoli attuali: `User = 0`, `PowerUser = 1`, `Admin = 2`.
- Registrazione pubblica locale crea sempre `User`.
- Il modello ruoli attuale non distingue ancora personale operativo locale da backoffice globale: `PowerUser` ha accesso operativo globale su show, sale, catalogo, credito e validazione, mentre `Admin` aggiunge gestione utenti e CRUD cinema.
- Login locale usa email + password BCrypt.
- `PasswordHash` è attualmente obbligatoria in `User`.
- `RefreshToken` è persistito e indicizzato per token, utente e device.
- Endpoint auth esistenti:
  - `POST /auth/register`
  - `POST /auth/login`
  - `POST /auth/refresh`
  - `POST /auth/logout`
  - `GET /auth/me`
- Endpoint admin utenti esistenti:
  - `GET /admin/utenti`
  - `PUT /admin/utenti/{id}/ruolo`
- Frontend esistente:
  - `login.html` + `js/pages/login.js`
  - `registrazione.html` + `js/pages/registrazione.js`
  - `profilo.html` + `js/pages/profilo.js`
  - `auth.js`, `api.js`, `route-guard.js`, `admin-shell.js`
- Non esiste ancora una pagina frontend dedicata alla gestione utenti admin.
- `route-guard.js` valida già `?redirect=` in alcuni casi, ma `login.js` e `Auth.redirectAfterLogin()` devono essere ricontrollati per evitare qualunque open redirect residuo.
- `IEmailService` esiste per i ticket, ma è specializzato su `SendOrderTicketsAsync`; per email account conviene introdurre un servizio dedicato o estendere in modo pulito l'infrastruttura SMTP.

## 1.2 Scope dell'iterazione

### In scope

- Social login Google per utenti normali `User` con qualunque account Google per cui Google restituisca un ID token valido e il claim `email_verified = true`, senza alcun vincolo sul dominio email (`gmail.com`, `issgreppi.it` o altri domini).
- Social login Microsoft identity platform per utenti normali `User`, consentendo account personali Microsoft (`outlook.com`, `hotmail.com`, `live.com`, `live.it`, ecc.) e account work/school Microsoft Entra ID, incluso `issgreppi.it`.
- Validazione backend dei token OIDC e dei claim provider-specifici: per Google email verificata; per Microsoft issuer/audience/tenant/identificatore stabile e disponibilità di un indirizzo email utilizzabile come contatto applicativo.
- Collegamento sicuro di un provider esterno a un account `User` esistente solo dopo validazione provider-specifica dell'identità e dell'indirizzo usato per il linking.
- Autocreazione account `User` da social login se l'indirizzo applicativo non è ancora registrato e il provider soddisfa le proprie regole: email verificata per Google, identità stabile più email-like disponibile per Microsoft.
- Blocco del social login per account `CinemaStaff`, `PowerUser` e `Admin`.
- Cambio password per utenti con credenziali locali.
- Recupero password via email con token temporaneo, hashato e single-use.
- Possibilità di impostare una password locale per account social-only tramite token email.
- Revoca refresh token e invalidazione token applicativi su reset password, cambio password e cambio ruolo.
- Pagina admin `utenti.html` per creazione/invito di `CinemaStaff`/`PowerUser`/`Admin`, assegnazioni cinema staff e promozione controllata di utenti esistenti.
- Ruolo operativo `CinemaStaff` per dipendenti CineBase, assegnabile solo da `Admin`, con autorizzazioni per cinema specifici e capability distinte: validazione biglietti, ricarica credito e gestione show.
- Enforcement backend dello scope cinema per tutte le operazioni `CinemaStaff`: nessun endpoint deve fidarsi del `CinemaId` inviato dal client senza verificare l'assegnazione attiva dell'operatore.
- UI admin per assegnare, modificare, revocare e visualizzare le assegnazioni `CinemaStaff` per cinema.
- Audit delle operazioni sensibili su credenziali e ruoli.
- Cancellazione account utente con doppia conferma email (GDPR art. 17 — diritto all'oblio / right to erasure).
- Cancellazione/anomizzazione account da admin con vincoli anti-abuso (nessun admin può cancellare un altro admin; ultimo admin non cancellabile).
- Esportazione portabilità dati personali in formato JSON strutturato (GDPR art. 20 — diritto alla portabilità).
- Anonimizzazione selettiva: i dati personali vengono cancellati, ma ordini/biglietti/movimenti credito restano per obblighi fiscali e contabili con userId anonimizzato.
- Disabilitazione/riabilitazione account via toggle `IsDisabled` da admin e da self-service (GDPR art. 18 — diritto di limitazione).
- Test automatici backend estesi.
- Smoke test frontend e manual verification.
- Aggiornamento documentazione e `.env.example`.

### Out of scope

- Single Sign-On per `CinemaStaff`, `PowerUser` e `Admin` tramite provider esterno.
- Assegnazione automatica dei ruoli applicativi da gruppi Google Workspace o Microsoft Entra ID.
- MFA/TOTP o passkey/WebAuthn.
- Gestione completa del ciclo di vita HR/scuola, disattivazione automatica account o sincronizzazione directory.
- Invio SMS o recupero password via telefono.
- Migrazione a cookie HttpOnly per l'intero modello auth frontend.
- Rework grafico esteso delle pagine auth oltre agli elementi necessari.
- Uso di Microsoft Graph o permessi Microsoft oltre i soli scope OIDC minimi (`openid`, `profile`, `email`) per leggere dati organizzativi, gruppi, ruoli directory o profili estesi.
- Sincronizzazione automatica dipendenti da HR, Active Directory, Google Workspace, Microsoft Entra ID o sistemi paghe/turni.
- Ruoli operativi specializzati ulteriori come `Cassiere`, `Maschera`, `ResponsabileCinema` o workflow approvativi multi-livello: la FASE 7.2 introduce capability per cinema sufficientemente estendibili, ma non una gerarchia HR completa.
- Permessi economici avanzati come storni, rettifiche negative, massimali per operatore o approvazione ricariche: la FASE 7.2 copre solo ricariche positive tracciate.
- Redazione di informativa privacy legale, nomina DPO, registro dei trattamenti, DPIA o data processing agreement — questi sono atti documentali che esulano dallo sviluppo software.
- Integrazione con sistemi esterni di consenso (CMP, cookie banner) o gestione automatizzata di data subject access request (DSAR) via portale.

## 1.3 Vincoli di sicurezza vincolanti

1. Il social login non deve mai assegnare `CinemaStaff`, `PowerUser` o `Admin`.
2. Un account `CinemaStaff`, `PowerUser` o `Admin` non deve poter entrare tramite Google/Microsoft: deve usare credenziali locali.
3. Un utente registrato autonomamente, anche via social, nasce sempre `User`.
4. La promozione a `CinemaStaff`, `PowerUser` o `Admin` è solo `AdminOnly`.
5. Un account social-only non può essere promosso a ruolo operativo/elevato finché non ha impostato una password locale.
6. Dopo cambio ruolo, reset password o cambio password, i refresh token devono essere revocati e i JWT esistenti devono diventare non riutilizzabili entro un limite controllato.
7. I token di reset/invito/setup password non devono essere salvati in chiaro nel database.
8. Il flusso `forgot-password` deve restituire sempre una risposta generica per evitare enumerazione email.
9. Tutti i redirect da login, reset, social callback e route guard devono accettare solo path relativi interni.
10. Provider token e access token esterni non devono essere persistiti, salvo esplicita necessità futura.
11. Per Microsoft il backend deve validare firma, `aud`, `iss`, `exp`, `nonce`, `tid` e identificatore stabile (`oid` quando disponibile, altrimenti `sub`) usando metadata OIDC attendibili; l'email Microsoft non deve essere usata come identificatore primario perché `email` e `preferred_username` sono claim mutabili e non sempre presenti.
12. Ogni operazione admin su ruoli/credenziali deve essere auditata.
13. Ogni operazione `CinemaStaff` su biglietti, credito o show deve verificare l'assegnazione attiva del dipendente al cinema interessato e la capability richiesta.
14. `CinemaStaff` non deve poter modificare catalogo globale (`Film`, `Registi`, `Categorie`, `Media`), cinema, sale/layout, utenti, ruoli o assegnazioni.
15. `PowerUser` e `Admin` mantengono capacità operative globali; `CinemaStaff` non è un `PowerUser` ridotto solo lato frontend, ma un ruolo con autorizzazione scoped lato backend.
16. Il cambio ruolo da/verso `CinemaStaff` e qualunque modifica alle assegnazioni cinema deve incrementare `AuthVersion`, revocare refresh token attivi e produrre audit.
17. Le assegnazioni cinema non devono essere incluse come fonte di verità nel JWT: il backend deve leggerle dal database o da cache server-side a TTL breve e invalidabile.
18. Non confrontare i ruoli usando l'ordine numerico dell'enum: usare policy esplicite. Per compatibilità con dati persistiti, non rinumerare i valori esistenti di `UserRole`.

## 1.4 Nomenclatura canonica

| Concetto | Nome consigliato |
| --- | --- |
| Provider esterno | `ExternalLoginProvider` (`Google`, `Microsoft`) |
| Login esterno collegato | `UserExternalLogin` |
| Token recupero/setup/invito | `AccountActionToken` |
| Stato OAuth temporaneo | `ExternalAuthState` |
| Codice scambio social -> app token | `ExternalAuthExchangeCode` |
| Audit sicurezza account | `UserSecurityAuditLog` |
| Ruolo personale operativo cinema | `CinemaStaff` |
| Assegnazione staff a cinema | `UserCinemaAssignment` |
| Capability staff | `CanValidateTickets`, `CanTopUpCredit`, `CanManageShows` |
| Servizio autorizzazione operativa | `ICinemaAccessService` / `CinemaAccessService` |
| Pagina richiesta recupero password | `recupera-password.html` |
| Pagina reset password | `reimposta-password.html` |
| Pagina completamento social login | `social-login-complete.html` |
| Pagina admin gestione utenti | `utenti.html` |

## 1.5 Riferimenti operativi

Per la parte social login, usare come riferimento concettuale il materiale del progetto EducationalGames indicato dal committente:

- `https://github.com/GreppiDev/Info5IA2526WebDev/blob/main/asp.net/api-samples/minimal-api/Esami/2023/EducationalGames/indicazioni-sviluppo-progetto.md#autenticazione-basata-su-microsoft-e-google---minimal-api`
- `https://github.com/GreppiDev/Info5IA2526WebDev/tree/main/asp.net/api-samples/minimal-api/Esami/2023/EducationalGames/EducationalGames`

Adattamento per CineBase:

- EducationalGames usa autenticazione esterna dentro un'app unificata con cookie; CineBase mantiene l'architettura attuale JWT + refresh token opaco.
- Rimane valido il principio di separare provider Google e Microsoft, gestire callback/failure provider-specifici e creare/collegare l'utente locale solo dopo validazione server-side.
- Per CineBase Google è un provider pubblico per utenti `User`: sono ammessi account Google con qualunque dominio email, purché Google certifichi quell'indirizzo con `email_verified = true`. Microsoft è anch'esso un provider pubblico per utenti `User`: sono ammessi account personali Microsoft e account work/school Microsoft Entra ID, incluso `issgreppi.it`, purché il token OIDC sia valido e produca un'identità stabile collegabile all'account applicativo.

## 1.6 Decisione aggiornata su Microsoft identity platform

La restrizione precedente a `issgreppi.it` non è più considerata un requisito funzionale. Dopo verifica della documentazione ufficiale Microsoft, l'Iterazione 5 deve supportare Microsoft come provider generalista, in modo analogo a Google per gli utenti normali, ma con regole di validazione diverse.

Riferimenti Microsoft rilevanti:

- `https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app`
- `https://learn.microsoft.com/en-us/entra/identity-platform/single-and-multi-tenant-apps`
- `https://learn.microsoft.com/en-us/entra/identity-platform/v2-protocols-oidc`
- `https://learn.microsoft.com/en-us/entra/identity-platform/id-token-claims-reference`
- `https://learn.microsoft.com/en-us/entra/identity-platform/publisher-verification-overview`
- `https://learn.microsoft.com/en-us/entra/identity-platform/scopes-oidc`

Conclusione tecnica:

- Microsoft identity platform consente registrazioni applicative per account personali Microsoft e account work/school configurando l'audience `Accounts in any organizational directory and personal Microsoft accounts` (`AzureADandPersonalMicrosoftAccount`).
- L'authority OIDC consigliata per questo scenario è `https://login.microsoftonline.com/common/v2.0`, perché accetta sia account personali sia account work/school.
- Per un login base con scope OIDC minimi (`openid`, `profile`, `email`) non emerge un obbligo generale di publisher verification. La publisher verification resta consigliata per fiducia e adozione, ma diventa più rilevante per app multitenant che chiedono permessi oltre il profilo base o per tenant con policy di consenso restrittive.
- Alcuni tenant Microsoft Entra ID possono comunque impedire il consenso utente o richiedere consenso amministrativo per policy interne. Il sistema deve gestire questi errori in modo chiaro, senza considerarli difetti del flusso applicativo.

Specifiche vincolanti per Microsoft in CineBase:

- La app registration Microsoft deve supportare account personali e account work/school.
- Il backend deve usare Authorization Code Flow + PKCE e validare server-side l'ID token.
- Il backend deve validare firma, `aud`, `iss`, `exp`, `nonce` e coerenza `tid`/issuer secondo metadata OIDC Microsoft.
- Il backend deve conservare come identificatore provider primario `Provider = Microsoft` + `ProviderTenantId = tid` + `ProviderUserId = oid` quando `oid` è presente; se `oid` manca, usare `sub` documentando che è pairwise per client/app.
- Per account personali Microsoft, il `tid` atteso è il tenant consumer Microsoft `9188040d-6c67-4c5b-b112-36a304b66dad`; per account work/school il `tid` identifica il tenant dell'organizzazione.
- `email` e `preferred_username` possono essere usati per mostrare l'indirizzo all'utente e per valorizzare l'email applicativa iniziale, ma non devono essere usati come identificatore stabile o come unica prova di autorizzazione.
- Se Microsoft non restituisce un claim email-like utilizzabile (`email` oppure `preferred_username` in formato email), l'autocreazione deve essere rifiutata con messaggio chiaro o rimandata a un flusso esplicito futuro di raccolta/verifica email.
- Il linking automatico a un account locale esistente con la stessa email è ammesso solo per account `User`, non disabilitati e non ambigui; deve essere auditato. Se si vuole un livello di sicurezza superiore, il piano consente di sostituire il linking automatico Microsoft con una conferma email locale, ma questa conferma non è obbligatoria nell'Iterazione 5 salvo decisione esplicita.
- Il social login Microsoft non deve mai autenticare account applicativi `CinemaStaff`, `PowerUser` o `Admin`.

Parti da controllare durante l'implementazione:

- configurazione `signInAudience` dell'app Microsoft su `AzureADandPersonalMicrosoftAccount`;
- uso dell'authority `common` e non di un tenant specifico;
- validazione issuer multi-tenant con metadata tenant-independent;
- gestione della chiave di firma con `kid` e key rollover;
- mapping stabile `tid + oid/sub` nella tabella `UserExternalLogin`;
- comportamento quando l'email Microsoft non è presente;
- comportamento quando un tenant work/school blocca il consenso utente;
- assenza di qualunque filtro hard-coded su `issgreppi.it` nel provider Microsoft, salvo eventuali filtri opzionali configurati esplicitamente in futuro;
- test con account personale Microsoft (`outlook.com`/`hotmail.com`/`live.*`) e account work/school (`issgreppi.it` o altro tenant disponibile);
- messaggi frontend per errori Microsoft centrati sulla causa reale: token non valido, consenso negato, policy tenant, email assente o account operativo/elevato.

---

## 2) Requisiti Funzionali Consolidati

## 2.1 Social login per utenti normali

Il login social deve supportare:

- Google OpenID Connect.
- Microsoft OpenID Connect per account personali Microsoft e account work/school Microsoft Entra ID.
- Creazione automatica di un account `User` quando il login avviene con Google, l'ID token Google è valido e contiene una email con `email_verified = true`, indipendentemente dal dominio dell'indirizzo.
- Creazione automatica di un account `User` quando il login avviene con Microsoft, l'ID token Microsoft è valido, contiene un'identità stabile (`tid` + `oid`/`sub`) e fornisce un indirizzo email-like utilizzabile come email applicativa.
- Collegamento al profilo esistente se l'indirizzo restituito dal provider corrisponde a un account `User` e soddisfa le regole provider-specifiche: email verificata per Google, email-like disponibile e identità stabile validata per Microsoft.
- Collegamento al profilo esistente da Microsoft solo se l'account applicativo è `User`, non disabilitato, non ambiguo e la policy di linking basata su email è accettata per l'Iterazione 5.
- Rifiuto esplicito del login Microsoft se il token non è valido, l'issuer non è coerente con il tenant, manca un identificatore stabile, manca un indirizzo email-like necessario alla creazione/linking, il consenso viene negato o il tenant esterno applica policy che impediscono il flusso.
- Rifiuto esplicito se l'account applicativo esistente è `CinemaStaff`, `PowerUser` o `Admin`.
- Emissione di JWT e refresh token applicativi esattamente come il login locale, passando da exchange code one-time.
- Conservazione minima dei dati provider: provider, subject/oid, tenant id quando disponibile, email usata nel login/linking, timestamp collegamento e ultimo accesso.

Regole provider:

- Google: validare `iss`, `aud`, firma, `exp`, `email` ed `email_verified == true`; non applicare vincoli su `hd` o sul dominio email. In pratica sono ammessi account Google con `gmail.com`, `issgreppi.it` o altri domini, purché Google dichiari l'email verificata. Se `hd` è presente, può essere registrato a scopo diagnostico ma non deve essere requisito di accesso.
- Microsoft: validare `iss`, `aud`, firma, `exp`, `nonce`, `tid`, `oid`/`sub`, `preferred_username` o `email`; usare l'authority `common` per accettare account personali Microsoft e account work/school. Non imporre vincoli di dominio o tenant in modo predefinito. Usare `tid + oid` o `tid + sub` come identità stabile del provider; usare `email`/`preferred_username` solo come email applicativa e dato di contatto, non come identificatore primario.

Nota Microsoft:

- Il provider Microsoft deve essere configurato come multi-audience (`AzureADandPersonalMicrosoftAccount`). La publisher verification non è un prerequisito generale per un login OIDC base con scope minimi, ma resta consigliata per aumentare fiducia e ridurre attriti di consenso in tenant esterni. I tenant work/school possono applicare policy locali che richiedono admin consent o bloccano l'app: il frontend deve mostrare un errore comprensibile e il backend deve auditare il rifiuto.

## 2.2 Credenziali locali

Tutti gli utenti con credenziali locali devono poter:

- modificare la propria password inserendo la password attuale;
- richiedere il recupero password da form pubblico;
- reimpostare password con token temporaneo ricevuto via email;
- essere disconnessi dalle sessioni esistenti dopo un reset o un cambio password.

Gli utenti social-only devono poter impostare una password locale tramite link email. Questo serve anche per rendere promuovibile un utente social-only a `CinemaStaff`, `PowerUser` o `Admin`.

## 2.3 Recupero password

Flusso richiesto:

1. L'utente clicca "Ho dimenticato la password" dal form login.
2. Viene aperta `recupera-password.html`.
3. L'utente inserisce l'email.
4. Il backend risponde sempre con messaggio generico.
5. Se l'email è registrata, il backend crea un token temporaneo specifico per utente e scopo.
6. Il token viene salvato solo come hash.
7. Viene inviata una email con link a `reimposta-password.html?token=...`.
8. Il token consente una sola reimpostazione entro TTL configurato.
9. Alla reimpostazione riuscita vengono revocati refresh token e invalidati i JWT precedenti.

TTL consigliati:

- reset password utente normale: 30 minuti;
- setup password per account social-only: 60 minuti;
- invito admin/power: 24 ore;
- exchange code social: 2 minuti;
- state OAuth: 10 minuti.

## 2.4 Creazione e promozione utenti operativi/elevati

Nessun utente può registrarsi autonomamente come `CinemaStaff`, `PowerUser` o `Admin`.

Flussi ammessi:

- `Admin` crea un nuovo account `CinemaStaff` tramite invito email assegnandogli obbligatoriamente uno o più cinema con capability operative esplicite.
- `Admin` crea un nuovo account `PowerUser` o `Admin` tramite invito email, senza mostrare o inviare password in chiaro.
- `Admin` promuove un utente `User` già registrato, se quell'utente ha credenziali locali attive.
- `Admin` può inviare a un utente social-only un link per impostare la password locale; la promozione a `CinemaStaff`, `PowerUser` o `Admin` resta bloccata finché la password non è stata impostata.
- `Admin` può modificare le assegnazioni cinema di un `CinemaStaff` senza cambiare ruolo, ma ogni modifica deve invalidare le sessioni attive.

Regole di sicurezza:

- mantenere il vincolo esistente che impedisce la degradazione dell'ultimo admin;
- impedire che un admin degradi sé stesso se è l'ultimo admin;
- revocare sessioni e incrementare `AuthVersion` al cambio ruolo;
- revocare sessioni e incrementare `AuthVersion` al cambio assegnazioni `CinemaStaff`;
- impedire login social a utenti già operativi/elevati;
- registrare audit su creazione, invito, promozione, degradazione, modifica assegnazioni e reset password admin-triggered.

## 2.5 Frontend utente

Le pagine auth devono evolvere così:

- `login.html`:
  - login locale esistente;
  - link "Ho dimenticato la password";
  - bottoni "Continua con Google" e "Continua con Microsoft";
  - messaggi chiari per consenso Microsoft negato, policy tenant, email Microsoft assente/non utilizzabile o account operativo/elevato che deve usare password locale.
- `registrazione.html`:
  - resta registrazione locale solo `User`;
  - può offrire gli stessi bottoni social, specificando che Google è aperto agli account Google verificati e Microsoft è aperto ad account personali e account work/school.
- `recupera-password.html`:
  - form email;
  - messaggio generico dopo submit.
- `reimposta-password.html`:
  - token da query string;
  - nuova password + conferma;
  - redirect a login al successo.
- `social-login-complete.html`:
  - scambia il codice temporaneo backend con token applicativi;
  - salva token usando `Auth.saveTokens` e `Auth.saveUser`;
  - redirige solo a path relativo interno.
- `profilo.html`:
  - sezione "Sicurezza account";
  - cambio password per utenti con password locale;
  - pulsante "Imposta password" per social-only, con invio link email.

## 2.6 Frontend admin

Nuova pagina `utenti.html` protetta da `AdminOnly`:

- tabella utenti con ricerca email/nome e filtro ruolo;
- colonne: email, nome, ruolo, provider collegati, password locale presente, data registrazione, ultimo login;
- creazione/invito nuovo `CinemaStaff`, `PowerUser` o `Admin`;
- promozione/degradazione ruolo con conferma;
- blocco visivo per utenti social-only non promuovibili;
- azione "Invia link imposta password";
- gestione assegnazioni `CinemaStaff`: elenco cinema, capability per cinema, stato attivo/disattivo, audit dell'ultima modifica, con vincolo di almeno un cinema attivo finché il ruolo resta `CinemaStaff`;
- messaggi chiari per ultimo admin, account operativo/elevato, errori di consenso/policy Microsoft e sessioni revocate.

## 2.7 Profilo `CinemaStaff` e permessi per cinema

La piattaforma deve distinguere il backoffice globale dal personale operativo dei singoli cinema.

Gerarchia logica desiderata:

```text
User
CinemaStaff + permessi per cinema
PowerUser globale
Admin globale
```

Questa è una gerarchia concettuale, non un ordine numerico dell'enum. Per non rompere dati persistiti, `UserRole.User`, `UserRole.PowerUser` e `UserRole.Admin` devono mantenere i valori numerici già usati dal database; `CinemaStaff` va aggiunto senza rinumerare i valori esistenti.

Responsabilità `CinemaStaff`:

- validare biglietti solo per cinema assegnati e solo se ha capability `CanValidateTickets`;
- caricare credito solo se ha capability `CanTopUpCredit`, registrando il cinema operativo e l'operatore;
- gestire show solo per cinema assegnati e solo se ha capability `CanManageShows`;
- accedere alle pagine operative necessarie (`dashboard.html`, `shows.html`, `ricarica-credito.html`, `validazione-biglietti.html`) con dati filtrati sui cinema autorizzati;
- visualizzare il proprio profilo e le proprie informazioni di sicurezza come gli altri utenti autenticati.

Limitazioni `CinemaStaff`:

- non può creare, modificare o cancellare film, registi, categorie o media;
- non può creare, modificare o cancellare cinema;
- non può creare, modificare o cancellare sale o layout posti;
- non può accedere a `utenti.html`, creare inviti, cambiare ruoli o assegnare cinema ad altri utenti;
- non può vedere movimenti credito globali o ricariche di cinema non assegnati;
- non può validare biglietti di un cinema diverso da quelli assegnati, anche se conosce il codice biglietto;
- non può usare social login dopo essere stato promosso a `CinemaStaff`.

Regole su capability:

- Un `CinemaStaff` può avere assegnazioni diverse su cinema diversi.
- Un'assegnazione può essere attiva ma con una sola capability, ad esempio solo validazione biglietti.
- Un utente con ruolo `CinemaStaff` deve avere sempre almeno una assegnazione attiva valida.
- Invito, promozione o cambio ruolo verso `CinemaStaff` devono essere rifiutati se non viene fornita almeno una assegnazione attiva.
- Un aggiornamento assegnazioni non può lasciare un `CinemaStaff` con zero assegnazioni attive; se si vuole rimuovere l'ultimo cinema, l'admin deve prima fare downgrade del ruolo oppure eseguire downgrade e revoca assegnazioni in modo coordinato.
- `PowerUser` e `Admin` sono considerati operatori globali: hanno implicitamente tutte le capability su tutti i cinema, senza necessità di righe `UserCinemaAssignment`.
- Il backend deve applicare queste regole anche se il frontend invia manualmente un `CinemaId` non autorizzato.

---

## 3) Decisioni Architetturali

## 3.1 Social login: flusso backend-mediated con exchange code

Scelta raccomandata: Authorization Code Flow + PKCE gestito dal backend, con redirect finale al frontend tramite exchange code temporaneo.

Motivazione:

- il frontend attuale è statico e salva i token applicativi in `localStorage`;
- non bisogna mettere access token applicativi direttamente nella query string;
- il backend deve essere l'unico punto che valida provider, email verificata Google, issuer/tenant/subject Microsoft e linking account;
- il pattern si integra con l'attuale `AuthResponseDTO` e refresh token applicativo.

Flusso:

1. Frontend apre `GET /auth/external/google/start?redirect=/profilo.html` o `GET /auth/external/microsoft/start?...`.
2. Backend valida il redirect relativo.
3. Backend crea `ExternalAuthState` con state hash, provider, redirect, nonce, code verifier PKCE e scadenza.
4. Backend reindirizza al provider.
5. Provider richiama `/auth/external/{provider}/callback`.
6. Backend valida state, scambia code e valida ID token secondo le regole del provider: Google richiede email verificata, Microsoft richiede issuer/audience/tenant/identificatore stabile coerenti e un indirizzo email-like se serve creare o collegare l'utente locale.
7. Backend crea/collega l'utente `User` oppure rifiuta.
8. Backend genera `ExternalAuthExchangeCode` one-time e redirect a `FRONTEND_BASE_URL/social-login-complete.html?code=...&redirect=...`, con redirect già validato e risanitizzato dal frontend.
9. Frontend chiama `POST /auth/external/exchange` con il code.
10. Backend restituisce `AuthResponseDTO` con JWT e refresh token applicativi.

## 3.2 Perché non usare token social direttamente nel frontend

Non usare Google/Microsoft SDK lato frontend come source of truth auth applicativa.

Motivi:

- il provider token non contiene i ruoli applicativi CineBase;
- le regole provider devono essere verificate lato backend: email verificata per Google, issuer/tenant/subject coerenti per Microsoft;
- il linking con account esistenti deve consultare il DB;
- bisogna impedire che provider esterni autentichino account operativi/elevati;
- il ciclo di refresh token applicativo è già custom e deve restare coerente.

## 3.3 Ruoli operativi/elevati e account social

Decisione vincolante:

- `User` può autenticarsi con password locale, Google o Microsoft; Google è consentito su qualunque dominio email se Google restituisce un'identità valida con `email_verified = true`, mentre Microsoft è consentito per account personali e work/school se il token OIDC è valido e contiene un'identità stabile collegabile.
- `CinemaStaff`, `PowerUser` e `Admin` possono autenticarsi solo con password locale.
- Se un account `User` social viene promosso, i provider collegati restano in storico ma non sono più utilizzabili per login finché il ruolo è operativo/elevato.
- La promozione incrementa `AuthVersion` e revoca refresh token.

Ragione:

- riduce il rischio che una compromissione o configurazione errata del provider esterno apra accesso amministrativo;
- mantiene controllo locale sulle credenziali privilegiate;
- evita ambiguità tra ruoli applicativi e identità esterne.

## 3.4 Opzioni valutate per creare `CinemaStaff`, `PowerUser` e `Admin`

| Opzione | Valutazione | Decisione |
| --- | --- | --- |
| Registrazione pubblica con scelta ruolo | Rischio critico di escalation, anche se nascosta nel frontend | **Vietata** |
| Admin crea `CinemaStaff` con assegnazioni cinema e capability esplicite | Rispecchia il personale operativo reale e limita blast radius | **Supportata e consigliata** |
| Admin crea utente con password temporanea mostrata a video | Funziona ma espone segreti e genera abitudini insicure | **Non consigliata** |
| Admin crea invito email e utente imposta password | Sicura, auditabile, nessuna password in chiaro | **Supportata e consigliata per CinemaStaff/PowerUser/Admin** |
| Admin promuove utente esistente con password locale | Utile per utenti già registrati, sicura se auditata | **Supportata** |
| Admin promuove utente social-only senza password locale | Rischio alto: account operativo/elevato dipendente solo da social login | **Vietata** |
| Ruoli automatici da gruppi Google/Microsoft | Potente ma richiede governance directory e test specifici | **Out of scope** |

## 3.5 Password e social-only

`PasswordHash` deve diventare nullable o semanticamente opzionale, perché un account creato via social può non avere password locale.

Regole:

- `PasswordHash == null` significa nessuna credenziale locale attiva.
- `LocalCredentialsEnabled == true` solo se esiste un hash valido.
- Login locale rifiuta account senza password con messaggio generico non enumerativo sul backend e messaggio UX utile sul frontend.
- `CinemaStaff`, `PowerUser` e `Admin` richiedono sempre `LocalCredentialsEnabled == true`.

## 3.6 Invalidazione sessioni e token

L'attuale JWT contiene il ruolo nel token. Se un ruolo cambia, un access token già emesso potrebbe restare valido fino alla scadenza. In questa iterazione va introdotto un meccanismo di invalidazione.

Soluzione consigliata:

- aggiungere `AuthVersion int` o `SecurityStamp string` su `User`;
- includere il valore nel JWT come claim, ad esempio `auth_version`;
- incrementare `AuthVersion` su cambio password, reset password, setup password, cambio ruolo, cambio assegnazioni `CinemaStaff`, disabilitazione account o cambio provider critico;
- in `JwtBearerEvents.OnTokenValidated`, validare che il claim corrisponda al valore DB;
- usare cache breve in memoria solo se serve contenere il costo DB, con TTL massimo 60 secondi;
- revocare comunque tutti i refresh token dell'utente per forzare nuovo login.

Pass condition: un token emesso prima di una promozione/degradazione non deve poter accedere a endpoint con ruolo non più coerente oltre il TTL di cache dichiarato.

## 3.7 Token temporanei

I token per reset password, invito admin e setup password devono essere:

- generati con `RandomNumberGenerator.GetBytes(32+)`;
- codificati URL-safe;
- salvati solo come hash SHA-256 o HMAC-SHA256;
- legati a `UserId`, `Purpose`, scadenza, `CreatedAtUtc`, `UsedAtUtc` e `CreatedByUserId` quando applicabile;
- invalidati dopo uso;
- invalidati se viene creato un nuovo token dello stesso scopo per lo stesso utente;
- mai loggati in chiaro.

## 3.8 Email account

Usare la configurazione SMTP già introdotta nell'Iterazione 4, ma non riusare il servizio ticket in modo improprio.

Scelta consigliata:

- creare `IAccountEmailService` / `AccountEmailService`;
- riusare internamente le impostazioni `SMTP_*`;
- mantenere `IEmailService` per i biglietti finché non viene estratta una base comune;
- nei test sostituire `IAccountEmailService` con fake dedicato.

Email minime:

- reset password;
- setup password account social-only;
- invito `CinemaStaff`/`PowerUser`/`Admin`, includendo per `CinemaStaff` l'indicazione dei cinema assegnati;
- notifica cambio password riuscito;
- notifica cambio ruolo, facoltativa ma consigliata.

## 3.9 Autorizzazione operativa scoped per cinema

La FASE 7.2 deve introdurre un livello di autorizzazione oltre al ruolo JWT. Il ruolo identifica la classe dell'utente; le assegnazioni definiscono dove e cosa può fare.

Decisione vincolante:

- `UserRole` non deve essere usato con confronti numerici (`>= PowerUser`, `> User`, ecc.). Usare sempre policy esplicite o metodi dedicati.
- Per compatibilità con i dati già persistiti, non cambiare i valori numerici esistenti: `User = 0`, `PowerUser = 1`, `Admin = 2`. Aggiungere `CinemaStaff = 3` oppure un valore nuovo non in conflitto, documentando che l'ordine numerico non rappresenta la gerarchia.
- `CinemaStaff` è privilegiato: richiede password locale, non social login, audit e invalidazione sessioni su cambio ruolo/permessi.
- `PowerUser` e `Admin` restano globali per le operazioni già accessibili con `PowerUserOrAdmin`.
- `CinemaStaff` non eredita `PowerUserOrAdmin`: le policy devono distinguere tra backoffice globale e staff operativo.
- Le operazioni staff devono passare da un servizio centralizzato, ad esempio `ICinemaAccessService`, per evitare controlli duplicati e incoerenti.

Servizio consigliato:

```text
ICinemaAccessService
  Task<bool> CanValidateTicketsAsync(int userId, string role, int cinemaId)
  Task<bool> CanTopUpCreditAsync(int userId, string role, int cinemaId)
  Task<bool> CanManageShowsAsync(int userId, string role, int cinemaId)
  Task<IReadOnlyList<OperationalCinemaDTO>> GetOperationalCinemasAsync(int userId, string role)
  Task EnsureCanValidateTicketsAsync(...)
  Task EnsureCanTopUpCreditAsync(...)
  Task EnsureCanManageShowsAsync(...)
```

Regola per ruoli globali:

- Se ruolo è `Admin` o `PowerUser`, il servizio restituisce permesso positivo su tutti i cinema attivi.
- Se ruolo è `CinemaStaff`, il servizio consulta `UserCinemaAssignments` attive.
- Se ruolo è `User` o anonimo, il servizio restituisce sempre permesso negativo.

Cache:

- È ammessa una cache server-side breve per ridurre query ripetute, ma deve avere TTL massimo 60 secondi e deve essere invalidata logicamente tramite `AuthVersion` quando cambiano assegnazioni o ruolo.
- Non includere la lista cinema nel JWT come fonte di verità. Se si inseriscono claim di comodo per la UI, il backend deve comunque ricontrollare il database.

---

## 4) Design Tecnico - Modello Dati

## 4.1 Modifiche a `User`

Estendere `backend/FilmAPI/Model/User.cs`:

```text
User(
  ...campi esistenti,
  PasswordHash string? nullable,
  NormalizedEmail string required unique,
  LocalCredentialsEnabled bool required default true,
  EmailVerifiedAtUtc datetime?,
  PasswordChangedAtUtc datetime?,
  MustChangePassword bool required default false,
  AuthVersion int required default 0,
  LastLoginAtUtc datetime?,
  LastLoginProvider string? max 30,
  IsDisabled bool required default false
)
```

Note:

- `NormalizedEmail` serve a rendere esplicita l'unicità case-insensitive.
- `PasswordHash` diventa nullable per account social-only.
- `IsDisabled` è opzionale ma consigliato perché la gestione utenti admin diventa più completa; se introdotto, tutti i login devono verificarlo.
- Gli utenti esistenti avranno `LocalCredentialsEnabled = true`, `AuthVersion = 0`, `EmailVerifiedAtUtc = null` salvo scelta di considerarli verificati per migrazione dev.
- In FASE 7.2 aggiungere navigation property `CinemaAssignments` verso `UserCinemaAssignment` se utile per query e DTO admin.

### 4.1.1 Estensione `UserRole` per `CinemaStaff`

Estendere `backend/FilmAPI/Model/UserRole.cs` senza rinumerare i valori esistenti:

```csharp
public enum UserRole
{
    User = 0,
    PowerUser = 1,
    Admin = 2,
    CinemaStaff = 3
}
```

Nota critica: l'ordine numerico è solo compatibilità storage, non gerarchia autorizzativa. Qualunque codice che confronta i ruoli numericamente deve essere sostituito da policy esplicite o helper dedicati.

## 4.2 `UserExternalLogin`

Nuova entità:

```text
UserExternalLogin(
  Id int PK,
  UserId int FK,
  Provider ExternalLoginProvider required,
  ProviderUserId string required max 255,
  ProviderTenantId string? max 255,
  EmailAtLogin string required max 255,
  LinkedAtUtc datetime required,
  LastLoginAtUtc datetime?,
  RevokedAtUtc datetime?
)
UNIQUE(Provider, ProviderUserId)
INDEX(UserId, Provider)
INDEX(EmailAtLogin)
```

Enum:

```text
ExternalLoginProvider
- Google = 0
- Microsoft = 1
```

## 4.3 `AccountActionToken`

Nuova entità:

```text
AccountActionToken(
  Id int PK,
  UserId int FK,
  Purpose AccountActionTokenPurpose required,
  TokenHash string required unique max 128,
  ExpiresAtUtc datetime required,
  CreatedAtUtc datetime required,
  UsedAtUtc datetime?,
  RevokedAtUtc datetime?,
  CreatedByUserId int? FK,
  RequestIp string? max 64,
  UserAgent string? max 512
)
INDEX(UserId, Purpose, ExpiresAtUtc)
```

Enum:

```text
AccountActionTokenPurpose
- PasswordReset = 0
- SetPassword = 1
- AdminInvite = 2
```

## 4.4 `ExternalAuthState`

Nuova entità temporanea:

```text
ExternalAuthState(
  Id int PK,
  Provider ExternalLoginProvider required,
  StateHash string required unique max 128,
  CodeVerifier string required max 256,
  Nonce string required max 128,
  RedirectPath string required max 512,
  CreatedAtUtc datetime required,
  ExpiresAtUtc datetime required,
  ConsumedAtUtc datetime?,
  RequestIp string? max 64,
  UserAgent string? max 512
)
```

## 4.5 `ExternalAuthExchangeCode`

Nuova entità temporanea:

```text
ExternalAuthExchangeCode(
  Id int PK,
  UserId int FK,
  CodeHash string required unique max 128,
  RedirectPath string required max 512,
  CreatedAtUtc datetime required,
  ExpiresAtUtc datetime required,
  ConsumedAtUtc datetime?,
  Provider ExternalLoginProvider required
)
```

## 4.6 `UserSecurityAuditLog`

Nuova entità:

```text
UserSecurityAuditLog(
  Id int PK,
  UserId int? FK,
  ActorUserId int? FK,
  EventType string required max 80,
  Provider string? max 30,
  IpAddress string? max 64,
  UserAgent string? max 512,
  MetadataJson string? max 4000,
  CreatedAtUtc datetime required
)
INDEX(UserId, CreatedAtUtc)
INDEX(ActorUserId, CreatedAtUtc)
INDEX(EventType, CreatedAtUtc)
```

Eventi minimi:

- `PasswordChanged`
- `PasswordResetRequested`
- `PasswordResetCompleted`
- `SetPasswordRequested`
- `SetPasswordCompleted`
- `ExternalLoginSucceeded`
- `ExternalLoginRejectedDomain`
- `ExternalLoginRejectedElevatedRole`
- `ExternalLoginLinked`
- `AdminInviteCreated`
- `AdminUserCreated`
- `RoleChanged`
- `RoleChangeRejected`
- `RefreshTokensRevoked`
- `CinemaStaffAssignmentCreated`
- `CinemaStaffAssignmentUpdated`
- `CinemaStaffAssignmentRevoked`
- `CinemaStaffAccessDenied`
- `CinemaStaffOperationalAction`

## 4.7 `UserCinemaAssignment`

Nuova entità per assegnare dipendenti CineBase a uno o più cinema con capability operative granulari.

```text
UserCinemaAssignment(
  Id int PK,
  UserId int FK required,
  CinemaId int FK required,
  CanValidateTickets bool required default false,
  CanTopUpCredit bool required default false,
  CanManageShows bool required default false,
  IsActive bool required default true,
  CreatedAtUtc datetime required,
  CreatedByUserId int? FK,
  UpdatedAtUtc datetime?,
  UpdatedByUserId int?,
  RevokedAtUtc datetime?,
  RevokedByUserId int?,
  Notes string? max 500
)
UNIQUE(UserId, CinemaId)
INDEX(UserId, IsActive)
INDEX(CinemaId, IsActive)
INDEX(CreatedByUserId)
INDEX(UpdatedByUserId)
INDEX(RevokedByUserId)
```

Delete behavior consigliato:

- `UserId` → `Cascade` per coerenza con eventuali cancellazioni fisiche in test/dev; nel flusso GDPR reale l'utente viene anonimizzato e le assegnazioni vanno revocate esplicitamente.
- `CinemaId` → `Cascade` o `Restrict` sono entrambi accettabili; preferire `Restrict` se si vuole impedire cancellazione cinema con personale assegnato, preferire `Cascade` se il progetto tratta la cancellazione cinema come rimozione totale. La scelta va documentata nella migration.
- `CreatedByUserId`, `UpdatedByUserId`, `RevokedByUserId` → `SetNull` o `Restrict` coerente con il resto del modello; evitare che la cancellazione/anomizzazione di un admin blocchi le assegnazioni storiche.

Regole dati:

- `UserId` deve riferirsi preferibilmente a un utente con `Ruolo = CinemaStaff`; non è necessario creare righe per `PowerUser` e `Admin` perché sono globali.
- Se esistono assegnazioni su un utente non `CinemaStaff`, il servizio deve ignorarle salvo uso futuro esplicitamente documentato.
- Almeno una capability deve essere `true` per considerare l'assegnazione utile; se tutte sono `false`, la UI deve mostrare warning e il backend può rifiutare il salvataggio.
- `IsActive = false` o `RevokedAtUtc != null` significa assegnazione non valida per autorizzare operazioni.
- Un utente con ruolo `CinemaStaff` deve avere almeno una riga `UserCinemaAssignment` attiva e valida; il backend deve impedire transizioni o aggiornamenti che lasciano il ruolo `CinemaStaff` senza alcuna assegnazione attiva.
- Ogni modifica deve incrementare `User.AuthVersion`, revocare refresh token e scrivere audit.

DTO consigliati:

```text
CinemaStaffAssignmentDTO
  Id
  UserId
  CinemaId
  CinemaNome
  CinemaCitta
  CanValidateTickets
  CanTopUpCredit
  CanManageShows
  IsActive
  CreatedAtUtc
  UpdatedAtUtc
  RevokedAtUtc

CinemaStaffAssignmentUpsertDTO
  CinemaId
  CanValidateTickets
  CanTopUpCredit
  CanManageShows
  IsActive
  Notes?

CinemaStaffAssignmentsUpdateDTO
  Assignments: List<CinemaStaffAssignmentUpsertDTO>

OperationalCinemaDTO
  CinemaId
  CinemaNome
  CinemaCitta
  CanValidateTickets
  CanTopUpCredit
  CanManageShows
```

---

## 5) API e Permessi

## 5.1 Endpoint auth pubblici

| Endpoint | Auth | Scopo |
| --- | --- | --- |
| `POST /auth/forgot-password` | Anonymous | Richiede email recupero password, risposta sempre generica |
| `POST /auth/reset-password` | Anonymous | Reimposta password tramite token temporaneo |
| `GET /auth/external/providers` | Anonymous | Provider social configurati e regole applicate per ciascun provider |
| `GET /auth/external/google/start?redirect=` | Anonymous | Avvia flusso Google |
| `GET /auth/external/google/callback` | Anonymous | Callback Google lato backend |
| `GET /auth/external/microsoft/start?redirect=` | Anonymous | Avvia flusso Microsoft |
| `GET /auth/external/microsoft/callback` | Anonymous | Callback Microsoft lato backend |
| `POST /auth/external/exchange` | Anonymous | Scambia exchange code con `AuthResponseDTO` |

Endpoint esistenti da mantenere:

- `POST /auth/register`
- `POST /auth/login`
- `POST /auth/refresh`
- `POST /auth/logout`
- `GET /auth/me`

## 5.2 Endpoint auth autenticati

| Endpoint | Auth | Scopo |
| --- | --- | --- |
| `POST /auth/change-password` | `Authenticated` | Cambio password con password attuale |
| `POST /auth/set-password/request` | `Authenticated` | Invia link per impostare password a social-only loggato |
| `GET /auth/security/me` | `Authenticated` | Stato sicurezza account: provider, password locale, ultimo cambio password |

## 5.3 Endpoint admin utenti

| Endpoint | Auth | Scopo |
| --- | --- | --- |
| `GET /admin/utenti?page=&pageSize=&search=&role=` | `AdminOnly` | Listing utenti paginato e filtrabile |
| `POST /admin/utenti/inviti` | `AdminOnly` | Crea invito CinemaStaff/PowerUser/Admin con link setup password |
| `POST /admin/utenti/{id}/password-setup` | `AdminOnly` | Invia link impostazione password a utente esistente |
| `PUT /admin/utenti/{id}/ruolo` | `AdminOnly` | Cambio ruolo controllato, estende endpoint esistente |
| `GET /admin/utenti/{id}/security` | `AdminOnly` | Dettaglio sicurezza utente e provider collegati |
| `GET /admin/utenti/{id}/cinema-assignments` | `AdminOnly` | Lista assegnazioni cinema/capability di un utente `CinemaStaff` |
| `PUT /admin/utenti/{id}/cinema-assignments` | `AdminOnly` | Sostituisce o aggiorna assegnazioni cinema/capability, con audit e revoca sessioni |

## 5.4 Endpoint operativi `CinemaStaff`

Questi endpoint possono continuare a vivere nei path esistenti `/admin/...` per minimizzare il refactor frontend, ma l'autorizzazione non deve più essere solo `PowerUserOrAdmin`: deve ammettere `CinemaStaff` e poi verificare lo scope cinema con `ICinemaAccessService`.

| Endpoint | Auth | Scope richiesto | Scopo |
| --- | --- | --- | --- |
| `GET /staff/me/cinemas` | `CinemaStaffOrPowerUserOrAdmin` | Nessuno; ritorna scope dell'utente | Elenca cinema operativi disponibili e capability correnti |
| `GET /admin/tickets/validate/{code}?cinemaId=` | `CinemaStaffOrPowerUserOrAdmin` | `CanValidateTickets` sul cinema indicato | Lookup biglietto per validazione senza esporre ticket di altri cinema |
| `POST /admin/tickets/validate` | `CinemaStaffOrPowerUserOrAdmin` | `CanValidateTickets` su `dto.CinemaId` | Valida biglietto nel cinema operativo autorizzato |
| `GET /admin/credito/users?email=` | `CinemaStaffOrPowerUserOrAdmin` | `CanTopUpCredit` su almeno un cinema assegnato per staff | Ricerca utente per ricarica; per staff richiede query non vuota e restituisce dati minimi |
| `GET /admin/credito/ricariche?cinemaId=&email=` | `CinemaStaffOrPowerUserOrAdmin` | `CanTopUpCredit` sul cinema richiesto; globale per PowerUser/Admin | Storico ricariche filtrato sui cinema autorizzati |
| `POST /admin/credito/ricariche` | `CinemaStaffOrPowerUserOrAdmin` | `CanTopUpCredit` su `dto.CinemaId` | Ricarica credito positiva tracciata con operatore e cinema |
| `POST /shows` | `CinemaStaffOrPowerUserOrAdmin` | `CanManageShows` su `dto.CinemaId` | Crea show nel cinema autorizzato |
| `PUT /shows/{id}` | `CinemaStaffOrPowerUserOrAdmin` | `CanManageShows` su cinema attuale e, se cambia, nuovo cinema | Modifica show senza consentire spostamenti non autorizzati |
| `DELETE /shows/{id}` | `CinemaStaffOrPowerUserOrAdmin` | `CanManageShows` sul cinema dello show | Elimina show solo se già consentito dalle regole biglietti esistenti |

Regole endpoint importanti:

- `GET /admin/tickets/validate/{code}` senza `cinemaId` non deve essere consentito a `CinemaStaff`, perché permetterebbe di scoprire dati di biglietti di altri cinema. Per semplicità si consiglia di richiedere `cinemaId` per tutti i ruoli e aggiornare il frontend.
- `CreditoTopUpRequestDTO.CinemaId` deve diventare obbligatorio per `CinemaStaff`; per `PowerUser`/`Admin` può restare opzionale solo se serve retrocompatibilità.
- `GET /admin/credito/users` per `CinemaStaff` non deve mai restituire un listing vuoto-query di tutti gli utenti. Richiedere email/query non vuota, preferibilmente almeno 3 caratteri o formato email completo.
- Le query di storico credito per `CinemaStaff` devono filtrare per `MovimentoCredito.CinemaId` incluso negli assegnamenti autorizzati.
- Le operazioni show devono verificare il cinema effettivo sul record DB, non solo il cinema ricevuto nel body.
- `PowerUser` e `Admin` devono continuare a funzionare come operatori globali per non rompere i flussi esistenti.

## 5.5 Matrice pagine frontend aggiornata

| Pagina | Anonimo | User | CinemaStaff | PowerUser | Admin |
| --- | --- | --- | --- | --- | --- |
| `login.html` | SI | - | - | - | - |
| `registrazione.html` | SI | - | - | - | - |
| `recupera-password.html` | SI | SI | SI | SI | SI |
| `reimposta-password.html` | SI | SI | SI | SI | SI |
| `social-login-complete.html` | SI | SI | SI | SI | SI |
| `profilo.html` | - | SI | SI | SI | SI |
| `dashboard.html` | - | - | SI operativa filtrata | SI globale | SI globale |
| `shows.html` | - | - | SI solo cinema assegnati con `CanManageShows` | SI globale | SI globale |
| `ricarica-credito.html` | - | - | SI solo cinema assegnati con `CanTopUpCredit` | SI globale | SI globale |
| `validazione-biglietti.html` | - | - | SI solo cinema assegnati con `CanValidateTickets` | SI globale | SI globale |
| `films.html`, `registi.html`, `categorie.html`, `media` | - | - | - | SI | SI |
| `sale.html` | - | - | - | SI | SI |
| `cinemas.html` | - | - | - | - | SI |
| `utenti.html` | - | - | - | - | SI |

Le altre pagine pubbliche o utente mantengono la matrice dell'Iterazione 4.1. La UI non è fonte di sicurezza: ogni limitazione per `CinemaStaff` deve essere confermata dal backend.

## 5.6 Variabili environment

Aggiornare `backend/.env.example`:

```env
# Account security / password reset
PASSWORD_RESET_TOKEN_TTL_MINUTES=30
SET_PASSWORD_TOKEN_TTL_MINUTES=60
ADMIN_INVITE_TOKEN_TTL_HOURS=24
AUTH_EXTERNAL_STATE_TTL_MINUTES=10
AUTH_EXTERNAL_EXCHANGE_TTL_MINUTES=2

# Google OIDC
GOOGLE_OAUTH_CLIENT_ID=<google_client_id>
GOOGLE_OAUTH_CLIENT_SECRET=<google_client_secret>
GOOGLE_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/google/callback
GOOGLE_REQUIRE_EMAIL_VERIFIED=true

# Microsoft OIDC / Entra ID
MICROSOFT_OAUTH_CLIENT_ID=<microsoft_client_id>
MICROSOFT_OAUTH_CLIENT_SECRET=<microsoft_client_secret>
MICROSOFT_OAUTH_REDIRECT_URI=http://localhost:5000/auth/external/microsoft/callback
MICROSOFT_AUTHORITY=common
MICROSOFT_ACCEPT_PERSONAL_ACCOUNTS=true
MICROSOFT_ACCEPT_WORK_SCHOOL_ACCOUNTS=true
MICROSOFT_REQUIRE_EMAIL_CLAIM=true

# Frontend URL already present but now required for reset/social links
FRONTEND_BASE_URL=http://localhost:5001
```

Note configurazione Microsoft:

- `MICROSOFT_AUTHORITY=common` indica l'endpoint Microsoft che accetta sia account personali sia account work/school.
- `MICROSOFT_ACCEPT_PERSONAL_ACCOUNTS` e `MICROSOFT_ACCEPT_WORK_SCHOOL_ACCOUNTS` devono restare entrambi `true` per soddisfare il requisito aggiornato.
- `MICROSOFT_REQUIRE_EMAIL_CLAIM=true` significa che, se Microsoft non restituisce `email` o `preferred_username` in formato email, CineBase non autocrea un utente perché non avrebbe un indirizzo locale affidabile da salvare.
- Non introdurre filtri `MICROSOFT_ALLOWED_TENANT_*` o `MICROSOFT_ALLOWED_DOMAIN_*` nell'Iterazione 5: il requisito aggiornato è Microsoft generalista con validazione token, non allowlist di tenant o domini.

---

## 6) Fasi di Implementazione

### FASE 0 - Preflight auth e mappa superfici di sicurezza

**Obiettivo**: evitare modifiche cieche su auth, RBAC e frontend.

**Attività**:

1. Inventariare backend auth e utenti:

```bash
rg -n "AuthService|IAuthService|AuthEndpoints|RefreshToken|PasswordHash|UserRole|AdminUtenti|UpdateUserRole|JWT|JwtBearer|RequireAuthorization|AdminOnly|PowerUserOrAdmin|Authenticated" backend/FilmAPI tests/backend --glob "!bin/**" --glob "!obj/**"
```

2. Inventariare frontend auth/redirect:

```bash
rg -n "redirect|login|registrazione|Auth\.|route-guard|cb_access_token|cb_refresh_token|getUserRole|adminPaths|PAGE_PERMISSIONS" frontend/CineBase.Web/wwwroot --glob "!**/*.map"
```

3. Inventariare email e SMTP:

```bash
rg -n "SMTP_|IEmailService|EmailService|SendOrderTicketsAsync|FRONTEND_BASE_URL" backend docs --glob "!bin/**" --glob "!obj/**"
```

4. Verificare test esistenti:

```bash
dotnet test tests/backend/FilmAPI.Tests.csproj
```

5. Annotare eventuali open redirect residui, in particolare in:
   - `frontend/CineBase.Web/wwwroot/js/pages/login.js`
   - `frontend/CineBase.Web/wwwroot/js/auth.js`
   - `frontend/CineBase.Web/wwwroot/js/route-guard.js`

**Verifica fase**:

- elenco file impattati aggiornato;
- baseline test nota;
- rischi auth/redirect mappati prima delle modifiche.

**Checklist fase**:

- [x] Ricerca backend auth eseguita
- [x] Ricerca frontend auth/redirect eseguita
- [x] Ricerca email/SMTP eseguita
- [x] Baseline test backend eseguita (198/198 PASS)
- [x] Open redirect residui annotati (3 trovati: `auth.js:220`, `login.js:25`, `login.js:89-90`)

---

### FASE 1 - Modello dati credenziali, provider esterni e audit

**Obiettivo**: introdurre la base persistente per social login, password opzionale, token temporanei e audit.

**Attività backend**:

1. Estendere `User` con i campi della sezione 4.1.
2. Creare enum:
   - `ExternalLoginProvider`
   - `AccountActionTokenPurpose`
3. Creare model:
   - `UserExternalLogin`
   - `AccountActionToken`
   - `ExternalAuthState`
   - `ExternalAuthExchangeCode`
   - `UserSecurityAuditLog`
4. Aggiornare `FilmDbContext` con `DbSet`, indici, unique constraint e delete behavior.
5. Creare migration `AddAccountSecurityAndExternalLogins`.
6. Ispezionare migration:
   - utenti esistenti mantengono credenziali locali attive;
   - `PasswordHash` viene reso nullable senza perdere hash esistenti;
   - `NormalizedEmail` viene valorizzato da email esistenti;
   - nessuna tabella ticketing/checkout/show viene toccata impropriamente.
7. Aggiornare `DataSeeder` se necessario per valorizzare i nuovi campi sugli utenti seed.

**Verifica fase**:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
```

```bash
dotnet ef migrations script --project backend/FilmAPI/FilmAPI.csproj --startup-project backend/FilmAPI/FilmAPI.csproj
```

**Test automatici minimi**:

- migration model snapshot contiene le nuove tabelle;
- utenti seed/admin esistenti riescono ancora a fare login locale;
- `PasswordHash` nullable non rompe `AuthService.LoginAsync`.

**Checklist fase**:

- [x] `User` esteso
- [x] Model external login/token/state/audit creati
- [x] `FilmDbContext` aggiornato
- [x] Migration creata e ispezionata
- [x] Seeder aggiornato se necessario
- [x] Build backend verde

---

### FASE 2 - Infrastruttura email account e token temporanei

**Obiettivo**: creare un'infrastruttura riusabile e testabile per reset password, setup password e inviti admin.

**Attività backend**:

1. Creare DTO per token e email account dove necessario.
2. Creare `IAccountTokenService` / `AccountTokenService` con metodi:
   - `CreateTokenAsync(userId, purpose, ttl, actorUserId, context)`
   - `ValidateTokenAsync(token, purpose)`
   - `ConsumeTokenAsync(token, purpose)`
   - `RevokeActiveTokensAsync(userId, purpose)`
3. Creare `IAccountEmailService` / `AccountEmailService` con metodi:
   - `SendPasswordResetAsync(user, resetUrl)`
   - `SendSetPasswordAsync(user, setupUrl)`
   - `SendAdminInviteAsync(user, inviteUrl, role)`
   - `SendPasswordChangedAsync(user)` facoltativo ma consigliato
4. Implementare hashing token con SHA-256 o HMAC-SHA256.
5. Aggiungere helper centralizzato per costruire URL frontend da `FRONTEND_BASE_URL`.
6. Aggiungere helper centralizzato `RedirectUrlValidator` per path relativi interni.
7. Aggiungere audit service leggero, ad esempio `IUserSecurityAuditService`.
8. Registrare servizi in DI.
9. Estendere `CustomWebApplicationFactory` con fake `IAccountEmailService`.

**Verifica fase**:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
```

**Test automatici minimi**:

- token salvato hashato, non in chiaro;
- token valido prima della scadenza;
- token scaduto rifiutato;
- token già usato rifiutato;
- creazione nuovo token revoca i token attivi dello stesso scopo;
- fake email riceve URL corretto e non logga token in chiaro.

**Checklist fase**:

- [x] `AccountTokenService` implementato
- [x] `AccountEmailService` implementato
- [x] Validatore redirect interno creato
- [x] Audit service creato
- [x] Fake email test creato
- [x] Test token/email verdi

---

### FASE 3 - Backend cambio password e recupero password

**Obiettivo**: completare la gestione credenziali locali per tutti gli utenti.

**Attività backend**:

1. Estendere DTO auth, preferibilmente in `DTO/AuthDTO.cs` o file dedicato:
   - `ChangePasswordRequestDTO`
   - `ForgotPasswordRequestDTO`
   - `ResetPasswordRequestDTO`
   - `AccountSecurityDTO`
2. Estendere `IAuthService` / `AuthService` con:
   - `ChangePasswordAsync(userId, dto, deviceId)`
   - `RequestPasswordResetAsync(dto, context)`
   - `ResetPasswordAsync(dto, context)`
   - `RequestSetPasswordAsync(userId, context)`
   - `GetAccountSecurityAsync(userId)`
3. Mappare nuovi endpoint in `AuthEndpoints`.
4. Validare password lato backend:
   - minimo 8 caratteri;
   - almeno maiuscola, minuscola e numero, coerente col frontend attuale;
   - blocco password uguale alla precedente, se verificabile.
5. `POST /auth/forgot-password`:
   - risposta sempre `200 OK` con messaggio generico;
   - crea token solo se utente esiste e non è disabilitato;
   - per social-only usa purpose `SetPassword` o permette reset per creare password locale, in base alla scelta implementativa documentata.
6. `POST /auth/reset-password`:
   - valida token;
   - aggiorna `PasswordHash` con BCrypt;
   - imposta `LocalCredentialsEnabled = true`;
   - aggiorna `PasswordChangedAtUtc`;
   - incrementa `AuthVersion`;
   - revoca refresh token;
   - consuma token;
   - scrive audit.
7. `POST /auth/change-password`:
   - richiede utente autenticato;
   - richiede password attuale se `LocalCredentialsEnabled = true`;
   - rifiuta social-only e suggerisce setup password via email;
   - aggiorna hash e revoca sessioni.
8. Aggiungere rate limiting su login e forgot password.

**Verifica fase**:

```bash
dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~Password"
```

**Test automatici minimi**:

- cambio password con password attuale corretta: OK;
- cambio password con password attuale errata: `400` o `401` coerente;
- login con vecchia password dopo cambio: fallisce;
- login con nuova password: OK;
- forgot password email esistente: risposta generica + email fake inviata;
- forgot password email inesistente: stessa risposta, nessuna email;
- reset token valido: password aggiornata;
- reset token riusato: rifiutato;
- reset token scaduto: rifiutato;
- reset revoca refresh token;
- reset incrementa `AuthVersion`;
- social-only può impostare password via token;
- audit scritto per richiesta e completamento reset.

**Checklist fase**:

- [x] DTO credenziali creati
- [x] Endpoint password mappati
- [x] Cambio password implementato
- [x] Forgot/reset password implementati
- [x] Revoca sessioni implementata
- [x] Rate limiting aggiunto
- [x] Test password/reset verdi

---

### FASE 4 - Backend social login Google/Microsoft per utenti `User`

**Obiettivo**: aggiungere accesso social sicuro per utenti normali, con Google aperto agli account Google verificati e Microsoft aperto ad account personali Microsoft e account work/school Microsoft Entra ID.

**Attività backend**:

1. Aggiungere package OIDC se non già disponibili transitivamente:

```bash
dotnet add backend/FilmAPI/FilmAPI.csproj package Microsoft.IdentityModel.Protocols.OpenIdConnect
```

2. Creare DTO:
   - `ExternalProviderDTO`
   - `ExternalExchangeRequestDTO`
   - `ExternalLoginErrorDTO` se utile.
3. Creare servizi:
   - `IExternalAuthService` / `ExternalAuthService`
   - `IExternalAuthProvider`
   - `GoogleExternalAuthProvider`
   - `MicrosoftExternalAuthProvider`
4. Implementare `GET /auth/external/providers`.
5. Implementare start flow provider:
   - genera state e nonce;
   - genera PKCE code verifier/challenge;
   - salva `ExternalAuthState`;
   - valida `redirect` come path relativo;
   - redirect al provider.
6. Implementare callback provider:
   - valida state single-use;
   - scambia authorization code con token endpoint provider;
   - valida ID token con metadata OIDC;
   - per Google, valida `email_verified == true` e non applica vincoli di dominio;
   - per Microsoft, valida `iss`, `aud`, firma, `exp`, `nonce`, `tid`, `oid`/`sub`, coerenza issuer/tenant e indirizzo email-like se necessario a creazione o linking;
   - crea/collega account `User`;
   - rifiuta account esistente `PowerUser`/`Admin`;
   - crea exchange code one-time;
   - redirect a `social-login-complete.html`.
7. Implementare `POST /auth/external/exchange`:
   - consuma exchange code;
   - genera JWT e refresh token applicativi;
   - aggiorna `LastLoginAtUtc`, `LastLoginProvider`;
   - scrive audit.
8. Non salvare provider access token o refresh token.
9. Pulire state/exchange scaduti con hosted service o lazy cleanup.

**Verifica fase**:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
```

**Test automatici minimi**:

- fake Google valido `utente@gmail.com`: crea `User`;
- fake Google valido `utente@outlook.com` con account Google e `email_verified = true`: crea `User`;
- fake Google valido `utente@issgreppi.it`: crea `User`;
- fake Microsoft valido account personale `utente@outlook.com`: crea `User`;
- fake Microsoft valido account work/school `utente@issgreppi.it`: crea `User`;
- fake Microsoft valido account work/school di tenant diverso: crea `User` se il token è valido e contiene email-like utilizzabile;
- Google valido con dominio generico: accettato se `email_verified == true`;
- email Google non verificata: rifiutata;
- Microsoft con issuer non coerente con `tid`: rifiutato;
- Microsoft senza `oid` e senza `sub`: rifiutato;
- Microsoft senza `email`/`preferred_username` email-like: rifiutato per autocreazione/linking;
- Microsoft con consenso negato o policy tenant che blocca l'app: rifiutato con errore gestibile;
- account `PowerUser` esistente con stessa email: social login rifiutato;
- account `Admin` esistente con stessa email: social login rifiutato;
- account `User` locale esistente: provider collegato;
- provider già collegato: login ritorna stesso utente;
- state mancante/scaduto/riusato: rifiutato;
- exchange code riusato: rifiutato;
- redirect esterno nel parametro `redirect`: normalizzato o rifiutato;
- ruolo nel token applicativo è sempre `User` per account social creati.

**Checklist fase**:

- [x] Provider service Google creato
- [x] Provider service Microsoft creato
- [x] Start/callback/exchange implementati
- [x] Email Google verificata validata backend senza vincolo dominio
- [x] Casi Google espliciti coperti con `gmail.com`, `outlook.com` e `issgreppi.it`
- [x] Microsoft personale e work/school coperti senza filtro hard-coded su dominio/tenant
- [x] Issuer/tenant/subject Microsoft validati backend
- [x] Casi Microsoft con email assente, consenso negato e policy tenant gestiti
- [x] Ruoli elevati bloccati da social login
- [x] State/exchange single-use implementati
- [x] Test social verdi (20 test, 275/275 PASS)
- [x] Smoke test reale Google e Microsoft OK

---

### FASE 5 - Backend admin utenti: creazione, invito, elevazione e hardening ruoli

**Obiettivo**: completare la gestione sicura degli utenti privilegiati.

**Attività backend**:

1. Estendere DTO admin utenti:
   - `AdminUserListItemDTO`
   - `AdminUserPagedResultDTO`
   - `CreateAdminUserInviteDTO`
   - `AdminUserSecurityDTO`
   - `UpdateRuoloDTO` con eventuali campi di conferma/audit note.
2. Estendere `IUserAdminService` / `UserAdminService`:
   - listing paginato e filtrabile;
   - creazione invito per `PowerUser`/`Admin`;
   - invio setup password a utente esistente;
   - cambio ruolo con validazioni forti.
3. Mantenere compatibilità minima di `GET /admin/utenti` se usato da test esistenti, oppure aggiornare test e frontend in modo coordinato.
4. Regole cambio ruolo:
   - solo `AdminOnly`;
   - vietato creare/promuovere se utente disabilitato;
   - vietato promuovere social-only a `PowerUser`/`Admin`;
   - vietato degradare ultimo admin;
   - cambio a `PowerUser`/`Admin` richiede `LocalCredentialsEnabled = true`;
   - cambio ruolo incrementa `AuthVersion` e revoca refresh token;
   - social login futuro rifiutato per ruoli operativi/elevati.
5. Creazione invito:
   - admin inserisce email, nome, cognome, ruolo target;
   - email deve essere normalizzata;
   - se email già esistente, restituire `409` e suggerire promozione;
   - creare utente con ruolo target, `PasswordHash = null`, `LocalCredentialsEnabled = false`, `MustChangePassword = true` e account non utilizzabile finché non imposta password, oppure creare stato pending documentato;
   - inviare token `AdminInvite`;
   - al completamento invito, impostare password e attivare credenziali locali.
6. Scrivere audit per tutte le operazioni.

**Decisione implementativa consigliata per inviti**:

- se il modello introduce `IsDisabled`, creare l'utente invitato con `IsDisabled = true` e abilitarlo al completamento password;
- se non si introduce `IsDisabled`, bloccare login locale finché `LocalCredentialsEnabled = false` e gestire messaggio chiaro.

**Test automatici minimi**:

- admin crea invito `PowerUser`: OK + email fake;
- admin crea invito `Admin`: OK + email fake;
- power user crea invito: `403`;
- user crea invito: `403`;
- anonimo crea invito: `401`;
- invito email duplicata: `409`;
- completamento invito imposta password e consente login;
- promozione `User` locale a `PowerUser`: OK;
- promozione `User` locale a `Admin`: OK;
- promozione social-only a `PowerUser/Admin`: `409` con codice errore gestibile dal frontend;
- downgrade ultimo admin: bloccato;
- cambio ruolo revoca refresh token e incrementa `AuthVersion`;
- audit scritto.

**Checklist fase**:

- [x] DTO admin utenti estesi
- [x] Listing paginato/filtrato implementato
- [x] Invito Admin/Power implementato
- [x] Promozione controllata implementata
- [x] Social-only elevazione bloccata
- [x] Ultimo admin protetto
- [x] Audit e revoca sessioni implementati
- [x] Test admin utenti verdi

---

### FASE 6 - Frontend login, recupero password e sicurezza profilo

**Obiettivo**: esporre i nuovi flussi credenziali agli utenti finali mantenendo redirect sicuri.

**Attività frontend**:

1. Aggiornare `login.html`:
   - link `recupera-password.html`;
   - bottoni Google/Microsoft;
   - messaggi per errori social.
2. Aggiornare `js/pages/login.js`:
   - sanitizzare sempre `redirect` con helper condiviso;
   - non usare `decodeURIComponent(redirect)` verso `window.location.href` senza validazione;
   - gestire errori backend social riportati via query string.
3. Aggiornare `auth.js`:
   - helper `sanitizeRedirectPath`;
   - `startExternalLogin(provider, redirect)`;
   - metodi `forgotPassword`, `resetPassword`, `changePassword`, `requestSetPassword`;
   - rimuovere ogni redirect non validato.
4. Creare `recupera-password.html` + `js/pages/recupera-password.js`.
5. Creare `reimposta-password.html` + `js/pages/reimposta-password.js`.
6. Creare `social-login-complete.html` + `js/pages/social-login-complete.js`.
7. Aggiornare `registrazione.html` e `registrazione.js` con messaggio o bottoni social opzionali.
8. Aggiornare `profilo.html`:
   - sezione "Sicurezza account";
   - form cambio password;
   - stato provider collegati;
   - pulsante invia link setup password se social-only.
9. Aggiornare `api.js` con i metodi endpoint nuovi.
10. Aggiornare `route-guard.js` per le nuove pagine.
11. Verificare responsive mobile e desktop.

**Verifica fase**:

```bash
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
```

**Smoke manuale fase**:

- login locale continua a funzionare;
- redirect dopo login accetta solo path interni;
- recupero password mostra sempre messaggio generico;
- reset password da link consente nuovo login;
- profilo cambia password e forza nuovo login sugli altri device;
- bottoni social reindirizzano al backend start endpoint;
- `social-login-complete.html` gestisce code valido, code scaduto e code riusato.

**Esito implementazione 2026-05-10**:

- `login.html` aggiornato con link recupero password, bottoni Google/Microsoft e visualizzazione errori social da query string.
- `registrazione.html` aggiornata con bottoni social opzionali e messaggio sui provider supportati.
- `recupera-password.html`, `reimposta-password.html` e `social-login-complete.html` create con rispettivi script pagina.
- `profilo.html` aggiornato con sezione "Sicurezza account": provider collegati, cambio password per credenziali locali e invio link setup password per account social-only.
- `auth.js` contiene `sanitizeRedirectPath`, avvio login esterno e metodi per forgot/reset/change/set password; tutti i redirect login/social usano path relativi interni.
- `api.js`, `route-guard.js` e `template-loader.js` aggiornati per endpoint e pagine nuove.
- Fix runtime social reale: token response Google/Microsoft deserializzati con `JsonNamingPolicy.SnakeCaseLower`; claim provider letti da payload JWT raw dopo validazione per evitare problemi di claim mapping; Microsoft confermato con account personale e account scuola/work-school.
- Hardening SSO provider: Google usa `prompt=select_account&max_age=0`, Microsoft usa `prompt=login&max_age=0` per evitare rientro silenzioso dopo logout CineBase.
- `ExternalAuthService` passa il redirect interno validato a `social-login-complete.html`, che lo risanifica prima del redirect finale.
- Verifica automatica: `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` → 305/305 PASS, 0 FAIL, 0 SKIP; `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` → OK, 0 warning, 0 errori.

**Checklist fase**:

- [x] Login UI aggiornata
- [x] Redirect login hardenizzato
- [x] Pagine recupero/reset create
- [x] Pagina social complete creata
- [x] Profilo sicurezza account aggiornato
- [x] `api.js` aggiornato
- [x] `route-guard.js` aggiornato
- [x] Build frontend verde

---

### FASE 6.1 - Fix e miglioramenti profilo, cinema preferito e UX account

**Obiettivo**: consolidare l'esperienza utente dopo la FASE 6 correggendo i problemi emersi su profilo, recupero password, cinema preferito e navigazione verso ordini/biglietti.

**Attività frontend/backend**:

1. Rifinire il recupero password per evitare qualunque enumerazione email:
   - messaggi frontend neutrali dopo submit;
   - risposta backend non distinguibile tra email esistente e non esistente;
   - test aggiornati sul testo non enumerativo.
2. Correggere la gestione del cinema preferito:
   - aggiungere azioni esplicite "Imposta preferito" in `my-cinemas.html` e `js/pages/my-cinemas.js`;
   - chiamare `API.setCinemaPreferito(cinemaId)` invece di limitarsi ad aprire il dettaglio cinema;
   - sincronizzare `localStorage` (`cb_selected_cinema`) con il valore salvato nel profilo.
3. Riorganizzare `profilo.html` per separare le aree funzionali:
   - dati personali;
   - accesso e password;
   - preferenze e credito;
   - ordini;
   - biglietti.
4. Convertire le sezioni profilo in accordion chiusi di default con menu stile dashboard:
   - menu laterale su desktop;
   - apertura di un solo pannello alla volta;
   - stato attivo nel menu;
   - supporto deep-link via hash, ad esempio `profilo.html#tickets-section`.
5. Aggiungere paginazione client-side per ordini e biglietti, mantenendo gli endpoint backend esistenti.
6. Aggiornare la voce "Biglietti" della navbar principale e della shell admin per aprire direttamente la sezione biglietti del profilo.
7. Proteggere i binding JavaScript dinamici da registrazioni multiple degli event listener dopo il render della sezione sicurezza.

**Verifica fase**:

```bash
node --check frontend/CineBase.Web/wwwroot/js/pages/profilo.js
```

```bash
node --check frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js
```

```bash
node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js
```

```bash
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
```

```bash
dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal
```

**Esito implementazione 2026-05-10**:

- Recupero password aggiornato con messaggio neutro/non enumerativo e test `PasswordCredentialsIntegrationTests` allineati.
- `my-cinemas` ora salva realmente il cinema preferito tramite API, aggiorna lo stato locale e mostra badge/azione coerenti in lista e dettaglio.
- `profilo.html` riorganizzato come dashboard account con sezioni accordion chiuse di default.
- `profilo.js` gestisce apertura/chiusura accordion, deep-link con hash, menu attivo e paginazione locale di ordini/biglietti.
- La voce "Biglietti" della navbar principale e della shell admin punta a `profilo.html#tickets-section` e apre il pannello corretto anche se l'utente è già sulla pagina profilo.
- Verifica automatica: `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` → 305/305 PASS, 0 FAIL, 0 SKIP; `dotnet build frontend/CineBase.Web/CineBase.Web.csproj` → OK, 0 warning, 0 errori; `node --check` sugli script modificati → OK.

**Checklist fase**:

- [x] Recupero password anti-enumerazione rifinito
- [x] Cinema preferito salvato da `my-cinemas`
- [x] Profilo riorganizzato in dashboard
- [x] Sezioni profilo trasformate in accordion
- [x] Ordini e biglietti paginati lato client
- [x] Link navbar "Biglietti" collegato a `#tickets-section`
- [x] Binding JavaScript dinamici protetti da duplicazioni
- [x] Build frontend verde
- [x] Test backend verdi

---

### FASE 7 - Frontend admin gestione utenti elevati

**Obiettivo**: fornire agli admin una UI operativa per account privilegiati.

**Attività frontend**:

1. Creare `frontend/CineBase.Web/wwwroot/utenti.html`.
2. Creare `frontend/CineBase.Web/wwwroot/js/pages/utenti.js`.
3. Aggiornare `admin-shell.js`:
   - aggiungere link `Utenti` visibile solo ad `Admin`;
   - evitare che `PowerUser` veda link non utilizzabili.
4. Aggiornare `route-guard.js`:
   - `utenti.html` solo `admin`.
5. Implementare tabella utenti:
   - ricerca;
   - filtro ruolo;
   - paginazione;
   - badge provider social;
   - badge password locale presente/assente;
   - badge ruolo.
6. Implementare modale invito:
   - email;
   - nome;
   - cognome;
   - ruolo `PowerUser` o `Admin`;
   - conferma prima dell'invio.
7. Implementare azioni riga:
   - cambia ruolo;
   - invia link setup password;
   - visualizza stato sicurezza.
8. Gestire errori specifici:
   - ultimo admin;
   - utente social-only non promuovibile;
   - email duplicata;
   - permessi insufficienti;
   - token invito già generato.

**Verifica fase**:

```bash
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
```

**Smoke manuale fase**:

- Admin vede `utenti.html` e link sidebar;
- PowerUser non vede link e viene rediretto se apre URL diretto;
- Admin crea invito PowerUser;
- Admin crea invito Admin;
- Admin promuove utente locale;
- Admin riceve blocco chiaro su utente social-only;
- Admin non può degradare ultimo admin.

**Checklist fase**:

- [x] `utenti.html` creato
- [x] `utenti.js` creato
- [x] Sidebar admin aggiornata
- [x] Route guard aggiornata
- [x] Listing utenti operativo
- [x] Invito Admin/Power operativo
- [x] Promozione/degradazione UI operativa
- [x] Build frontend verde

---

### FASE 7.1 - GDPR: cancellazione account, portabilità dati e anonimizzazione

**Obiettivo**: rendere CineBase conforme agli articoli 15, 17, 18 e 20 del GDPR consentendo all'utente di esportare i propri dati, cancellare il proprio account e all'admin di gestire account con anonimizzazione selettiva per le transazioni soggette a obblighi fiscali e contabili.

**Analisi preliminare del modello dati — comportamento FK su cancellazione User**:

| Entità | FK | DeleteBehavior | Comportamento | Azione richiesta |
| --- | --- | --- | --- | --- |
| `RefreshToken` | `UserId` | **Cascade** | Cancellazione automatica | Nessuna |
| `UserExternalLogin` | `UserId` | **Cascade** | Cancellazione automatica | Nessuna |
| `AccountActionToken` | `UserId` | **Cascade** | Cancellazione automatica | Nessuna |
| `ExternalAuthExchangeCode` | `UserId` | **Cascade** | Cancellazione automatica | Nessuna |
| `AccountActionToken` | `CreatedByUserId` | **Restrict** | Blocca cancellazione | Impostare a NULL prima della cancellazione |
| `Ordine` | `UserId` | **Restrict** | Blocca cancellazione | **Anonimizzare**: mantenere riga, userId → placeholder |
| `Biglietto` | `UserId` | **Restrict** | Blocca cancellazione | **Anonimizzare**: mantenere riga, userId → placeholder |
| `Biglietto` | `ValidatoDaUserId` | **Restrict** | Blocca cancellazione | Impostare a NULL prima della cancellazione |
| `MovimentoCredito` | `UserId` | **Restrict** | Blocca cancellazione | **Anonimizzare**: mantenere riga, userId → placeholder |
| `MovimentoCredito` | `OperatoreUserId` | **Restrict** | Blocca cancellazione | Impostare a NULL prima della cancellazione |
| `ShowPostoStato` | `UserId` | **Restrict** | Blocca cancellazione | Eliminare righe (hold temporanei) |
| `UserSecurityAuditLog` | `UserId` | **SetNull** | Anonimizzazione automatica | Nessuna (già SetNull) |
| `UserSecurityAuditLog` | `ActorUserId` | **SetNull** | Anonimizzazione automatica | Nessuna (già SetNull) |
| `UserCinemaAssignment` | `UserId` | **Cascade/Restrict secondo FASE 7.2** | Staff assignment operativo | Disattivare/revocare assegnazioni prima o durante anonimizzazione |
| `UserCinemaAssignment` | `CreatedBy/UpdatedBy/RevokedByUserId` | **SetNull/Restrict secondo FASE 7.2** | Storico actor admin | Impostare a NULL o gestire coerentemente con FK scelte |
| `User.CinemaPreferitoId` | → `Cinema` | **SetNull** (lato Cinema) | Nessun blocco | Nessuna (FK uscente, non entrante) |

**Conseguenza architetturale**: NON si può fare `DELETE User` diretto perché le entità con `Restrict` (Ordini, Biglietti, MovimentiCredito) bloccano il DB. La strategia corretta è:

1. **Anonimizzare** i dati personali dell'utente (email, nome, cognome, telefono, password hash) sostituendoli con placeholder (`deleted_XXXX@anonymous.invalid`, `Utente`, `Anonimo`, etc.)
2. **Rilasciare** gli hold temporanei (`ShowPostoStato`)
3. **Annullare** i FK che bloccano (`CreatedByUserId`, `ValidatoDaUserId`, `OperatoreUserId`)
4. **Conservare** Ordini, Biglietti e MovimentiCredito con userId intatto (il record User esiste ancora, ma anonimizzato)
5. Le entità Cascade vengono gestite automaticamente dal DB

**Domanda architetturale: quale approccio per ordini/biglietti/credito?** Due strade possibili:

| Approccio | Pro | Contro | Decisione |
| --- | --- | --- | --- |
| **A — User row mantenuta anonimizzata** | Ordini/biglietti/credito restano collegati a un userId valido (tutti i JOIN funzionano); nessuna migration; semplice | Una riga "fantasma" resta nella tabella Users | **Consigliato e adottato** |
| **B — Delete reale + migration FK nullable** | Nessuna riga residua in Users | Richiede migration per rendere nullable `Ordine.UserId`, `Biglietto.UserId`, `MovimentoCredito.UserId`; impatta tutte le query esistenti; rischioso | **Scartato per questa iterazione** |

**Vincoli di cancellazione per ruolo**:

| Ruolo utente da cancellare | Auto-cancellazione | Cancellazione da Admin |
| --- | --- | --- |
| `User` | **Consentita**, con doppia conferma email | **Consentita** |
| `CinemaStaff` | **Consentita**, con doppia conferma email; assegnazioni operative revocate | **Consentita**; assegnazioni operative revocate |
| `PowerUser` | **Consentita**, con doppia conferma email | **Consentita** |
| `Admin` | **Consentita**, con doppia conferma email | **Bloccata se ultimo admin**; consentita altrimenti |
| Qualsiasi ruolo con transazioni attive | **Consentita** (dati anonimizzati, transazioni conservate) | **Consentita** (idem) |

**Regola anti-abuso per admin**: un admin non può cancellare un altro admin se quest'ultimo è l'unico admin rimasto.

---

### 7.1.1 — Backend: servizio cancellazione e anonimizzazione

**Nuovo servizio**: `IAccountDeletionService` / `AccountDeletionService`

```text
IAccountDeletionService
  Task<UserDataExportDTO> ExportUserDataAsync(int userId)
  Task RequestDeletionAsync(int userId, TokenCreationContext context)
  Task ConfirmDeletionAsync(string token, TokenCreationContext context)
  Task AdminDeleteUserAsync(int userId, int requestingUserId, TokenCreationContext context)
  Task AdminToggleDisableAsync(int userId, int requestingUserId)
  Task AdminAnonymizeUserAsync(int userId, int requestingUserId)
```

**Flusso auto-cancellazione utente**:

1. Utente autenticato chiama `POST /auth/me/delete/request`.
2. Backend crea token `AccountActionTokenPurpose.DeleteAccount` (nuovo valore enum), TTL 60 minuti.
3. Backend invia email di conferma con link `conferma-cancellazione.html?token=...`.
4. Utente clicca il link (o visita la pagina e conferma).
5. Frontend chiama `POST /auth/me/delete/confirm` con il token.
6. Backend consuma il token, esegue l'anonimizzazione, revoca tutte le sessioni e risponde `200`.
7. L'utente viene disconnesso. Qualsiasi tentativo di login con la vecchia email fallisce.

**Flusso cancellazione da admin**:

1. Admin autenticato chiama `DELETE /admin/utenti/{id}`.
2. Backend verifica: l'admin non cancella sé stesso se è ultimo admin; il target non è admin se l'operazione lascerebbe zero admin.
3. Backend verifica che l'admin abbia il ruolo `Admin`.
4. Backend esegue anonimizzazione immediata (senza conferma email del target — l'admin agisce come titolare del trattamento).
5. Audit `AdminDeletedUser` con actorUserId = admin, userId = target.
6. Risposta `200` con conferma.

**Algoritmo di anonimizzazione** (`AnonymizeUserAsync`):

1. Carica User con tutte le navigation property rilevanti.
2. Rilascia `ShowPostoStato` dove `UserId == userId` (DELETE).
3. Annulla `AccountActionToken.CreatedByUserId` dove `CreatedByUserId == userId` (SET NULL).
4. Annulla `Biglietto.ValidatoDaUserId` dove `ValidatoDaUserId == userId` (SET NULL).
5. Annulla `MovimentoCredito.OperatoreUserId` dove `OperatoreUserId == userId` (SET NULL).
6. Se esistono `UserCinemaAssignment`, revoca/disattiva le assegnazioni operative attive.
7. Revoca tutti i `RefreshToken` attivi.
8. Sostituisce dati personali:
   - `Email` → `deleted_{userId}@anonymous.invalid`
   - `NormalizedEmail` → `DELETED_{userId}@ANONYMOUS.INVALID`
   - `Nome` → `Utente`
   - `Cognome` → `Anonimo`
   - `Telefono` → `null`
   - `PasswordHash` → `null`
   - `LocalCredentialsEnabled` → `false`
   - `IsDisabled` → `true`
   - `AuthVersion` → incrementato
   - `AnonymizedAtUtc` → `DateTime.UtcNow` (nuovo campo)
9. Audit `AccountAnonymized`.
10. Salva modifiche.

**Nuovo campo su `User`**:

```text
AnonymizedAtUtc datetime?
```
Indica quando l'account è stato anonimizzato. Se valorizzato, tutti i login sono bloccati a prescindere da `IsDisabled`.

**Nuovo valore enum `AccountActionTokenPurpose`**:

```text
DeleteAccount = 3
```

---

### 7.1.2 — Backend: esportazione portabilità dati (GDPR art. 20)

**Nuovo DTO**: `UserDataExportDTO`

```text
UserDataExportDTO
  Profile: UserProfileDTO (email, nome, cognome, telefono, dataRegistrazione, ruolo)
  Security: AccountSecurityDTO (provider, ultimo login, auth version)
  Ordini: List<OrdineSummaryDTO>
  Biglietti: List<BigliettoSummaryDTO>
  Credito: List<MovimentoCreditoExportDTO>
  ExternalLogins: List<ExternalLoginInfoDTO>
  CinemaStaffAssignments: List<CinemaStaffAssignmentDTO>
  RichiestoIl: DateTime
  Formato: "JSON" / "CSV"
```

**Nuovo endpoint**: `POST /auth/me/export` [Authenticated]

- Restituisce JSON strutturato con TUTTI i dati personali dell'utente.
- Non richiede token di conferma (l'utente è già autenticato).
- Audit `UserDataExported`.

**Nuovo endpoint admin**: `POST /admin/utenti/{id}/export` [AdminOnly]

- Stesso comportamento, accessibile solo da Admin.
- Audit con `actorUserId`.

---

### 7.1.3 — Backend: toggle IsDisabled (GDPR art. 18 — limitazione)

**Nuovo endpoint**: `POST /admin/utenti/{id}/disable` e `POST /admin/utenti/{id}/enable` [AdminOnly]

- Abilita/disabilita l'account.
- Se l'utente è anonimizzato (`AnonymizedAtUtc != null`), restituire errore.
- Se si disabilita l'ultimo admin, restituire errore.
- Audit `AccountDisabled` / `AccountEnabled`.
- Disabilitare revoca refresh token; riabilitare non li ripristina.

---

### 7.1.4 — Backend: nuovi endpoint riepilogativi

| Endpoint | Auth | Scopo |
| --- | --- | --- |
| `POST /auth/me/export` | `Authenticated` | Esporta tutti i dati personali in JSON |
| `POST /auth/me/delete/request` | `Authenticated` | Richiede cancellazione account (invia email conferma) |
| `POST /auth/me/delete/confirm` | `Anonymous` | Conferma cancellazione con token email |
| `DELETE /admin/utenti/{id}` | `AdminOnly` | Cancella/anomizza utente (admin) |
| `POST /admin/utenti/{id}/export` | `AdminOnly` | Esporta dati personali utente |
| `POST /admin/utenti/{id}/disable` | `AdminOnly` | Disabilita account |
| `POST /admin/utenti/{id}/enable` | `AdminOnly` | Riabilita account |

---

### 7.1.5 — Modifiche a `AuthService.LoginAsync`

Estendere `LoginAsync` per bloccare login su account anonimizzati:

```csharp
if (user.AnonymizedAtUtc is not null)
    throw new UnauthorizedAccessException("Credenziali non valide");
```

---

### 7.1.6 — Modifiche a `IAccountEmailService` / `AccountEmailService`

Aggiungere metodo:

```csharp
Task<EmailSendResult> SendAccountDeletionConfirmationAsync(string toEmail, string toName, string confirmationUrl)
```

Template email: conferma cancellazione con link monouso, warning su irreversibilità, riferimento a obblighi fiscali per conservazione transazioni.

---

### 7.1.7 — Frontend: sezione "Privacy e dati" nel profilo

Aggiungere a `profilo.html` nella sezione "Sicurezza account":

- **Pulsante "Esporta i miei dati"**: chiama `POST /auth/me/export`, scarica JSON.
- **Pulsante "Cancella il mio account"**: apre modale di conferma con:
  - Warning: "La cancellazione è irreversibile. I dati delle transazioni (ordini, biglietti, credito) saranno conservati in forma anonima per obblighi fiscali (10 anni)."
  - Campo: "Scrivi CANCELLA per confermare" (anti-click accidentale).
  - Bottone "Richiedi cancellazione" che chiama `POST /auth/me/delete/request`.
  - Messaggio: "Abbiamo inviato un'email di conferma. Clicca il link per completare la cancellazione."

---

### 7.1.8 — Frontend: pagina `conferma-cancellazione.html`

Nuova pagina pubblica che:
- Legge `?token=` dalla query string.
- Chiama `POST /auth/me/delete/confirm` con il token.
- Mostra esito: successo ("Account cancellato. Grazie per aver usato CineBase.") o errore ("Token non valido, scaduto o già utilizzato.").
- In caso di successo, cancella token da localStorage e reindirizza a `index.html`.

---

### 7.1.9 — Frontend: azioni admin in `utenti.html`

Aggiungere alla tabella utenti in `utenti.html`:

- **Colonna "Stato"**: badge `Attivo` (verde), `Disabilitato` (grigio), `Anonimizzato` (rosso).
- **Azione "Disabilita/Riabilita"**: toggle con conferma.
- **Azione "Esporta dati"**: scarica JSON dei dati dell'utente.
- **Azione "Cancella utente"**: modale di conferma con:
  - Warning: "Stai per anonimizzare tutti i dati personali di questo utente. Ordini e biglietti saranno conservati in forma anonima. Operazione irreversibile."
  - Campo: "Scrivi il nome utente per confermare."
  - Bottone "Cancella utente" che chiama `DELETE /admin/utenti/{id}`.
- **Blocco UI**: se l'utente target è l'ultimo admin, il pulsante "Cancella" è disabilitato con tooltip "Non puoi cancellare l'ultimo admin".
- **Blocco UI**: se l'utente target è già anonimizzato, tutte le azioni tranne "Esporta dati" sono disabilitate.

---

### 7.1.10 — Variabili environment

```env
# GDPR / Account deletion
ACCOUNT_DELETION_TOKEN_TTL_MINUTES=60
```

---

### 7.1.11 — Test automatici minimi

**Backend** (`tests/backend/Integration/AccountDeletionIntegrationTests.cs`):

- AD1: Export dati utente con ordini e biglietti → OK
- AD2: Export dati utente senza transazioni → OK vuoto
- AD3: Richiesta cancellazione invia email con token
- AD4: Conferma cancellazione con token valido → account anonimizzato
- AD5: Conferma cancellazione con token scaduto → rifiutato
- AD6: Conferma cancellazione con token riusato → rifiutato
- AD7: Login dopo anonimizzazione → rifiutato
- AD8: Admin cancella utente → anonimizzazione immediata
- AD9: Admin non può cancellare ultimo admin
- AD10: Admin non può cancellare admin se rimarrebbe zero admin
- AD11: Toggle IsDisabled → OK
- AD12: Toggle IsDisabled ultimo admin → bloccato
- AD13: Toggle IsDisabled utente anonimizzato → bloccato
- AD14: Anonimizzazione preserva ordini e biglietti (userId intatto)
- AD15: Anonimizzazione cancella refresh token
- AD16: Anonimizzazione cancella show posti stato
- AD17: PowerUser non può accedere a endpoint admin cancellazione
- AD18: User non può accedere a endpoint admin cancellazione
- AD19: Audit scritto per cancellazione e export
- AD20: cancellazione/anomizzazione `CinemaStaff` revoca assegnazioni operative attive
- AD21: export dati `CinemaStaff` include assegnazioni cinema/capability

**Frontend** (manuale/smoke):
- Profilo: pulsante esporta dati scarica JSON
- Profilo: flusso cancellazione con modale e link email
- `conferma-cancellazione.html`: token valido mostra successo
- `conferma-cancellazione.html`: token invalido mostra errore
- `utenti.html`: admin vede colonna stato e azioni
- `utenti.html`: admin cancella utente con modale
- `utenti.html`: admin non può cancellare ultimo admin (pulsante disabilitato)

---

### 7.1.12 — Nuovi file previsti

**Backend**:
- `Services/IAccountDeletionService.cs`
- `Services/AccountDeletionService.cs`
- `DTO/UserDataExportDTO.cs`
- `Model/AccountActionTokenPurpose.cs` (modifica: aggiungere `DeleteAccount = 3`)
- `Model/User.cs` (modifica: aggiungere `AnonymizedAtUtc`)
- `Services/AuthService.cs` (modifica: bloccare login account anonimizzati)
- `Services/IAccountEmailService.cs` (modifica: `SendAccountDeletionConfirmationAsync`)
- `Services/AccountEmailService.cs` (modifica)
- `Endpoints/AuthEndpoints.cs` (modifica: nuovi endpoint `/auth/me/...`)
- `Endpoints/AdminUtentiEndpoints.cs` (modifica: nuovi endpoint disable/enable/delete/export)
- `Data/FilmDbContext.cs` (modifica: nuovo campo User)
- `Migrations/..._AddAccountDeletionFields.cs` (nuova migration)

**Test**:
- `tests/backend/Integration/AccountDeletionIntegrationTests.cs`
- `tests/backend/Integration/CustomWebApplicationFactory.cs` (modifica: helper per utenti anonimizzati)

**Frontend**:
- `frontend/CineBase.Web/wwwroot/conferma-cancellazione.html`
- `frontend/CineBase.Web/wwwroot/js/pages/conferma-cancellazione.js`
- `frontend/CineBase.Web/wwwroot/profilo.html` (modifica: sezione privacy)
- `frontend/CineBase.Web/wwwroot/js/pages/profilo.js` (modifica)
- `frontend/CineBase.Web/wwwroot/utenti.html` (modifica: azioni admin)
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js` (modifica)
- `frontend/CineBase.Web/wwwroot/js/api.js` (modifica: nuovi metodi)
- `frontend/CineBase.Web/wwwroot/js/route-guard.js` (modifica: nuova pagina)

---

### 7.1.13 — Criteri di accettazione specifici

1. Utente autenticato può esportare tutti i suoi dati personali in JSON.
2. Utente autenticato può richiedere la cancellazione del proprio account.
3. La cancellazione richiede doppia conferma via email (link con token temporaneo single-use).
4. Dopo la cancellazione, i dati personali sono anonimizzati (email → placeholder, nome/cognome → "Utente Anonimo", password hash → null).
5. Dopo la cancellazione, ordini, biglietti e movimenti credito sono conservati con userId intatto ma dati personali non più recuperabili.
6. Dopo la cancellazione, il login con le vecchie credenziali è impossibile.
7. Admin può cancellare/anomizzare un account utente senza conferma email del target.
8. Admin non può cancellare l'ultimo admin.
9. Admin non può cancellare un admin se rimarrebbe zero admin.
10. Admin può disabilitare/riabilitare account.
11. Admin non può disabilitare l'ultimo admin.
12. Admin può esportare i dati personali di qualsiasi utente.
13. Ogni operazione di cancellazione, export, disable/enable produce audit log.
14. Utenti anonimizzati non possono effettuare login né social login.
15. Utenti `CinemaStaff` anonimizzati o disabilitati non mantengono assegnazioni operative attive.
16. Build backend e frontend verdi.
17. Test automatici backend specifici tutti verdi.
18. `backend/.env.example` aggiornato.

---

### 7.1.14 — Stima effort

| Attività | Tempo stimato |
| --- | --- |
| Enum `DeleteAccount`, campo `AnonymizedAtUtc`, migration | 30-45 min |
| `AccountDeletionService` (anonimizzazione, export, cancellazione) | 90-150 min |
| Nuovi endpoint auth/admin (7 endpoint) | 60-90 min |
| Modifiche `AuthService` (blocco login anonimizzati) | 15-30 min |
| Estensione `AccountEmailService` (email conferma cancellazione) | 30-45 min |
| Frontend profilo (export, cancellazione) | 60-90 min |
| Frontend `conferma-cancellazione.html` | 30-45 min |
| Frontend `utenti.html` (azioni admin GDPR) | 60-90 min |
| Test backend (19 test) | 90-120 min |
| Smoke test e verifica manuale | 30-60 min |
| Documentazione e `.env.example` | 15-30 min |
| **Totale realistico** | **1-1.5 giornate tecniche** |

---

### 7.1.15 — Checklist fase

- [x] Enum `DeleteAccount` aggiunto a `AccountActionTokenPurpose`
- [x] Campo `AnonymizedAtUtc` aggiunto a `User` + migration
- [x] `AccountDeletionService` implementato
- [x] Endpoint cancellazione/export/toggle mappati
- [x] `AuthService` blocca login account anonimizzati
- [x] Email conferma cancellazione implementata
- [x] Frontend profilo: export dati e richiesta cancellazione
- [x] Frontend `conferma-cancellazione.html` creato
- [x] Frontend `utenti.html`: azioni admin GDPR
- [x] `api.js`, `route-guard.js` aggiornati
- [x] Test backend account deletion verdi (22 test)
- [x] Build backend verde
- [x] Build frontend verde
- [x] `.env.example` aggiornato
- [x] `ExternalAuthService` hardening (check `AnonymizedAtUtc` su `existingLogin`)
- [x] `AnonymizeUserInternalAsync` elimina fisicamente `UserExternalLogin`
- [x] `showConfirm` usa `innerHTML` per supportare HTML nei modali
- [x] Smoke test ri-registrazione Microsoft post-cancellazione OK

---

### FASE 7.2 - CinemaStaff scoped per cinema e permessi operativi

**Obiettivo**: introdurre un profilo operativo per i dipendenti CineBase che consenta di lavorare solo sui cinema assegnati, senza concedere i privilegi globali di `PowerUser` e senza esporre funzioni amministrative.

Questa fase nasce da una distinzione funzionale importante:

- `User` è cliente finale.
- `CinemaStaff` è personale operativo locale, vincolato a uno o più cinema e a capability esplicite.
- `PowerUser` è backoffice globale non amministrativo.
- `Admin` è amministratore globale con gestione utenti, ruoli, assegnazioni e cinema.

**Decisione vincolante**: `CinemaStaff` non è un `PowerUser` con link nascosti. Deve avere enforcement backend su ogni operazione sensibile.

---

### 7.2.1 — Analisi delle superfici attuali da correggere

| Area | Stato attuale | Rischio | Correzione richiesta |
| --- | --- | --- | --- |
| Validazione biglietti | `/admin/tickets/validate` è `PowerUserOrAdmin`; lookup per codice non richiede scope cinema backend | Un operatore ammesso potrebbe vedere o validare ticket di qualunque cinema se conosce il codice o manipola `CinemaId` | Ammettere `CinemaStaff`, ma richiedere `CanValidateTickets` sul cinema e verificare ticket-cinema lato backend |
| Ricarica credito | `/admin/credito` è `PowerUserOrAdmin`; ricerca utenti e storico sono globali | Un dipendente locale avrebbe visibilità e potere economico troppo ampi | Ammettere `CinemaStaff` solo con `CanTopUpCredit`, `CinemaId` obbligatorio e storico filtrato |
| Gestione show | `POST/PUT/DELETE /shows` sono `PowerUserOrAdmin` globali | Un dipendente potrebbe creare/modificare show in cinema non propri | Ammettere `CinemaStaff` solo con `CanManageShows` sul cinema effettivo dello show |
| Sale/layout | `sale.html` e endpoint sale sono `PowerUserOrAdmin` | Layout posti e sale sono configurazione strutturale, non attività base di staff | Lasciare `PowerUserOrAdmin`; `CinemaStaff` può solo leggere sale pubbliche necessarie agli show |
| Catalogo film/registi/categorie/media | Endpoint globali `PowerUserOrAdmin` | Catalogo condiviso da tutta la piattaforma | Escludere `CinemaStaff` |
| Cinema CRUD | Backend già `AdminOnly`; frontend oggi va ricontrollato | Creare/modificare cinema è amministrazione piattaforma | Restare `AdminOnly` |
| Gestione utenti | `utenti.html` e `/admin/utenti` sono `AdminOnly` | Escalation ruoli/assegnazioni | Restare `AdminOnly`, estendendo la pagina per assegnazioni staff |
| Social login | blocca già `PowerUser/Admin` | `CinemaStaff` sarebbe privilegiato ma potrebbe entrare via provider pubblico | Estendere blocco social anche a `CinemaStaff` |
| GDPR deletion | anonimizza utente e resetta FK operative | Assegnazioni staff potrebbero restare attive su utente anonimizzato/disabilitato | Revocare o disattivare assegnazioni in anonimizzazione e disabilitazione |

---

### 7.2.2 — Backend: modello dati e migration

**Modifiche obbligatorie**:

1. Estendere `UserRole` senza rinumerare valori esistenti:

```csharp
public enum UserRole
{
    User = 0,
    PowerUser = 1,
    Admin = 2,
    CinemaStaff = 3
}
```

2. Creare model `UserCinemaAssignment` come descritto nella sezione 4.7.

3. Aggiornare `User`:

```csharp
public List<UserCinemaAssignment> CinemaAssignments { get; set; } = new();
```

4. Aggiornare `Cinema` se utile:

```csharp
public List<UserCinemaAssignment> StaffAssignments { get; set; } = new();
```

5. Aggiornare `FilmDbContext`:

- `DbSet<UserCinemaAssignment>`;
- unique index `(UserId, CinemaId)`;
- indici `(UserId, IsActive)`, `(CinemaId, IsActive)`;
- vincoli FK e delete behavior documentati nella migration.

6. Creare migration consigliata:

```text
AddCinemaStaffAssignments
```

7. Ispezionare migration verificando:

- nessun cambio ai valori esistenti `UserRole` in DB;
- nessuna modifica distruttiva a utenti esistenti;
- nessun impatto su ordini, biglietti, credito e show esistenti;
- tabella `UserCinemaAssignments` creata con unique constraint e indici.

8. Aggiornare `DataSeeder` solo se utile per sviluppo locale:

- creare un utente `CinemaStaff` demo con password locale;
- assegnarlo a 1-2 cinema seed con capability differenziate;
- non rendere obbligatorio il seed se complica test esistenti.

**Nota delicata**: non convertire automaticamente utenti `PowerUser` esistenti a `CinemaStaff`. La fase introduce il nuovo ruolo, ma la classificazione di account reali deve essere decisione amministrativa esplicita.

---

### 7.2.3 — Backend: policy, helper e servizio autorizzazione cinema

**Policy consigliate in `Program.cs`**:

```csharp
options.AddPolicy("CinemaStaffOrPowerUserOrAdmin", policy =>
    policy.RequireAssertion(context => HasAnyRole(context, "CinemaStaff", "PowerUser", "Admin")));

options.AddPolicy("GlobalBackoffice", policy =>
    policy.RequireAssertion(context => HasAnyRole(context, "PowerUser", "Admin")));
```

`PowerUserOrAdmin` può restare per compatibilità, ma non deve essere riutilizzata per endpoint che ora ammettono `CinemaStaff`.

**Servizio obbligatorio**: `ICinemaAccessService` / `CinemaAccessService`.

Responsabilità:

- leggere ruolo corrente e userId;
- trattare `PowerUser` e `Admin` come globali;
- trattare `CinemaStaff` come autorizzato solo se esiste assegnazione attiva sul cinema con la capability richiesta;
- rifiutare `User`, anonimo, account disabilitati o anonimizzati;
- fornire lista cinema operativi per la UI;
- centralizzare messaggi/exception per evitare controlli duplicati nei servizi.

Metodi consigliati:

```text
Task<IReadOnlyList<OperationalCinemaDTO>> GetOperationalCinemasAsync(int userId, UserRole role)
Task<bool> CanValidateTicketsAsync(int userId, UserRole role, int cinemaId)
Task<bool> CanTopUpCreditAsync(int userId, UserRole role, int cinemaId)
Task<bool> CanManageShowsAsync(int userId, UserRole role, int cinemaId)
Task EnsureCanValidateTicketsAsync(int userId, UserRole role, int cinemaId)
Task EnsureCanTopUpCreditAsync(int userId, UserRole role, int cinemaId)
Task EnsureCanManageShowsAsync(int userId, UserRole role, int cinemaId)
```

Eccezioni consigliate:

- `UnauthorizedAccessException` o errore applicativo mappato a `403` per permesso mancante;
- `ArgumentException` mappato a `400` per `CinemaId` invalido;
- `KeyNotFoundException` mappato a `404` solo quando la risorsa non esiste, non quando esiste ma fuori scope.

Regola anti information disclosure:

- Se una risorsa esiste ma il `CinemaStaff` non è autorizzato, preferire `403` con messaggio generico oppure `404` coerente per non confermare l'esistenza. Scegliere una strategia e testarla.
- Per validazione ticket, messaggi troppo specifici possono aiutare l'operatore ma anche rivelare dati. Per `CinemaStaff`, evitare di mostrare dettagli del ticket finché il cinema non è autorizzato.

---

### 7.2.4 — Backend: estensione admin utenti e assegnazioni staff

Estendere `UserAdminService` e DTO esistenti.

**DTO da aggiornare/creare**:

- `AdminUserListItemDTO`: aggiungere ruolo `CinemaStaff`, `StaffAssignmentsCount`, `StaffAssignedCinemaNames` sintetico.
- `AdminUserSecurityDTO`: includere assegnazioni staff attive/revocate.
- `CreateAdminUserInviteDTO`: consentire `Ruolo = CinemaStaff` e lista assegnazioni iniziali opzionale/obbligatoria secondo decisione UI.
- `UpdateRuoloDTO`: consentire cambio a/da `CinemaStaff`.
- `CinemaStaffAssignmentDTO`, `CinemaStaffAssignmentsUpdateDTO`.

**Endpoint admin da aggiungere**:

```text
GET /admin/utenti/{id}/cinema-assignments
PUT /admin/utenti/{id}/cinema-assignments
```

**Regole creazione/invito `CinemaStaff`**:

- Solo `AdminOnly`.
- Email duplicata → `409` come inviti esistenti.
- Account creato come `IsDisabled = true`, `LocalCredentialsEnabled = false`, `MustChangePassword = true`, coerente con inviti PowerUser/Admin.
- Completamento invito via token `AdminInvite` abilita account.
- Social-only non può essere promosso a `CinemaStaff` finché non imposta password locale.
- L'invito `CinemaStaff` deve includere obbligatoriamente almeno una assegnazione attiva con almeno una capability.
- Se il payload non contiene almeno una assegnazione attiva valida, il backend deve rifiutare la richiesta con `400` o `409` coerente.

**Regole modifica ruolo**:

- `User -> CinemaStaff`: richiede `LocalCredentialsEnabled = true`, `IsDisabled = false`, almeno una assegnazione valida o assegnazione contestuale.
- `CinemaStaff -> User`: revocare o disattivare tutte le assegnazioni staff.
- `CinemaStaff -> PowerUser/Admin`: le assegnazioni possono restare come storico ma non devono limitare il ruolo globale; documentare se vengono revocate o ignorate.
- `PowerUser/Admin -> CinemaStaff`: rimuove privilegi globali; richiede assegnazioni staff valide.
- Ogni cambio ruolo incrementa `AuthVersion`, revoca refresh token e audit `RoleChanged`.

**Regole modifica assegnazioni**:

- Solo `AdminOnly`.
- Cinema deve esistere.
- Non permettere duplicati nella lista inviata.
- Non salvare assegnazione con tutte le capability false, salvo se `IsActive = false` e usata come storico.
- Se l'utente target ha ruolo `CinemaStaff`, il payload finale deve contenere almeno una assegnazione attiva valida; in caso contrario, rifiutare l'update.
- Aggiornare righe esistenti invece di eliminarle quando possibile, per mantenere storico audit.
- Se una assegnazione viene rimossa dalla UI, impostare `IsActive = false`, `RevokedAtUtc`, `RevokedByUserId` invece di cancellare fisicamente.
- Incrementare `AuthVersion` dell'utente target e revocare refresh token.
- Audit `CinemaStaffAssignmentCreated`, `CinemaStaffAssignmentUpdated`, `CinemaStaffAssignmentRevoked` con metadata JSON: cinemaId, capability prima/dopo, actor.

---

### 7.2.5 — Backend: validazione biglietti scoped

File coinvolti:

- `Endpoints/ValidazioneBigliettiEndpoints.cs`
- `Services/ValidazioneBigliettoService.cs`
- `Services/BigliettoService.cs` se il lookup resta centralizzato lì
- `DTO/BigliettoDTO.cs`

Modifiche richieste:

1. Cambiare authorization group da `PowerUserOrAdmin` a `CinemaStaffOrPowerUserOrAdmin`.
2. Modificare lookup per richiedere `cinemaId` almeno per `CinemaStaff`:

```text
GET /admin/tickets/validate/{code}?cinemaId=123
```

3. Prima di restituire dettagli ticket, verificare:

- operatore autenticato valido;
- cinema richiesto valido;
- operatore ha `CanValidateTickets` su quel cinema;
- ticket appartiene a quel cinema.

4. In `POST /admin/tickets/validate`, prima di validare:

- normalizzare codice;
- verificare `dto.CinemaId`;
- chiamare `EnsureCanValidateTicketsAsync`;
- poi verificare che il ticket appartenga al cinema richiesto.

5. Scrivere audit operativo facoltativo ma consigliato:

- successo: `CinemaStaffOperationalAction` con action `TicketValidated`;
- rifiuto scope: `CinemaStaffAccessDenied`.

Test minimi:

- staff con `CanValidateTickets` valida biglietto del proprio cinema: OK;
- staff senza capability su quel cinema: `403`;
- staff assegnato a cinema A tenta ticket cinema B: `403` o `409` coerente, ma non deve validare;
- staff con solo `CanTopUpCredit` non valida ticket: `403`;
- PowerUser/Admin validano qualunque cinema come prima;
- User/anonimo bloccati;
- lookup senza `cinemaId` per staff bloccato;
- lookup ticket altro cinema non espone dettagli a staff non autorizzato.

---

### 7.2.6 — Backend: credito scoped

File coinvolti:

- `Endpoints/CreditoEndpoints.cs`
- `Services/CreditoService.cs`
- `DTO/CreditoDTO.cs`

Modifiche richieste:

1. Cambiare group `/admin/credito` da `PowerUserOrAdmin` a `CinemaStaffOrPowerUserOrAdmin`.
2. `POST /admin/credito/ricariche`:

- per `CinemaStaff`, `dto.CinemaId` deve essere obbligatorio;
- verificare `CanTopUpCredit` su `dto.CinemaId`;
- importo deve restare positivo;
- movimento credito deve salvare `OperatoreUserId` e `CinemaId`;
- audit operativo consigliato.

3. `GET /admin/credito/ricariche`:

- per `CinemaStaff`, filtrare sempre per cinema assegnati con `CanTopUpCredit`;
- se viene passato `cinemaId`, verificare che sia autorizzato;
- se non viene passato `cinemaId`, restituire solo movimenti dei cinema autorizzati, non globale;
- PowerUser/Admin mantengono vista globale o filtro opzionale.

4. `GET /admin/credito/users?email=`:

- per `CinemaStaff`, richiedere query email non vuota;
- preferire almeno 3 caratteri o formato email completo;
- non restituire listing globale degli utenti;
- restituire solo campi minimi necessari alla ricarica: id, email, nome, cognome, saldo;
- PowerUser/Admin possono mantenere comportamento esistente se necessario.

Test minimi:

- staff con `CanTopUpCredit` ricarica utente su cinema assegnato: OK;
- staff tenta ricarica con `CinemaId = null`: `400`;
- staff tenta cinema non assegnato: `403`;
- staff senza capability top-up: `403`;
- staff vede storico solo dei cinema autorizzati;
- staff search utenti senza email/query: `400`;
- PowerUser/Admin ricaricano come prima;
- movimento credito registra operatore e cinema corretti;
- audit scritto o, se non implementato, motivazione documentata.

---

### 7.2.7 — Backend: gestione show scoped

File coinvolti:

- `Endpoints/ShowsEndpoints.cs`
- `Services/ShowService.cs`
- `DTO/ShowDTO.cs` se serve aggiungere metadata di permesso

Modifiche richieste:

1. Lasciare `GET /shows` e `GET /shows/{id}` pubblici come oggi.
2. Cambiare `POST/PUT/DELETE /shows` da `PowerUserOrAdmin` a `CinemaStaffOrPowerUserOrAdmin`.
3. `POST /shows`:

- verificare `CanManageShows` su `dto.CinemaId`;
- verificare che la sala appartenga al cinema come già avviene;
- mantenere anti-overlap esistente.

4. `PUT /shows/{id}`:

- caricare lo show esistente prima di applicare update;
- verificare `CanManageShows` sul cinema attuale dello show;
- se `dto.CinemaId` cambia, verificare anche `CanManageShows` sul nuovo cinema;
- impedire a staff di spostare show tra cinema non autorizzati;
- mantenere controlli sala/cinema e anti-overlap.

5. `DELETE /shows/{id}`:

- caricare show e verificarne il cinema;
- verificare `CanManageShows`;
- mantenere blocco se esistono biglietti emessi.

6. Listing UI per `CinemaStaff`:

- il backend pubblico può restare globale, ma la pagina `shows.html` per staff deve usare i cinema autorizzati come filtro;
- se si introduce un endpoint dedicato filtrato, preferire `GET /staff/me/cinemas` + `GET /shows?cinemaId=`.

Test minimi:

- staff con `CanManageShows` crea show nel proprio cinema: OK;
- staff tenta cinema non assegnato: `403`;
- staff con solo validazione non crea show: `403`;
- staff modifica show del proprio cinema: OK;
- staff modifica show di altro cinema: `403`;
- staff tenta di spostare show verso cinema non assegnato: `403`;
- staff cancella show del proprio cinema senza biglietti: OK;
- staff non cancella show con biglietti emessi: conflict esistente;
- PowerUser/Admin comportamento globale invariato;
- User/anonimo non possono creare/modificare/cancellare show.

---

### 7.2.8 — Frontend: route guard, shell e pagine operative

File coinvolti:

- `frontend/CineBase.Web/wwwroot/js/auth.js`
- `frontend/CineBase.Web/wwwroot/js/route-guard.js`
- `frontend/CineBase.Web/wwwroot/js/admin-shell.js`
- `frontend/CineBase.Web/wwwroot/js/template-loader.js`
- `frontend/CineBase.Web/wwwroot/js/api.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `frontend/CineBase.Web/wwwroot/js/pages/ricarica-credito.js`
- `frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js`
- `frontend/CineBase.Web/wwwroot/js/pages/utenti.js`

Modifiche richieste:

1. Normalizzare ruolo `CinemaStaff`:

- `auth.js` e `route-guard.js` devono riconoscere stringa `CinemaStaff`, eventuale valore numerico `3` e forma normalizzata `cinemastaff`.

2. Aggiornare `PAGE_PERMISSIONS`:

- `dashboard.html`: `cinemastaff`, `poweruser`, `admin`;
- `shows.html`: `cinemastaff`, `poweruser`, `admin`;
- `ricarica-credito.html`: `cinemastaff`, `poweruser`, `admin`;
- `validazione-biglietti.html`: `cinemastaff`, `poweruser`, `admin`;
- `films.html`, `registi.html`, `categorie.html`, `sale.html`: solo `poweruser`, `admin`;
- `utenti.html`: solo `admin`;
- `cinemas.html`: consigliato solo `admin`, coerente con backend `AdminOnly` su CRUD cinema; `CinemaStaff` non deve accedere.

3. Aggiornare `admin-shell.js`:

- nascondere link non autorizzati tramite `data-admin-roles`;
- mostrare a `CinemaStaff` solo Dashboard, Show, Ricarica Credito, Validazione e Profilo/Biglietti;
- se `CinemaStaff` non ha capability per una pagina, nascondere link o mostrare stato disabilitato con spiegazione;
- mantenere `Utenti` solo Admin.

4. Aggiungere API:

```javascript
API.getOperationalCinemas()
API.getUserCinemaAssignments(userId)
API.updateUserCinemaAssignments(userId, assignments)
```

5. `shows.js`:

- per `CinemaStaff`, caricare cinema operativi da `/staff/me/cinemas`;
- mostrare solo cinema con `CanManageShows`;
- pre-selezionare il primo cinema autorizzato;
- impedire submit se nessun cinema autorizzato;
- non mostrare dropdown globale dei cinema per staff;
- gestire `403` mostrando messaggio chiaro.

6. `ricarica-credito.js`:

- per `CinemaStaff`, caricare solo cinema con `CanTopUpCredit`;
- rendere cinema obbligatorio e non manipolabile fuori elenco;
- search utente richiede email/query;
- storico ricariche filtrato sui cinema autorizzati.

7. `validazione-biglietti.js`:

- per `CinemaStaff`, caricare solo cinema con `CanValidateTickets`;
- inviare sempre `cinemaId` anche nella lookup `GET`;
- mantenere modalità Auto Click, ma solo dopo cinema autorizzato selezionato;
- se nessun cinema autorizzato, disabilitare scanner/input e mostrare messaggio.

8. `utenti.js`:

- aggiungere ruolo `CinemaStaff` nei filtri e nelle modali;
- modale invito staff con selezione cinema/capability;
- modale gestione assegnazioni per utenti esistenti;
- dettaglio sicurezza mostra assegnazioni attive/revocate;
- cambio ruolo verso `CinemaStaff` richiede assegnazioni o mostra warning bloccante;
- visualizzare badge `CinemaStaff` distinto da `PowerUser`.

Verifiche frontend minime:

- `node --check` sugli script modificati;
- `dotnet build frontend/CineBase.Web/CineBase.Web.csproj`;
- smoke manuale con account staff con 0, 1 e più cinema assegnati.

---

### 7.2.9 — Integrazione con GDPR/account deletion

La FASE 7.2 viene dopo la FASE 7.1, quindi deve integrarsi con cancellazione/anomizzazione.

Aggiornare `AccountDeletionService`:

- se target è `CinemaStaff`, disattivare tutte le assegnazioni attive (`IsActive = false`, `RevokedAtUtc`) durante anonimizzazione;
- se target è actor storico (`CreatedByUserId`, `UpdatedByUserId`, `RevokedByUserId`), gestire `SetNull` o comportamento coerente con FK;
- export dati personali deve includere assegnazioni staff se l'utente è/era `CinemaStaff`;
- disabilitazione account deve revocare refresh token e impedire uso operativo, anche se assegnazioni restano in storico.

Aggiornare vincoli admin:

- Admin può cancellare/anomizzare `CinemaStaff` come gli altri utenti non-admin;
- dopo anonimizzazione, nessuna assegnazione staff deve restare attiva;
- riabilitare un account disabilitato non deve riattivare automaticamente assegnazioni revocate.

Test minimi:

- cancellazione `CinemaStaff` revoca assegnazioni;
- export `CinemaStaff` include assegnazioni;
- staff disabilitato non può usare endpoint operativi;
- account anonimizzato con vecchie assegnazioni non può autenticarsi né operare.

---

### 7.2.10 — Test automatici minimi

Nuovo file consigliato:

```text
tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs
```

Copertura obbligatoria:

**Modello e ruolo**:

- CS1: enum `CinemaStaff` non rinumera `User`, `PowerUser`, `Admin`.
- CS2: migration crea `UserCinemaAssignments` con unique `(UserId, CinemaId)`.
- CS3: admin può creare invito `CinemaStaff` con assegnazione iniziale.
- CS4: invito `CinemaStaff` completato imposta password e abilita login locale.
- CS5: social-only non può essere promosso a `CinemaStaff`.
- CS6: social login rifiuta account `CinemaStaff` esistente.
- CS6B: invito `CinemaStaff` senza almeno una assegnazione attiva valida viene rifiutato.

**Assegnazioni admin**:

- CS7: Admin legge assegnazioni staff.
- CS8: Admin aggiorna assegnazioni staff e incrementa `AuthVersion`.
- CS9: aggiornamento assegnazioni revoca refresh token.
- CS10: non-admin non può modificare assegnazioni.
- CS11: assegnazione con cinema inesistente rifiutata.
- CS12: assegnazione con tutte le capability false rifiutata o salvata inattiva secondo decisione documentata.
- CS13: audit scritto su create/update/revoke assegnazione.
- CS13B: update assegnazioni che lascerebbe un `CinemaStaff` con zero assegnazioni attive viene rifiutato.

**Validazione biglietti**:

- CS14: staff con `CanValidateTickets` valida ticket del cinema assegnato.
- CS15: staff senza capability validazione riceve `403`.
- CS16: staff di cinema A non valida ticket di cinema B.
- CS17: lookup ticket richiede cinema autorizzato e non espone dettagli fuori scope.
- CS18: PowerUser/Admin validano globalmente.

**Credito**:

- CS19: staff con `CanTopUpCredit` ricarica credito nel cinema assegnato.
- CS20: staff non può ricaricare con `CinemaId` null.
- CS21: staff non può ricaricare cinema non assegnato.
- CS22: staff vede storico solo dei cinema autorizzati.
- CS23: staff search utenti senza query rifiutato.
- CS24: movimento credito contiene operatore e cinema corretti.

**Show**:

- CS25: staff con `CanManageShows` crea show nel cinema assegnato.
- CS26: staff senza capability show riceve `403`.
- CS27: staff non crea show in cinema non assegnato.
- CS28: staff modifica show del proprio cinema.
- CS29: staff non modifica show di altro cinema.
- CS30: staff non sposta show verso cinema non assegnato.
- CS31: staff elimina show autorizzato senza biglietti.
- CS32: staff non elimina show con biglietti emessi, mantenendo conflict esistente.

**RBAC frontend/backend indiretto**:

- CS33: `CinemaStaff` non accede a endpoint film write.
- CS34: `CinemaStaff` non accede a endpoint registi/categorie/media write.
- CS35: `CinemaStaff` non accede a endpoint sale write/layout.
- CS36: `CinemaStaff` non accede a `/admin/utenti`.
- CS37: `User` non accede agli endpoint operativi staff.
- CS38: `PowerUser` conserva accesso globale esistente.
- CS39: `Admin` conserva accesso globale e gestione assegnazioni.

**GDPR/disable integration**:

- CS40: disabilitare `CinemaStaff` blocca endpoint operativi.
- CS41: anonimizzare `CinemaStaff` revoca assegnazioni attive.
- CS42: export dati include assegnazioni staff.

Comandi verifica:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
dotnet build tests/backend/FilmAPI.Tests.csproj
dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CinemaStaff"
dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal
```

---

### 7.2.11 — Nuovi file previsti

**Backend**:

- `Model/UserCinemaAssignment.cs`
- `DTO/CinemaStaffDTO.cs` oppure estensione `DTO/UserAdminDTO.cs`
- `Services/ICinemaAccessService.cs`
- `Services/CinemaAccessService.cs`
- `Migrations/..._AddCinemaStaffAssignments.cs`

**Backend modificati**:

- `Model/UserRole.cs`
- `Model/User.cs`
- `Model/Cinema.cs` se si aggiunge navigation
- `Data/FilmDbContext.cs`
- `Program.cs`
- `Services/AuthService.cs`
- `Services/ExternalAuthService.cs`
- `Services/UserAdminService.cs`
- `Services/AccountDeletionService.cs`
- `Endpoints/AdminUtentiEndpoints.cs`
- `Endpoints/ValidazioneBigliettiEndpoints.cs`
- `Endpoints/CreditoEndpoints.cs`
- `Endpoints/ShowsEndpoints.cs`
- `Services/ValidazioneBigliettoService.cs`
- `Services/CreditoService.cs`
- `Services/ShowService.cs`
- `DTO/UserAdminDTO.cs`
- `DTO/CreditoDTO.cs`
- `DTO/BigliettoDTO.cs`

**Frontend modificati**:

- `js/auth.js`
- `js/api.js`
- `js/route-guard.js`
- `js/admin-shell.js`
- `js/template-loader.js`
- `utenti.html`
- `js/pages/utenti.js`
- `shows.html`
- `js/pages/shows.js`
- `ricarica-credito.html`
- `js/pages/ricarica-credito.js`
- `validazione-biglietti.html`
- `js/pages/validazione-biglietti.js`

**Test**:

- `tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs`
- `tests/backend/Integration/CustomWebApplicationFactory.cs` (helper utenti staff e assegnazioni)

---

### 7.2.12 — Criteri di accettazione specifici

1. Esiste ruolo `CinemaStaff` senza rinumerare `User`, `PowerUser`, `Admin`.
2. `CinemaStaff` richiede credenziali locali e non può autenticarsi via Google/Microsoft.
3. Admin può invitare o promuovere utenti a `CinemaStaff` solo se hanno password locale o completano invito con password.
4. Admin può assegnare uno o più cinema a `CinemaStaff` con capability distinte.
5. Un utente con ruolo `CinemaStaff` non può esistere senza almeno una assegnazione cinema attiva valida.
6. Cambio ruolo e cambio assegnazioni revocano refresh token, incrementano `AuthVersion` e producono audit.
7. `CinemaStaff` può validare solo biglietti dei cinema assegnati con `CanValidateTickets`.
8. `CinemaStaff` può ricaricare credito solo indicando un cinema assegnato con `CanTopUpCredit`.
9. `CinemaStaff` può creare/modificare/cancellare show solo nei cinema assegnati con `CanManageShows`.
10. `CinemaStaff` non può accedere a gestione utenti, ruoli, assegnazioni, catalogo globale, cinema CRUD, sale/layout o media.
11. `PowerUser` e `Admin` mantengono accesso globale operativo esistente.
12. La UI mostra a `CinemaStaff` solo le pagine operative consentite e filtra i cinema selezionabili.
13. Il backend blocca manipolazioni manuali di `CinemaId` anche se la UI è bypassata.
14. Account disabilitati o anonimizzati non possono usare assegnazioni staff residue.
15. Suite backend completa verde.
16. Build frontend verde.

---

### 7.2.13 — Checklist fase

- [x] `UserRole.CinemaStaff` aggiunto senza rinumerare ruoli esistenti
- [x] `UserCinemaAssignment` model + DbContext + migration creati
- [x] DTO staff/assegnazioni creati
- [x] `ICinemaAccessService` implementato e registrato in DI
- [x] Policy `CinemaStaffOrPowerUserOrAdmin` aggiunta
- [x] Social login bloccato per `CinemaStaff`
- [x] Admin invite/promozione `CinemaStaff` implementati
- [x] Endpoint admin assegnazioni implementati
- [x] Cambio assegnazioni incrementa `AuthVersion`, revoca refresh token e scrive audit
- [x] Validazione biglietti scoped per cinema implementata
- [x] Ricarica credito scoped per cinema implementata
- [x] Gestione show scoped per cinema implementata
- [x] Frontend route guard riconosce `cinemastaff`
- [x] Sidebar mostra a `CinemaStaff` solo pagine operative autorizzate
- [x] `shows.js` riconosce CinemaStaff con endpoint scoped
- [x] `ricarica-credito.js` riconosce CinemaStaff con endpoint scoped
- [x] `validazione-biglietti.js` riconosce CinemaStaff con endpoint scoped
- [x] `utenti.js` gestisce invito e assegnazioni `CinemaStaff`
- [x] Integrazione GDPR/disable aggiornata per revocare assegnazioni
- [x] Test `CinemaStaffAuthorizationIntegrationTests` aggiunti
- [x] Build backend verde
- [x] Build frontend verde
- [x] Suite backend completa verde

---

### FASE 7.3 - Hardening frontend pagine protette e UX route guard

**Obiettivo**: eliminare il flicker delle pagine non autorizzate e impedire il rendering visibile prematuro di shell/layout/componenti protetti, mantenendo esplicitamente accettato il modello attuale di pagina/template statico servito da `wwwroot`.

**Esito dell'analisi attuale**:

- `frontend/CineBase.Web/Program.cs` serve `wwwroot` come static files tramite `UseStaticFiles()`.
- Le pagine protette (`utenti.html`, `dashboard.html`, `shows.html`, ecc.) vengono quindi scaricate dal browser prima di qualunque controllo client-side.
- I token applicativi sono salvati in `localStorage` e vengono letti solo dagli script frontend (`auth.js`, `route-guard.js`, `api.js`).
- Il server che espone i file statici non può leggere `localStorage`, quindi non può decidere server-side se restituire o negare `/*.html` in base all'utente.
- `route-guard.js` esegue oggi il redirect dopo il download del file HTML e, in molti casi, dopo `DOMContentLoaded`, causando il flicker del markup iniziale.
- La sicurezza reale oggi è sugli endpoint backend autorizzati; il template statico può essere scaricato, ma i contenuti dinamici e le operazioni dipendono dal codice JS e dai controlli backend.

**Decisione di fase**:

- Questa fase copre hardening UX/client-side e sequencing corretto del bootstrap frontend.
- Non richiede di impedire il download del template statico, perché questo non è considerato un problema nel modello adottato.
- L'obiettivo è evitare che un utente non autorizzato veda o monti visivamente la pagina applicativa prima del redirect, non cambiare il paradigma di hosting.

**Attività frontend minime**:

1. Introdurre uno stato globale tipo `route-guard-pending` applicato prima del rendering visibile sulle pagine protette.
2. Modificare `frontend/CineBase.Web/wwwroot/js/route-guard.js` affinché:
   - riconosca immediatamente se la pagina corrente è protetta;
   - nasconda il contenuto prima del `DOMContentLoaded`;
   - rimuova lo stato pending solo dopo autorizzazione confermata;
   - usi `window.location.replace(...)` per tutti i redirect del guard;
   - esponga un evento o hook semplice per segnalare che la pagina è autorizzata.
3. Aggiornare le pagine protette (`dashboard.html`, `films.html`, `registi.html`, `cinemas.html`, `shows.html`, `categorie.html`, `sale.html`, `ricarica-credito.html`, `validazione-biglietti.html`, `utenti.html`, `profilo.html`, `acquista.html`, `pagamento.html`, `esito-acquisto.html`) per partire in stato hidden o con loader neutro fino al via libera del guard.
4. Aggiornare `admin-shell.js`, `template-loader.js` e gli script pagina che montano UI sensibile affinché attendano l'autorizzazione prima di renderizzare il layout finale.
5. Dove il costo è basso, alleggerire il markup iniziale delle pagine più sensibili e lasciare ai file JS il popolamento delle sezioni dinamiche dopo autorizzazione.
6. Uniformare messaggi, toast e redirect di accesso negato per evitare doppio redirect o rendering intermedio.

**Criteri di accettazione**:

- apertura diretta anonima di una pagina protetta non mostra contenuti protetti riconoscibili prima del redirect a login;
- apertura diretta da utente autenticato ma non autorizzato non mostra contenuti protetti riconoscibili prima del redirect a `/index.html?forbidden=true`;
- su connessioni lente non si vede la shell admin completa prima del redirect;
- `admin-shell.js` e i principali script pagina non montano la UI finale finché il guard non autorizza la pagina;
- resta esplicitamente accettato che il template statico sia scaricabile; il requisito di sicurezza riguarda il contenuto dinamico e le API, non il blocco del file HTML.

**Comandi verifica**:

```bash
node --check frontend/CineBase.Web/wwwroot/js/route-guard.js
node --check frontend/CineBase.Web/wwwroot/js/admin-shell.js
node --check frontend/CineBase.Web/wwwroot/js/template-loader.js
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
```

- Verifica manuale browser su aperture dirette anonime/non autorizzate: esito positivo dichiarato in sessione.

**Checklist fase**:

- [x] `route-guard.js` nasconde subito le pagine protette fino all'esito del controllo
- [x] Redirect del guard uniformati con `window.location.replace(...)`
- [x] Pagine protette coperte da stato iniziale hidden globale o loader neutro
- [x] `admin-shell.js` e `template-loader.js` attendono l'autorizzazione
- [x] Ridotta la quantità di markup protetto visibile in `dashboard.html`, `shows.html`, `utenti.html`
- [x] Build frontend verde
- [x] Smoke manuale anonimo/user non autorizzato su `dashboard.html`, `shows.html`, `utenti.html` OK
- [x] Modello accettato "template statico + contenuto dinamico protetto" documentato

---

### FASE 8 - Test automatici estesi auth/security

**Obiettivo**: portare la nuova superficie auth sotto copertura automatica robusta.

**Nuovi file test consigliati**:

- `tests/backend/Integration/PasswordCredentialsIntegrationTests.cs`
- `tests/backend/Integration/ExternalAuthIntegrationTests.cs`
- `tests/backend/Integration/AdminUserSecurityIntegrationTests.cs`
- `tests/backend/Integration/AccountDeletionIntegrationTests.cs`
- `tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs`
- eventuali estensioni a `AuthIntegrationTests.cs` e `RbacIntegrationTests.cs`

**Aggiornare `CustomWebApplicationFactory`**:

- fake `IAccountEmailService`;
- fake provider OIDC Google/Microsoft o fake `IExternalAuthProvider`;
- helper per creare utenti social-only;
- helper per creare token reset/invito quando serve;
- helper per leggere audit log;
- helper per creare utenti anonimizzati.
- helper per creare utenti `CinemaStaff` con assegnazioni cinema e capability differenziate.

**Casi test obbligatori**:

Password e reset:

- cambio password success;
- cambio password password attuale errata;
- reset password email esistente/inesistente non enumerativo;
- token reset single-use;
- token reset scaduto;
- revoca refresh token post reset;
- invalidazione `AuthVersion`.

Social:

- Google valido con email verificata su dominio generico, ad esempio `gmail.com`;
- Google valido con email verificata su dominio generico esterno, ad esempio `outlook.com`, purché sia un account Google valido;
- Google valido con email verificata su dominio `issgreppi.it`;
- Microsoft valido con account personale, ad esempio `outlook.com`, `hotmail.com` o `live.*`;
- Microsoft valido con account work/school `issgreppi.it`;
- Microsoft valido con account work/school di tenant diverso;
- Google con email non verificata rifiutato;
- Microsoft con issuer non coerente con `tid` rifiutato;
- Microsoft senza identificatore stabile rifiutato;
- Microsoft senza email-like utilizzabile rifiutato per autocreazione/linking;
- Microsoft con consenso negato o policy tenant bloccante gestito con errore chiaro;
- account operativo/elevato (`CinemaStaff`, `PowerUser`, `Admin`) rifiutato;
- linking account `User` esistente;
- exchange code single-use;
- state replay bloccato;
- redirect esterno bloccato.

Admin utenti:

- admin crea invito `PowerUser`;
- admin crea invito `Admin`;
- admin crea invito `CinemaStaff` con assegnazioni cinema;
- non-admin non può creare inviti;
- promozione utente locale OK;
- promozione social-only rifiutata;
- ultimo admin non degradabile;
- cambio ruolo revoca sessioni;
- audit presente.

CinemaStaff e permessi cinema:

- enum `CinemaStaff` aggiunto senza rinumerare ruoli esistenti;
- social login rifiuta `CinemaStaff`;
- admin crea/aggiorna/revoca assegnazioni cinema;
- cambio assegnazioni revoca sessioni e incrementa `AuthVersion`;
- staff valida biglietti solo con `CanValidateTickets` sul cinema corretto;
- staff ricarica credito solo con `CanTopUpCredit` e `CinemaId` autorizzato;
- staff gestisce show solo con `CanManageShows` sul cinema corretto;
- staff non accede a catalogo globale, sale/layout, cinema CRUD e utenti;
- PowerUser/Admin conservano accesso globale.

Account deletion e GDPR:

- export dati utente con e senza transazioni;
- richiesta cancellazione invia email;
- conferma cancellazione con token valido/scaduto/riusato;
- login bloccato dopo anonimizzazione;
- admin delete utente;
- admin non può cancellare ultimo admin;
- toggle IsDisabled e vincoli;
- anonimizzazione preserva ordini/biglietti;
- RBAC endpoint admin cancellazione.

RBAC e regressione:

- endpoint `utenti` AdminOnly;
- login/register/refresh/logout/me esistenti non regrediscono;
- `User` normale continua ad accedere a checkout/profilo;
- `CinemaStaff` accede solo a pagine operative e profilo;
- `PowerUser/Admin` continuano ad accedere alle pagine operative già esistenti.

**Comandi verifica**:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
dotnet build tests/backend/FilmAPI.Tests.csproj
dotnet test tests/backend/FilmAPI.Tests.csproj
```

**Checklist fase**:

- [ ] Fake email account implementato
- [ ] Fake provider social implementato
- [ ] Test password/reset aggiunti
- [ ] Test social aggiunti
- [ ] Test admin utenti aggiunti
- [ ] Test account deletion aggiunti
- [ ] Test CinemaStaff/scoping cinema aggiunti
- [ ] Test RBAC estesi
- [ ] Suite backend verde

---

### FASE 9 - Smoke test runtime e verifica manuale sicurezza

**Obiettivo**: verificare end-to-end ciò che i test automatici non coprono pienamente, soprattutto browser, redirect ed email reale.

**Build da eseguire**:

```bash
dotnet build backend/FilmAPI/FilmAPI.csproj
dotnet build frontend/CineBase.Web/CineBase.Web.csproj
dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj
dotnet test tests/backend/FilmAPI.Tests.csproj
```

**Smoke runtime locale**:

- `login.html` 200;
- `registrazione.html` 200;
- `recupera-password.html` 200;
- `reimposta-password.html` 200;
- `social-login-complete.html` 200;
- `profilo.html` protetta;
- `utenti.html` AdminOnly;
- `shows.html`, `ricarica-credito.html`, `validazione-biglietti.html` accessibili a `CinemaStaff` solo se autenticato;
- `films.html`, `registi.html`, `categorie.html`, `sale.html`, `utenti.html` non accessibili a `CinemaStaff`;
- `GET /auth/external/providers` 200;
- `POST /auth/forgot-password` 200 generico;
- `POST /auth/change-password` 401 da anonimo;
- `GET /staff/me/cinemas` 401 anonimo, 403 user, 200 staff/power/admin;
- `GET /admin/utenti` 401 anonimo, 403 user/staff/power, 200 admin.

**Verifica manuale browser**:

- login locale User;
- login locale CinemaStaff con cinema assegnato;
- login locale CinemaStaff senza cinema assegnato mostra messaggio chiaro e non consente operazioni;
- login locale PowerUser;
- login locale Admin;
- registrazione pubblica crea sempre User;
- cambio password User;
- reset password User;
- reset password Admin;
- apertura diretta `utenti.html` da PowerUser viene bloccata;
- apertura diretta `utenti.html`, `films.html`, `sale.html` da CinemaStaff viene bloccata;
- apertura diretta anonima `dashboard.html`, `shows.html`, `utenti.html` non mostra markup protetto percepibile prima del redirect;
- apertura diretta da utente autenticato ma non autorizzato non mostra shell admin completa prima del redirect;
- CinemaStaff vede solo cinema assegnati in validazione, ricarica credito e gestione show;
- CinemaStaff non può validare un biglietto di un altro cinema manipolando URL/body;
- CinemaStaff non può ricaricare credito su cinema non assegnato manipolando il body;
- CinemaStaff non può creare o modificare show su cinema non assegnato;
- Admin crea invito PowerUser;
- Admin crea invito CinemaStaff e assegna capability per cinema;
- Admin modifica assegnazioni CinemaStaff e le sessioni vecchie vengono invalidate;
- utente invitato imposta password e accede;
- Admin promuove utente locale;
- Admin non può promuovere social-only senza password;
- social login Google reale con account `gmail.com`, se credenziali provider disponibili;
- social login Google reale con account Google verificato su dominio esterno, ad esempio `outlook.com`, se credenziali provider disponibili;
- social login Google reale con account `@issgreppi.it`, se credenziali provider disponibili;
- social login Microsoft reale con account personale, ad esempio `outlook.com`, se credenziali provider disponibili;
- social login Microsoft reale con account work/school `@issgreppi.it`, se tenant/config disponibili;
- social login Microsoft reale con account work/school di altro tenant, se testabile;
- social login Microsoft con consenso negato o policy tenant bloccante mostra errore chiaro, se testabile;
- open redirect: `login.html?redirect=https://evil.example` non deve uscire dal sito;
- open redirect: callback social con redirect esterno non deve uscire dal sito.

**Verifica email reale opzionale ma consigliata**:

- invio reset password via SMTP configurato;
- link reset apre frontend corretto;
- token non riutilizzabile dopo reset.

**Checklist fase**:

- [ ] Build backend verde
- [ ] Build frontend verde
- [ ] Build seeder verde
- [ ] Test backend verdi
- [ ] Smoke pagine auth OK
- [ ] Smoke endpoint auth/admin OK
- [ ] Verifica manuale ruoli completata
- [ ] Verifica provider reali eseguita o motivazione documentata
- [ ] Verifica email reale eseguita o motivazione documentata
- [ ] Open redirect verificati

---

### FASE 10 - Documentazione finale

**Obiettivo**: rendere tracciabile lo stato dell'Iterazione 5.

Aggiornare:

- `docs/project/status.md`
- `docs/project/changelog.md`
- `docs/project/dev_iteration/5/PianoDiLavoro.md`
- `backend/.env.example`
- `docs/tutorials/TUTORIAL_SOCIAL_LOGIN_GOOGLE_MICROSOFT.md`

`status.md` deve indicare:

- fasi Iterazione 5 completate;
- numero test aggiornato;
- provider social supportati;
- regole provider applicate: Google email verificata, Microsoft personale/work-school con issuer, tenant e subject validati;
- stato verifica SMTP/provider reali;
- eventuali limiti residui.

`changelog.md` deve indicare:

- model/migration aggiunti;
- endpoint auth/social/password aggiunti;
- pagina admin utenti aggiunta;
- frontend login/reset/profilo aggiornato;
- hardening sessioni/redirect/ruoli;
- test automatici aggiunti;
- verifiche manuali eseguite.

Questo piano deve essere aggiornato:

- tabella `Stato Avanzamento Fasi`;
- checklist delle fasi;
- scostamenti tecnici reali;
- risultati finali test e smoke.

**Checklist fase**:

- [ ] `status.md` aggiornato
- [ ] `changelog.md` aggiornato
- [ ] `.env.example` aggiornato
- [ ] Tutorial social login Google/Microsoft aggiornato
- [ ] Piano Iterazione 5 aggiornato con esiti reali
- [ ] Eventuali limiti o test non eseguiti documentati

---

## 7) File e Aree Impattate

## 7.1 Backend `backend/FilmAPI/`

File da modificare:

- `Model/User.cs`
- `Model/RefreshToken.cs` se serve correlare meglio sessioni/device
- `Data/FilmDbContext.cs`
- `Services/AuthService.cs`
- `Services/IAuthService.cs`
- `Services/UserAdminService.cs`
- `Services/IUserAdminService.cs`
- `Services/ValidazioneBigliettoService.cs`
- `Services/CreditoService.cs`
- `Services/ShowService.cs`
- `Endpoints/AuthEndpoints.cs`
- `Endpoints/AdminUtentiEndpoints.cs`
- `Endpoints/ValidazioneBigliettiEndpoints.cs`
- `Endpoints/CreditoEndpoints.cs`
- `Endpoints/ShowsEndpoints.cs`
- `DTO/AuthDTO.cs`
- `DTO/UserAdminDTO.cs`
- `DTO/BigliettoDTO.cs`
- `DTO/CreditoDTO.cs`
- `DTO/ShowDTO.cs`
- `Program.cs`
- `FilmAPI.csproj`
- `Data/DataSeeder.cs`
- `Migrations/FilmDbContextModelSnapshot.cs`

Nuovi file probabili:

- `Model/ExternalLoginProvider.cs`
- `Model/UserExternalLogin.cs`
- `Model/AccountActionToken.cs`
- `Model/AccountActionTokenPurpose.cs`
- `Model/ExternalAuthState.cs`
- `Model/ExternalAuthExchangeCode.cs`
- `Model/UserSecurityAuditLog.cs`
- `Model/UserCinemaAssignment.cs`
- `DTO/AuthCredentialsDTO.cs` o estensione `AuthDTO.cs`
- `DTO/ExternalAuthDTO.cs`
- `DTO/AdminUserDTO.cs` se si separano i DTO admin estesi
- `DTO/CinemaStaffDTO.cs` se si separano i DTO staff/assegnazioni
- `Services/IAccountTokenService.cs`
- `Services/AccountTokenService.cs`
- `Services/IAccountEmailService.cs`
- `Services/AccountEmailService.cs`
- `Services/IExternalAuthService.cs`
- `Services/ExternalAuthService.cs`
- `Services/IExternalAuthProvider.cs`
- `Services/GoogleExternalAuthProvider.cs`
- `Services/MicrosoftExternalAuthProvider.cs`
- `Services/IUserSecurityAuditService.cs`
- `Services/UserSecurityAuditService.cs`
- `Services/RedirectUrlValidator.cs`
- `Services/IAccountDeletionService.cs`
- `Services/AccountDeletionService.cs`
- `Services/ICinemaAccessService.cs`
- `Services/CinemaAccessService.cs`
- `DTO/UserDataExportDTO.cs`

## 7.2 Frontend `frontend/CineBase.Web/wwwroot/`

File da modificare:

- `login.html`
- `registrazione.html`
- `profilo.html`
- `js/auth.js`
- `js/api.js`
- `js/route-guard.js`
- `js/admin-shell.js`
- `js/pages/login.js`
- `js/pages/registrazione.js`
- `js/pages/profilo.js`
- `shows.html`
- `ricarica-credito.html`
- `validazione-biglietti.html`
- `js/pages/shows.js`
- `js/pages/ricarica-credito.js`
- `js/pages/validazione-biglietti.js`
- `css/styles.css` solo se necessario

Nuovi file:

- `recupera-password.html`
- `reimposta-password.html`
- `social-login-complete.html`
- `conferma-cancellazione.html`
- `utenti.html`
- `js/pages/recupera-password.js`
- `js/pages/reimposta-password.js`
- `js/pages/social-login-complete.js`
- `js/pages/conferma-cancellazione.js`
- `js/pages/utenti.js`

## 7.3 Test

File da modificare:

- `tests/backend/Integration/AuthIntegrationTests.cs`
- `tests/backend/Integration/RbacIntegrationTests.cs`
- `tests/backend/Integration/CustomWebApplicationFactory.cs`

Nuovi file:

- `tests/backend/Integration/PasswordCredentialsIntegrationTests.cs`
- `tests/backend/Integration/ExternalAuthIntegrationTests.cs`
- `tests/backend/Integration/AdminUserSecurityIntegrationTests.cs`
- `tests/backend/Integration/AccountDeletionIntegrationTests.cs`
- `tests/backend/Integration/CinemaStaffAuthorizationIntegrationTests.cs`

## 7.4 Configurazione e documentazione

- `backend/.env.example`
- `docs/project/status.md`
- `docs/project/changelog.md`
- `docs/tutorials/TUTORIAL_SOCIAL_LOGIN_GOOGLE_MICROSOFT.md`

---

## 8) Rischi e Mitigazioni

| Rischio | Probabilità | Impatto | Mitigazione |
| --- | --- | --- | --- |
| Social login assegna o conserva privilegi operativi/elevati | Media senza vincoli | Critico | Social login solo `User`; rifiuto runtime per `CinemaStaff`/`PowerUser`/`Admin`; test dedicati |
| Email/domain spoofing provider | Media | Alto | Validare ID token provider; per Google richiedere `email_verified`, per Microsoft validare firma, issuer, tenant e subject stabile senza fidarsi del dominio email |
| Account takeover tramite linking email non verificata | Media | Alto | Collegare solo dopo validazione provider-specifica; Google richiede email verificata; Microsoft richiede identità stabile e linking auditato, con eventuale conferma email se si decide di rafforzare il flusso |
| Open redirect su login o social callback | Media | Alto | Helper unico per redirect relativi; test automatici e manuali con URL esterni |
| Token reset salvati in chiaro | Bassa se progettato bene | Critico | Salvare solo hash; non loggare token; test su DB |
| Enumerazione utenti da forgot password | Alta se non curata | Medio/Alto | Risposta sempre generica; rate limiting; audit |
| Vecchio JWT resta admin dopo downgrade | Alta con JWT stateless attuale | Alto | `AuthVersion`/`SecurityStamp` validato e refresh token revocati |
| Promozione social-only a ruolo operativo/elevato | Media | Alto | Blocco backend + UI; setup password obbligatorio prima della promozione |
| Password locale mancante rompe login esistente | Media | Alto | Migrazione con default per utenti esistenti; test regressione login |
| Microsoft claim email non uniforme | Media | Medio | Usare `email`/`preferred_username` solo come indirizzo applicativo, non come identificatore stabile; identificare il provider con `tid + oid/sub`; documentare claim supportati; test fake |
| Google aperto a domini generici crea utenti esterni | Media | Medio | Consentito dal requisito: assegnare sempre e solo ruolo `User`, nessuna elevazione senza password locale e audit su provider |
| Microsoft aperto ad account personali e work/school crea utenti esterni | Media | Medio | Consentito dal requisito: assegnare sempre e solo ruolo `User`, nessuna elevazione senza password locale, audit provider e gestione chiara di tenant policy/consenso negato |
| `CinemaStaff` aggira lo scope manipolando `CinemaId` nel client | Alta se controllato solo da UI | Alto | Enforcement backend centralizzato in `ICinemaAccessService`; test per validazione, credito e show cross-cinema |
| Lookup biglietto espone dati di altri cinema | Media | Alto | Richiedere/verificare `cinemaId` nel lookup e non restituire dettagli se staff non autorizzato |
| Ricarica credito troppo permissiva per staff | Media | Alto | `CinemaId` obbligatorio per staff, storico filtrato, ricerca utenti non globale, audit e test sui movimenti |
| Rinumero enum `UserRole` rompe utenti persistiti | Media | Critico | Non rinumerare `User=0`, `PowerUser=1`, `Admin=2`; aggiungere `CinemaStaff` con valore nuovo e policy esplicite |
| Assegnazioni staff cambiate ma sessioni vecchie restano operative | Media | Alto | Incrementare `AuthVersion`, revocare refresh token, controllare DB/cache server-side su ogni operazione scoped |
| Provider reali non configurabili in locale | Alta | Medio | Test automatici con provider fake; smoke reale opzionale ma documentato |
| Email SMTP non configurata | Media | Medio | Fake test automatico; messaggi chiari; verifica reale opzionale; `.env.example` aggiornato |
| Aumento complessità auth | Alta | Medio | Fasi piccole, servizi separati, test mirati, nessun cambio cookie/token storage globale |

---

## 9) Piano Test Dettagliato

## 9.1 Test automatici backend obbligatori

| Area | Copertura minima |
| --- | --- |
| Login locale regressione | register/login/refresh/logout/me esistenti ancora verdi |
| Password change | success, password attuale errata, social-only senza password, revoca sessioni |
| Forgot/reset | no enumeration, token valido, token riuso, token scaduto, email fake, hash token |
| Setup password | account social-only imposta password e diventa promuovibile |
| Google social | email verificata su `gmail.com`, su dominio esterno tipo `outlook.com`, su `issgreppi.it`, email non verificata rifiutata, linking, ruolo User |
| Microsoft social | account personale valido, account work/school `issgreppi.it`, account work/school altro tenant, issuer/tenant incoerente rifiutato, subject mancante rifiutato, email-like assente rifiutata per autocreazione/linking, consenso negato gestito |
| Social security | CinemaStaff/PowerUser/Admin rifiutati, exchange code one-time, state replay bloccato |
| Admin invite | create CinemaStaff/Admin/Power, duplicate email, non-admin forbidden, invito completato |
| Role management | promozione User locale, blocco social-only, blocco ultimo admin, revoca token |
| CinemaStaff scoped | invito/promozione staff, assegnazioni cinema, revoca sessioni su cambio assegnazioni, validazione ticket scoped, ricarica credito scoped, show scoped, blocco catalogo/sale/utenti, PowerUser/Admin globali invariati |
| Audit | eventi sensibili creati con actor/user corretti |
| Account deletion | export dati, richiesta/conferma cancellazione, token scaduto/riusato, anonimizzazione preserva transazioni, blocco login post-anonimizzazione, admin delete, admin non può cancellare ultimo admin, toggle IsDisabled, RBAC endpoint admin |
| Redirect | redirect esterni rifiutati in login/social flow |

## 9.2 Test automatici frontend

Il repository non risulta avere un test runner frontend dedicato. In questa iterazione non è obbligatorio introdurre Playwright o Vitest solo per i nuovi flussi, salvo decisione esplicita.

Verifiche automatiche realistiche:

- build `frontend/CineBase.Web`;
- eventuale smoke HTTP statico se già usato nel progetto;
- test backend sugli endpoint che alimentano le pagine.

Se si decide di introdurre Playwright, limitarsi a smoke essenziali:

- login page render;
- forgot password form submit;
- reset password form con token fake intercettato;
- route guard `utenti.html` per ruoli.

## 9.3 Verifica manuale obbligatoria

- User locale: login, cambio password, forgot/reset.
- User social: login Google/Microsoft, profilo, checkout base non regressivo.
- CinemaStaff: login locale, accesso solo a dashboard operativa/show/ricarica/validazione, cinema filtrati per assegnazione, blocco pagine globali e utenti.
- PowerUser: login locale, accesso dashboard operativa, social login rifiutato.
- Admin: login locale, accesso `utenti.html`, invito/promozione/degradazione controllata.
- Anonimo: pagine pubbliche e auth forms.
- Redirect malevoli: nessuna uscita verso domini esterni.

---

## 10) Stima Effort

| Attività | Tempo stimato |
| --- | --- |
| Preflight e mappa auth | 30-45 min |
| Modello dati + migration | 60-120 min |
| Token/email account | 60-120 min |
| Cambio/reset password backend | 90-150 min |
| Social login backend Google/Microsoft | 180-300 min |
| Admin utenti backend | 90-180 min |
| GDPR: cancellazione, portabilità, anonimizzazione | 480-720 min (1-1.5 giornate) |
| CinemaStaff backend: modello, policy, assegnazioni e enforcement cinema | 300-480 min |
| Frontend auth/reset/profilo | 120-210 min |
| Frontend admin utenti | 120-210 min |
| Frontend GDPR (profilo privacy, conferma cancellazione, admin azioni) | 120-180 min |
| Frontend CinemaStaff (route guard, sidebar, pagine operative filtrate, assegnazioni utenti) | 240-360 min |
| Test automatici backend | 180-300 min |
| Smoke/manual verification | 60-120 min |
| Documentazione finale | 30-60 min |
| **Totale realistico** | **4-7 giornate tecniche**, dipendente dalla disponibilità credenziali Google/Microsoft reali e dalla profondità della UI staff |

---

## 11) Criteri di Accettazione Definitivi

L'Iterazione 5 può essere marcata completata solo se:

1. La registrazione pubblica locale crea sempre `User`.
2. Social login Google crea o collega solo utenti `User` quando Google restituisce un ID token valido con `email_verified = true`, senza alcun vincolo sul dominio email.
3. Social login Microsoft crea o collega solo utenti `User` con account personali Microsoft o account work/school quando il token OIDC è valido, issuer/tenant/subject sono coerenti e l'indirizzo email-like richiesto dal modello applicativo è disponibile.
4. Social login Microsoft con token non valido, issuer/tenant incoerente, subject assente, email-like assente per autocreazione/linking, consenso negato o policy tenant bloccante viene rifiutato con errore gestibile.
5. Social login per account `CinemaStaff` viene rifiutato.
6. Social login per account `PowerUser` viene rifiutato.
7. Social login per account `Admin` viene rifiutato.
8. `CinemaStaff`, `PowerUser` e `Admin` possono accedere con credenziali locali.
9. Gli utenti con password locale possono cambiare password.
10. Cambio password invalida refresh token e token applicativi precedenti secondo `AuthVersion`/`SecurityStamp`.
11. Forgot password risponde in modo non enumerativo.
12. Reset password usa token temporaneo hashato e single-use.
13. Reset password revoca sessioni esistenti.
14. Account social-only può impostare password locale tramite link email.
15. Admin può creare invito `CinemaStaff` senza password in chiaro e con assegnazioni cinema/capability.
16. Admin può creare invito `PowerUser` senza password in chiaro.
17. Admin può creare invito `Admin` senza password in chiaro.
18. Admin può promuovere un `User` locale a `CinemaStaff`, `PowerUser` o `Admin`.
19. Admin non può promuovere un account social-only finché non ha password locale.
20. Un account `CinemaStaff` deve avere sempre almeno una assegnazione cinema attiva valida; invito, promozione e update assegnazioni che violano questa regola vengono rifiutati.
21. Ultimo admin non può essere degradato.
22. Cambio ruolo revoca refresh token e invalida JWT precedenti.
23. Cambio assegnazioni `CinemaStaff` revoca refresh token e invalida JWT precedenti.
24. Tutte le operazioni sensibili producono audit log.
25. `utenti.html` è accessibile solo ad `Admin`.
26. `PowerUser` non vede o non può usare strumenti di gestione utenti.
27. `CinemaStaff` non vede o non può usare strumenti di gestione utenti, catalogo globale, sale/layout, cinema CRUD e media.
28. `CinemaStaff` può validare biglietti solo per cinema assegnati con `CanValidateTickets`.
29. `CinemaStaff` può ricaricare credito solo per cinema assegnati con `CanTopUpCredit` e con `CinemaId` tracciato.
30. `CinemaStaff` può gestire show solo per cinema assegnati con `CanManageShows`.
31. Il backend blocca manipolazioni manuali di `CinemaId` per validazione, credito e show.
32. `PowerUser` e `Admin` mantengono accesso operativo globale.
33. Tutti i redirect auth/social/reset sono limitati a path interni.
34. Build backend verde.
35. Build frontend verde.
36. Build seeder verde.
37. Suite backend completa verde.
38. `backend/.env.example` documenta tutte le variabili nuove.
39. `status.md` e `changelog.md` sono aggiornati.
40. Eventuali test provider reali non eseguiti sono dichiarati esplicitamente con motivo.
41. Utente autenticato può esportare tutti i suoi dati personali in formato JSON strutturato.
42. Utente può richiedere la cancellazione del proprio account con doppia conferma via email; la cancellazione anonimizza i dati personali ma conserva ordini/biglietti/movimenti credito per obblighi fiscali.
43. Admin può cancellare/anomizzare account utente; non può cancellare l'ultimo admin né lasciare il sistema senza admin.
44. Admin può disabilitare e riabilitare account; non può disabilitare l'ultimo admin.
45. Account anonimizzati non possono effettuare login né social login.
46. Ogni operazione GDPR (export, cancellazione, disable/enable) produce audit log.
47. Account `CinemaStaff` disabilitati o anonimizzati non conservano assegnazioni operative attive.

---

## 12) Prompt Operativo Consigliato

```text
Implementa l'Iterazione 5 descritta in `docs/project/dev_iteration/5/PianoDiLavoro.md`.

Obiettivo: aggiungere gestione credenziali completa, recupero password via email, social login Google aperto agli account Google verificati, social login Microsoft aperto agli account personali Microsoft e agli account work/school, strumenti Admin per creare o promuovere CinemaStaff/PowerUser/Admin in modo sicuro, e autorizzazione operativa CinemaStaff scoped per cinema.

Segui rigorosamente le fasi:
1. preflight auth e mappa superfici di sicurezza;
2. modello dati per password opzionale, provider esterni, token temporanei, state OAuth e audit;
3. infrastruttura token/email account;
4. cambio password e forgot/reset password backend;
5. social login backend Google/Microsoft con OIDC, Google senza vincolo dominio, Microsoft senza filtro dominio/tenant predefinito ma con validazione issuer/tenant/subject e blocco ruoli operativi/elevati;
6. gestione admin utenti con inviti e promozioni controllate;
7. frontend login/reset/profilo/social complete;
8. frontend `utenti.html` AdminOnly;
9. GDPR: cancellazione account, portabilità dati, anonimizzazione e toggle account;
10. CinemaStaff: ruolo operativo con assegnazioni obbligatorie per almeno un cinema, capability ValidateTickets/TopUpCredit/ManageShows, enforcement backend e UI admin;
11. test automatici backend estesi;
12. smoke test runtime e verifica manuale sicurezza;
13. documentazione finale.

Non consentire mai autoregistrazione come CinemaStaff/PowerUser/Admin. Non consentire social login per CinemaStaff/PowerUser/Admin. Un utente con ruolo CinemaStaff deve avere sempre almeno un cinema assegnato attivo e valido. Non salvare token temporanei in chiaro. Non lasciare redirect non validati. Non fidarti mai del CinemaId inviato dal frontend per autorizzare operazioni staff: validazione biglietti, ricarica credito e gestione show devono controllare le assegnazioni attive lato backend. Non rinumerare i valori esistenti di UserRole. Non considerare completata la fase finché build backend/frontend/seeder e suite backend non sono verdi, oppure finché ogni verifica non eseguita è dichiarata esplicitamente con motivazione.
```
