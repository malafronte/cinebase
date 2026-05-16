# FASE 5 - CORS first-class e separazione configurazione frontend/backend

Data: 2026-05-16
Stato: **Completata**

---

## Scopo

Rendere i CORS una superficie architetturale esplicita della 5.2, separandoli definitivamente dalla configurazione pubblica del frontend.

La fase chiude l'accoppiamento ereditato dalla 5.1 tra:

- URL pubblica del frontend usata per link, email, redirect e ritorni browser;
- allowlist delle origini browser autorizzate a chiamare direttamente il backend.

---

## Modifiche applicate

## 1. Nuovo helper condiviso per configurazione frontend/CORS

È stato introdotto `backend/FilmAPI/Services/FrontendEnvironment.cs` come punto unico per:

- leggere `FRONTEND_PUBLIC_BASE_URL`;
- comporre URL frontend assolute per email, callback e ritorni utente;
- leggere e normalizzare `CORS_ALLOWED_ORIGINS`;
- mantenere un fallback locale sicuro su `http://localhost:5001` e `http://127.0.0.1:5001` quando la allowlist non è configurata.

Questo elimina la duplicazione dei vecchi helper `GetFrontendBaseUrl()` sparsi nei servizi backend.

## 2. Policy CORS separata dalla link generation

`backend/FilmAPI/Program.cs` usa ora `FrontendEnvironment.GetAllowedCorsOrigins()`.

Conseguenze:

- la policy `AllowCineBaseFrontend` non deriva più da `FRONTEND_BASE_URL`;
- il backend usa solo `CORS_ALLOWED_ORIGINS` per decidere quali origini browser accettare;
- il modello bearer-token resta invariato e non introduce `AllowCredentials()`;
- gli header esposti restano limitati a `Authorization`.

## 3. Consumer backend migrati a `FRONTEND_PUBLIC_BASE_URL`

I flussi che generano URL frontend pubbliche ora passano tutti da `FrontendEnvironment.BuildFrontendUrl(...)`:

- reset/setup password in `AuthService`;
- conferma cancellazione account in `AccountDeletionService`;
- callback e redirect di social login in `ExternalAuthService` e `AuthEndpoints`;
- inviti admin e setup password in `UserAdminService`;
- ritorni checkout hosted in `PagamentoService`;
- URL/QR di validazione ticket in `BigliettoService`.

Il backend non contiene più riferimenti runtime a `FRONTEND_BASE_URL` o `FRONTEND_ALLOWED_ORIGINS`.

## 4. Configurazione ambiente riallineata

`backend/.env` e `backend/.env.example` usano ora:

- `FRONTEND_PUBLIC_BASE_URL` per il dominio pubblico frontend;
- `CORS_ALLOWED_ORIGINS` per la allowlist browser diretta verso il backend.

Le note chiariscono anche che:

- in produzione direct-to-backend la allowlist deve contenere le origini frontend reali;
- in preview edge same-origin con rewrite `/api` e `/media` il backend può non dover conoscere l'origine preview nel CORS.

## 5. Note edge aggiornate

`frontend/CineBase.Web/edge/README.md` documenta ora esplicitamente la distinzione tra:

- `FRONTEND_PUBLIC_BASE_URL` per il dominio pubblico frontend;
- `CORS_ALLOWED_ORIGINS` per le sole topologie direct-to-backend.

---

## Copertura test aggiunta

È stato aggiunto `tests/backend/Integration/CorsConfigurationIntegrationTests.cs` con verifiche esplicite su:

- request semplici da origine consentita;
- request semplici da origine non consentita;
- preflight `OPTIONS` per upload media con `Authorization` e `Content-Type`;
- preflight da origine non consentita;
- fetch autenticati e upload media con header CORS corretti.

Le verifiche confermano anche che il backend non emette `Access-Control-Allow-Credentials` nel modello corrente bearer-token.

---

## Verifiche eseguite

| Comando | Esito |
| --- | --- |
| `dotnet build backend/FilmAPI/FilmAPI.csproj` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~CorsConfigurationIntegrationTests|FullyQualifiedName~ExternalAuthIntegrationTests|FullyQualifiedName~AccountDeletionIntegrationTests|FullyQualifiedName~AccountTokenIntegrationTests|FullyQualifiedName~CheckoutHostedIntegrationTests|FullyQualifiedName~BigliettoServiceTests" --verbosity minimal` | **OK** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj --verbosity minimal` | **442/442 PASS** |

Nota operativa:

- un primo tentativo dei test mirati è fallito per file lock su `backend/FilmAPI/obj/Debug/net9.0/FilmAPI.dll` perché build e test erano stati lanciati in parallelo sullo stesso progetto; il rilancio sequenziale è andato a buon fine senza errori di codice.

---

## Esito FASE 5

La FASE 5 è completata perché il backend distingue ora in modo netto:

- `FRONTEND_PUBLIC_BASE_URL` per link e ritorni utente;
- `CORS_ALLOWED_ORIGINS` per le origini browser autorizzate.

I CORS sono verificati come requisito di primo livello su dev/direct-to-backend, mentre le preview edge same-origin restano documentate come topologia che può evitare aperture CORS non-prod lato backend.

---

## Riferimenti

- `backend/FilmAPI/Program.cs`
- `backend/FilmAPI/Services/FrontendEnvironment.cs`
- `backend/FilmAPI/Services/AuthService.cs`
- `backend/FilmAPI/Services/AccountDeletionService.cs`
- `backend/FilmAPI/Services/ExternalAuthService.cs`
- `backend/FilmAPI/Services/UserAdminService.cs`
- `backend/FilmAPI/Services/PagamentoService.cs`
- `backend/FilmAPI/Services/BigliettoService.cs`
- `backend/FilmAPI/Endpoints/AuthEndpoints.cs`
- `backend/.env`
- `backend/.env.example`
- `tests/backend/Integration/CorsConfigurationIntegrationTests.cs`
- `docs/project/dev_iteration/5.2/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.2/DecisioneArchitetturale.md`
- `docs/project/dev_iteration/5.2/FASE1_ContrattoRuntimeETopologie.md`
