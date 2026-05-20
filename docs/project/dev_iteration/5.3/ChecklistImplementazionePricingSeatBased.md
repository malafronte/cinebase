# Checklist Tecnica - Implementazione Pricing Seat-Based 5.3

Data: 2026-05-20
Stato: **Checklist operativa**

---

## 1. Preparazione

- confermare che la baseline documentale di riferimento sia:
- `docs/project/dev_iteration/5.3/PianoDiLavoro.md`
- `docs/project/dev_iteration/5.3/PropostaTecnicaPricingSeatCategoryEListinoShow.md`
- `docs/project/dev_iteration/5.3/PropostaImplementationReadyPricingSeatCategoryEListinoShow.md`
- congelare i nomi canonici delle categorie: `Platea`, `Galleria`, `Vip`, `Access`
- confermare che i default siano `base`, `base`, `+20%`, `-20%`
- confermare che il supplemento sala resti una componente separata del prezzo

---

## 2. FASE 2.3.0 - Chiusura modello

- aggiungere `SeatCategory` al glossario tecnico e al dominio
- chiudere eventuali dubbi residui su `Access`
- confermare il confine tra listino base e future scontistiche
- validare che la UI pubblica non continui a comunicare un prezzo unico una volta introdotto il listino differenziato

Exit criteria:

- tutte le categorie e i default sono stabili
- nessuna ambiguità aperta sul ruolo di `Settore`, `IsWheelchair`, `SeatCategory`

---

## 3. FASE 2.3.1 - Modello dati e migration

- creare enum `SeatCategory`
- creare entità `ShowSeatPrice`
- estendere `SalaPosto`
- estendere `Show`
- estendere `ShowPostoStato`
- estendere `Biglietto`
- aggiornare `FilmDbContext` con `DbSet` e mapping EF
- creare migration schema base
- creare migration o script di backfill per:
- `SalaPosto.SeatCategory`
- `ShowSeatPrice`
- `Biglietto.SeatCategory`
- eventuali snapshot `ShowPostoStato`
- applicare hardening finale su nullable o not-null

Verifiche minime:

- migration genera schema atteso
- DB test locale contiene `ShowSeatPrice`
- backfill assegna categorie corrette ai posti seedati

---

## 4. FASE 2.3.2 - CRUD show admin e seeder

- introdurre `ShowSeatPriceDTO`
- estendere `ShowCreateDTO`, `ShowUpdateDTO`, `ShowDTO`
- implementare policy centralizzata `ShowSeatPricingPolicy`
- aggiornare `ShowService.CreateAsync(...)`
- aggiornare `ShowService.UpdateAsync(...)`
- aggiornare `ShowService.MapToDTO(...)`
- aggiornare endpoint `/shows`
- aggiornare `shows.html`
- aggiornare `shows.js`
- aggiornare `FilmApiSeeder` per creare il listino show
- aggiornare eventuale README seeder se necessario

Verifiche minime:

- creare show con soli default
- creare show con override `Vip`
- creare show con override `Access`
- rigenerazione seeder produce listino coerente

---

## 5. FASE 2.3.3 - Checkout, ordini, ticket e frontend prenotazione

- estendere `SeatMapDTO` e `SeatInfoDTO`
- aggiornare `SeatHoldService.GetSeatMapAsync(...)`
- aggiornare `SeatHoldService.CreateHoldAsync(...)` per valorizzare gli snapshot prezzo
- aggiornare `CheckoutService.CreateOrdineAsync(...)`
- aggiornare `PagamentoService` per il totale reale da snapshot
- aggiornare `BigliettoService.EmitTicketsForOrderAsync(...)`
- aggiornare `BigliettoDTO` e `OrdineSummaryDTO` dove necessario
- aggiornare `acquista.js`
- aggiornare `acquista.html` solo se serve testo diverso per il box prezzo

Verifiche minime:

- ordine con 2 posti `Platea` totalizza correttamente
- ordine con 1 `Platea` + 1 `Vip` totalizza correttamente
- ordine con 1 `Access` usa lo sconto corretto
- ticket emesso conserva il prezzo usato al momento del hold
- modifica successiva del listino show non altera un hold già aperto

---

## 6. FASE 2.3.3 bis - Discovery pubblica prezzo

- decidere se aggiornare subito `ProgrammazioneService` e `scheda-film.js`
- se sì:
- introdurre `PrezzoMinimo` e `PrezzoMassimo` in `FilmSchedaShowItemDTO`
- aggiornare mapping in `ProgrammazioneService`
- aggiornare `scheda-film.js` per mostrare range corretto
- se no:
- lasciare la discovery senza prezzo oppure senza claim fuorviante di prezzo unico

Verifiche minime:

- nessuna superficie pubblica comunica un prezzo unico falso

---

## 7. FASE 2.3.4 - Test e smoke

- aggiornare `SalaIntegrationTests.cs`
- aggiornare `ShowIntegrationTests.cs`
- aggiornare `CheckoutIntegrationTests.cs`
- aggiornare `CheckoutHostedIntegrationTests.cs`
- aggiornare `TicketIntegrationTests.cs`
- aggiornare `ValidazioneTicketIntegrationTests.cs`
- aggiornare `ProgrammazioneIntegrationTests.cs`
- aggiungere smoke frontend hosted se servono per `acquista`

Verifiche minime:

- suite backend ticketing verde
- smoke frontend hosted verde
- nessuna regressione sul checkout hosted

---

## 8. Checklist di rilascio locale

- migration applicata correttamente
- seed locale rigenerato
- admin `/sale` permette di vedere o impostare `SeatCategory`
- admin `/shows` permette di impostare il listino
- `/prenotazione/posti/{showId}` mostra il prezzo corretto dei posti
- `/prenotazione/pagamento/{orderId}` mostra totale coerente
- ticket PDF e dettaglio biglietto riportano prezzo coerente

---

## 9. Checklist di rollback mentale

- se fallisce il backfill `SeatCategory`, la migration base è ancora revertibile?
- se il frontend `acquista.js` riceve il nuovo contratto, il backend lo serve su tutti gli ambienti usati nei test?
- se il seeder non viene aggiornato insieme al backend, gli show generati risultano coerenti?
- se un hold esiste già e il listino cambia, il totale resta congelato?

Se una di queste risposte è `no`, fermarsi e riallineare il rollout prima di proseguire.
