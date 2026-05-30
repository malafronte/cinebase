# FASE 7 - Report Test Docker Compose

Data esecuzione (UTC): 2026-05-30T07:04:31Z

## Ambiente

- Repository: `CineBase`
- Branch: `dev_iteration_6`
- Compose file: `docker-compose.yml`
- Env file base: `.env.docker.example`
- Project name isolato: `cinebase-fase7-smoke`
- Porte smoke isolate: backend `http://localhost:39383`, frontend `http://localhost:46457`, Mailpit `http://localhost:40163`

## Sintesi

- Simulazione clone-and-run eseguita con reset completo volumi e rebuild dello stack.
- Tempo bootstrap fino a backend `ready` e frontend `/healthz`: **69.5 s**.
- Home pubblica raggiungibile: **True**.
- Catalogo seedato disponibile: **50 film**.
- Programmazione disponibile: **7968 show**.
- Provider OAuth esposti in baseline: **0**.
- Email di registrazione verificata in Mailpit per `compose-smoke-937a87168a5d@cinebase.test`.
- Upload copertina persistente verificato con path `/media/covers/933408bd-3c24-4cc0-a13d-da5e5caded3b.png` prima e dopo `docker compose restart filmapi`.
- Reseed `--reset-shows --force` verificato: show prima `7968`, show dopo `7968`.
- Reset completo `down -v` + `up -d` rieseguito in **4.3 s** con catalogo nuovamente presente (**50 film**).

## Esiti F7

| ID | Verifica | Esito | Note |
| --- | --- | --- | --- |
| F7-1 | `docker compose down -v && docker compose up -d --build` | **OK** | Stack ricreato da zero senza DB host preesistente; reset finale `down -v` + `up -d` rieseguito con successo |
| F7-2 | `GET http://localhost:46457/` | **OK** | Home pubblica con film in evidenza caricati |
| F7-3 | `GET http://localhost:39383/api/films` | **OK** | Catalogo JSON non vuoto dopo seed snapshot |
| F7-4 | Login `admin@cinebase.it` / password seedata | **OK** | Login API e navigazione admin browser riusciti |
| F7-5 | Registrazione o reset password | **OK** | Email catturata da Mailpit con subject `CineBase - Verifica la tua email` |
| F7-6 | Upload copertina film + restart backend | **OK** | File media ancora servito dopo restart container backend |
| F7-7 | `docker compose run --rm seeder --reset-shows --force` | **OK** | Reseed completato e conteggio show ancora coerente |
| F7-8 | Verifica UI login con OAuth non configurato | **OK** | Pulsanti Google/Microsoft nascosti quando `/api/auth/external/providers` restituisce `[]` |

## Stato stack

```text
NAME                                  IMAGE                               COMMAND                  SERVICE        CREATED              STATUS                        PORTS
cinebase-fase7-smoke-cinebase-web-1   cinebase-fase7-smoke-cinebase-web   "dotnet CineBase.Web…"   cinebase-web   About a minute ago   Up 47 seconds (healthy)       0.0.0.0:46457->8080/tcp, [::]:46457->8080/tcp
cinebase-fase7-smoke-filmapi-1        cinebase-fase7-smoke-filmapi        "dotnet FilmAPI.dll"     filmapi        About a minute ago   Up 40 seconds (healthy)       0.0.0.0:39383->8080/tcp, [::]:39383->8080/tcp
cinebase-fase7-smoke-mailpit-1        axllent/mailpit                     "/mailpit"               mailpit        About a minute ago   Up About a minute (healthy)   0.0.0.0:40163->8025/tcp, [::]:40163->8025/tcp
cinebase-fase7-smoke-mariadb-1        mariadb:10.11                       "docker-entrypoint.s…"   mariadb        About a minute ago   Up About a minute (healthy)   3306/tcp
cinebase-fase7-smoke-seeder-1         cinebase-fase7-smoke-seeder         "dotnet FilmApiSeede…"   seeder         About a minute ago   Exited (0) 48 seconds ago
```

## Osservazioni

- La simulazione conferma il percorso `clone repository -> docker compose up -d --build` come bootstrap locale usabile.
- Per rendere F7-8 verificabile end-to-end è stato necessario allineare la UI login/registrazione alla lista provider realmente esposta dal backend.
- L'ordine osservato resta coerente con la FASE 6: backend `ready` prima del job `seeder`, frontend dopo il completamento del one-shot.

## Estratti log rilevanti

### filmapi

```text
filmapi-1  | warn: Microsoft.EntityFrameworkCore.Model.Validation[10400]
filmapi-1  |       Sensitive data logging is enabled. Log entries and exception messages may include sensitive application data; this mode should only be enabled during development.
filmapi-1  | warn: 05/30/2026 07:06:43.501 CoreEventId.SensitiveDataLoggingEnabledWarning[10400] (Microsoft.EntityFrameworkCore.Infrastructure) 
filmapi-1  |       Sensitive data logging is enabled. Log entries and exception messages may include sensitive application data; this mode should only be enabled during development.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT GET_LOCK('__film-api-db_EFMigrationsLock', 259200)
filmapi-1  | info: 05/30/2026 07:06:44.249 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT GET_LOCK('__film-api-db_EFMigrationsLock', 259200)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (
filmapi-1  |           `MigrationId` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ProductVersion` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK___EFMigrationsHistory` PRIMARY KEY (`MigrationId`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.373 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (
filmapi-1  |           `MigrationId` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ProductVersion` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK___EFMigrationsHistory` PRIMARY KEY (`MigrationId`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (5ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA='film-api-db' AND TABLE_NAME='__EFMigrationsHistory';
filmapi-1  | info: 05/30/2026 07:06:44.413 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (5ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA='film-api-db' AND TABLE_NAME='__EFMigrationsHistory';
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (8ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `MigrationId`, `ProductVersion`
filmapi-1  |       FROM `__EFMigrationsHistory`
filmapi-1  |       ORDER BY `MigrationId`;
filmapi-1  | info: 05/30/2026 07:06:44.426 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (8ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `MigrationId`, `ProductVersion`
filmapi-1  |       FROM `__EFMigrationsHistory`
filmapi-1  |       ORDER BY `MigrationId`;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260312120556_InitialCreate'.
filmapi-1  | info: 05/30/2026 07:06:44.441 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260312120556_InitialCreate'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER DATABASE CHARACTER SET utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.469 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER DATABASE CHARACTER SET utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (11ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Cinemas` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Nome` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Indirizzo` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Citta` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Cinemas` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.481 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (11ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Cinemas` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Nome` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Indirizzo` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Citta` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Cinemas` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (8ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Registi` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Cognome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Nazionalita` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Registi` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.488 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (8ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Registi` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Cognome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Nazionalita` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Registi` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Films` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Titolo` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `DataProduzione` datetime(6) NOT NULL,
filmapi-1  |           `RegistaId` int NOT NULL,
filmapi-1  |           `Durata` int NOT NULL,
filmapi-1  |           `CopertinaPath` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `FilmatoPath` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_Films` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Films_Registi_RegistaId` FOREIGN KEY (`RegistaId`) REFERENCES `Registi` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.501 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Films` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Titolo` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `DataProduzione` datetime(6) NOT NULL,
filmapi-1  |           `RegistaId` int NOT NULL,
filmapi-1  |           `Durata` int NOT NULL,
filmapi-1  |           `CopertinaPath` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `FilmatoPath` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_Films` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Films_Registi_RegistaId` FOREIGN KEY (`RegistaId`) REFERENCES `Registi` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Proiezioni` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `Data` datetime(6) NOT NULL,
filmapi-1  |           `Ora` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Proiezioni` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Proiezioni_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Proiezioni_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.517 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Proiezioni` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `Data` datetime(6) NOT NULL,
filmapi-1  |           `Ora` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Proiezioni` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Proiezioni_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Proiezioni_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Films_RegistaId` ON `Films` (`RegistaId`);
filmapi-1  | info: 05/30/2026 07:06:44.539 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Films_RegistaId` ON `Films` (`RegistaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Proiezioni_CinemaId_FilmId_Data_Ora` ON `Proiezioni` (`CinemaId`, `FilmId`, `Data`, `Ora`);
filmapi-1  | info: 05/30/2026 07:06:44.561 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Proiezioni_CinemaId_FilmId_Data_Ora` ON `Proiezioni` (`CinemaId`, `FilmId`, `Data`, `Ora`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Proiezioni_FilmId` ON `Proiezioni` (`FilmId`);
filmapi-1  | info: 05/30/2026 07:06:44.582 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Proiezioni_FilmId` ON `Proiezioni` (`FilmId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (3ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260312120556_InitialCreate', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:44.586 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (3ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260312120556_InitialCreate', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260406071504_AddCategorieAndAuth'.
filmapi-1  | info: 05/30/2026 07:06:44.586 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260406071504_AddCategorieAndAuth'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (8ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Categorie` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Categorie` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.617 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (8ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Categorie` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Categorie` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Users` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Email` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `PasswordHash` longtext CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Cognome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Telefono` varchar(20) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `Ruolo` int NOT NULL,
filmapi-1  |           `DataRegistrazione` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Users` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.626 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Users` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Email` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `PasswordHash` longtext CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Cognome` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Telefono` varchar(20) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `Ruolo` int NOT NULL,
filmapi-1  |           `DataRegistrazione` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Users` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `FilmCategorie` (
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `CategoriaId` int NOT NULL,
filmapi-1  |           CONSTRAINT `PK_FilmCategorie` PRIMARY KEY (`FilmId`, `CategoriaId`),
filmapi-1  |           CONSTRAINT `FK_FilmCategorie_Categorie_CategoriaId` FOREIGN KEY (`CategoriaId`) REFERENCES `Categorie` (`Id`) ON DELETE CASCADE,
filmapi-1  |           CONSTRAINT `FK_FilmCategorie_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.639 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `FilmCategorie` (
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `CategoriaId` int NOT NULL,
filmapi-1  |           CONSTRAINT `PK_FilmCategorie` PRIMARY KEY (`FilmId`, `CategoriaId`),
filmapi-1  |           CONSTRAINT `FK_FilmCategorie_Categorie_CategoriaId` FOREIGN KEY (`CategoriaId`) REFERENCES `Categorie` (`Id`) ON DELETE CASCADE,
filmapi-1  |           CONSTRAINT `FK_FilmCategorie_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Prenotazioni` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ProiezioneId` int NOT NULL,
filmapi-1  |           `NumeroPosti` int NOT NULL,
filmapi-1  |           `Note` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `DataPrenotazione` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Prenotazioni` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Prenotazioni_Proiezioni_ProiezioneId` FOREIGN KEY (`ProiezioneId`) REFERENCES `Proiezioni` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Prenotazioni_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.654 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Prenotazioni` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ProiezioneId` int NOT NULL,
filmapi-1  |           `NumeroPosti` int NOT NULL,
filmapi-1  |           `Note` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `DataPrenotazione` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Prenotazioni` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Prenotazioni_Proiezioni_ProiezioneId` FOREIGN KEY (`ProiezioneId`) REFERENCES `Proiezioni` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Prenotazioni_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `RefreshTokens` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Token` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ExpiresAt` datetime(6) NOT NULL,
filmapi-1  |           `CreatedAt` datetime(6) NOT NULL,
filmapi-1  |           `RevokedAt` datetime(6) NULL,
filmapi-1  |           CONSTRAINT `PK_RefreshTokens` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_RefreshTokens_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:44.669 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `RefreshTokens` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Token` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ExpiresAt` datetime(6) NOT NULL,
filmapi-1  |           `CreatedAt` datetime(6) NOT NULL,
filmapi-1  |           `RevokedAt` datetime(6) NULL,
filmapi-1  |           CONSTRAINT `PK_RefreshTokens` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_RefreshTokens_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Categorie_Nome` ON `Categorie` (`Nome`);
filmapi-1  | info: 05/30/2026 07:06:44.689 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Categorie_Nome` ON `Categorie` (`Nome`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_FilmCategorie_CategoriaId` ON `FilmCategorie` (`CategoriaId`);
filmapi-1  | info: 05/30/2026 07:06:44.709 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_FilmCategorie_CategoriaId` ON `FilmCategorie` (`CategoriaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Prenotazioni_ProiezioneId` ON `Prenotazioni` (`ProiezioneId`);
filmapi-1  | info: 05/30/2026 07:06:44.731 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Prenotazioni_ProiezioneId` ON `Prenotazioni` (`ProiezioneId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Prenotazioni_UserId` ON `Prenotazioni` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:44.753 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Prenotazioni_UserId` ON `Prenotazioni` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (39ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_RefreshTokens_Token` ON `RefreshTokens` (`Token`);
filmapi-1  | info: 05/30/2026 07:06:44.793 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (39ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_RefreshTokens_Token` ON `RefreshTokens` (`Token`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_RefreshTokens_UserId` ON `RefreshTokens` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:44.814 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_RefreshTokens_UserId` ON `RefreshTokens` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Users_Email` ON `Users` (`Email`);
filmapi-1  | info: 05/30/2026 07:06:44.833 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Users_Email` ON `Users` (`Email`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260406071504_AddCategorieAndAuth', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:44.835 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260406071504_AddCategorieAndAuth', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260413200358_AddRefreshTokenDeviceId'.
filmapi-1  | info: 05/30/2026 07:06:44.835 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260413200358_AddRefreshTokenDeviceId'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `RefreshTokens` ADD `DeviceId` varchar(128) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'web-default';
filmapi-1  | info: 05/30/2026 07:06:44.862 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `RefreshTokens` ADD `DeviceId` varchar(128) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'web-default';
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE RefreshTokens SET DeviceId = 'web-default' WHERE DeviceId = '';
filmapi-1  | info: 05/30/2026 07:06:44.863 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE RefreshTokens SET DeviceId = 'web-default' WHERE DeviceId = '';
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_RefreshTokens_UserId_DeviceId` ON `RefreshTokens` (`UserId`, `DeviceId`);
filmapi-1  | info: 05/30/2026 07:06:44.885 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_RefreshTokens_UserId_DeviceId` ON `RefreshTokens` (`UserId`, `DeviceId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260413200358_AddRefreshTokenDeviceId', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:44.888 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260413200358_AddRefreshTokenDeviceId', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260416171534_AddMultisalaTicketing'.
filmapi-1  | info: 05/30/2026 07:06:44.888 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260416171534_AddMultisalaTicketing'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `CinemaPreferitoId` int NULL;
filmapi-1  | info: 05/30/2026 07:06:44.973 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `CinemaPreferitoId` int NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `CreditoResiduo` decimal(10,2) NOT NULL DEFAULT 0.0;
filmapi-1  | info: 05/30/2026 07:06:44.988 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `CreditoResiduo` decimal(10,2) NOT NULL DEFAULT 0.0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `CastText` varchar(2000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:45.004 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `CastText` varchar(2000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `DataRilascio` date NULL;
filmapi-1  | info: 05/30/2026 07:06:45.018 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `DataRilascio` date NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `DescrizioneLunga` varchar(2000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:45.033 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `DescrizioneLunga` varchar(2000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `CodiceLocale` varchar(50) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:45.049 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `CodiceLocale` varchar(50) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `Latitudine` double NULL;
filmapi-1  | info: 05/30/2026 07:06:45.065 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `Latitudine` double NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `Longitudine` double NULL;
filmapi-1  | info: 05/30/2026 07:06:45.082 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `Longitudine` double NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `Telefono` varchar(20) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:45.096 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Cinemas` ADD `Telefono` varchar(20) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Sale` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `NumeroProgressivo` int NOT NULL,
filmapi-1  |           `TipoSala` int NOT NULL,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `Supplemento` decimal(10,2) NOT NULL,
filmapi-1  |           `IsAttiva` tinyint(1) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Sale` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Sale_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.108 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Sale` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `NumeroProgressivo` int NOT NULL,
filmapi-1  |           `TipoSala` int NOT NULL,
filmapi-1  |           `Nome` varchar(100) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `Supplemento` decimal(10,2) NOT NULL,
filmapi-1  |           `IsAttiva` tinyint(1) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Sale` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Sale_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `SalaPosti` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `SalaId` int NOT NULL,
filmapi-1  |           `Settore` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Fila` int NOT NULL,
filmapi-1  |           `Numero` int NOT NULL,
filmapi-1  |           `PosX` int NULL,
filmapi-1  |           `PosY` int NULL,
filmapi-1  |           `IsWheelchair` tinyint(1) NOT NULL,
filmapi-1  |           `IsAttivo` tinyint(1) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_SalaPosti` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_SalaPosti_Sale_SalaId` FOREIGN KEY (`SalaId`) REFERENCES `Sale` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.120 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `SalaPosti` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `SalaId` int NOT NULL,
filmapi-1  |           `Settore` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Fila` int NOT NULL,
filmapi-1  |           `Numero` int NOT NULL,
filmapi-1  |           `PosX` int NULL,
filmapi-1  |           `PosY` int NULL,
filmapi-1  |           `IsWheelchair` tinyint(1) NOT NULL,
filmapi-1  |           `IsAttivo` tinyint(1) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_SalaPosti` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_SalaPosti_Sale_SalaId` FOREIGN KEY (`SalaId`) REFERENCES `Sale` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Shows` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `SalaId` int NOT NULL,
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `StartAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `DurataMinutiSnapshot` int NOT NULL,
filmapi-1  |           `PrezzoBase` decimal(10,2) NOT NULL,
filmapi-1  |           `SupplementoSala` decimal(10,2) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Shows` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Shows_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Shows_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Shows_Sale_SalaId` FOREIGN KEY (`SalaId`) REFERENCES `Sale` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.137 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Shows` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `SalaId` int NOT NULL,
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `StartAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `DurataMinutiSnapshot` int NOT NULL,
filmapi-1  |           `PrezzoBase` decimal(10,2) NOT NULL,
filmapi-1  |           `SupplementoSala` decimal(10,2) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_Shows` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Shows_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Shows_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Shows_Sale_SalaId` FOREIGN KEY (`SalaId`) REFERENCES `Sale` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Ordini` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CodiceOrdine` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `SalaId` int NOT NULL,
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `HoldToken` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `NumeroBiglietti` int NOT NULL,
filmapi-1  |           `TotaleLordo` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoCredito` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoCarta` decimal(10,2) NOT NULL,
filmapi-1  |           `StripePaymentIntentId` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `IdempotencyKey` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `Stato` int NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `PaidAtUtc` datetime(6) NULL,
filmapi-1  |           `TicketEmailSentAtUtc` datetime(6) NULL,
filmapi-1  |           `TicketEmailLastError` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_Ordini` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Ordini_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Sale_SalaId` FOREIGN KEY (`SalaId`) REFERENCES `Sale` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.165 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Ordini` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `CodiceOrdine` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `SalaId` int NOT NULL,
filmapi-1  |           `FilmId` int NOT NULL,
filmapi-1  |           `HoldToken` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `NumeroBiglietti` int NOT NULL,
filmapi-1  |           `TotaleLordo` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoCredito` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoCarta` decimal(10,2) NOT NULL,
filmapi-1  |           `StripePaymentIntentId` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `IdempotencyKey` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `Stato` int NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `PaidAtUtc` datetime(6) NULL,
filmapi-1  |           `TicketEmailSentAtUtc` datetime(6) NULL,
filmapi-1  |           `TicketEmailLastError` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_Ordini` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Ordini_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Films_FilmId` FOREIGN KEY (`FilmId`) REFERENCES `Films` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Sale_SalaId` FOREIGN KEY (`SalaId`) REFERENCES `Sale` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Ordini_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Biglietti` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `OrdineId` int NOT NULL,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `SalaPostoId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `CodiceBiglietto` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `BarcodeValue` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `PrezzoBase` decimal(10,2) NOT NULL,
filmapi-1  |           `Supplemento` decimal(10,2) NOT NULL,
filmapi-1  |           `PrezzoTotale` decimal(10,2) NOT NULL,
filmapi-1  |           `Stato` int NOT NULL,
filmapi-1  |           `ValidatoAtUtc` datetime(6) NULL,
filmapi-1  |           `ValidatoDaUserId` int NULL,
filmapi-1  |           `ValidatoCinemaId` int NULL,
filmapi-1  |           CONSTRAINT `PK_Biglietti` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Biglietti_Cinemas_ValidatoCinemaId` FOREIGN KEY (`ValidatoCinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE CASCADE,
filmapi-1  |           CONSTRAINT `FK_Biglietti_SalaPosti_SalaPostoId` FOREIGN KEY (`SalaPostoId`) REFERENCES `SalaPosti` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Users_ValidatoDaUserId` FOREIGN KEY (`ValidatoDaUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.191 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `Biglietti` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `OrdineId` int NOT NULL,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `SalaPostoId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `CodiceBiglietto` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `BarcodeValue` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `PrezzoBase` decimal(10,2) NOT NULL,
filmapi-1  |           `Supplemento` decimal(10,2) NOT NULL,
filmapi-1  |           `PrezzoTotale` decimal(10,2) NOT NULL,
filmapi-1  |           `Stato` int NOT NULL,
filmapi-1  |           `ValidatoAtUtc` datetime(6) NULL,
filmapi-1  |           `ValidatoDaUserId` int NULL,
filmapi-1  |           `ValidatoCinemaId` int NULL,
filmapi-1  |           CONSTRAINT `PK_Biglietti` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_Biglietti_Cinemas_ValidatoCinemaId` FOREIGN KEY (`ValidatoCinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE CASCADE,
filmapi-1  |           CONSTRAINT `FK_Biglietti_SalaPosti_SalaPostoId` FOREIGN KEY (`SalaPostoId`) REFERENCES `SalaPosti` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_Biglietti_Users_ValidatoDaUserId` FOREIGN KEY (`ValidatoDaUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `MovimentiCredito` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Tipo` int NOT NULL,
filmapi-1  |           `Importo` decimal(10,2) NOT NULL,
filmapi-1  |           `SaldoPre` decimal(10,2) NOT NULL,
filmapi-1  |           `SaldoPost` decimal(10,2) NOT NULL,
filmapi-1  |           `OperatoreUserId` int NULL,
filmapi-1  |           `CinemaId` int NULL,
filmapi-1  |           `OrdineId` int NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `Note` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_MovimentiCredito` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Users_OperatoreUserId` FOREIGN KEY (`OperatoreUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.213 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `MovimentiCredito` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Tipo` int NOT NULL,
filmapi-1  |           `Importo` decimal(10,2) NOT NULL,
filmapi-1  |           `SaldoPre` decimal(10,2) NOT NULL,
filmapi-1  |           `SaldoPost` decimal(10,2) NOT NULL,
filmapi-1  |           `OperatoreUserId` int NULL,
filmapi-1  |           `CinemaId` int NULL,
filmapi-1  |           `OrdineId` int NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `Note` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_MovimentiCredito` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Users_OperatoreUserId` FOREIGN KEY (`OperatoreUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_MovimentiCredito_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ShowPostiStato` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `SalaPostoId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Stato` int NOT NULL,
filmapi-1  |           `HoldToken` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `ScadeAtUtc` datetime(6) NULL,
filmapi-1  |           `OrdineId` int NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_ShowPostiStato` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_SalaPosti_SalaPostoId` FOREIGN KEY (`SalaPostoId`) REFERENCES `SalaPosti` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE CASCADE,
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:45.234 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ShowPostiStato` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `SalaPostoId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Stato` int NOT NULL,
filmapi-1  |           `HoldToken` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `ScadeAtUtc` datetime(6) NULL,
filmapi-1  |           `OrdineId` int NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_ShowPostiStato` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_SalaPosti_SalaPostoId` FOREIGN KEY (`SalaPostoId`) REFERENCES `SalaPosti` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE CASCADE,
filmapi-1  |           CONSTRAINT `FK_ShowPostiStato_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Users_CinemaPreferitoId` ON `Users` (`CinemaPreferitoId`);
filmapi-1  | info: 05/30/2026 07:06:45.260 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Users_CinemaPreferitoId` ON `Users` (`CinemaPreferitoId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (30ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Biglietti_CodiceBiglietto` ON `Biglietti` (`CodiceBiglietto`);
filmapi-1  | info: 05/30/2026 07:06:45.291 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (30ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Biglietti_CodiceBiglietto` ON `Biglietti` (`CodiceBiglietto`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_OrdineId` ON `Biglietti` (`OrdineId`);
filmapi-1  | info: 05/30/2026 07:06:45.318 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_OrdineId` ON `Biglietti` (`OrdineId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_SalaPostoId` ON `Biglietti` (`SalaPostoId`);
filmapi-1  | info: 05/30/2026 07:06:45.343 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_SalaPostoId` ON `Biglietti` (`SalaPostoId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Biglietti_ShowId_SalaPostoId` ON `Biglietti` (`ShowId`, `SalaPostoId`);
filmapi-1  | info: 05/30/2026 07:06:45.368 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Biglietti_ShowId_SalaPostoId` ON `Biglietti` (`ShowId`, `SalaPostoId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (36ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_UserId` ON `Biglietti` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:45.404 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (36ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_UserId` ON `Biglietti` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (55ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_ValidatoCinemaId` ON `Biglietti` (`ValidatoCinemaId`);
filmapi-1  | info: 05/30/2026 07:06:45.460 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (55ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_ValidatoCinemaId` ON `Biglietti` (`ValidatoCinemaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (33ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_ValidatoDaUserId` ON `Biglietti` (`ValidatoDaUserId`);
filmapi-1  | info: 05/30/2026 07:06:45.494 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (33ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_ValidatoDaUserId` ON `Biglietti` (`ValidatoDaUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (39ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_CinemaId` ON `MovimentiCredito` (`CinemaId`);
filmapi-1  | info: 05/30/2026 07:06:45.534 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (39ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_CinemaId` ON `MovimentiCredito` (`CinemaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_OperatoreUserId` ON `MovimentiCredito` (`OperatoreUserId`);
filmapi-1  | info: 05/30/2026 07:06:45.558 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_OperatoreUserId` ON `MovimentiCredito` (`OperatoreUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_OrdineId` ON `MovimentiCredito` (`OrdineId`);
filmapi-1  | info: 05/30/2026 07:06:45.579 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_OrdineId` ON `MovimentiCredito` (`OrdineId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_UserId` ON `MovimentiCredito` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:45.601 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_MovimentiCredito_UserId` ON `MovimentiCredito` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_CinemaId` ON `Ordini` (`CinemaId`);
filmapi-1  | info: 05/30/2026 07:06:45.623 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_CinemaId` ON `Ordini` (`CinemaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Ordini_CodiceOrdine` ON `Ordini` (`CodiceOrdine`);
filmapi-1  | info: 05/30/2026 07:06:45.644 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Ordini_CodiceOrdine` ON `Ordini` (`CodiceOrdine`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_FilmId` ON `Ordini` (`FilmId`);
filmapi-1  | info: 05/30/2026 07:06:45.662 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_FilmId` ON `Ordini` (`FilmId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Ordini_IdempotencyKey` ON `Ordini` (`IdempotencyKey`);
filmapi-1  | info: 05/30/2026 07:06:45.682 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Ordini_IdempotencyKey` ON `Ordini` (`IdempotencyKey`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_SalaId` ON `Ordini` (`SalaId`);
filmapi-1  | info: 05/30/2026 07:06:45.704 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_SalaId` ON `Ordini` (`SalaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_ShowId` ON `Ordini` (`ShowId`);
filmapi-1  | info: 05/30/2026 07:06:45.728 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_ShowId` ON `Ordini` (`ShowId`);
filmapi-1  | info: 05/30/2026 07:06:45.749 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_UserId` ON `Ordini` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Ordini_UserId` ON `Ordini` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_SalaPosti_SalaId_Settore_Fila_Numero` ON `SalaPosti` (`SalaId`, `Settore`, `Fila`, `Numero`);
filmapi-1  | info: 05/30/2026 07:06:45.775 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_SalaPosti_SalaId_Settore_Fila_Numero` ON `SalaPosti` (`SalaId`, `Settore`, `Fila`, `Numero`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Sale_CinemaId_NumeroProgressivo` ON `Sale` (`CinemaId`, `NumeroProgressivo`);
filmapi-1  | info: 05/30/2026 07:06:45.797 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Sale_CinemaId_NumeroProgressivo` ON `Sale` (`CinemaId`, `NumeroProgressivo`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_HoldToken` ON `ShowPostiStato` (`HoldToken`);
filmapi-1  | info: 05/30/2026 07:06:45.819 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_HoldToken` ON `ShowPostiStato` (`HoldToken`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_OrdineId` ON `ShowPostiStato` (`OrdineId`);
filmapi-1  | info: 05/30/2026 07:06:45.842 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_OrdineId` ON `ShowPostiStato` (`OrdineId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_SalaPostoId` ON `ShowPostiStato` (`SalaPostoId`);
filmapi-1  | info: 05/30/2026 07:06:45.862 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_SalaPostoId` ON `ShowPostiStato` (`SalaPostoId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_ScadeAtUtc` ON `ShowPostiStato` (`ScadeAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:45.884 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_ScadeAtUtc` ON `ShowPostiStato` (`ScadeAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ShowPostiStato_ShowId_SalaPostoId` ON `ShowPostiStato` (`ShowId`, `SalaPostoId`);
filmapi-1  | info: 05/30/2026 07:06:45.905 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ShowPostiStato_ShowId_SalaPostoId` ON `ShowPostiStato` (`ShowId`, `SalaPostoId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_UserId` ON `ShowPostiStato` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:45.925 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowPostiStato_UserId` ON `ShowPostiStato` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Shows_CinemaId_SalaId_StartAtUtc` ON `Shows` (`CinemaId`, `SalaId`, `StartAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:45.945 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Shows_CinemaId_SalaId_StartAtUtc` ON `Shows` (`CinemaId`, `SalaId`, `StartAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Shows_FilmId` ON `Shows` (`FilmId`);
filmapi-1  | info: 05/30/2026 07:06:45.965 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Shows_FilmId` ON `Shows` (`FilmId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Shows_SalaId` ON `Shows` (`SalaId`);
filmapi-1  | info: 05/30/2026 07:06:45.986 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Shows_SalaId` ON `Shows` (`SalaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (31ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD CONSTRAINT `FK_Users_Cinemas_CinemaPreferitoId` FOREIGN KEY (`CinemaPreferitoId`) REFERENCES `Cinemas` (`Id`) ON DELETE SET NULL;
filmapi-1  | info: 05/30/2026 07:06:46.017 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (31ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD CONSTRAINT `FK_Users_Cinemas_CinemaPreferitoId` FOREIGN KEY (`CinemaPreferitoId`) REFERENCES `Cinemas` (`Id`) ON DELETE SET NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (7ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       -- =====================================================
filmapi-1  |       -- DATA MIGRATION: AddMultisalaTicketing
filmapi-1  |       -- This handles:
filmapi-1  |       -- 1. Backfill CreditoResiduo = 0 for existing users
filmapi-1  |       -- 2. Create default 'Sala 1' for each cinema that doesn't have any sale
filmapi-1  |       -- 3. Migrate legacy Proiezioni to Shows with conflict handling
filmapi-1  |       -- =====================================================
filmapi-1  |       
filmapi-1  |       -- 1. Backfill CreditoResiduo = 0 for existing users
filmapi-1  |       UPDATE Users SET CreditoResiduo = 0 WHERE CreditoResiduo IS NULL;
filmapi-1  |       
filmapi-1  |       -- 2. Create default 'Sala 1' for each cinema that doesn't have any sale
filmapi-1  |       INSERT INTO Sale (CinemaId, NumeroProgressivo, TipoSala, Nome, Supplemento, IsAttiva)
filmapi-1  |       SELECT c.Id, 1, 0, 'Sala 1', 0, true
filmapi-1  |       FROM Cinemas c
filmapi-1  |       WHERE NOT EXISTS (SELECT 1 FROM Sale s WHERE s.CinemaId = c.Id);
filmapi-1  |       
filmapi-1  |       -- 3. Build legacy slots (StartAt + EndAt from Data/Ora + durata film)
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyProiezioni;
filmapi-1  |       CREATE TEMPORARY TABLE _LegacyProiezioni (
filmapi-1  |           ProiezioneId INT NOT NULL PRIMARY KEY,
filmapi-1  |           CinemaId INT NOT NULL,
filmapi-1  |           FilmId INT NOT NULL,
filmapi-1  |           StartAtUtc DATETIME NOT NULL,
filmapi-1  |           EndAtUtc DATETIME NOT NULL,
filmapi-1  |           DurataMinuti INT NOT NULL
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       INSERT INTO _LegacyProiezioni (ProiezioneId, CinemaId, FilmId, StartAtUtc, EndAtUtc, DurataMinuti)
filmapi-1  |       SELECT
filmapi-1  |           p.Id,
filmapi-1  |           p.CinemaId,
filmapi-1  |           p.FilmId,
filmapi-1  |           DATE_ADD(DATE(p.Data), INTERVAL TIME_TO_SEC(TIME(p.Ora)) SECOND) AS StartAtUtc,
filmapi-1  |           DATE_ADD(
filmapi-1  |               DATE_ADD(DATE(p.Data), INTERVAL TIME_TO_SEC(TIME(p.Ora)) SECOND),
filmapi-1  |               INTERVAL COALESCE(f.Durata, 120) MINUTE
filmapi-1  |           ) AS EndAtUtc,
filmapi-1  |           COALESCE(f.Durata, 120) AS DurataMinuti
filmapi-1  |       FROM Proiezioni p
filmapi-1  |       INNER JOIN Films f ON f.Id = p.FilmId;
filmapi-1  |       
filmapi-1  |       -- 4. Mark overlaps/conflicts for Sala 1 assignment
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyConflitti;
filmapi-1  |       CREATE TEMPORARY TABLE _LegacyConflitti (
filmapi-1  |           ProiezioneId INT NOT NULL PRIMARY KEY,
filmapi-1  |           CinemaId INT NOT NULL,
filmapi-1  |           FilmId INT NOT NULL,
filmapi-1  |           StartAtUtc DATETIME NOT NULL,
filmapi-1  |           DurataMinuti INT NOT NULL
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       INSERT INTO _LegacyConflitti (ProiezioneId, CinemaId, FilmId, StartAtUtc, DurataMinuti)
filmapi-1  |       SELECT
filmapi-1  |           lp.ProiezioneId,
filmapi-1  |           lp.CinemaId,
filmapi-1  |           lp.FilmId,
filmapi-1  |           lp.StartAtUtc,
filmapi-1  |           lp.DurataMinuti
filmapi-1  |       FROM _LegacyProiezioni lp
filmapi-1  |       WHERE EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM _LegacyProiezioni lp2
filmapi-1  |           WHERE lp2.CinemaId = lp.CinemaId
filmapi-1  |             AND lp2.ProiezioneId <> lp.ProiezioneId
filmapi-1  |             AND lp.StartAtUtc < lp2.EndAtUtc
filmapi-1  |             AND lp.EndAtUtc > lp2.StartAtUtc
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       -- 5. Non-conflicting Proiezioni -> Sala 1
filmapi-1  |       INSERT INTO Shows (CinemaId, SalaId, FilmId, StartAtUtc, DurataMinutiSnapshot, PrezzoBase, SupplementoSala)
filmapi-1  |       SELECT
filmapi-1  |           lp.CinemaId,
filmapi-1  |           s1.Id AS SalaId,
filmapi-1  |           lp.FilmId,
filmapi-1  |           lp.StartAtUtc,
filmapi-1  |           lp.DurataMinuti,
filmapi-1  |           8.50,
filmapi-1  |           0
filmapi-1  |       FROM _LegacyProiezioni lp
filmapi-1  |       INNER JOIN Sale s1
filmapi-1  |           ON s1.CinemaId = lp.CinemaId
filmapi-1  |          AND s1.NumeroProgressivo = 1
filmapi-1  |       LEFT JOIN _LegacyConflitti lc
filmapi-1  |           ON lc.ProiezioneId = lp.ProiezioneId
filmapi-1  |       WHERE lc.ProiezioneId IS NULL
filmapi-1  |         AND NOT EXISTS (
filmapi-1  |             SELECT 1
filmapi-1  |             FROM Shows sh
filmapi-1  |             WHERE sh.CinemaId = lp.CinemaId
filmapi-1  |               AND sh.SalaId = s1.Id
filmapi-1  |               AND sh.StartAtUtc = lp.StartAtUtc
filmapi-1  |         );
filmapi-1  |       
filmapi-1  |       -- 6. Conflicting Proiezioni -> auto-migrate salas (one sala per conflicting show)
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyAssegnazioniConflitti;
filmapi-1  |       CREATE TEMPORARY TABLE _LegacyAssegnazioniConflitti (
filmapi-1  |           ProiezioneId INT NOT NULL PRIMARY KEY,
filmapi-1  |           CinemaId INT NOT NULL,
filmapi-1  |           FilmId INT NOT NULL,
filmapi-1  |           StartAtUtc DATETIME NOT NULL,
filmapi-1  |           DurataMinuti INT NOT NULL,
filmapi-1  |           NumeroProgressivo INT NOT NULL,
filmapi-1  |           KEY IX_Conflitti_Cinema_Numero (CinemaId, NumeroProgressivo)
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       INSERT INTO _LegacyAssegnazioniConflitti (ProiezioneId, CinemaId, FilmId, StartAtUtc, DurataMinuti, NumeroProgressivo)
filmapi-1  |       SELECT
filmapi-1  |           lc.ProiezioneId,
filmapi-1  |           lc.CinemaId,
filmapi-1  |           lc.FilmId,
filmapi-1  |           lc.StartAtUtc,
filmapi-1  |           lc.DurataMinuti,
filmapi-1  |           base.MaxNumeroProgressivo + ROW_NUMBER() OVER (
filmapi-1  |               PARTITION BY lc.CinemaId
filmapi-1  |               ORDER BY lc.StartAtUtc, lc.ProiezioneId
filmapi-1  |           ) AS NumeroProgressivo
filmapi-1  |       FROM _LegacyConflitti lc
filmapi-1  |       INNER JOIN (
filmapi-1  |           SELECT c.Id AS CinemaId, COALESCE(MAX(s.NumeroProgressivo), 0) AS MaxNumeroProgressivo
filmapi-1  |           FROM Cinemas c
filmapi-1  |           LEFT JOIN Sale s ON s.CinemaId = c.Id
filmapi-1  |           GROUP BY c.Id
filmapi-1  |       ) base ON base.CinemaId = lc.CinemaId;
filmapi-1  |       
filmapi-1  |       INSERT INTO Sale (CinemaId, NumeroProgressivo, TipoSala, Nome, Supplemento, IsAttiva)
filmapi-1  |       SELECT
filmapi-1  |           ac.CinemaId,
filmapi-1  |           ac.NumeroProgressivo,
filmapi-1  |           0,
filmapi-1  |           CONCAT('Sala auto-migrata ', ac.NumeroProgressivo),
filmapi-1  |           0,
filmapi-1  |           true
filmapi-1  |       FROM _LegacyAssegnazioniConflitti ac
filmapi-1  |       LEFT JOIN Sale s
filmapi-1  |           ON s.CinemaId = ac.CinemaId
filmapi-1  |          AND s.NumeroProgressivo = ac.NumeroProgressivo
filmapi-1  |       WHERE s.Id IS NULL;
filmapi-1  |       
filmapi-1  |       INSERT INTO Shows (CinemaId, SalaId, FilmId, StartAtUtc, DurataMinutiSnapshot, PrezzoBase, SupplementoSala)
filmapi-1  |       SELECT
filmapi-1  |           ac.CinemaId,
filmapi-1  |           s.Id AS SalaId,
filmapi-1  |           ac.FilmId,
filmapi-1  |           ac.StartAtUtc,
filmapi-1  |           ac.DurataMinuti,
filmapi-1  |           8.50,
filmapi-1  |           0
filmapi-1  |       FROM _LegacyAssegnazioniConflitti ac
filmapi-1  |       INNER JOIN Sale s
filmapi-1  |           ON s.CinemaId = ac.CinemaId
filmapi-1  |          AND s.NumeroProgressivo = ac.NumeroProgressivo
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM Shows sh
filmapi-1  |           WHERE sh.CinemaId = ac.CinemaId
filmapi-1  |             AND sh.SalaId = s.Id
filmapi-1  |             AND sh.StartAtUtc = ac.StartAtUtc
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyAssegnazioniConflitti;
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyConflitti;
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyProiezioni;
filmapi-1  | info: 05/30/2026 07:06:46.026 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (7ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       -- =====================================================
filmapi-1  |       -- DATA MIGRATION: AddMultisalaTicketing
filmapi-1  |       -- This handles:
filmapi-1  |       -- 1. Backfill CreditoResiduo = 0 for existing users
filmapi-1  |       -- 2. Create default 'Sala 1' for each cinema that doesn't have any sale
filmapi-1  |       -- 3. Migrate legacy Proiezioni to Shows with conflict handling
filmapi-1  |       -- =====================================================
filmapi-1  |       
filmapi-1  |       -- 1. Backfill CreditoResiduo = 0 for existing users
filmapi-1  |       UPDATE Users SET CreditoResiduo = 0 WHERE CreditoResiduo IS NULL;
filmapi-1  |       
filmapi-1  |       -- 2. Create default 'Sala 1' for each cinema that doesn't have any sale
filmapi-1  |       INSERT INTO Sale (CinemaId, NumeroProgressivo, TipoSala, Nome, Supplemento, IsAttiva)
filmapi-1  |       SELECT c.Id, 1, 0, 'Sala 1', 0, true
filmapi-1  |       FROM Cinemas c
filmapi-1  |       WHERE NOT EXISTS (SELECT 1 FROM Sale s WHERE s.CinemaId = c.Id);
filmapi-1  |       
filmapi-1  |       -- 3. Build legacy slots (StartAt + EndAt from Data/Ora + durata film)
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyProiezioni;
filmapi-1  |       CREATE TEMPORARY TABLE _LegacyProiezioni (
filmapi-1  |           ProiezioneId INT NOT NULL PRIMARY KEY,
filmapi-1  |           CinemaId INT NOT NULL,
filmapi-1  |           FilmId INT NOT NULL,
filmapi-1  |           StartAtUtc DATETIME NOT NULL,
filmapi-1  |           EndAtUtc DATETIME NOT NULL,
filmapi-1  |           DurataMinuti INT NOT NULL
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       INSERT INTO _LegacyProiezioni (ProiezioneId, CinemaId, FilmId, StartAtUtc, EndAtUtc, DurataMinuti)
filmapi-1  |       SELECT
filmapi-1  |           p.Id,
filmapi-1  |           p.CinemaId,
filmapi-1  |           p.FilmId,
filmapi-1  |           DATE_ADD(DATE(p.Data), INTERVAL TIME_TO_SEC(TIME(p.Ora)) SECOND) AS StartAtUtc,
filmapi-1  |           DATE_ADD(
filmapi-1  |               DATE_ADD(DATE(p.Data), INTERVAL TIME_TO_SEC(TIME(p.Ora)) SECOND),
filmapi-1  |               INTERVAL COALESCE(f.Durata, 120) MINUTE
filmapi-1  |           ) AS EndAtUtc,
filmapi-1  |           COALESCE(f.Durata, 120) AS DurataMinuti
filmapi-1  |       FROM Proiezioni p
filmapi-1  |       INNER JOIN Films f ON f.Id = p.FilmId;
filmapi-1  |       
filmapi-1  |       -- 4. Mark overlaps/conflicts for Sala 1 assignment
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyConflitti;
filmapi-1  |       CREATE TEMPORARY TABLE _LegacyConflitti (
filmapi-1  |           ProiezioneId INT NOT NULL PRIMARY KEY,
filmapi-1  |           CinemaId INT NOT NULL,
filmapi-1  |           FilmId INT NOT NULL,
filmapi-1  |           StartAtUtc DATETIME NOT NULL,
filmapi-1  |           DurataMinuti INT NOT NULL
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       INSERT INTO _LegacyConflitti (ProiezioneId, CinemaId, FilmId, StartAtUtc, DurataMinuti)
filmapi-1  |       SELECT
filmapi-1  |           lp.ProiezioneId,
filmapi-1  |           lp.CinemaId,
filmapi-1  |           lp.FilmId,
filmapi-1  |           lp.StartAtUtc,
filmapi-1  |           lp.DurataMinuti
filmapi-1  |       FROM _LegacyProiezioni lp
filmapi-1  |       WHERE EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM _LegacyProiezioni lp2
filmapi-1  |           WHERE lp2.CinemaId = lp.CinemaId
filmapi-1  |             AND lp2.ProiezioneId <> lp.ProiezioneId
filmapi-1  |             AND lp.StartAtUtc < lp2.EndAtUtc
filmapi-1  |             AND lp.EndAtUtc > lp2.StartAtUtc
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       -- 5. Non-conflicting Proiezioni -> Sala 1
filmapi-1  |       INSERT INTO Shows (CinemaId, SalaId, FilmId, StartAtUtc, DurataMinutiSnapshot, PrezzoBase, SupplementoSala)
filmapi-1  |       SELECT
filmapi-1  |           lp.CinemaId,
filmapi-1  |           s1.Id AS SalaId,
filmapi-1  |           lp.FilmId,
filmapi-1  |           lp.StartAtUtc,
filmapi-1  |           lp.DurataMinuti,
filmapi-1  |           8.50,
filmapi-1  |           0
filmapi-1  |       FROM _LegacyProiezioni lp
filmapi-1  |       INNER JOIN Sale s1
filmapi-1  |           ON s1.CinemaId = lp.CinemaId
filmapi-1  |          AND s1.NumeroProgressivo = 1
filmapi-1  |       LEFT JOIN _LegacyConflitti lc
filmapi-1  |           ON lc.ProiezioneId = lp.ProiezioneId
filmapi-1  |       WHERE lc.ProiezioneId IS NULL
filmapi-1  |         AND NOT EXISTS (
filmapi-1  |             SELECT 1
filmapi-1  |             FROM Shows sh
filmapi-1  |             WHERE sh.CinemaId = lp.CinemaId
filmapi-1  |               AND sh.SalaId = s1.Id
filmapi-1  |               AND sh.StartAtUtc = lp.StartAtUtc
filmapi-1  |         );
filmapi-1  |       
filmapi-1  |       -- 6. Conflicting Proiezioni -> auto-migrate salas (one sala per conflicting show)
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyAssegnazioniConflitti;
filmapi-1  |       CREATE TEMPORARY TABLE _LegacyAssegnazioniConflitti (
filmapi-1  |           ProiezioneId INT NOT NULL PRIMARY KEY,
filmapi-1  |           CinemaId INT NOT NULL,
filmapi-1  |           FilmId INT NOT NULL,
filmapi-1  |           StartAtUtc DATETIME NOT NULL,
filmapi-1  |           DurataMinuti INT NOT NULL,
filmapi-1  |           NumeroProgressivo INT NOT NULL,
filmapi-1  |           KEY IX_Conflitti_Cinema_Numero (CinemaId, NumeroProgressivo)
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       INSERT INTO _LegacyAssegnazioniConflitti (ProiezioneId, CinemaId, FilmId, StartAtUtc, DurataMinuti, NumeroProgressivo)
filmapi-1  |       SELECT
filmapi-1  |           lc.ProiezioneId,
filmapi-1  |           lc.CinemaId,
filmapi-1  |           lc.FilmId,
filmapi-1  |           lc.StartAtUtc,
filmapi-1  |           lc.DurataMinuti,
filmapi-1  |           base.MaxNumeroProgressivo + ROW_NUMBER() OVER (
filmapi-1  |               PARTITION BY lc.CinemaId
filmapi-1  |               ORDER BY lc.StartAtUtc, lc.ProiezioneId
filmapi-1  |           ) AS NumeroProgressivo
filmapi-1  |       FROM _LegacyConflitti lc
filmapi-1  |       INNER JOIN (
filmapi-1  |           SELECT c.Id AS CinemaId, COALESCE(MAX(s.NumeroProgressivo), 0) AS MaxNumeroProgressivo
filmapi-1  |           FROM Cinemas c
filmapi-1  |           LEFT JOIN Sale s ON s.CinemaId = c.Id
filmapi-1  |           GROUP BY c.Id
filmapi-1  |       ) base ON base.CinemaId = lc.CinemaId;
filmapi-1  |       
filmapi-1  |       INSERT INTO Sale (CinemaId, NumeroProgressivo, TipoSala, Nome, Supplemento, IsAttiva)
filmapi-1  |       SELECT
filmapi-1  |           ac.CinemaId,
filmapi-1  |           ac.NumeroProgressivo,
filmapi-1  |           0,
filmapi-1  |           CONCAT('Sala auto-migrata ', ac.NumeroProgressivo),
filmapi-1  |           0,
filmapi-1  |           true
filmapi-1  |       FROM _LegacyAssegnazioniConflitti ac
filmapi-1  |       LEFT JOIN Sale s
filmapi-1  |           ON s.CinemaId = ac.CinemaId
filmapi-1  |          AND s.NumeroProgressivo = ac.NumeroProgressivo
filmapi-1  |       WHERE s.Id IS NULL;
filmapi-1  |       
filmapi-1  |       INSERT INTO Shows (CinemaId, SalaId, FilmId, StartAtUtc, DurataMinutiSnapshot, PrezzoBase, SupplementoSala)
filmapi-1  |       SELECT
filmapi-1  |           ac.CinemaId,
filmapi-1  |           s.Id AS SalaId,
filmapi-1  |           ac.FilmId,
filmapi-1  |           ac.StartAtUtc,
filmapi-1  |           ac.DurataMinuti,
filmapi-1  |           8.50,
filmapi-1  |           0
filmapi-1  |       FROM _LegacyAssegnazioniConflitti ac
filmapi-1  |       INNER JOIN Sale s
filmapi-1  |           ON s.CinemaId = ac.CinemaId
filmapi-1  |          AND s.NumeroProgressivo = ac.NumeroProgressivo
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM Shows sh
filmapi-1  |           WHERE sh.CinemaId = ac.CinemaId
filmapi-1  |             AND sh.SalaId = s.Id
filmapi-1  |             AND sh.StartAtUtc = ac.StartAtUtc
filmapi-1  |       );
filmapi-1  |       
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyAssegnazioniConflitti;
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyConflitti;
filmapi-1  |       DROP TEMPORARY TABLE IF EXISTS _LegacyProiezioni;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (4ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260416171534_AddMultisalaTicketing', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:46.030 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (4ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260416171534_AddMultisalaTicketing', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260419152609_AddStripeCheckoutFieldsToOrdine'.
filmapi-1  | info: 05/30/2026 07:06:46.030 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260419152609_AddStripeCheckoutFieldsToOrdine'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `CheckoutCompletedAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:46.072 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `CheckoutCompletedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `CheckoutExpiresAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:46.088 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `CheckoutExpiresAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `CreditoRiservato` decimal(10,2) NOT NULL DEFAULT 0.0;
filmapi-1  | info: 05/30/2026 07:06:46.104 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `CreditoRiservato` decimal(10,2) NOT NULL DEFAULT 0.0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `LastPaymentError` varchar(1000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:46.118 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `LastPaymentError` varchar(1000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `StripeCheckoutSessionId` varchar(120) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:46.136 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Ordini` ADD `StripeCheckoutSessionId` varchar(120) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260419152609_AddStripeCheckoutFieldsToOrdine', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:46.137 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260419152609_AddStripeCheckoutFieldsToOrdine', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260505170828_DropLegacyProiezionePrenotazioneTables'.
filmapi-1  | info: 05/30/2026 07:06:46.137 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260505170828_DropLegacyProiezionePrenotazioneTables'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       DROP TABLE `Prenotazioni`;
filmapi-1  | info: 05/30/2026 07:06:46.181 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       DROP TABLE `Prenotazioni`;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       DROP TABLE `Proiezioni`;
filmapi-1  | info: 05/30/2026 07:06:46.195 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       DROP TABLE `Proiezioni`;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (3ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260505170828_DropLegacyProiezionePrenotazioneTables', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:46.198 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (3ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260505170828_DropLegacyProiezionePrenotazioneTables', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:46.198 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260509071409_AddAccountSecurityAndExternalLogins'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260509071409_AddAccountSecurityAndExternalLogins'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (60ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` MODIFY COLUMN `PasswordHash` longtext CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:46.410 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (60ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` MODIFY COLUMN `PasswordHash` longtext CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `AuthVersion` int NOT NULL DEFAULT 0;
filmapi-1  | info: 05/30/2026 07:06:46.437 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `AuthVersion` int NOT NULL DEFAULT 0;
filmapi-1  | info: 05/30/2026 07:06:46.467 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (29ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `EmailVerifiedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (29ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `EmailVerifiedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `IsDisabled` tinyint(1) NOT NULL DEFAULT FALSE;
filmapi-1  | info: 05/30/2026 07:06:46.484 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `IsDisabled` tinyint(1) NOT NULL DEFAULT FALSE;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `LastLoginAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:46.507 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `LastLoginAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `LastLoginProvider` varchar(30) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:46.522 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `LastLoginProvider` varchar(30) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `LocalCredentialsEnabled` tinyint(1) NOT NULL DEFAULT FALSE;
filmapi-1  | info: 05/30/2026 07:06:46.537 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `LocalCredentialsEnabled` tinyint(1) NOT NULL DEFAULT FALSE;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `MustChangePassword` tinyint(1) NOT NULL DEFAULT FALSE;
filmapi-1  | info: 05/30/2026 07:06:46.552 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `MustChangePassword` tinyint(1) NOT NULL DEFAULT FALSE;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `NormalizedEmail` varchar(255) CHARACTER SET utf8mb4 NOT NULL DEFAULT '';
filmapi-1  | info: 05/30/2026 07:06:46.569 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `NormalizedEmail` varchar(255) CHARACTER SET utf8mb4 NOT NULL DEFAULT '';
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `PasswordChangedAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:46.585 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `PasswordChangedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE Users SET NormalizedEmail = UPPER(Email) WHERE NormalizedEmail = '';
filmapi-1  | info: 05/30/2026 07:06:46.586 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE Users SET NormalizedEmail = UPPER(Email) WHERE NormalizedEmail = '';
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE Users SET LocalCredentialsEnabled = 1 WHERE PasswordHash IS NOT NULL;
filmapi-1  | info: 05/30/2026 07:06:46.587 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE Users SET LocalCredentialsEnabled = 1 WHERE PasswordHash IS NOT NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `AccountActionTokens` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Purpose` int NOT NULL,
filmapi-1  |           `TokenHash` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ExpiresAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `UsedAtUtc` datetime(6) NULL,
filmapi-1  |           `RevokedAtUtc` datetime(6) NULL,
filmapi-1  |           `CreatedByUserId` int NULL,
filmapi-1  |           `RequestIp` varchar(64) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `UserAgent` varchar(512) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_AccountActionTokens` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_AccountActionTokens_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_AccountActionTokens_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:46.603 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `AccountActionTokens` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Purpose` int NOT NULL,
filmapi-1  |           `TokenHash` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ExpiresAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `UsedAtUtc` datetime(6) NULL,
filmapi-1  |           `RevokedAtUtc` datetime(6) NULL,
filmapi-1  |           `CreatedByUserId` int NULL,
filmapi-1  |           `RequestIp` varchar(64) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `UserAgent` varchar(512) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_AccountActionTokens` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_AccountActionTokens_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_AccountActionTokens_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ExternalAuthExchangeCodes` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `CodeHash` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `RedirectPath` varchar(512) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ExpiresAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ConsumedAtUtc` datetime(6) NULL,
filmapi-1  |           `Provider` int NOT NULL,
filmapi-1  |           CONSTRAINT `PK_ExternalAuthExchangeCodes` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ExternalAuthExchangeCodes_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:46.616 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ExternalAuthExchangeCodes` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `CodeHash` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `RedirectPath` varchar(512) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ExpiresAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ConsumedAtUtc` datetime(6) NULL,
filmapi-1  |           `Provider` int NOT NULL,
filmapi-1  |           CONSTRAINT `PK_ExternalAuthExchangeCodes` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ExternalAuthExchangeCodes_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ExternalAuthStates` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Provider` int NOT NULL,
filmapi-1  |           `StateHash` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `CodeVerifier` varchar(256) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Nonce` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `RedirectPath` varchar(512) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ExpiresAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ConsumedAtUtc` datetime(6) NULL,
filmapi-1  |           `RequestIp` varchar(64) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `UserAgent` varchar(512) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_ExternalAuthStates` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:46.627 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ExternalAuthStates` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `Provider` int NOT NULL,
filmapi-1  |           `StateHash` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `CodeVerifier` varchar(256) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Nonce` varchar(128) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `RedirectPath` varchar(512) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ExpiresAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ConsumedAtUtc` datetime(6) NULL,
filmapi-1  |           `RequestIp` varchar(64) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `UserAgent` varchar(512) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_ExternalAuthStates` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `UserExternalLogins` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Provider` int NOT NULL,
filmapi-1  |           `ProviderUserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ProviderTenantId` varchar(255) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `EmailAtLogin` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `LinkedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `LastLoginAtUtc` datetime(6) NULL,
filmapi-1  |           `RevokedAtUtc` datetime(6) NULL,
filmapi-1  |           CONSTRAINT `PK_UserExternalLogins` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_UserExternalLogins_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:46.639 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `UserExternalLogins` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Provider` int NOT NULL,
filmapi-1  |           `ProviderUserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ProviderTenantId` varchar(255) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `EmailAtLogin` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `LinkedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `LastLoginAtUtc` datetime(6) NULL,
filmapi-1  |           `RevokedAtUtc` datetime(6) NULL,
filmapi-1  |           CONSTRAINT `PK_UserExternalLogins` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_UserExternalLogins_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `UserSecurityAuditLogs` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NULL,
filmapi-1  |           `ActorUserId` int NULL,
filmapi-1  |           `EventType` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Provider` varchar(30) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `IpAddress` varchar(64) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `UserAgent` varchar(512) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `MetadataJson` varchar(4000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_UserSecurityAuditLogs` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_UserSecurityAuditLogs_Users_ActorUserId` FOREIGN KEY (`ActorUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserSecurityAuditLogs_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:46.665 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `UserSecurityAuditLogs` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NULL,
filmapi-1  |           `ActorUserId` int NULL,
filmapi-1  |           `EventType` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Provider` varchar(30) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `IpAddress` varchar(64) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `UserAgent` varchar(512) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `MetadataJson` varchar(4000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_UserSecurityAuditLogs` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_UserSecurityAuditLogs_Users_ActorUserId` FOREIGN KEY (`ActorUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserSecurityAuditLogs_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:46.689 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Users_NormalizedEmail` ON `Users` (`NormalizedEmail`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Users_NormalizedEmail` ON `Users` (`NormalizedEmail`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_AccountActionTokens_CreatedByUserId` ON `AccountActionTokens` (`CreatedByUserId`);
filmapi-1  | info: 05/30/2026 07:06:46.712 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_AccountActionTokens_CreatedByUserId` ON `AccountActionTokens` (`CreatedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_AccountActionTokens_TokenHash` ON `AccountActionTokens` (`TokenHash`);
filmapi-1  | info: 05/30/2026 07:06:46.738 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_AccountActionTokens_TokenHash` ON `AccountActionTokens` (`TokenHash`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_AccountActionTokens_UserId_Purpose_ExpiresAtUtc` ON `AccountActionTokens` (`UserId`, `Purpose`, `ExpiresAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:46.763 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_AccountActionTokens_UserId_Purpose_ExpiresAtUtc` ON `AccountActionTokens` (`UserId`, `Purpose`, `ExpiresAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ExternalAuthExchangeCodes_CodeHash` ON `ExternalAuthExchangeCodes` (`CodeHash`);
filmapi-1  | info: 05/30/2026 07:06:46.788 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ExternalAuthExchangeCodes_CodeHash` ON `ExternalAuthExchangeCodes` (`CodeHash`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ExternalAuthExchangeCodes_UserId` ON `ExternalAuthExchangeCodes` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:46.806 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ExternalAuthExchangeCodes_UserId` ON `ExternalAuthExchangeCodes` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ExternalAuthStates_StateHash` ON `ExternalAuthStates` (`StateHash`);
filmapi-1  | info: 05/30/2026 07:06:46.821 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ExternalAuthStates_StateHash` ON `ExternalAuthStates` (`StateHash`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserExternalLogins_EmailAtLogin` ON `UserExternalLogins` (`EmailAtLogin`);
filmapi-1  | info: 05/30/2026 07:06:46.839 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserExternalLogins_EmailAtLogin` ON `UserExternalLogins` (`EmailAtLogin`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_UserExternalLogins_Provider_ProviderUserId` ON `UserExternalLogins` (`Provider`, `ProviderUserId`);
filmapi-1  | info: 05/30/2026 07:06:46.856 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_UserExternalLogins_Provider_ProviderUserId` ON `UserExternalLogins` (`Provider`, `ProviderUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserExternalLogins_UserId_Provider` ON `UserExternalLogins` (`UserId`, `Provider`);
filmapi-1  | info: 05/30/2026 07:06:46.875 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserExternalLogins_UserId_Provider` ON `UserExternalLogins` (`UserId`, `Provider`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserSecurityAuditLogs_ActorUserId_CreatedAtUtc` ON `UserSecurityAuditLogs` (`ActorUserId`, `CreatedAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:46.894 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserSecurityAuditLogs_ActorUserId_CreatedAtUtc` ON `UserSecurityAuditLogs` (`ActorUserId`, `CreatedAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserSecurityAuditLogs_EventType_CreatedAtUtc` ON `UserSecurityAuditLogs` (`EventType`, `CreatedAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:46.910 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserSecurityAuditLogs_EventType_CreatedAtUtc` ON `UserSecurityAuditLogs` (`EventType`, `CreatedAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserSecurityAuditLogs_UserId_CreatedAtUtc` ON `UserSecurityAuditLogs` (`UserId`, `CreatedAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:46.929 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserSecurityAuditLogs_UserId_CreatedAtUtc` ON `UserSecurityAuditLogs` (`UserId`, `CreatedAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260509071409_AddAccountSecurityAndExternalLogins', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:46.931 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260509071409_AddAccountSecurityAndExternalLogins', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260510101610_AddAccountDeletionFields'.
filmapi-1  | info: 05/30/2026 07:06:46.931 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260510101610_AddAccountDeletionFields'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `AnonymizedAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:46.976 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `AnonymizedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510101610_AddAccountDeletionFields', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:46.978 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510101610_AddAccountDeletionFields', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260510115820_AddCinemaStaffAssignments'.
filmapi-1  | info: 05/30/2026 07:06:46.978 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260510115820_AddCinemaStaffAssignments'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `UserCinemaAssignments` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `CanValidateTickets` tinyint(1) NOT NULL,
filmapi-1  |           `CanTopUpCredit` tinyint(1) NOT NULL,
filmapi-1  |           `CanManageShows` tinyint(1) NOT NULL,
filmapi-1  |           `IsActive` tinyint(1) NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CreatedByUserId` int NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NULL,
filmapi-1  |           `UpdatedByUserId` int NULL,
filmapi-1  |           `RevokedAtUtc` datetime(6) NULL,
filmapi-1  |           `RevokedByUserId` int NULL,
filmapi-1  |           `Notes` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_UserCinemaAssignments` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_RevokedByUserId` FOREIGN KEY (`RevokedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_UpdatedByUserId` FOREIGN KEY (`UpdatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:47.080 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (27ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `UserCinemaAssignments` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `CinemaId` int NOT NULL,
filmapi-1  |           `CanValidateTickets` tinyint(1) NOT NULL,
filmapi-1  |           `CanTopUpCredit` tinyint(1) NOT NULL,
filmapi-1  |           `CanManageShows` tinyint(1) NOT NULL,
filmapi-1  |           `IsActive` tinyint(1) NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CreatedByUserId` int NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NULL,
filmapi-1  |           `UpdatedByUserId` int NULL,
filmapi-1  |           `RevokedAtUtc` datetime(6) NULL,
filmapi-1  |           `RevokedByUserId` int NULL,
filmapi-1  |           `Notes` varchar(500) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           CONSTRAINT `PK_UserCinemaAssignments` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Cinemas_CinemaId` FOREIGN KEY (`CinemaId`) REFERENCES `Cinemas` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_RevokedByUserId` FOREIGN KEY (`RevokedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_UpdatedByUserId` FOREIGN KEY (`UpdatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_UserCinemaAssignments_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_CinemaId_IsActive` ON `UserCinemaAssignments` (`CinemaId`, `IsActive`);
filmapi-1  | info: 05/30/2026 07:06:47.102 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_CinemaId_IsActive` ON `UserCinemaAssignments` (`CinemaId`, `IsActive`);
filmapi-1  | info: 05/30/2026 07:06:47.121 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_CreatedByUserId` ON `UserCinemaAssignments` (`CreatedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_CreatedByUserId` ON `UserCinemaAssignments` (`CreatedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_RevokedByUserId` ON `UserCinemaAssignments` (`RevokedByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.143 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_RevokedByUserId` ON `UserCinemaAssignments` (`RevokedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_UpdatedByUserId` ON `UserCinemaAssignments` (`UpdatedByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.163 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_UpdatedByUserId` ON `UserCinemaAssignments` (`UpdatedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_UserCinemaAssignments_UserId_CinemaId` ON `UserCinemaAssignments` (`UserId`, `CinemaId`);
filmapi-1  | info: 05/30/2026 07:06:47.186 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_UserCinemaAssignments_UserId_CinemaId` ON `UserCinemaAssignments` (`UserId`, `CinemaId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_UserId_IsActive` ON `UserCinemaAssignments` (`UserId`, `IsActive`);
filmapi-1  | info: 05/30/2026 07:06:47.208 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_UserCinemaAssignments_UserId_IsActive` ON `UserCinemaAssignments` (`UserId`, `IsActive`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510115820_AddCinemaStaffAssignments', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:47.210 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510115820_AddCinemaStaffAssignments', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260510162833_AddLegalAcceptanceFields'.
filmapi-1  | info: 05/30/2026 07:06:47.211 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260510162833_AddLegalAcceptanceFields'.
filmapi-1  | info: 05/30/2026 07:06:47.260 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `PrivacyPolicyAcceptedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `PrivacyPolicyAcceptedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `PrivacyPolicyVersion` varchar(50) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:47.274 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `PrivacyPolicyVersion` varchar(50) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `TermsAcceptedAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:47.291 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `TermsAcceptedAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `TermsAcceptedVersion` varchar(50) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:47.306 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Users` ADD `TermsAcceptedVersion` varchar(50) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510162833_AddLegalAcceptanceFields', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:47.308 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510162833_AddLegalAcceptanceFields', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260510184044_AddShowCancellationAndRefunds'.
filmapi-1  | info: 05/30/2026 07:06:47.308 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260510184044_AddShowCancellationAndRefunds'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancellationPublicMessage` varchar(1000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:47.413 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancellationPublicMessage` varchar(1000) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancellationReason` varchar(500) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:47.429 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancellationReason` varchar(500) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancelledAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:47.447 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancelledAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancelledByUserId` int NULL;
filmapi-1  | info: 05/30/2026 07:06:47.460 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `CancelledByUserId` int NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `State` int NOT NULL DEFAULT 0;
filmapi-1  | info: 05/30/2026 07:06:47.480 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD `State` int NOT NULL DEFAULT 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `CancellationReason` varchar(500) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: 05/30/2026 07:06:47.501 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `CancellationReason` varchar(500) CHARACTER SET utf8mb4 NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `CancelledAtUtc` datetime(6) NULL;
filmapi-1  | info: 05/30/2026 07:06:47.520 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `CancelledAtUtc` datetime(6) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `CancelledByUserId` int NULL;
filmapi-1  | info: 05/30/2026 07:06:47.537 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `CancelledByUserId` int NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `OrdineRefundId` int NULL;
filmapi-1  | info: 05/30/2026 07:06:47.551 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `OrdineRefundId` int NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ShowCancellations` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `CancelledAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CancelledByUserId` int NOT NULL,
filmapi-1  |           `Reason` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `PublicMessage` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `InternalNotes` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `RefundMode` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `EmailRequested` tinyint(1) NOT NULL,
filmapi-1  |           `EmailSubject` varchar(200) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `EmailBody` varchar(4000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NULL,
filmapi-1  |           CONSTRAINT `PK_ShowCancellations` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ShowCancellations_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ShowCancellations_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:47.577 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ShowCancellations` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `CancelledAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CancelledByUserId` int NOT NULL,
filmapi-1  |           `Reason` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `PublicMessage` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `InternalNotes` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `RefundMode` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `EmailRequested` tinyint(1) NOT NULL,
filmapi-1  |           `EmailSubject` varchar(200) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `EmailBody` varchar(4000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NULL,
filmapi-1  |           CONSTRAINT `PK_ShowCancellations` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ShowCancellations_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ShowCancellations_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (39ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ManualRefundReviews` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowCancellationId` int NOT NULL,
filmapi-1  |           `OrdineId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ReasonCode` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Status` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Resolution` varchar(40) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `ResolutionNotes` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CreatedByUserId` int NOT NULL,
filmapi-1  |           `ReviewedAtUtc` datetime(6) NULL,
filmapi-1  |           `ReviewedByUserId` int NULL,
filmapi-1  |           `ReviewedByOperatorId` int NULL,
filmapi-1  |           CONSTRAINT `PK_ManualRefundReviews` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_ShowCancellations_ShowCancellationId` FOREIGN KEY (`ShowCancellationId`) REFERENCES `ShowCancellations` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_ReviewedByOperatorId` FOREIGN KEY (`ReviewedByOperatorId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_ReviewedByUserId` FOREIGN KEY (`ReviewedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:47.617 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (39ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ManualRefundReviews` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowCancellationId` int NOT NULL,
filmapi-1  |           `OrdineId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `ReasonCode` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Status` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `Resolution` varchar(40) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `ResolutionNotes` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `CreatedByUserId` int NOT NULL,
filmapi-1  |           `ReviewedAtUtc` datetime(6) NULL,
filmapi-1  |           `ReviewedByUserId` int NULL,
filmapi-1  |           `ReviewedByOperatorId` int NULL,
filmapi-1  |           CONSTRAINT `PK_ManualRefundReviews` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_ShowCancellations_ShowCancellationId` FOREIGN KEY (`ShowCancellationId`) REFERENCES `ShowCancellations` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_ReviewedByOperatorId` FOREIGN KEY (`ReviewedByOperatorId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_ReviewedByUserId` FOREIGN KEY (`ReviewedByUserId`) REFERENCES `Users` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_ManualRefundReviews_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `OrdineRefunds` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowCancellationId` int NOT NULL,
filmapi-1  |           `OrdineId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Status` int NOT NULL,
filmapi-1  |           `Metodo` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ImportoCarta` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoCredito` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoTotale` decimal(10,2) NOT NULL,
filmapi-1  |           `StripePaymentIntentId` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `StripeRefundId` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `StripeRefundStatus` varchar(40) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreditRefundMovementId` int NULL,
filmapi-1  |           `FailureMessage` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `RetryCount` int NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ProcessedAtUtc` datetime(6) NULL,
filmapi-1  |           `CompletedAtUtc` datetime(6) NULL,
filmapi-1  |           `LastAttemptAtUtc` datetime(6) NULL,
filmapi-1  |           `CreatedByUserId` int NOT NULL,
filmapi-1  |           `EmailSentAtUtc` datetime(6) NULL,
filmapi-1  |           `EmailLastError` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `EmailRetryCount` int NOT NULL,
filmapi-1  |           CONSTRAINT `PK_OrdineRefunds` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_MovimentiCredito_CreditRefundMovementId` FOREIGN KEY (`CreditRefundMovementId`) REFERENCES `MovimentiCredito` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_ShowCancellations_ShowCancellationId` FOREIGN KEY (`ShowCancellationId`) REFERENCES `ShowCancellations` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:47.644 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `OrdineRefunds` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowCancellationId` int NOT NULL,
filmapi-1  |           `OrdineId` int NOT NULL,
filmapi-1  |           `UserId` int NOT NULL,
filmapi-1  |           `Status` int NOT NULL,
filmapi-1  |           `Metodo` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
filmapi-1  |           `ImportoCarta` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoCredito` decimal(10,2) NOT NULL,
filmapi-1  |           `ImportoTotale` decimal(10,2) NOT NULL,
filmapi-1  |           `StripePaymentIntentId` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `StripeRefundId` varchar(120) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `StripeRefundStatus` varchar(40) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `CreditRefundMovementId` int NULL,
filmapi-1  |           `FailureMessage` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `RetryCount` int NOT NULL,
filmapi-1  |           `CreatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           `ProcessedAtUtc` datetime(6) NULL,
filmapi-1  |           `CompletedAtUtc` datetime(6) NULL,
filmapi-1  |           `LastAttemptAtUtc` datetime(6) NULL,
filmapi-1  |           `CreatedByUserId` int NOT NULL,
filmapi-1  |           `EmailSentAtUtc` datetime(6) NULL,
filmapi-1  |           `EmailLastError` varchar(1000) CHARACTER SET utf8mb4 NULL,
filmapi-1  |           `EmailRetryCount` int NOT NULL,
filmapi-1  |           CONSTRAINT `PK_OrdineRefunds` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_MovimentiCredito_CreditRefundMovementId` FOREIGN KEY (`CreditRefundMovementId`) REFERENCES `MovimentiCredito` (`Id`) ON DELETE SET NULL,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_Ordini_OrdineId` FOREIGN KEY (`OrdineId`) REFERENCES `Ordini` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_ShowCancellations_ShowCancellationId` FOREIGN KEY (`ShowCancellationId`) REFERENCES `ShowCancellations` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_Users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
filmapi-1  |           CONSTRAINT `FK_OrdineRefunds_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Shows_CancelledByUserId` ON `Shows` (`CancelledByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.663 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Shows_CancelledByUserId` ON `Shows` (`CancelledByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_CancelledByUserId` ON `Biglietti` (`CancelledByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.683 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_CancelledByUserId` ON `Biglietti` (`CancelledByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_OrdineRefundId` ON `Biglietti` (`OrdineRefundId`);
filmapi-1  | info: 05/30/2026 07:06:47.702 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_Biglietti_OrdineRefundId` ON `Biglietti` (`OrdineRefundId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_CreatedByUserId` ON `ManualRefundReviews` (`CreatedByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.726 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (24ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_CreatedByUserId` ON `ManualRefundReviews` (`CreatedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_OrdineId` ON `ManualRefundReviews` (`OrdineId`);
filmapi-1  | info: 05/30/2026 07:06:47.748 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_OrdineId` ON `ManualRefundReviews` (`OrdineId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_ReasonCode_CreatedAtUtc` ON `ManualRefundReviews` (`ReasonCode`, `CreatedAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:47.767 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (19ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_ReasonCode_CreatedAtUtc` ON `ManualRefundReviews` (`ReasonCode`, `CreatedAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_ReviewedByOperatorId` ON `ManualRefundReviews` (`ReviewedByOperatorId`);
filmapi-1  | info: 05/30/2026 07:06:47.794 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (26ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_ReviewedByOperatorId` ON `ManualRefundReviews` (`ReviewedByOperatorId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_ReviewedByUserId` ON `ManualRefundReviews` (`ReviewedByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.817 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (23ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_ReviewedByUserId` ON `ManualRefundReviews` (`ReviewedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ManualRefundReviews_ShowCancellationId_OrdineId` ON `ManualRefundReviews` (`ShowCancellationId`, `OrdineId`);
filmapi-1  | info: 05/30/2026 07:06:47.835 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ManualRefundReviews_ShowCancellationId_OrdineId` ON `ManualRefundReviews` (`ShowCancellationId`, `OrdineId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_Status_CreatedAtUtc` ON `ManualRefundReviews` (`Status`, `CreatedAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:47.855 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_Status_CreatedAtUtc` ON `ManualRefundReviews` (`Status`, `CreatedAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_UserId` ON `ManualRefundReviews` (`UserId`);
filmapi-1  | info: 05/30/2026 07:06:47.875 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ManualRefundReviews_UserId` ON `ManualRefundReviews` (`UserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_CreatedByUserId` ON `OrdineRefunds` (`CreatedByUserId`);
filmapi-1  | info: 05/30/2026 07:06:47.893 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_CreatedByUserId` ON `OrdineRefunds` (`CreatedByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_CreditRefundMovementId` ON `OrdineRefunds` (`CreditRefundMovementId`);
filmapi-1  | info: 05/30/2026 07:06:47.910 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_CreditRefundMovementId` ON `OrdineRefunds` (`CreditRefundMovementId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_OrdineRefunds_OrdineId` ON `OrdineRefunds` (`OrdineId`);
filmapi-1  | info: 05/30/2026 07:06:47.928 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_OrdineRefunds_OrdineId` ON `OrdineRefunds` (`OrdineId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_ShowCancellationId_Status` ON `OrdineRefunds` (`ShowCancellationId`, `Status`);
filmapi-1  | info: 05/30/2026 07:06:47.946 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_ShowCancellationId_Status` ON `OrdineRefunds` (`ShowCancellationId`, `Status`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_StripeRefundId` ON `OrdineRefunds` (`StripeRefundId`);
filmapi-1  | info: 05/30/2026 07:06:47.967 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_StripeRefundId` ON `OrdineRefunds` (`StripeRefundId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_UserId_CreatedAtUtc` ON `OrdineRefunds` (`UserId`, `CreatedAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:47.989 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (22ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_OrdineRefunds_UserId_CreatedAtUtc` ON `OrdineRefunds` (`UserId`, `CreatedAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowCancellations_CancelledAtUtc` ON `ShowCancellations` (`CancelledAtUtc`);
filmapi-1  | info: 05/30/2026 07:06:48.009 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowCancellations_CancelledAtUtc` ON `ShowCancellations` (`CancelledAtUtc`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowCancellations_CancelledByUserId` ON `ShowCancellations` (`CancelledByUserId`);
filmapi-1  | info: 05/30/2026 07:06:48.029 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE INDEX `IX_ShowCancellations_CancelledByUserId` ON `ShowCancellations` (`CancelledByUserId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ShowCancellations_ShowId` ON `ShowCancellations` (`ShowId`);
filmapi-1  | info: 05/30/2026 07:06:48.054 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (25ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ShowCancellations_ShowId` ON `ShowCancellations` (`ShowId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (48ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD CONSTRAINT `FK_Biglietti_OrdineRefunds_OrdineRefundId` FOREIGN KEY (`OrdineRefundId`) REFERENCES `OrdineRefunds` (`Id`);
filmapi-1  | info: 05/30/2026 07:06:48.103 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (48ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD CONSTRAINT `FK_Biglietti_OrdineRefunds_OrdineRefundId` FOREIGN KEY (`OrdineRefundId`) REFERENCES `OrdineRefunds` (`Id`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (47ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD CONSTRAINT `FK_Biglietti_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`);
filmapi-1  | info: 05/30/2026 07:06:48.150 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (47ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD CONSTRAINT `FK_Biglietti_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (36ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD CONSTRAINT `FK_Shows_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`);
filmapi-1  | info: 05/30/2026 07:06:48.186 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (36ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Shows` ADD CONSTRAINT `FK_Shows_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510184044_AddShowCancellationAndRefunds', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:48.188 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260510184044_AddShowCancellationAndRefunds', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260520174125_AddSeatCategoryAndShowSeatPrices'.
filmapi-1  | info: 05/30/2026 07:06:48.188 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260520174125_AddSeatCategoryAndShowSeatPrices'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `PrezzoBaseSnapshot` decimal(10,2) NULL;
filmapi-1  | info: 05/30/2026 07:06:48.270 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `PrezzoBaseSnapshot` decimal(10,2) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `PrezzoTotaleSnapshot` decimal(10,2) NULL;
filmapi-1  | info: 05/30/2026 07:06:48.287 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (17ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `PrezzoTotaleSnapshot` decimal(10,2) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `SeatCategorySnapshot` int NULL;
filmapi-1  | info: 05/30/2026 07:06:48.303 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `SeatCategorySnapshot` int NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `SupplementoSalaSnapshot` decimal(10,2) NULL;
filmapi-1  | info: 05/30/2026 07:06:48.319 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `ShowPostiStato` ADD `SupplementoSalaSnapshot` decimal(10,2) NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `SalaPosti` ADD `SeatCategory` int NOT NULL DEFAULT 0;
filmapi-1  | info: 05/30/2026 07:06:48.334 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (15ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `SalaPosti` ADD `SeatCategory` int NOT NULL DEFAULT 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `SeatCategory` int NOT NULL DEFAULT 0;
filmapi-1  | info: 05/30/2026 07:06:48.348 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Biglietti` ADD `SeatCategory` int NOT NULL DEFAULT 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ShowSeatPrices` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `SeatCategory` int NOT NULL,
filmapi-1  |           `PrezzoBase` decimal(10,2) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_ShowSeatPrices` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ShowSeatPrices_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:48.362 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `ShowSeatPrices` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `ShowId` int NOT NULL,
filmapi-1  |           `SeatCategory` int NOT NULL,
filmapi-1  |           `PrezzoBase` decimal(10,2) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_ShowSeatPrices` PRIMARY KEY (`Id`),
filmapi-1  |           CONSTRAINT `FK_ShowSeatPrices_Shows_ShowId` FOREIGN KEY (`ShowId`) REFERENCES `Shows` (`Id`) ON DELETE CASCADE
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ShowSeatPrices_ShowId_SeatCategory` ON `ShowSeatPrices` (`ShowId`, `SeatCategory`);
filmapi-1  | info: 05/30/2026 07:06:48.384 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (21ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_ShowSeatPrices_ShowId_SeatCategory` ON `ShowSeatPrices` (`ShowId`, `SeatCategory`);
filmapi-1  | info: 05/30/2026 07:06:48.386 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260520174125_AddSeatCategoryAndShowSeatPrices', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260520174125_AddSeatCategoryAndShowSeatPrices', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260520175510_BackfillSeatCategoryAndShowSeatPrices'.
filmapi-1  | info: 05/30/2026 07:06:48.386 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260520175510_BackfillSeatCategoryAndShowSeatPrices'.
filmapi-1  | info: 05/30/2026 07:06:48.387 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       UPDATE `SalaPosti`
filmapi-1  |       SET `SeatCategory` = CASE
filmapi-1  |           WHEN `IsWheelchair` = TRUE THEN 3
filmapi-1  |           WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'ACCESS%' THEN 3
filmapi-1  |           WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'VIP%' THEN 2
filmapi-1  |           WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'GALLERIA%' THEN 1
filmapi-1  |           ELSE 0
filmapi-1  |       END
filmapi-1  |       WHERE `SeatCategory` = 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       UPDATE `SalaPosti`
filmapi-1  |       SET `SeatCategory` = CASE
filmapi-1  |           WHEN `IsWheelchair` = TRUE THEN 3
filmapi-1  |           WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'ACCESS%' THEN 3
filmapi-1  |           WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'VIP%' THEN 2
filmapi-1  |           WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'GALLERIA%' THEN 1
filmapi-1  |           ELSE 0
filmapi-1  |       END
filmapi-1  |       WHERE `SeatCategory` = 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 0,
filmapi-1  |           CASE
filmapi-1  |               WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN ROUND(s.`PrezzoBase` / 100.0, 2)
filmapi-1  |               ELSE s.`PrezzoBase`
filmapi-1  |           END
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 0
filmapi-1  |       );
filmapi-1  | info: 05/30/2026 07:06:48.388 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 0,
filmapi-1  |           CASE
filmapi-1  |               WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN ROUND(s.`PrezzoBase` / 100.0, 2)
filmapi-1  |               ELSE s.`PrezzoBase`
filmapi-1  |           END
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 0
filmapi-1  |       );
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (0ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 1,
filmapi-1  |           CASE
filmapi-1  |               WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN ROUND(s.`PrezzoBase` / 100.0, 2)
filmapi-1  |               ELSE s.`PrezzoBase`
filmapi-1  |           END
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 1
filmapi-1  |       );
filmapi-1  | info: 05/30/2026 07:06:48.389 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (0ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 1,
filmapi-1  |           CASE
filmapi-1  |               WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN ROUND(s.`PrezzoBase` / 100.0, 2)
filmapi-1  |               ELSE s.`PrezzoBase`
filmapi-1  |           END
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 1
filmapi-1  |       );
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 2,
filmapi-1  |           ROUND(
filmapi-1  |               (CASE
filmapi-1  |                   WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN s.`PrezzoBase` / 100.0
filmapi-1  |                   ELSE s.`PrezzoBase`
filmapi-1  |               END) * 1.20,
filmapi-1  |               2)
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 2
filmapi-1  |       );
filmapi-1  | info: 05/30/2026 07:06:48.389 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 2,
filmapi-1  |           ROUND(
filmapi-1  |               (CASE
filmapi-1  |                   WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN s.`PrezzoBase` / 100.0
filmapi-1  |                   ELSE s.`PrezzoBase`
filmapi-1  |               END) * 1.20,
filmapi-1  |               2)
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 2
filmapi-1  |       );
filmapi-1  | info: 05/30/2026 07:06:48.390 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 3,
filmapi-1  |           ROUND(
filmapi-1  |               (CASE
filmapi-1  |                   WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN s.`PrezzoBase` / 100.0
filmapi-1  |                   ELSE s.`PrezzoBase`
filmapi-1  |               END) * 0.80,
filmapi-1  |               2)
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 3
filmapi-1  |       );
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
filmapi-1  |       SELECT s.`Id`, 3,
filmapi-1  |           ROUND(
filmapi-1  |               (CASE
filmapi-1  |                   WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN s.`PrezzoBase` / 100.0
filmapi-1  |                   ELSE s.`PrezzoBase`
filmapi-1  |               END) * 0.80,
filmapi-1  |               2)
filmapi-1  |       FROM `Shows` s
filmapi-1  |       WHERE NOT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `ShowSeatPrices` sp
filmapi-1  |           WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 3
filmapi-1  |       );
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       UPDATE `Biglietti` b
filmapi-1  |       SET `SeatCategory` = COALESCE((
filmapi-1  |           SELECT sp.`SeatCategory`
filmapi-1  |           FROM `SalaPosti` sp
filmapi-1  |           WHERE sp.`Id` = b.`SalaPostoId`
filmapi-1  |           LIMIT 1
filmapi-1  |       ), b.`SeatCategory`)
filmapi-1  |       WHERE b.`SeatCategory` = 0;
filmapi-1  | info: 05/30/2026 07:06:48.391 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |       UPDATE `Biglietti` b
filmapi-1  |       SET `SeatCategory` = COALESCE((
filmapi-1  |           SELECT sp.`SeatCategory`
filmapi-1  |           FROM `SalaPosti` sp
filmapi-1  |           WHERE sp.`Id` = b.`SalaPostoId`
filmapi-1  |           LIMIT 1
filmapi-1  |       ), b.`SeatCategory`)
filmapi-1  |       WHERE b.`SeatCategory` = 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260520175510_BackfillSeatCategoryAndShowSeatPrices', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:48.393 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260520175510_BackfillSeatCategoryAndShowSeatPrices', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260523124316_AddPlatformSettings'.
filmapi-1  | info: 05/30/2026 07:06:48.393 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260523124316_AddPlatformSettings'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (10ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `PlatformSettings` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `DefaultBaseTicketPrice` decimal(10,2) NOT NULL,
filmapi-1  |           `DefaultBufferMinutes` int NOT NULL,
filmapi-1  |           `VipSurchargePercent` decimal(5,2) NOT NULL,
filmapi-1  |           `AccessDiscountPercent` decimal(5,2) NOT NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_PlatformSettings` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: 05/30/2026 07:06:48.465 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (10ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE TABLE `PlatformSettings` (
filmapi-1  |           `Id` int NOT NULL AUTO_INCREMENT,
filmapi-1  |           `DefaultBaseTicketPrice` decimal(10,2) NOT NULL,
filmapi-1  |           `DefaultBufferMinutes` int NOT NULL,
filmapi-1  |           `VipSurchargePercent` decimal(5,2) NOT NULL,
filmapi-1  |           `AccessDiscountPercent` decimal(5,2) NOT NULL,
filmapi-1  |           `UpdatedAtUtc` datetime(6) NOT NULL,
filmapi-1  |           CONSTRAINT `PK_PlatformSettings` PRIMARY KEY (`Id`)
filmapi-1  |       ) CHARACTER SET=utf8mb4;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260523124316_AddPlatformSettings', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:48.467 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260523124316_AddPlatformSettings', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260523182615_AddFilmStatusAndTmdbId'.
filmapi-1  | info: 05/30/2026 07:06:48.467 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260523182615_AddFilmStatusAndTmdbId'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `Stato` int NOT NULL DEFAULT 1;
filmapi-1  | info: 05/30/2026 07:06:48.513 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (18ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `Stato` int NOT NULL DEFAULT 1;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `TmdbId` int NULL;
filmapi-1  | info: 05/30/2026 07:06:48.529 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (16ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Films` ADD `TmdbId` int NULL;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Films_TmdbId` ON `Films` (`TmdbId`);
filmapi-1  | info: 05/30/2026 07:06:48.549 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (20ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       CREATE UNIQUE INDEX `IX_Films_TmdbId` ON `Films` (`TmdbId`);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |                       UPDATE Films
filmapi-1  |                       SET Stato = 0
filmapi-1  |                       WHERE DataRilascio IS NOT NULL
filmapi-1  |                         AND DataRilascio > CURDATE()
filmapi-1  |                         AND Id NOT IN (SELECT DISTINCT FilmId FROM Shows WHERE State != 1);
filmapi-1  | info: 05/30/2026 07:06:48.551 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       
filmapi-1  |                       UPDATE Films
filmapi-1  |                       SET Stato = 0
filmapi-1  |                       WHERE DataRilascio IS NOT NULL
filmapi-1  |                         AND DataRilascio > CURDATE()
filmapi-1  |                         AND Id NOT IN (SELECT DISTINCT FilmId FROM Shows WHERE State != 1);
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260523182615_AddFilmStatusAndTmdbId', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:48.553 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260523182615_AddFilmStatusAndTmdbId', '9.0.11');
filmapi-1  | info: Microsoft.EntityFrameworkCore.Migrations[20402]
filmapi-1  |       Applying migration '20260524085621_AddRegistaCreatedAtUtcAndRecentiGiorni'.
filmapi-1  | info: 05/30/2026 07:06:48.553 RelationalEventId.MigrationApplying[20402] (Microsoft.EntityFrameworkCore.Migrations) 
filmapi-1  |       Applying migration '20260524085621_AddRegistaCreatedAtUtcAndRecentiGiorni'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Registi` ADD `CreatedAtUtc` datetime(6) NOT NULL DEFAULT '0001-01-01 00:00:00';
filmapi-1  | info: 05/30/2026 07:06:48.607 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (14ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `Registi` ADD `CreatedAtUtc` datetime(6) NOT NULL DEFAULT '0001-01-01 00:00:00';
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `PlatformSettings` ADD `RegistiRecentiGiorni` int NOT NULL DEFAULT 0;
filmapi-1  | info: 05/30/2026 07:06:48.620 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (13ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       ALTER TABLE `PlatformSettings` ADD `RegistiRecentiGiorni` int NOT NULL DEFAULT 0;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE Registi SET CreatedAtUtc = '2026-03-01 07:06:48' WHERE CreatedAtUtc < '2020-01-01'
filmapi-1  | info: 05/30/2026 07:06:48.621 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE Registi SET CreatedAtUtc = '2026-03-01 07:06:48' WHERE CreatedAtUtc < '2020-01-01'
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE PlatformSettings SET RegistiRecentiGiorni = 30 WHERE RegistiRecentiGiorni = 0
filmapi-1  | info: 05/30/2026 07:06:48.622 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       UPDATE PlatformSettings SET RegistiRecentiGiorni = 30 WHERE RegistiRecentiGiorni = 0
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260524085621_AddRegistaCreatedAtUtcAndRecentiGiorni', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:48.624 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
filmapi-1  |       VALUES ('20260524085621_AddRegistaCreatedAtUtcAndRecentiGiorni', '9.0.11');
filmapi-1  | info: 05/30/2026 07:06:48.630 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT RELEASE_LOCK('__film-api-db_EFMigrationsLock')
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (2ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT RELEASE_LOCK('__film-api-db_EFMigrationsLock')
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `r`.`Id`, `r`.`CreatedAt`, `r`.`DeviceId`, `r`.`ExpiresAt`, `r`.`RevokedAt`, `r`.`Token`, `r`.`UserId`
filmapi-1  |       FROM `RefreshTokens` AS `r`
filmapi-1  |       WHERE CHAR_LENGTH(`r`.`Token`) <> 64
filmapi-1  | info: 05/30/2026 07:06:48.983 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `r`.`Id`, `r`.`CreatedAt`, `r`.`DeviceId`, `r`.`ExpiresAt`, `r`.`RevokedAt`, `r`.`Token`, `r`.`UserId`
filmapi-1  |       FROM `RefreshTokens` AS `r`
filmapi-1  |       WHERE CHAR_LENGTH(`r`.`Token`) <> 64
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (43ms) [Parameters=[@__enforcementSinceUtc_0='2026-05-19T00:00:00.0000000Z' (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `u`.`Id`, `u`.`AnonymizedAtUtc`, `u`.`AuthVersion`, `u`.`CinemaPreferitoId`, `u`.`Cognome`, `u`.`CreditoResiduo`, `u`.`DataRegistrazione`, `u`.`Email`, `u`.`EmailVerifiedAtUtc`, `u`.`IsDisabled`, `u`.`LastLoginAtUtc`, `u`.`LastLoginProvider`, `u`.`LocalCredentialsEnabled`, `u`.`MustChangePassword`, `u`.`Nome`, `u`.`NormalizedEmail`, `u`.`PasswordChangedAtUtc`, `u`.`PasswordHash`, `u`.`PrivacyPolicyAcceptedAtUtc`, `u`.`PrivacyPolicyVersion`, `u`.`Ruolo`, `u`.`Telefono`, `u`.`TermsAcceptedAtUtc`, `u`.`TermsAcceptedVersion`
filmapi-1  |       FROM `Users` AS `u`
filmapi-1  |       WHERE ((`u`.`LocalCredentialsEnabled` AND (`u`.`PasswordHash` IS NOT NULL)) AND `u`.`EmailVerifiedAtUtc` IS NULL) AND (`u`.`DataRegistrazione` < @__enforcementSinceUtc_0)
filmapi-1  | info: 05/30/2026 07:06:49.106 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (43ms) [Parameters=[@__enforcementSinceUtc_0='2026-05-19T00:00:00.0000000Z' (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `u`.`Id`, `u`.`AnonymizedAtUtc`, `u`.`AuthVersion`, `u`.`CinemaPreferitoId`, `u`.`Cognome`, `u`.`CreditoResiduo`, `u`.`DataRegistrazione`, `u`.`Email`, `u`.`EmailVerifiedAtUtc`, `u`.`IsDisabled`, `u`.`LastLoginAtUtc`, `u`.`LastLoginProvider`, `u`.`LocalCredentialsEnabled`, `u`.`MustChangePassword`, `u`.`Nome`, `u`.`NormalizedEmail`, `u`.`PasswordChangedAtUtc`, `u`.`PasswordHash`, `u`.`PrivacyPolicyAcceptedAtUtc`, `u`.`PrivacyPolicyVersion`, `u`.`Ruolo`, `u`.`Telefono`, `u`.`TermsAcceptedAtUtc`, `u`.`TermsAcceptedVersion`
filmapi-1  |       FROM `Users` AS `u`
filmapi-1  |       WHERE ((`u`.`LocalCredentialsEnabled` AND (`u`.`PasswordHash` IS NOT NULL)) AND `u`.`EmailVerifiedAtUtc` IS NULL) AND (`u`.`DataRegistrazione` < @__enforcementSinceUtc_0)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `Users` AS `u`)
filmapi-1  | info: 05/30/2026 07:06:49.125 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `Users` AS `u`)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (5ms) [Parameters=[@p0=NULL (DbType = DateTime), @p1='0', @p2=NULL (DbType = Int32), @p3='CineBase' (Nullable = false) (Size = 100), @p4='0', @p5='2026-05-30T07:06:49.6637611Z' (DbType = DateTime), @p6='admin@cinebase.it' (Nullable = false) (Size = 255), @p7='2026-05-30T07:06:49.6636802Z' (Nullable = true) (DbType = DateTime), @p8='False', @p9=NULL (DbType = DateTime), @p10=NULL (Size = 30), @p11='True', @p12='False', @p13='Admin' (Nullable = false) (Size = 100), @p14='ADMIN@CINEBASE.IT' (Nullable = false) (Size = 255), @p15=NULL (DbType = DateTime), @p16='$2a$11$pK1j5a0idicVNk6G5a.rV.a9XPSbbKP6OkPjkQVfTsar2kuCC6/ei' (Size = 4000), @p17=NULL (DbType = DateTime), @p18=NULL (Size = 50), @p19='2', @p20=NULL (Size = 20), @p21=NULL (DbType = DateTime), @p22=NULL (Size = 50)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SET AUTOCOMMIT = 1;
filmapi-1  |       INSERT INTO `Users` (`AnonymizedAtUtc`, `AuthVersion`, `CinemaPreferitoId`, `Cognome`, `CreditoResiduo`, `DataRegistrazione`, `Email`, `EmailVerifiedAtUtc`, `IsDisabled`, `LastLoginAtUtc`, `LastLoginProvider`, `LocalCredentialsEnabled`, `MustChangePassword`, `Nome`, `NormalizedEmail`, `PasswordChangedAtUtc`, `PasswordHash`, `PrivacyPolicyAcceptedAtUtc`, `PrivacyPolicyVersion`, `Ruolo`, `Telefono`, `TermsAcceptedAtUtc`, `TermsAcceptedVersion`)
filmapi-1  |       VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16, @p17, @p18, @p19, @p20, @p21, @p22)
filmapi-1  |       RETURNING `Id`;
filmapi-1  | info: 05/30/2026 07:06:49.975 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (5ms) [Parameters=[@p0=NULL (DbType = DateTime), @p1='0', @p2=NULL (DbType = Int32), @p3='CineBase' (Nullable = false) (Size = 100), @p4='0', @p5='2026-05-30T07:06:49.6637611Z' (DbType = DateTime), @p6='admin@cinebase.it' (Nullable = false) (Size = 255), @p7='2026-05-30T07:06:49.6636802Z' (Nullable = true) (DbType = DateTime), @p8='False', @p9=NULL (DbType = DateTime), @p10=NULL (Size = 30), @p11='True', @p12='False', @p13='Admin' (Nullable = false) (Size = 100), @p14='ADMIN@CINEBASE.IT' (Nullable = false) (Size = 255), @p15=NULL (DbType = DateTime), @p16='$2a$11$pK1j5a0idicVNk6G5a.rV.a9XPSbbKP6OkPjkQVfTsar2kuCC6/ei' (Size = 4000), @p17=NULL (DbType = DateTime), @p18=NULL (Size = 50), @p19='2', @p20=NULL (Size = 20), @p21=NULL (DbType = DateTime), @p22=NULL (Size = 50)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SET AUTOCOMMIT = 1;
filmapi-1  |       INSERT INTO `Users` (`AnonymizedAtUtc`, `AuthVersion`, `CinemaPreferitoId`, `Cognome`, `CreditoResiduo`, `DataRegistrazione`, `Email`, `EmailVerifiedAtUtc`, `IsDisabled`, `LastLoginAtUtc`, `LastLoginProvider`, `LocalCredentialsEnabled`, `MustChangePassword`, `Nome`, `NormalizedEmail`, `PasswordChangedAtUtc`, `PasswordHash`, `PrivacyPolicyAcceptedAtUtc`, `PrivacyPolicyVersion`, `Ruolo`, `Telefono`, `TermsAcceptedAtUtc`, `TermsAcceptedVersion`)
filmapi-1  |       VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16, @p17, @p18, @p19, @p20, @p21, @p22)
filmapi-1  |       RETURNING `Id`;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `Categorie` AS `c`)
filmapi-1  | info: 05/30/2026 07:06:50.013 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `Categorie` AS `c`)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@p0='Drammatico' (Nullable = false) (Size = 100), @p1='Commedia' (Nullable = false) (Size = 100), @p2='Avventura' (Nullable = false) (Size = 100), @p3='Fantasy' (Nullable = false) (Size = 100), @p4='Horror' (Nullable = false) (Size = 100), @p5='Azione' (Nullable = false) (Size = 100), @p6='Fantascienza' (Nullable = false) (Size = 100), @p7='Thriller' (Nullable = false) (Size = 100), @p8='Animazione' (Nullable = false) (Size = 100), @p9='Documentario' (Nullable = false) (Size = 100), @p10='Romantico' (Nullable = false) (Size = 100), @p11='Storico' (Nullable = false) (Size = 100)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p0)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p1)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p2)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p3)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p4)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p5)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p6)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p7)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p8)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p9)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p10)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p11)
filmapi-1  |       RETURNING `Id`;
filmapi-1  | info: 05/30/2026 07:06:50.041 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@p0='Drammatico' (Nullable = false) (Size = 100), @p1='Commedia' (Nullable = false) (Size = 100), @p2='Avventura' (Nullable = false) (Size = 100), @p3='Fantasy' (Nullable = false) (Size = 100), @p4='Horror' (Nullable = false) (Size = 100), @p5='Azione' (Nullable = false) (Size = 100), @p6='Fantascienza' (Nullable = false) (Size = 100), @p7='Thriller' (Nullable = false) (Size = 100), @p8='Animazione' (Nullable = false) (Size = 100), @p9='Documentario' (Nullable = false) (Size = 100), @p10='Romantico' (Nullable = false) (Size = 100), @p11='Storico' (Nullable = false) (Size = 100)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p0)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p1)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p2)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p3)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p4)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p5)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p6)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p7)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p8)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p9)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p10)
filmapi-1  |       RETURNING `Id`;
filmapi-1  |       INSERT INTO `Categorie` (`Nome`)
filmapi-1  |       VALUES (@p11)
filmapi-1  |       RETURNING `Id`;
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `PlatformSettings` AS `p`)
filmapi-1  | info: 05/30/2026 07:06:50.059 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT EXISTS (
filmapi-1  |           SELECT 1
filmapi-1  |           FROM `PlatformSettings` AS `p`)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@p0='1', @p1='20', @p2='8.50', @p3='15', @p4='30', @p5='2026-05-30T07:06:50.0603285Z' (DbType = DateTime), @p6='20'], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SET AUTOCOMMIT = 1;
filmapi-1  |       INSERT INTO `PlatformSettings` (`Id`, `AccessDiscountPercent`, `DefaultBaseTicketPrice`, `DefaultBufferMinutes`, `RegistiRecentiGiorni`, `UpdatedAtUtc`, `VipSurchargePercent`)
filmapi-1  |       VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6);
filmapi-1  | info: 05/30/2026 07:06:50.092 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@p0='1', @p1='20', @p2='8.50', @p3='15', @p4='30', @p5='2026-05-30T07:06:50.0603285Z' (DbType = DateTime), @p6='20'], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SET AUTOCOMMIT = 1;
filmapi-1  |       INSERT INTO `PlatformSettings` (`Id`, `AccessDiscountPercent`, `DefaultBaseTicketPrice`, `DefaultBufferMinutes`, `RegistiRecentiGiorni`, `UpdatedAtUtc`, `VipSurchargePercent`)
filmapi-1  |       VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6);
filmapi-1  | info: FilmAPI.StartupBootstrap[0]
filmapi-1  |       Bootstrap backend completato: migrazioni e seed iniziale eseguiti.
filmapi-1  | warn: Microsoft.AspNetCore.DataProtection.Repositories.FileSystemXmlRepository[60]
filmapi-1  |       Storing keys in a directory '/home/app/.aspnet/DataProtection-Keys' that may not be persisted outside of the container. Protected data will be unavailable when container is destroyed. For more information go to https://aka.ms/aspnet/dataprotectionwarning
filmapi-1  | warn: Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager[35]
filmapi-1  |       No XML encryptor configured. Key {6162eb5d-e41b-4fe5-9bea-482e0a5a1984} may be persisted to storage in unencrypted form.
filmapi-1  | warn: Microsoft.AspNetCore.Hosting.Diagnostics[15]
filmapi-1  |       Overriding HTTP_PORTS '8080' and HTTPS_PORTS ''. Binding to values defined by URLS instead 'http://+:8080'.
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@__now_0='2026-05-30T07:06:50.1160382Z' (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `r`.`Id`, `r`.`CreatedAt`, `r`.`DeviceId`, `r`.`ExpiresAt`, `r`.`RevokedAt`, `r`.`Token`, `r`.`UserId`
filmapi-1  |       FROM `RefreshTokens` AS `r`
filmapi-1  |       WHERE `r`.`RevokedAt` IS NOT NULL OR (`r`.`ExpiresAt` <= @__now_0)
filmapi-1  | info: 05/30/2026 07:06:50.162 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@__now_0='2026-05-30T07:06:50.1160382Z' (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `r`.`Id`, `r`.`CreatedAt`, `r`.`DeviceId`, `r`.`ExpiresAt`, `r`.`RevokedAt`, `r`.`Token`, `r`.`UserId`
filmapi-1  |       FROM `RefreshTokens` AS `r`
filmapi-1  |       WHERE `r`.`RevokedAt` IS NOT NULL OR (`r`.`ExpiresAt` <= @__now_0)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@__now_0='2026-05-30T07:06:50.1211014Z' (Nullable = true) (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `s`.`Id`, `s`.`HoldToken`, `s`.`OrdineId`, `s`.`PrezzoBaseSnapshot`, `s`.`PrezzoTotaleSnapshot`, `s`.`SalaPostoId`, `s`.`ScadeAtUtc`, `s`.`SeatCategorySnapshot`, `s`.`ShowId`, `s`.`Stato`, `s`.`SupplementoSalaSnapshot`, `s`.`UpdatedAtUtc`, `s`.`UserId`
filmapi-1  |       FROM `ShowPostiStato` AS `s`
filmapi-1  |       WHERE (`s`.`Stato` = 0) AND (`s`.`ScadeAtUtc` <= @__now_0)
filmapi-1  | info: 05/30/2026 07:06:50.168 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@__now_0='2026-05-30T07:06:50.1211014Z' (Nullable = true) (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `s`.`Id`, `s`.`HoldToken`, `s`.`OrdineId`, `s`.`PrezzoBaseSnapshot`, `s`.`PrezzoTotaleSnapshot`, `s`.`SalaPostoId`, `s`.`ScadeAtUtc`, `s`.`SeatCategorySnapshot`, `s`.`ShowId`, `s`.`Stato`, `s`.`SupplementoSalaSnapshot`, `s`.`UpdatedAtUtc`, `s`.`UserId`
filmapi-1  |       FROM `ShowPostiStato` AS `s`
filmapi-1  |       WHERE (`s`.`Stato` = 0) AND (`s`.`ScadeAtUtc` <= @__now_0)
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@__now_0='2026-05-30T07:06:50.1211014Z' (Nullable = true) (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `o`.`Id`, `o`.`CheckoutCompletedAtUtc`, `o`.`CheckoutExpiresAtUtc`, `o`.`CinemaId`, `o`.`CodiceOrdine`, `o`.`CreatedAtUtc`, `o`.`CreditoRiservato`, `o`.`FilmId`, `o`.`HoldToken`, `o`.`IdempotencyKey`, `o`.`ImportoCarta`, `o`.`ImportoCredito`, `o`.`LastPaymentError`, `o`.`NumeroBiglietti`, `o`.`PaidAtUtc`, `o`.`SalaId`, `o`.`ShowId`, `o`.`Stato`, `o`.`StripeCheckoutSessionId`, `o`.`StripePaymentIntentId`, `o`.`TicketEmailLastError`, `o`.`TicketEmailSentAtUtc`, `o`.`TotaleLordo`, `o`.`UserId`
filmapi-1  |       FROM `Ordini` AS `o`
filmapi-1  |       WHERE ((`o`.`Stato` = 5) AND `o`.`CheckoutExpiresAtUtc` IS NOT NULL) AND (`o`.`CheckoutExpiresAtUtc` <= @__now_0)
filmapi-1  | info: 05/30/2026 07:06:50.240 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (1ms) [Parameters=[@__now_0='2026-05-30T07:06:50.1211014Z' (Nullable = true) (DbType = DateTime)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `o`.`Id`, `o`.`CheckoutCompletedAtUtc`, `o`.`CheckoutExpiresAtUtc`, `o`.`CinemaId`, `o`.`CodiceOrdine`, `o`.`CreatedAtUtc`, `o`.`CreditoRiservato`, `o`.`FilmId`, `o`.`HoldToken`, `o`.`IdempotencyKey`, `o`.`ImportoCarta`, `o`.`ImportoCredito`, `o`.`LastPaymentError`, `o`.`NumeroBiglietti`, `o`.`PaidAtUtc`, `o`.`SalaId`, `o`.`ShowId`, `o`.`Stato`, `o`.`StripeCheckoutSessionId`, `o`.`StripePaymentIntentId`, `o`.`TicketEmailLastError`, `o`.`TicketEmailSentAtUtc`, `o`.`TotaleLordo`, `o`.`UserId`
filmapi-1  |       FROM `Ordini` AS `o`
filmapi-1  |       WHERE ((`o`.`Stato` = 5) AND `o`.`CheckoutExpiresAtUtc` IS NOT NULL) AND (`o`.`CheckoutExpiresAtUtc` <= @__now_0)
filmapi-1  | info: FilmAPI.Services.ExpiredHoldCleanupService[0]
filmapi-1  |       Pulizia hold scaduti completata. Rimossi: 0
filmapi-1  | info: Microsoft.Hosting.Lifetime[14]
filmapi-1  |       Now listening on: http://[::]:8080
filmapi-1  | info: Microsoft.Hosting.Lifetime[0]
filmapi-1  |       Application started. Press Ctrl+C to shut down.
filmapi-1  | info: Microsoft.Hosting.Lifetime[0]
filmapi-1  |       Hosting environment: Development
filmapi-1  | info: Microsoft.Hosting.Lifetime[0]
filmapi-1  |       Content root path: /app
filmapi-1  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
filmapi-1  |       Executed DbCommand (3ms) [Parameters=[@___defaultCoverPath_0='/media/defaults/cover-default.jpg' (Size = 500)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `f`.`Id`, `f`.`Titolo`, `f`.`DataProduzione`, `f`.`RegistaId`, `r`.`Nome`, `r`.`Cognome`, `f`.`Durata`, COALESCE(`f`.`CopertinaPath`, @___defaultCoverPath_0), `f`.`FilmatoPath`, `f`.`DescrizioneLunga`, `f`.`CastText`, `f`.`DataRilascio`, CASE `f`.`Stato`
filmapi-1  |           WHEN 0 THEN 'InArrivo'
filmapi-1  |           WHEN 1 THEN 'InCartellone'
filmapi-1  |           WHEN 2 THEN 'FuoriCartellone'
filmapi-1  |           ELSE CAST(`f`.`Stato` AS char)
filmapi-1  |       END, `f`.`TmdbId`, `r`.`Id`, `s`.`Id`, `s`.`Nome`, `s`.`FilmId`, `s`.`CategoriaId`
filmapi-1  |       FROM `Films` AS `f`
filmapi-1  |       INNER JOIN `Registi` AS `r` ON `f`.`RegistaId` = `r`.`Id`
filmapi-1  |       LEFT JOIN (
filmapi-1  |           SELECT `c`.`Id`, `c`.`Nome`, `f0`.`FilmId`, `f0`.`CategoriaId`
filmapi-1  |           FROM `FilmCategorie` AS `f0`
filmapi-1  |           INNER JOIN `Categorie` AS `c` ON `f0`.`CategoriaId` = `c`.`Id`
filmapi-1  |       ) AS `s` ON `f`.`Id` = `s`.`FilmId`
filmapi-1  |       ORDER BY `f`.`Id`, `r`.`Id`, `s`.`FilmId`, `s`.`CategoriaId`
filmapi-1  | info: 05/30/2026 07:07:17.731 RelationalEventId.CommandExecuted[20101] (Microsoft.EntityFrameworkCore.Database.Command) 
filmapi-1  |       Executed DbCommand (3ms) [Parameters=[@___defaultCoverPath_0='/media/defaults/cover-default.jpg' (Size = 500)], CommandType='Text', CommandTimeout='30']
filmapi-1  |       SELECT `f`.`Id`, `f`.`Titolo`, `f`.`DataProduzione`, `f`.`RegistaId`, `r`.`Nome`, `r`.`Cognome`, `f`.`Durata`, COALESCE(`f`.`CopertinaPath`, @___defaultCoverPath_0), `f`.`FilmatoPath`, `f`.`DescrizioneLunga`, `f`.`CastText`, `f`.`DataRilascio`, CASE `f`.`Stato`
filmapi-1  |           WHEN 0 THEN 'InArrivo'
filmapi-1  |           WHEN 1 THEN 'InCartellone'
filmapi-1  |           WHEN 2 THEN 'FuoriCartellone'
filmapi-1  |           ELSE CAST(`f`.`Stato` AS char)
filmapi-1  |       END, `f`.`TmdbId`, `r`.`Id`, `s`.`Id`, `s`.`Nome`, `s`.`FilmId`, `s`.`CategoriaId`
filmapi-1  |       FROM `Films` AS `f`
filmapi-1  |       INNER JOIN `Registi` AS `r` ON `f`.`RegistaId` = `r`.`Id`
filmapi-1  |       LEFT JOIN (
filmapi-1  |           SELECT `c`.`Id`, `c`.`Nome`, `f0`.`FilmId`, `f0`.`CategoriaId`
filmapi-1  |           FROM `FilmCategorie` AS `f0`
filmapi-1  |           INNER JOIN `Categorie` AS `c` ON `f0`.`CategoriaId` = `c`.`Id`
filmapi-1  |       ) AS `s` ON `f`.`Id` = `s`.`FilmId`
filmapi-1  |       ORDER BY `f`.`Id`, `r`.`Id`, `s`.`FilmId`, `s`.`CategoriaId`
```

### seeder

```text
seeder-1  | Sorgente seed: snapshot offline.
seeder-1  | Seeding categorie...
seeder-1  | Caricamento catalogo film da snapshot...
seeder-1  | Aggiornamento film e registi...
seeder-1  | Aggiornamento cinema e sale...
seeder-1  | Generazione show e programmazione...
seeder-1  | Completato: 50 film, 20 cinema, 83 sale.
```