# Linee Guida per Agente AI - Test Backend FilmAPI

## Obiettivo

Queste linee guida servono a far generare a un agente AI la suite di test di integrazione per FilmAPI evitando i problemi di configurazione gia' incontrati.

---

## 1) Setup Progetto Test (obbligatorio)

1. Usa un progetto test separato: `tests/FilmAPI.Tests.csproj`.
2. Mantieni `TargetFramework` allineato al progetto API: `net9.0`.
3. Pacchetti richiesti nel progetto test:
   - `Microsoft.AspNetCore.Mvc.Testing`
   - `Microsoft.EntityFrameworkCore.Sqlite`
   - `Microsoft.NET.Test.Sdk`
   - `xunit`
   - `xunit.runner.visualstudio`
4. Aggiungi `ProjectReference` al progetto API (`..\FilmAPI.csproj`).

---

## 2) Evitare Contaminazione tra Progetti

Nel progetto API (`FilmAPI.csproj`) escludi la cartella `tests` da tutti gli item rilevanti:

```xml
<ItemGroup>
  <Compile Remove="tests\**\*.cs" />
  <Content Remove="tests\**\*" />
  <None Remove="tests\**\*" />
</ItemGroup>
```

Questo evita errori di compilazione incrociata e warning di copia artifact (`MvcTestingAppManifest.json`).

---

## 3) Requisiti Minimi nel Progetto API

In `Program.cs`:

1. Dichiara in fondo al file:

```csharp
public partial class Program;
```

2. Gestisci versione DB via env var, mantenendo autodetect in runtime reale ma disattivabile nei test:

```csharp
var dbUseAutoDetect = (Environment.GetEnvironmentVariable("DB_USE_AUTODETECT") ?? "true")
    .Equals("true", StringComparison.OrdinalIgnoreCase);
var dbServerVersion = Environment.GetEnvironmentVariable("DB_SERVER_VERSION") ?? "10.11.0-mariadb";

var serverVersion = dbUseAutoDetect
    ? ServerVersion.AutoDetect(connectionString)
    : ServerVersion.Parse(dbServerVersion);
```

---

## 4) Configurazione Ambiente

In `.env` e `.env.example` includi:

```env
DB_USE_AUTODETECT=true
DB_SERVER_VERSION=10.11.0-mariadb
```

Note:
- runtime locale/container `mariadb:lts`: lasciare `DB_USE_AUTODETECT=true`
- test integrazione: impostare `DB_USE_AUTODETECT=false` nella test factory

---

## 5) CustomWebApplicationFactory (pattern consigliato)

Nel progetto test crea `CustomWebApplicationFactory` con queste regole:

1. Usa SQLite in-memory con connessione condivisa aperta per tutta la durata test.
2. Imposta env var test-safe nel costruttore:
   - `DB_USE_AUTODETECT=false`
   - `DB_SERVER_VERSION=10.11.0-mariadb`
3. In `ConfigureWebHost`, rimuovi registrazioni EF precedenti prima di aggiungere SQLite:
   - `IDbContextOptionsConfiguration<FilmDbContext>`
   - `DbContextOptions<FilmDbContext>`
   - `FilmDbContext`
4. Fornisci helper `ResetDatabaseAsync(...)` con `EnsureDeletedAsync` + `EnsureCreatedAsync` per isolamento test.

Se non rimuovi le registrazioni precedenti, puoi ottenere errore:
- provider multipli EF nello stesso container (`Pomelo` + `Sqlite`).

---

## 6) Regole di Implementazione Test

1. Scrivi test endpoint-level con `HttpClient` (no chiamate dirette al DbContext nei test principali).
2. Naming test con ID specifica (`R1_...`, `F3_...`) per tracciabilita'.
3. Ogni test deve fare reset del DB all'inizio.
4. Crea helper riusabili per seed (`CreateRegistaAsync`, `CreateFilmAsync`, ecc.).
5. Asserzioni minime per ogni test:
   - codice HTTP atteso
   - payload atteso (campi chiave)

---

## 7) Mappa Copertura Richiesta

Implementare tutti i casi di `TestSpecification.md`:

- Registi: `R1-R9`
- Films: `F1-F8`
- Cinemas: `C1-C5`
- Proiezioni: `P1-P8`
- Integrati: `E1-E3`

La suite attuale include 33 test totali (32 da specifica + 1 aggiuntivo relazionale utile).

---

## 8) Check di Validazione Finale

Comandi da eseguire:

```bash
dotnet test tests/FilmAPI.Tests.csproj
dotnet test claude-code-test.sln
```

Criterio accettazione:
- tutti i test verdi
- nessun warning ricorrente di copia artifact da `tests` al progetto API

---

## 9) Errori Comuni da Evitare

1. Non usare `InMemory` EF se devi testare vincoli relazionali/unique: preferisci SQLite in-memory.
2. Non lasciare `AutoDetect` attivo nei test.
3. Non dimenticare `public partial class Program;`.
4. Non lasciare la cartella `tests` inclusa nel progetto API.
5. Non cambiare target framework del test in versione diversa dal progetto API.

---

## 10) Prompt Pronto da Dare a un Agente AI

"Implementa o aggiorna i test di integrazione di FilmAPI in `tests/FilmAPI.Tests.csproj` con xUnit + WebApplicationFactory + SQLite in-memory. Copri tutti i casi in `TestSpecification.md` con naming `R1..E3`. Mantieni isolamento test con `ResetDatabaseAsync`. Non usare EF InMemory provider. Non rompere `Program.cs`: deve restare con `public partial class Program;` e gestione `DB_USE_AUTODETECT`/`DB_SERVER_VERSION`. Verifica con `dotnet test tests/FilmAPI.Tests.csproj` e `dotnet test claude-code-test.sln`." 
