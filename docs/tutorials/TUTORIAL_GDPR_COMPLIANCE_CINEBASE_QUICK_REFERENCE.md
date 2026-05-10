# Quick reference: compliance GDPR in CineBase

- **Autore:** OpenCode
- **Progetto di riferimento:** CineBase
- **Ambito:** sintesi operativa per la `FASE 7.4`

> **Nota documentale**: i riferimenti a titolare del trattamento, ufficio privacy, DPO/RPD e responsabili esterni riportati in questo documento sono placeholder documentali. Prima del rilascio reale devono essere sostituiti con i soggetti effettivi.

## 1. Scopo

Questa quick reference riassume il minimo necessario per completare la `FASE 7.4` di CineBase senza perdere il quadro delle decisioni già prese.

Per l'approfondimento completo si rimanda a [TUTORIAL_GDPR_COMPLIANCE_CINEBASE.md](./TUTORIAL_GDPR_COMPLIANCE_CINEBASE.md).

## 2. Decisione architetturale approvata

| Tema | Decisione |
| --- | --- |
| Modello di compliance | approccio intermedio, coerente con lo stack attuale |
| CMP completo | non richiesto in `FASE 7.4` |
| Self-hosting immediato font/CDN | non obbligatorio in `FASE 7.4` |
| Risorse esterne passive | ammesse solo se dichiarate con trasparenza nelle informative |
| Geolocalizzazione | solo su opt-in esplicito |
| Pagine legali | obbligatorie: `privacy.html`, `cookie.html`, `termini-condizioni.html` |
| Acceptance documenti | richiesta in registrazione, social login e checkout dove applicabile |

## 3. Cosa è già presente

- `FASE 7.1` completata: export dati, cancellazione account, anonimizzazione, toggle disabilitazione.
- Hardening auth completato nelle fasi `1-7.3`: password, token temporanei, audit, social login controllato, route guard.
- Distinzione ruoli applicativi già presente: `User`, `CinemaStaff`, `PowerUser`, `Admin`.

## 4. Cosa resta da completare nella FASE 7.4

1. Pubblicare `privacy.html`, `cookie.html` e `termini-condizioni.html` con testi coerenti al trattamento reale.
2. Documentare cookie e tecnologie assimilate, includendo `localStorage`, geolocalizzazione e risorse esterne passive.
3. Rendere la geolocalizzazione esplicitamente opt-in, eliminando ogni richiesta automatica in background.
4. Aggiungere link legali nel footer e nei touchpoint principali del funnel.
5. Gestire presa visione e accettazione versionata dei documenti legali nei flussi richiesti.
6. Inserire un notice leggero sulle risorse esterne attualmente caricate automaticamente.

## 5. Inventario minimo da dichiarare

### 5.1 `localStorage`

| Chiave | Uso |
| --- | --- |
| `cb_access_token` | access token applicativo |
| `cb_refresh_token` | refresh token applicativo |
| `cb_user` | cache profilo utente autenticato |
| `cb_device_id` | identificatore device/sessione applicativa |
| `cinebase-theme` | preferenza tema chiaro/scuro |
| `cb_selected_cinema` | cinema preferito o cinema operativo selezionato |
| `cb_validation_mode` | modalità operativa validazione biglietti |
| `cb_validation_cinema` | cinema operativo validazione biglietti |

### 5.2 Risorse esterne passive attuali

| Risorsa | Tipo | Nota privacy |
| --- | --- | --- |
| `cdn.tailwindcss.com` | CDN script/style | richiesta HTTP verso terzo |
| `fonts.googleapis.com` | font remoto | richiesta HTTP verso terzo |
| `cdnjs.cloudflare.com` | CDN librerie | richiesta HTTP verso terzo |
| `images.unsplash.com` | immagini remote | richiesta HTTP verso terzo |

### 5.3 Integrazioni user-triggered

| Integrazione | Quando si attiva |
| --- | --- |
| `Stripe` | solo durante il checkout |
| `Google` | solo su scelta login/registrazione social |
| `Microsoft` | solo su scelta login/registrazione social |
| Geolocalizzazione browser | solo dopo opt-in esplicito |

## 6. Touchpoint frontend da coprire

- `footer-landing.html`: link pubblici alle pagine legali.
- `registrazione.html`: presa visione e accettazione documenti applicabili.
- flusso social login: richiamo chiaro a privacy e termini prima della prosecuzione.
- checkout: richiamo ai termini e alla privacy nel punto in cui si conferma l'operazione.

## 7. Regole di wording

- Non dichiarare in modo assoluto che la piattaforma usa "solo cookie tecnici" se il frontend carica risorse esterne passive.
- Usare una formula prudente: tecnologie tecniche e funzionali, storage locale e risorse esterne di presentazione descritte nelle informative.
- Distinguere i ruoli applicativi dalle figure GDPR: `Admin` non coincide automaticamente con il titolare del trattamento.

## 8. Checklist rapida di accettazione

- [ ] `privacy.html` pubblicata e linkata.
- [ ] `cookie.html` pubblicata e linkata.
- [ ] `termini-condizioni.html` pubblicata e linkata.
- [ ] inventario `localStorage` documentato.
- [ ] geolocalizzazione trasformata in opt-in esplicito.
- [ ] notice leggero sulle risorse esterne presente.
- [ ] registrazione con acceptance documenti.
- [ ] social login con richiamo documenti.
- [ ] checkout con richiamo documenti.
- [ ] versionamento dei testi legali tracciabile lato backend o persistence layer dedicato.

## 9. Placeholder documentali coerenti

| Ambito | Placeholder |
| --- | --- |
| Titolare del trattamento | `CineBase S.r.l.` |
| Sede | `Via delle Arti 25, 20121 Milano (MI), Italia` |
| Email privacy | `privacy@cinebase.example` |
| Referente diritti interessato | `Dott.ssa Martina Rinaldi` |
| Email diritti | `diritti@cinebase.example` |
| DPO / RPD | `Avv. Luca Ferri` |
| Email DPO | `dpo@cinebase.example` |

## 10. Nota finale

La `FASE 7.4` non richiede ancora un framework enterprise di consent management, ma richiede una trasparenza pubblica reale e coerente con il comportamento effettivo del frontend CineBase.
