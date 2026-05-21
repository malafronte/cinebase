# FASE 2.3.4 - Regression Suite e Documentazione Pricing Seat-Based

Data chiusura fase: 2026-05-20
Aggiornamento follow-up: 2026-05-21
Stato: **Completata**

---

## 1. Scopo

Consolidare il refactoring pricing seat-based delle FASI 2.3.1-2.3.3 con prove automatiche e documentazione operativa sufficienti a prevenire regressioni future, soprattutto in vista del layer sconti, coupon e loyalty.

---

## 2. Test di regressione aggiunti

### 2.1 CheckoutIntegrationTests (CheckoutIntegrationTests.cs)

| Test | Descrizione |
|------|-------------|
| **CH23** | Ordine con posti misti Platea (10 EUR) + Vip (12 EUR) → totale lordo 22 EUR, verificando che il prezzo reale per posto venga sommato correttamente |
| **CH24** | Ordine con posto Access (8 EUR) → applica lo sconto -20% e verifica che il totale lordo sia 8 EUR |
| **CH25** | **Snapshot immutability**: creato hold con prezzi 10 EUR/Platea, poi il listino show viene portato a 50 EUR/Platea; l'ordine creato dopo usa ancora i prezzi snapshot dell'hold (10 EUR/posto, totale 20 EUR) |

### 2.2 TicketIntegrationTests (TicketIntegrationTests.cs)

| Test | Descrizione |
|------|-------------|
| **TK4** | Pagamento con posti misti (Platea+Vip): BigliettoDetailDTO include `SeatCategory` corretto per ogni ticket (Platea=10 EUR, Vip=12 EUR) |
| **TK5** | PDF con posti misti: verifica che il PDF contenga prezzi differenziati per categoria (Prezzo base: 10,00 EUR per Platea, Prezzo base: 12,00 EUR per Vip) |

### 2.3 CheckoutHostedIntegrationTests (CheckoutHostedIntegrationTests.cs)

| Test | Descrizione |
|------|-------------|
| **CH8P** | Hosted checkout carta con posti misti Platea+Vip → `ImportoCarta` = 22 EUR e `TotaleLordo` ordine = 22 EUR |
| **CH8Q** | Hosted checkout misto (credito+carta) con posti Platea+Vip+Access → `ImportoCredito` = 10 EUR, `ImportoCarta` = 20 EUR (totale 30 EUR) |

### 2.4 ValidazioneTicketIntegrationTests (ValidazioneTicketIntegrationTests.cs)

| Test | Descrizione |
|------|-------------|
| **VT4** | TicketValidationLookup include `SeatCategory` = "Platea" con prezzi corretti (PrezzoBase=9, Supplemento=1, Totale=10) |
| **VT5** | TicketValidationLookup per biglietto VIP: `SeatCategory` = "Vip", `PrezzoBase` = 12 EUR |

### 2.5 ProgrammazioneIntegrationTests (ProgrammazioneIntegrationTests.cs)

| Test | Descrizione |
|------|-------------|
| **PG22** | FilmSchedaDTO con show dotati di `ShowSeatPrice`: ogni `FilmSchedaShowItemDTO` espone `PrezzoMinimo` > 0 e `PrezzoMassimo` > 0 con `PrezzoMinimo <= PrezzoMassimo` |

### 2.6 SalaIntegrationTests (SalaIntegrationTests.cs)

| Test | Descrizione |
|------|-------------|
| **S21** | `SavePosti` con `SeatCategory` esplicito: Platea, Vip e Access vengono preservati dopo il salvataggio |
| **S22** | `GetPosti` restituisce `SeatCategory` dai dati persistiti (Platea, Vip, Access) |
| **S23** | `SavePosti` senza `SeatCategory` esplicito (stringa vuota): inferenza da settore (`GALLERIA-CENTRO` → Galleria, `VIP-RIGHT` → Vip, `ACCESS-DX` → Access) |

### 2.7 FrontendHostedSmokeTests (FrontendHostedSmokeTests.cs)

| Test | Descrizione |
|------|-------------|
| **FE18** | Guardrail anti-regressione: `acquista.js` non deve contenere `unitPrice`, `length * price`, `Prezzo unitario`; deve contenere `prezzoTotale`, `prezzoMinimo`, `prezzoMassimo`, `seatCategory`; anche `acquista.html` non deve contenere "Prezzo unitario" |

---

## 3. Copertura riepilogativa

| Area | Test pre-esistenti | Nuovi test 2.3.4 | Totale |
|------|-------------------|-------------------|--------|
| Checkout (seat map, hold, ordini) | CH1-CH22 (22) | CH23-CH25 (3) | **25** |
| Ticket (emissione, PDF, download) | TK1-TK3 (3) | TK4-TK5 (2) | **5** |
| Checkout hosted (Stripe) | CH8A-CH8O (15) | CH8P-CH8Q (2) | **17** |
| Validazione ticket | VT1-VT3 (3) | VT4-VT5 (2) | **5** |
| Programmazione/FilmScheda | PG1-PG21 (21) | PG22 (1) | **22** |
| Sale (CRUD, posti) | S1-S20 (20) | S21-S23 (3) | **23** |
| Frontend smoke/guardrail | FE1-FE17 (17) | FE18 (1) | **18** |

Nuovi test totali in FASE 2.3.4: **14**

---

## 4. Documentazione operativa: confine tra listino base e futuro layer sconti

### 4.1 Listino base per posto (FASE 2.3.x)

Il listino base è definito da:

- **`SeatCategory`** su `SalaPosto`: la categoria prezzo del posto (Platea, Galleria, Vip, Access)
- **`ShowSeatPrice`**: il prezzo base in EUR per ogni categoria in uno specifico show
- **`Show.SupplementoSala`**: supplemento uniforme per tutti i posti dello show

**Formula prezzo totale posto (5.3):**
```
PrezzoTotalePosto = ShowSeatPrice.PrezzoBase + Show.SupplementoSala
```

**Policy default centralizzata** in `ShowSeatPricingPolicy.BuildDefaults()`:
- Platea = base
- Galleria = base
- Vip = base * 1.20
- Access = base * 0.80

I prezzi sono **persistiti come valori assoluti**, non come percentuali.

### 4.2 Snapshot prezzo su hold

Durante il flusso di acquisto, `ShowPostoStato` congela il prezzo tramite:
- `SeatCategorySnapshot`
- `PrezzoBaseSnapshot`
- `SupplementoSalaSnapshot`
- `PrezzoTotaleSnapshot`

Questo garantisce che un cambio del listino show non alteri ordini o ticket già avviati.

### 4.3 Dove finisce il listino base

Il listino base termina al prezzo totale del biglietto. Il `Biglietto` salva:
- `PrezzoBase` (da ShowSeatPrice)
- `Supplemento` (da Show.SupplementoSala)
- `PrezzoTotale` (somma dei due)
- `SeatCategory` (snapshot storico)

Questi campi rappresentano il prezzo **prima di qualunque sconto futuro**.

### 4.4 Dove inizierà il futuro layer sconti

Il layer sconti **non esiste ancora** nel modello. Quando verrà introdotto, dovrà:

1. **Non modificare** `ShowSeatPrice` (il listino base resta immutato)
2. **Non modificare** `Show.PrezzoBase` o `Show.SupplementoSala` per applicare sconti
3. **Aggiungere campi separati** su `Ordine` e/o `Biglietto`:
   - `TotaleSconti` (importo totale degli sconti applicati)
   - `PrezzoNetto` (prezzo finale dopo sconti)
   - `CouponCode` / `CampaignId` (riferimento alla promo)
4. **Calcolare lo sconto** sul totale lordo seat-based, non sul vecchio `Show.PrezzoBase`

Schema concettuale:
```
PrezzoTotalePosto (da listino base + supplemento)
    → Somma posti selezionati = TotaleLordo
        → [FUTURO] Applicazione sconti/coupon/campaign
            → PrezzoNetto (finale per l'utente)
```

---

## 5. Guardrail operativi

### 5.1 Guardrail automatici (test)

| Guardrail | File | Cosa blocca |
|-----------|------|-------------|
| CH25 | CheckoutIntegrationTests.cs | Cambio listino dopo hold → hold prezzi invariati |
| FE18 | FrontendHostedSmokeTests.cs | Regressione a `unitPrice` globale in acquista.js |
| SH9B, SH17B, SH17C | ShowIntegrationTests.cs | Payload SeatPrices parziali, refresh default, null preservation |
| SeederStyleTouchedShows | FilmApiSeederIntegrationTests.cs | Drift tra PrezzoBase e ShowSeatPrice nel rerun seeder |

### 5.2 Guardrail architetturali (da rispettare nelle fasi future)

1. **Unica fonte canonica del listino**: `ShowSeatPrice`, non `Show.PrezzoBase`.
2. **Prezzo congelato in fase di acquisto**: snapshot su `ShowPostoStato` e poi su `Biglietto`.
3. **Seeder e CRUD admin allineati** nella stessa tranche.
4. **Nessuna superficie utente** che comunichi un prezzo unico scorretto dopo il rollout seat-based.
5. **Layer sconti separato**: mai riscrivere `ShowSeatPrice` per applicare sconti.
6. **Prezzi assoluti, non percentuali**: il DB salva sempre valori EUR, mai moltiplicatori.

---

## 6. Verifiche

### 6.1 Suite test backend

```
dotnet test tests/backend/FilmAPI.Tests.csproj: 476/476 PASS, 0 FAIL, 0 SKIP
```

Filtri mirati:
- `FrontendHostedSmokeTests`: **34/34 PASS** (include FE18)
- `Checkout`: **47/47 PASS** (include CH23-CH25 e CH8P-CH8Q)
- `Ticket + ValidazioneTicket + Sala + Programmazione`: **67/67 PASS** (include TK4-TK5, VT4-VT5, S21-S23, PG22)

### 6.2 Browser audit Playwright

```
npx playwright test -c ../../tests/frontend/playwright.config.cjs: 33/34 PASS
```

Il failure residuo (`registration page success redirect`) era pre-esistente alla chiusura originaria del 2026-05-20: la FASE 2.2 aveva già sostituito `#success-alert` con la modale `#registration-success-modal`, ma il browser audit non era ancora stato riallineato.

### 6.3 Build

```
dotnet build backend/FilmAPI/FilmAPI.csproj: OK
dotnet build frontend/CineBase.Web/CineBase.Web.csproj: OK
dotnet build tests/backend/FilmAPI.Tests.csproj: OK
```

### 6.4 Follow-up 2026-05-21

Il giorno successivo alla chiusura originaria della fase è stato eseguito un follow-up mirato per riallineare la suite browser, rafforzare la copertura di `PG22` e stabilizzare il seeder locale usato per verificare i prezzi per categoria posto.

- `tests/frontend/browser-audit.spec.cjs` e `tests/frontend/browser-audit.matrix.cjs`: il caso `/registrati` verifica ora la modale `#registration-success-modal`, l'email mostrata e il redirect a `/accedi` solo dopo click su `#success-modal-login-btn`, coerentemente con la UX introdotta in FASE 2.2.
- `tests/frontend/browser-audit.spec.cjs`: l'helper mock `iso(...)` usa ora il giorno locale invece del giorno UTC, evitando falsi negativi date-sensitive su `scheda-film` e `my-cinemas` subito dopo mezzanotte locale.
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`: `PG22` non si limita più a prezzi positivi e ordinati; ora verifica il range seedato `PrezzoMinimo = 8 EUR`, `PrezzoMassimo = 12 EUR`, insieme a `PrezzoBase = 10 EUR` e `SupplementoSala = 0 EUR`.
- `backend/scripts/FilmApiSeeder/Program.cs`: la creazione dei `SalaPosto` valorizza ora `SeatCategory` tramite `ShowSeatPricingPolicy.InferSeatCategoryFromSettoreAndWheelchair(...)`, così i posti ricreati da `--reset-all --force` mantengono il pricing per categoria corretto.
- `backend/scripts/FilmApiSeeder/Program.cs`: `ResetAllAsync` rimuove prima le `UserCinemaAssignments` e continua ad azzerare `CinemaPreferitoId`, evitando il vincolo FK che bloccava il reset completo nei DB locali con staff assegnato ai cinema seedati.
- `tests/backend/Integration/FilmApiSeederIntegrationTests.cs`: aggiunti i test `SeederStyleSeatLayout_AssignsSeatCategoryFromSettoreAndWheelchair` e `ResetAllAsync_RemovesUserCinemaAssignmentsBeforeDeletingCinemas`.
- `backend/scripts/FilmApiSeeder/README.md`: aggiornata la nota operativa del reset completo, esplicitando l'impatto su riferimenti utente e la rigenerazione coerente del pricing seat-based.

Verifiche follow-up:
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~ProgrammazioneIntegrationTests.PG22_GetFilmScheda_IncludesPrezzoMinimoAndPrezzoMassimoFromShowSeatPrices" --verbosity minimal`: **1/1 PASS**
- `dotnet build backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj`: **OK**
- `dotnet test tests/backend/FilmAPI.Tests.csproj --filter "FullyQualifiedName~FilmApiSeederIntegrationTests" --verbosity minimal`: **3/3 PASS**
- `dotnet run --project backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj -- --reset-all --force`: **OK** (`64 film`, `20 cinema`, `83 sale`)
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: **OK**
- `npx playwright test -c ../../tests/frontend/playwright.config.cjs` in `frontend/CineBase.Web`: **34/34 PASS**

---

## 7. Riferimenti

- `docs/project/dev_iteration/5.3/PianoDiLavoro.md` - Piano di lavoro 5.3
- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md` - Proposta tecnica originale
- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md` - Proposta implementation-ready
- `docs/project/dev_iteration/5.3/ChecklistImplementazionePricingSeatBased.md` - Checklist implementativa
- `docs/project/dev_iteration/5.3/ReviewCriticaPropostaPricingSeatBased.md` - Review critica preventiva
