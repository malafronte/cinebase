# Migrazione .NET 9 → .NET 10 — Percorso A (solo TFM)

Data: 2026-05-24
Branch: `dev_iteration_5_3`

## Contesto

Il progetto CineBase era target `.NET 9.0` su 4 progetti:
- `backend/FilmAPI/FilmAPI.csproj` (ASP.NET Core Web API, 14 package NuGet)
- `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` (console app seeder)
- `frontend/CineBase.Web/CineBase.Web.csproj` (ASP.NET Core static file host)
- `tests/backend/FilmAPI.Tests.csproj` (566 test di integrazione)

Il SDK `.NET 10.0.300` era già installato e attivo come default (`dotnet --version` → `10.0.300`). Nessun `global.json` pinnava la versione SDK.

## Blocco noto: Pomelo.EntityFrameworkCore.MySql

La dipendenza critica è `Pomelo.EntityFrameworkCore.MySql` v9.0.0, che dichiara compatibilità con:
- **EF Core**: 9.0.x
- **.NET**: 8.0+

Al momento della migrazione (maggio 2026), su NuGet l'ultima versione disponibile è la **9.0.0** (rilasciata il 2025-08-17). Non esiste una versione 10.0.0 né preview pubbliche per EF Core 10.

Questo esclude un upgrade completo dei package (Percorso B), perché Pomelo 9.0.0 dipende transitivamente da EF Core 9.0.x e NuGet rifiuterebbe la risoluzione con EF Core 10.

## Approccio adottato — Percorso A

**Solo cambio TFM, nessun upgrade package.** Il runtime .NET 10 è backward-compatible con assembly compilati per TFM inferiori (`net8.0`, `net9.0`). Pomelo 9.0.0 + EF Core 9.0.11 girano su .NET 10 senza modifiche.

### Modifiche effettuate

| File | Modifica |
|---|---|
| `backend/FilmAPI/FilmAPI.csproj` | `<TargetFramework>net9.0</TargetFramework>` → `net10.0` |
| `backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj` | `<TargetFramework>net9.0</TargetFramework>` → `net10.0` |
| `frontend/CineBase.Web/CineBase.Web.csproj` | `<TargetFramework>net9.0</TargetFramework>` → `net10.0` |
| `tests/backend/FilmAPI.Tests.csproj` | `<TargetFramework>net9.0</TargetFramework>` → `net10.0` |
| `tests/backend/Integration/CustomWebApplicationFactory.cs:23` | `WebApplicationFactory<Program>` → `WebApplicationFactory<FilmDbContext>` |
| `backend/FilmAPI/Services/SeatHoldService.cs` | `!` → null check espliciti (`if (show.Sala == null)`) |

### Problematica CS0433 — Tipo `Program` ambiguo

**Errore**: `error CS0433: The type 'Program' exists in both 'CineBase.Web' and 'FilmAPI'`

**Causa**: In .NET 10 entrambi i progetti generano una classe `Program` pubblica nella root namespace (top-level statements). Il progetto di test referenzia entrambi e `WebApplicationFactory<Program>` diventa ambiguo.

**Soluzione**: `WebApplicationFactory<T>` usa `T` solo per individuare l'entry assembly. Sostituito `Program` con `FilmDbContext` (tipo presente solo in `FilmAPI.Data`, non in `CineBase.Web`).

### Gestione warning CS8602

I 4 warning pre-esistenti (`Dereference of a possibly null reference`) su `show.Sala.IsAttiva` e `show.Film.Stato` sono stati risolti con null check espliciti anziché `!` (null-forgiving operator):

```csharp
if (show.Sala == null)
    throw new InvalidOperationException("Dati sala non caricati per questo show.");

if (show.Film == null)
    throw new InvalidOperationException("Dati film non caricati per questo show.");
```

Questo approccio è preferibile al `!` perché:
- Se qualcuno rimuove accidentalmente l'`Include`, l'errore è esplicito e immediato
- Non sopprime il warning ma lo risolve con una guardia reale
- Documenta l'intent: questi campi DEVONO essere caricati via `Include`

## Verifiche

| Comando | Esito |
|---|---|
| `dotnet build --verbosity minimal` | **0 Warning, 0 Error** |
| `dotnet test tests/backend/FilmAPI.Tests.csproj` | **566/566 PASS** (runtime `net10.0`) |
| `npx playwright test` | **47/47 PASS** |

## Strategia futura — Percorso B

Quando Pomelo rilascerà la versione 10.0.0 (con dipendenza da EF Core 10.x), sarà possibile completare la migrazione con l'upgrade dei package.

### Passaggi previsti

1. **Aspettare il rilascio di Pomelo 10.0.0 su NuGet** — monitorare il [repository GitHub](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql) e la [issue #2016](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/issues/2016)

2. **Upgrade package**:
   ```
   Pomelo.EntityFrameworkCore.MySql 9.0.0 → 10.0.0
   Microsoft.AspNetCore.Authentication.JwtBearer 9.0.11 → 10.0.x
   Microsoft.AspNetCore.OpenApi 9.0.11 → 10.0.x
   Microsoft.EntityFrameworkCore.Design 9.0.11 → 10.0.x
   Microsoft.AspNetCore.Mvc.Testing 9.0.11 → 10.0.x
   Microsoft.EntityFrameworkCore.InMemory 9.0.11 → 10.0.x
   Microsoft.EntityFrameworkCore.Sqlite 9.0.11 → 10.0.x
   Microsoft.IdentityModel.Protocols.OpenIdConnect 8.18.0 → verificare compatibilità
   ```

3. **Verificare package terzi** per compatibilità .NET 10:
   - `ZXing.Net 0.16.11` — poco manutenuto, rischio medio. Valutare fork o sostituzione.
   - `Moq 4.20.72` — da verificare, rischio basso.
   - `QuestPDF`, `Stripe.net`, `MailKit`, `BCrypt.Net-Next`, `DotNetEnv`, `QRCoder` — rischio basso, generalmente reattivi alle nuove major.
   - `xunit 2.9.2`, `FluentAssertions 8.8.0`, `coverlet 6.0.4` — tooling di test, rischio medio.

4. **Verificare breaking changes di ASP.NET Core 10**:
   - Serializzazione JSON (System.Text.Json può cambiare default)
   - Middleware pipeline (ordine, nuovi middleware obbligatori)
   - Autenticazione JWT (cambiamenti a `TokenValidationParameters`)
   - CORS (possibili restrizioni aggiuntive)
   - Analizzatori più severi (warning-as-error su nuovi pattern)

5. **Eseguire build e suite test completa** e verificare 0 warning, 0 errori.

### Tempistiche stimate

Pomelo segue tipicamente il ciclo di rilascio di EF Core con 1-3 mesi di ritardo. Con .NET 10 e EF Core 10 attesi in GA a novembre 2026, una versione stabile di Pomelo 10.0.0 è prevedibile per fine 2026 / inizio 2027. Le nightly build potrebbero essere disponibili prima tramite il feed Azure DevOps del progetto.
