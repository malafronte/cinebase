# Testing Report - FilmAPI

## 1. Stato Attuale

La configurazione di testing backend e' stata stabilizzata e i test di integrazione sono ora eseguibili in modo ripetibile.

- Progetto test separato: `tests/FilmAPI.Tests.csproj`
- Infrastruttura: `WebApplicationFactory<Program>` + SQLite in-memory
- Esecuzione: `dotnet test tests/FilmAPI.Tests.csproj`
- Risultato corrente: **33 test totali, 33 passati, 0 falliti**

---

## 2. Problemi Tecnici Risolti

### 2.1 Conflitto tra progetto principale e progetto test

**Problema**
Il progetto principale intercettava file di test in compilazione, causando errori su usings e riferimenti xUnit.

**Fix applicato**
In `FilmAPI.csproj` e' stato aggiunto:

```xml
<ItemGroup>
  <Compile Remove="tests\**\*.cs" />
</ItemGroup>
```

---

### 2.2 Accessibilita' della classe Program per i test

**Problema**
`WebApplicationFactory<Program>` richiede un tipo accessibile nel progetto API Minimal.

**Fix applicato**
In `Program.cs` e' stata dichiarata la classe parziale:

```csharp
public partial class Program;
```

---

### 2.3 Autodetect DB e stabilita' test

**Problema**
`ServerVersion.AutoDetect(connectionString)` e' corretto in runtime reale, ma nei test puo' introdurre dipendenza da connessione esterna.

**Fix applicato**
In `Program.cs` e' stata introdotta configurazione a variabili ambiente:

- `DB_USE_AUTODETECT` (`true`/`false`)
- `DB_SERVER_VERSION` (es. `10.11.0-mariadb`)

Comportamento:
- produzione/dev: autodetect attivo di default
- test: autodetect disattivato via env var impostate nella factory

---

### 2.4 Override provider EF Core nei test

**Problema**
Conflitto provider registrati (`Pomelo.EntityFrameworkCore.MySql` + `Microsoft.EntityFrameworkCore.Sqlite`) nello stesso service provider.

**Fix applicato**
In `tests/CustomWebApplicationFactory.cs`:

- rimozione registrazioni precedenti di `FilmDbContext`
- rimozione configurazione opzioni `IDbContextOptionsConfiguration<FilmDbContext>`
- registrazione `FilmDbContext` con `UseSqlite(_connection)`

---

## 3. Configurazione Ambiente Aggiornata

Aggiornati entrambi i file:

- `.env`
- `.env.example`

con le chiavi:

- `DB_USE_AUTODETECT=true`
- `DB_SERVER_VERSION=10.11.0-mariadb`

Questo mantiene compatibilita' con container `mariadb:lts` e permette fallback esplicito senza perdere l'autodetect in ambiente normale.

---

## 4. Copertura Implementata (TestSpecification)

Test implementati in `tests/ApiIntegrationTests.cs` con naming tracciabile per ID specifica.

### 4.1 Registi

- R1, R2, R3, R4, R5, R6, R7, R8, R9

### 4.2 Films

- F1, F2, F3, F4, F5, F6, F7, F8

### 4.3 Cinemas

- C1, C2, C3, C4, C5

### 4.4 Proiezioni

- P1, P2, P3, P4, P5, P6, P7, P8

### 4.5 Integrati

- E1, E2, E3

Nota: e' presente un test aggiuntivo preesistente per endpoint relazionale regista/film, mantenuto nella suite.

---

## 5. Risultato Esecuzione

Comando eseguito:

```bash
dotnet test tests/FilmAPI.Tests.csproj
```

Esito:

- Totale: 33
- Passati: 33
- Falliti: 0

---

## 6. Gap tra Specifica e Implementazione API

Nessun gap aperto rilevato nella suite attuale rispetto ai casi implementati.

### 6.1 Chiusura gap R9

E' stata aggiunta validazione esplicita nell'endpoint `POST /registi` in `Endpoints/RegistiEndpoints.cs`:

- verifica `Nome`, `Cognome`, `Nazionalita` non vuoti o whitespace
- ritorno `400 BadRequest` in caso di input incompleto

Questo allinea il comportamento applicativo alla specifica R9.

---

## 7. File Coinvolti

- `FilmAPI.csproj`
- `Program.cs`
- `.env.example`
- `tests/FilmAPI.Tests.csproj`
- `tests/CustomWebApplicationFactory.cs`
- `tests/ApiIntegrationTests.cs`

---

## 8. Conclusione

La pipeline di test e' stata ripristinata e resa affidabile. La suite copre l'intera specifica endpoint indicata in `TestSpecification.md` (con un test aggiuntivo) e risulta completamente verde.

*Report aggiornato il 16/03/2026*
