# Proposta Implementation-Ready - Pricing `SeatCategory` e Listino Show

Data: 2026-05-20
Stato: **Proposta tecnica implementation-ready**

---

## 1. Scopo

Tradurre la proposta tecnica `SeatCategory + ShowSeatPrice` in una versione più vicina all'implementazione, usando i nomi reali del codice esistente, i DTO attuali e il perimetro concreto della futura `FASE 2.3.x`.

Questo documento non implementa nulla, ma definisce:

- schema EF proposto;
- sequenza di migrazioni consigliata;
- DTO target e transitori;
- servizi da modificare;
- ordine operativo di rollout;
- punti di compatibilità temporanea da mantenere;
- punti che è meglio non fare in 5.3 per contenere il rischio.

---

## 2. Ambito concreto del codice da toccare

Backend dominio e persistenza:

- `backend/FilmAPI/Model/SalaPosto.cs`
- `backend/FilmAPI/Model/Show.cs`
- `backend/FilmAPI/Model/ShowPostoStato.cs`
- `backend/FilmAPI/Model/Biglietto.cs`
- `backend/FilmAPI/Data/FilmDbContext.cs`

DTO ed endpoint:

- `backend/FilmAPI/DTO/SalaDTO.cs`
- `backend/FilmAPI/DTO/ShowDTO.cs`
- `backend/FilmAPI/DTO/CheckoutDTO.cs`
- `backend/FilmAPI/DTO/BigliettoDTO.cs`
- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`
- `backend/FilmAPI/Endpoints/SaleEndpoints.cs`
- `backend/FilmAPI/Endpoints/ShowsEndpoints.cs`
- `backend/FilmAPI/Endpoints/CheckoutEndpoints.cs`

Servizi:

- `backend/FilmAPI/Services/SalaService.cs`
- `backend/FilmAPI/Services/ShowService.cs`
- `backend/FilmAPI/Services/ProgrammazioneService.cs`
- `backend/FilmAPI/Services/SeatHoldService.cs`
- `backend/FilmAPI/Services/CheckoutService.cs`
- `backend/FilmAPI/Services/PagamentoService.cs`
- `backend/FilmAPI/Services/BigliettoService.cs`

Frontend:

- `frontend/CineBase.Web/wwwroot/js/pages/sale.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js`
- `frontend/CineBase.Web/wwwroot/js/pages/programmazione.js` solo se si decide di esporre prezzo minimo nelle superfici discovery più ampie

Seed e test:

- `backend/scripts/FilmApiSeeder/Program.cs`
- `tests/backend/Integration/SalaIntegrationTests.cs`
- `tests/backend/Integration/ShowIntegrationTests.cs`
- `tests/backend/Integration/CheckoutIntegrationTests.cs`
- `tests/backend/Integration/CheckoutHostedIntegrationTests.cs`
- `tests/backend/Integration/TicketIntegrationTests.cs`
- `tests/backend/Integration/ValidazioneTicketIntegrationTests.cs`
- `tests/backend/Integration/ProgrammazioneIntegrationTests.cs`

---

## 3. Schema EF target

## 3.1 Nuovo enum `SeatCategory`

File proposto:

- `backend/FilmAPI/Model/SeatCategory.cs`

```csharp
namespace FilmAPI.Model;

public enum SeatCategory
{
    Platea = 0,
    Galleria = 1,
    Vip = 2,
    Access = 3
}
```

## 3.2 Estensione `SalaPosto`

File da modificare:

- `backend/FilmAPI/Model/SalaPosto.cs`

Campi proposti:

```csharp
[Required]
public SeatCategory SeatCategory { get; set; } = SeatCategory.Platea;
```

Scelta implementation-ready:

- `SeatCategory` deve essere non nullable nel modello finale;
- nella migration iniziale conviene assegnargli un default DB pari a `Platea` per semplificare il backfill iniziale.

## 3.3 Nuova entità `ShowSeatPrice`

File proposto:

- `backend/FilmAPI/Model/ShowSeatPrice.cs`

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FilmAPI.Model;

public class ShowSeatPrice
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int ShowId { get; set; }

    [ForeignKey(nameof(ShowId))]
    public Show? Show { get; set; }

    [Required]
    public SeatCategory SeatCategory { get; set; }

    [Required]
    [Column(TypeName = "decimal(10,2)")]
    public decimal PrezzoBase { get; set; }
}
```

## 3.4 Estensione `Show`

File da modificare:

- `backend/FilmAPI/Model/Show.cs`

Aggiunta proposta:

```csharp
public ICollection<ShowSeatPrice> SeatPrices { get; set; } = new List<ShowSeatPrice>();
```

## 3.5 Estensione `ShowPostoStato`

File da modificare:

- `backend/FilmAPI/Model/ShowPostoStato.cs`

Campi proposti:

```csharp
[Required]
public SeatCategory SeatCategorySnapshot { get; set; }

[Required]
[Column(TypeName = "decimal(10,2)")]
public decimal PrezzoBaseSnapshot { get; set; }

[Required]
[Column(TypeName = "decimal(10,2)")]
public decimal SupplementoSalaSnapshot { get; set; }

[Required]
[Column(TypeName = "decimal(10,2)")]
public decimal PrezzoTotaleSnapshot { get; set; }
```

Scelta implementation-ready:

- se si vuole minimizzare il numero di migration, questi campi possono nascere subito non-null con backfill SQL deterministico;
- se si preferisce minore rischio operativo, si può fare una prima migration nullable e una seconda di hardening a not-null dopo il backfill applicativo.

Raccomandazione: nella 5.3 conviene partire nullable solo se si teme complessità sul backfill. Altrimenti meglio nascere già con una migration forte e uno script di popolamento atomico.

## 3.6 Estensione `Biglietto`

File da modificare:

- `backend/FilmAPI/Model/Biglietto.cs`

Campo proposto:

```csharp
[Required]
public SeatCategory SeatCategory { get; set; }
```

Questo mantiene il ticket autosufficiente anche se in futuro cambia la categoria del posto nella sala.

---

## 4. Configurazione `FilmDbContext`

File da modificare:

- `backend/FilmAPI/Data/FilmDbContext.cs`

## 4.1 Nuovo `DbSet`

```csharp
public DbSet<ShowSeatPrice> ShowSeatPrices { get; set; }
```

## 4.2 Configurazione EF proposta

```csharp
modelBuilder.Entity<ShowSeatPrice>(entity =>
{
    entity.HasIndex(e => new { e.ShowId, e.SeatCategory })
          .IsUnique();

    entity.HasOne(sp => sp.Show)
          .WithMany(s => s.SeatPrices)
          .HasForeignKey(sp => sp.ShowId)
          .OnDelete(DeleteBehavior.Cascade);
});
```

Note:

- nessun cambio sugli indici univoci attuali di `SalaPosto`, `Show`, `ShowPostoStato`, `Biglietto`;
- non è necessario introdurre indici aggiuntivi su `SeatCategory` in `SalaPosto` nella prima versione, a meno che non emergano query reali che li richiedano.

---

## 5. Strategia migration EF consigliata

## 5.1 Sequenza raccomandata

Si consiglia di spezzare il rollout in **tre migration applicative**, non una sola enorme.

### Migration A - Base schema pricing

Obiettivo:

- creare `SeatCategory` su `SalaPosto`;
- creare tabella `ShowSeatPrices`;
- aggiungere campi snapshot a `ShowPostoStato`;
- aggiungere `SeatCategory` a `Biglietto`.

### Migration B - Backfill dati esistenti

Obiettivo:

- valorizzare `SalaPosto.SeatCategory` con regole da `Settore`/`IsWheelchair`;
- creare righe `ShowSeatPrice` per ogni show esistente da `Show.PrezzoBase`;
- valorizzare `Biglietto.SeatCategory` usando il posto associato;
- valorizzare eventuali snapshot `ShowPostoStato` esistenti se ci sono hold vivi nel dataset locale.

### Migration C - Hardening finale

Obiettivo:

- rendere not-null i campi che fossero stati introdotti nullable;
- aggiungere eventuali vincoli finali e default non più transitori.

## 5.2 Perché tre migration e non una sola

Perché separano bene:

- introduzione dello schema;
- popolamento dati legacy;
- irrigidimento finale del contratto.

Questo riduce il rischio di rollback complesso e rende più leggibili i failure se qualcosa va storto nel backfill.

---

## 6. Policy default server-side

File proposto:

- `backend/FilmAPI/Services/ShowSeatPricingPolicy.cs`

API suggerita:

```csharp
internal static class ShowSeatPricingPolicy
{
    public static IReadOnlyList<ShowSeatPrice> BuildDefaults(int showId, decimal basePrice)
    {
        var normalized = TicketPriceNormalizer.NormalizeUnitPrice(basePrice);
        return new List<ShowSeatPrice>
        {
            new() { ShowId = showId, SeatCategory = SeatCategory.Platea, PrezzoBase = normalized },
            new() { ShowId = showId, SeatCategory = SeatCategory.Galleria, PrezzoBase = normalized },
            new() { ShowId = showId, SeatCategory = SeatCategory.Vip, PrezzoBase = Math.Round(normalized * 1.20m, 2, MidpointRounding.AwayFromZero) },
            new() { ShowId = showId, SeatCategory = SeatCategory.Access, PrezzoBase = Math.Round(normalized * 0.80m, 2, MidpointRounding.AwayFromZero) }
        };
    }
}
```

Ragioni:

- centralizza i default;
- riusa `TicketPriceNormalizer` dove ha senso;
- permette a `ShowService` e `FilmApiSeeder` di usare la stessa regola.

---

## 7. DTO target e transitori

## 7.1 `SalaDTO`

File da modificare:

- `backend/FilmAPI/DTO/SalaDTO.cs`

Estensione proposta:

```csharp
public class SalaPostoDTO
{
    public int Id { get; set; }
    public int SalaId { get; set; }
    public string Settore { get; set; } = "PLATEA";
    public string SeatCategory { get; set; } = "Platea";
    public int Fila { get; set; }
    public int Numero { get; set; }
    public int? PosX { get; set; }
    public int? PosY { get; set; }
    public bool IsWheelchair { get; set; }
    public bool IsAttivo { get; set; } = true;
}
```

Scelta: stringa nel DTO, enum nel dominio.

## 7.2 `ShowDTO`

File da modificare:

- `backend/FilmAPI/DTO/ShowDTO.cs`

DTO aggiuntivo suggerito:

```csharp
public class ShowSeatPriceDTO
{
    public string SeatCategory { get; set; } = string.Empty;
    public decimal PrezzoBase { get; set; }
}
```

Estensioni a `ShowDTO`:

```csharp
public decimal PrezzoMinimo { get; set; }
public decimal PrezzoMassimo { get; set; }
public List<ShowSeatPriceDTO> SeatPrices { get; set; } = new();
```

Estensioni a `ShowCreateDTO` e `ShowUpdateDTO`:

```csharp
public List<ShowSeatPriceDTO>? SeatPrices { get; set; }
```

`PrezzoBase` resta ancora presente come shorthand transitorio.

## 7.3 `CheckoutDTO`

File da modificare:

- `backend/FilmAPI/DTO/CheckoutDTO.cs`

Evoluzione proposta:

```csharp
public class SeatMapDTO
{
    public int ShowId { get; set; }
    public string FilmTitolo { get; set; } = string.Empty;
    public string CinemaNome { get; set; } = string.Empty;
    public string SalaNome { get; set; } = string.Empty;
    public DateTime StartAtUtc { get; set; }
    public decimal PrezzoMinimo { get; set; }
    public decimal PrezzoMassimo { get; set; }
    public DateTime? ScadeAtUtc { get; set; }
    public List<SeatInfoDTO> Posti { get; set; } = new();
}

public class SeatInfoDTO
{
    public int SalaPostoId { get; set; }
    public string Settore { get; set; } = string.Empty;
    public string SeatCategory { get; set; } = string.Empty;
    public int Fila { get; set; }
    public int Numero { get; set; }
    public bool IsWheelchair { get; set; }
    public SeatStatus Stato { get; set; }
    public decimal PrezzoBase { get; set; }
    public decimal SupplementoSala { get; set; }
    public decimal PrezzoTotale { get; set; }
}
```

Scelta importante: si propone di rimuovere dall'uso applicativo `SeatMapDTO.PrezzoBase` e `SeatMapDTO.SupplementoSala` come prezzo unico, ma la rimozione fisica del campo può anche avvenire in un secondo tempo se serve compatibilità frontend temporanea.

## 7.4 `ProgrammazioneDTO`

File da modificare:

- `backend/FilmAPI/DTO/ProgrammazioneDTO.cs`

`FilmSchedaShowItemDTO` oggi espone:

- `PrezzoBase`
- `SupplementoSala`

Proposta implementation-ready:

```csharp
public class FilmSchedaShowItemDTO
{
    public int ShowId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public decimal PrezzoMinimo { get; set; }
    public decimal PrezzoMassimo { get; set; }
    public int SalaId { get; set; }
    public string? SalaNome { get; set; }
    public int SalaNumeroProgressivo { get; set; }
}
```

Scelta suggerita: non toccare `ProgrammazioneFilmDTO` e `CinemaScheduleShowItemDTO` nella prima tranche se non mostrano ancora prezzi.

## 7.5 `BigliettoDTO`

File da modificare:

- `backend/FilmAPI/DTO/BigliettoDTO.cs`

Aggiunte proposte:

- `SeatCategory` su `OrdineTicketSummaryDTO`
- `SeatCategory` su `BigliettoSummaryDTO`
- `SeatCategory` ereditato o ripetuto su `BigliettoDetailDTO`
- `SeatCategory` anche su `TicketValidationLookupDTO` e `TicketPdfModel` se si vuole coerenza massima del documento emesso e degli strumenti admin

---

## 8. Servizi backend da modificare

## 8.1 `SalaService`

Deve:

- leggere e scrivere `SeatCategory` in `SalaPostoDTO`;
- introdurre una normalizzazione minima lato backend della stringa DTO verso enum dominio;
- opzionalmente inferire `SeatCategory` da `Settore` solo quando il payload non la invia, ma solo come fallback transitorio.

## 8.2 `ShowService`

Deve:

- creare e aggiornare il listino `ShowSeatPrice`;
- calcolare `PrezzoMinimo` e `PrezzoMassimo` sul DTO di uscita;
- usare `PrezzoBase` come shorthand legacy soltanto se `SeatPrices` non è presente;
- includere `SeatPrices` nei metodi `GetAllAsync`, `GetPagedAsync`, `GetByIdAsync`.

## 8.3 `ProgrammazioneService`

Deve:

- includere `SeatPrices` o comunque calcolare `PrezzoMinimo/PrezzoMassimo` per `FilmSchedaShowItemDTO`;
- smettere di esporre `PrezzoBase` show-wide come se fosse il prezzo unico dello spettacolo.

## 8.4 `SeatHoldService`

Deve:

- calcolare il prezzo del singolo posto leggendo `SalaPosto.SeatCategory` e il relativo `ShowSeatPrice`;
- valorizzare gli snapshot in `ShowPostoStato` al momento di `CreateHoldAsync(...)`;
- restituire in `SeatMapDTO` il prezzo reale per posto e il range min/max dello show.

## 8.5 `CheckoutService`

Deve:

- costruire `TotaleLordo` sommando `PrezzoTotaleSnapshot` degli hold, non `show.PrezzoBase * seatCount`;
- usare gli snapshot come sorgente di verità per il totale ordine;
- se necessario, popolare nel summary ordine il dettaglio dei prezzi dei ticket già emessi o dei posti già venduti.

## 8.6 `PagamentoService`

Deve:

- sostituire il metodo `CalculateTotal(Show show, int numberOfSeats)` con un calcolo basato sugli hold snapshotizzati dell'ordine;
- mantenere lo split credito/carta sul totale reale risultante;
- lasciare Stripe con una singola line item aggregata d'ordine, senza dover entrare in una scomposizione per singolo posto in questa fase.

## 8.7 `BigliettoService`

Deve:

- emettere ticket leggendo `SeatCategorySnapshot`, `PrezzoBaseSnapshot`, `SupplementoSalaSnapshot`, `PrezzoTotaleSnapshot` dagli hold sold dell'ordine;
- non leggere più `ordine.Show?.PrezzoBase` come sorgente del prezzo del biglietto.

---

## 9. Frontend target per tranche

## 9.1 `sale.js`

Tranche minima:

- aggiungere gestione `seatCategory` ai posti caricati e salvati;
- aggiungere un controllo UI nel seat editor per la categoria prezzo;
- mantenere `Settore` come input libero solo per layout.

## 9.2 `shows.js`

Tranche minima:

- aggiungere nel modal show una sezione listino con quattro input categoria;
- continuare a consentire un base price iniziale per popolare i default, ma non inviare solo quello se l'utente modifica i prezzi categoria;
- in tabella admin mostrare almeno `PrezzoMinimo` e `PrezzoMassimo`, oppure un badge `da X a Y`.

## 9.3 `acquista.js`

Tranche minima:

- sostituire il `unitPrice` globale con il prezzo del singolo posto;
- mostrare `Prezzi: da X a Y` nell'header show;
- mostrare nel riepilogo il prezzo del singolo posto selezionato;
- sommare prezzi eterogenei per il totale.

## 9.4 `scheda-film.js`

Tranche minima:

- se si mostra un prezzo per show, usare `PrezzoMinimo/PrezzoMassimo`;
- se non si vuole toccare la UI subito, almeno aggiornare il contratto backend e rimandare la visualizzazione del prezzo alle superfici checkout.

---

## 10. Rollout consigliato in ordine pratico

1. Introdurre enum, entità e migration schema base.
2. Backfill di `SalaPosto.SeatCategory` e `ShowSeatPrice`.
3. Estendere `SalaDTO` e `SalaService`.
4. Estendere `ShowDTO`, `ShowService`, `/shows`, `shows.js`, `shows.html`.
5. Aggiornare `FilmApiSeeder` per generare il listino.
6. Aggiornare `SeatHoldService` e `CheckoutDTO`.
7. Aggiornare `CheckoutService`, `PagamentoService`, `BigliettoService`.
8. Aggiornare `acquista.js`.
9. Aggiornare `ProgrammazioneService` e `scheda-film.js` se si decide di comunicare il range prezzi anche prima della scelta posto.
10. Chiudere con test e smoke.

Questo ordine minimizza i momenti in cui il frontend si aspetta un contratto che il backend non sa ancora servire.

---

## 11. Cose da non fare in 5.3

Per ridurre il rischio, si raccomanda di **non** fare in questa iterazione:

- introdurre subito un motore sconto generico;
- introdurre una tabella `OrdineRiga` se non emerge una necessità concreta oltre agli snapshot hold;
- snapshot della piantina completa per singolo show;
- regole pricing dipendenti da `Settore` come fonte canonica;
- percentuali persistite in DB come unica fonte di verità del listino.

---

## 12. Decisioni finali raccomandate

Per partire con l'implementazione riducendo il rework, si raccomanda di adottare queste decisioni come baseline operativa:

1. `SeatCategory` enum forte nel dominio.
2. `ShowSeatPrice` come listino canonico per show.
3. `Show.PrezzoBase` mantenuto solo transitoriamente.
4. `ShowPostoStato` con snapshot prezzo e categoria.
5. `Biglietto` con `SeatCategory` snapshot storico.
6. `Access` trattato come categoria pricing esplicita, non come puro effetto collaterale di `IsWheelchair`.
7. CRUD admin e seeder allineati alla stessa policy server-side.
8. Discovery pubblica che migra da `PrezzoBase` a `PrezzoMinimo/PrezzoMassimo` dove mostra prezzi prima della scelta posto.
