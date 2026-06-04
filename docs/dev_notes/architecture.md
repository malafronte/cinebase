# Architettura di CineBase

## Panoramica

CineBase è una piattaforma di ticketing per cinema costruita con un'architettura **API-first**. Il backend espone una REST API completa mentre il frontend è costituito da pagine HTML quasi statiche servite da un host ASP.NET Core minimale, deployabili anche su edge nodes (Vercel, Cloudflare Workers).

## Componenti del sistema

```
┌─────────────────────────────────────────────────────────────────┐
│                        CineBase.Web                              │
│                  (Frontend ASP.NET Core)                         │
│                                                                  │
│  wwwroot/                                                        │
│  ├── *.html           (30 pagine statiche)                       │
│  ├── js/                                                        │
│  │   ├── runtime-config.js    (configurazione runtime dinamica)  │
│  │   ├── routes.js            (routing client-side)              │
│  │   ├── auth.js              (autenticazione client)            │
│  │   ├── api.js               (client API centralizzato)         │
│  │   ├── route-guard.js       (controllo accessi)                │
│  │   ├── navbar.js            (barra di navigazione)             │
│  │   └── pages/*.js           (logica per pagina)                │
│  └── css/                     (Tailwind CSS 3.4)                 │
│                                                                  │
│  Middleware: SecurityHeaders, OpenGraphUrlResolver                │
│  Porta: 8080 (container) / 5001 (host)                           │
└──────────────────────────┬──────────────────────────────────────┘
                           │ HTTPS (CORS con credenziali)
                           ▼
┌─────────────────────────────────────────────────────────────────┐
│                        FilmAPI (Backend)                         │
│                  (ASP.NET Core Minimal API)                      │
│                                                                  │
│  Program.cs                                                      │
│  ├── JWT Bearer Auth + Policy Authorization                      │
│  ├── CORS (AllowCredentials, allowed origins da env)             │
│  ├── Rate Limiting (login, forgot-password)                      │
│  ├── Servizi scoped (~30) + Hosted Services (3)                  │
│  └── Endpoints mappati sotto /api (20+ gruppi)                   │
│                                                                  │
│  /api/auth/*      Autenticazione, registrazione, token           │
│  /api/films/*     Catalogo film                                  │
│  /api/cinemas/*   Cinema e sale                                  │
│  /api/shows/*     Programmazione spettacoli                      │
│  /api/checkout/*  Prenotazione, ordini, pagamenti                │
│  /api/admin/*     Backoffice amministrativo                      │
│  /api/tmdb/*      Integrazione TMDB                              │
│  /auth/external/* OAuth callback (Google/Microsoft)              │
│  /stripe/webhook  Webhook Stripe (root-level)                    │
│                                                                  │
│  Porta: 8080 (container) / 5000 (host)                           │
└──────────────────────────┬──────────────────────────────────────┘
                           │ MySQL/MariaDB
                           ▼
┌─────────────────────────────────────────────────────────────────┐
│                     MariaDB 10.11                                │
│                                                                  │
│  27 tabelle (EF Core + Pomelo MySQL provider)                    │
│  Bootstrap automatico: MigrateAsync() → DataSeeder.SeedAsync()   │
└─────────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────────┐
│                    FilmApiSeeder                                 │
│              (Console App .NET - Job one-shot)                   │
│                                                                  │
│  Popola catalogo film, cinema, sale, programmazione              │
│  Due modalità: snapshot (default) o live TMDB                    │
└─────────────────────────────────────────────────────────────────┘
```

## Topologia di deployment

### `direct-backend` (produzione)
Il frontend effettua chiamate API direttamente all'URL assoluto del backend (`https://api.cinebase.it/api`). Il CORS è configurato per accettare richieste dal dominio del frontend.

```
Browser ──► https://www.cinebase.it           (CineBase.Web - pagine statiche)
  │
  └──────► https://api.cinebase.it/api/*      (FilmAPI - CORS + credenziali)
```

### `edge-rewrite` (preview / Vercel / Cloudflare)
Il frontend usa URL relativi (`/api/*`) e un edge worker riscrive le richieste verso il backend. Questa topologia permette il deploy del frontend su piattaforme edge senza gestire CORS cross-origin.

```
Browser ──► https://preview.cinebase.it        (Vercel/Cloudflare + edge worker)
  │            │
  │            ├── /*.html, /js/*              (asset statici)
  │            └── /api/* ──► https://api.cinebase.it/api/*
```

## Tecnologie principali

| Layer | Tecnologia |
|---|---|
| Backend | ASP.NET Core 10 Minimal API |
| ORM | Entity Framework Core con Pomelo MySQL provider |
| Database | MariaDB 10.11 |
| Autenticazione | JWT (HMAC-SHA256) + Refresh Token con cookie HTTP-only |
| Pagamenti | Stripe Checkout (hosted) + Credito interno |
| Email | MailKit (SMTP) |
| PDF Biglietti | QuestPDF |
| QR Code | QRCoder / ZXing.Net |
| Frontend | HTML, JavaScript vanilla, Tailwind CSS 3.4 |
| Grafici | Chart.js 4.4 |
| Container | Docker / Docker Compose |
| Cloud | Azure Container Apps |
