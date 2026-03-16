# AI Testing Quick Guide (Short)

## Goal

Generate and run FilmAPI integration tests without breaking project setup.

## Do This

1. Use a separate test project: `tests/FilmAPI.Tests.csproj` on `net9.0`.
2. Use packages: `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.EntityFrameworkCore.Sqlite`, `xunit`, `Microsoft.NET.Test.Sdk`.
3. Keep `Program` testable with `public partial class Program;` in `Program.cs`.
4. Keep runtime DB config env-based:
   - `DB_USE_AUTODETECT` (default `true`)
   - `DB_SERVER_VERSION` (default `10.11.0-mariadb`)
5. In tests, force:
   - `DB_USE_AUTODETECT=false`
   - `DB_SERVER_VERSION=10.11.0-mariadb`
6. In `CustomWebApplicationFactory`, remove existing EF registrations before adding SQLite.
7. Use SQLite in-memory (not EF InMemory provider) to test relational/unique constraints.
8. Reset DB per test (`EnsureDeleted` + `EnsureCreated`) for isolation.
9. Keep tests endpoint-level via `HttpClient`, with naming mapped to spec IDs (`R1..E3`).
10. Ensure API project excludes `tests` folder from build items in `FilmAPI.csproj`:

```xml
<ItemGroup>
  <Compile Remove="tests\**\*.cs" />
  <Content Remove="tests\**\*" />
  <None Remove="tests\**\*" />
</ItemGroup>
```

## Final Checks

```bash
dotnet test tests/FilmAPI.Tests.csproj
dotnet test claude-code-test.sln
```

Both must pass.
