# Stato Progetto

Data aggiornamento: 2026-03-29

## Branch di lavoro
- `dev_iteration_2_frontend`

## Stato generale
- Iterazione 2.1 media upload: **completata**
- Backend API: **stabile**, 71 test automatici verdi
- Frontend: **stabile**, upload copertine funzionante

## Completato in sessione 2026-03-29 (Iterazione 2.1)

### Backend (FilmAPI)
- Creato endpoint `POST /media/covers` per upload copertine (multipart/form-data)
- Implementato `MediaService` con validazioni:
  - MIME consentiti: `image/jpeg`, `image/png`, `image/webp`
  - Estensioni consentite: `.jpg`, `.jpeg`, `.png`, `.webp`
  - Dimensione massima: 5 MB
  - Nome file sicuro con GUID
- Salvataggio file in `wwwroot/media/covers/`
- Configurato static file serving (`app.UseStaticFiles()`)
- Aggiunta validazione `filmatoPath` come URL assoluto http/https in `FilmService`
- Creati DTO: `MediaUploadResultDTO`, `MediaDTO`
- Aggiornato `CustomWebApplicationFactory` per supportare WebRoot nei test

### Frontend (CineBase.Web)
- Aggiornato `films.html`: campo input file per copertina + campo Trailer URL
- Aggiornato `films.js`: gestione upload copertina prima del submit film, spinner durante upload
- Aggiunto metodo `uploadCover(file)` in `api.js` per multipart upload
- Corretto rendering immagini copertina: path `/media/*` risolti verso backend (`http://localhost:5000`)
- Aggiornato `home.js` per compatibilità con path copertine caricati

### Test
- 71 test passati (5 nuovi test integration):
  - `M1_UploadCover_ReturnsOk_WithValidImage`
  - `M2_UploadCover_ReturnsBadRequest_WhenNoFile`
  - `M3_UploadCover_ReturnsBadRequest_WhenUnsupportedMimeType`
  - `F9_PostFilms_ReturnsBadRequest_WhenFilmatoPathIsInvalidUrl`
  - `F10_PostFilms_AcceptsValidFilmatoUrl`
- Aggiornati test esistenti per rimuovere `filmatoPath` con URL non validi

## Completato in sessione 2026-03-18 (commit 2eb4fe4)
- Aggiunto modal proiezione alla dashboard
- Risolti errori CRUD nelle pagine admin

## Verifiche eseguite
- Test backend (`tests/backend/FilmAPI.Tests.csproj`): **71/71 PASS**
- Verifica manuale frontend:
  - Upload copertina film funzionante
  - Visualizzazione copertine su `films.html` e `index.html`
  - Validazione URL trailer
  - Edit film senza nuova copertina (preserva valore esistente)

## Prossimi passi suggeriti
- Implementare cancellazione file copertina orfani (opzionale)
- Aggiungere preview immagine prima dell'upload
- Valitare CDN per file media in produzione
