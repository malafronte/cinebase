# Proposta Tecnica Pricing `SeatCategory` e Listino Show - Iterazione 5.3

Data: 2026-05-20
Stato: **Proposta tecnica**

---

## 1. Scopo

Definire una proposta tecnica concreta per passare da un modello di prezzo unico per show a un modello di pricing per tipologia posto, mantenendo il sistema coerente con il dominio attuale di CineBase e preparandolo a future scontistiche senza progettarle né implementarle in questa fase.

La proposta assume come regole di default:

- `Platea`: prezzo base standard dello show;
- `Galleria`: stesso prezzo base di `Platea`;
- `Vip`: sovrapprezzo di default del `20%`;
- `Access`: sconto di default del `20%` rispetto a `Platea`, ma configurabile esattamente come `Vip`.

---

## 2. Contesto attuale

Oggi il pricing è strutturato così:

- `Show` salva solo `PrezzoBase` e `SupplementoSala`;
- `SalaPosto` salva `Settore`, `Fila`, `Numero`, `PosX`, `PosY`, `IsWheelchair`, ma non una categoria prezzo esplicita;
- `SeatMapDTO`, `CheckoutService`, `PagamentoService` e `BigliettoService` assumono un unico prezzo unitario per tutti i posti dello stesso show;
- il frontend `acquista.js` espone all'utente un solo `Prezzo: X/posto`, non un listino differenziato per categoria;
- i marker `PLATEA-*`, `GALLERIA-*`, `VIP` e `ACCESS-*` sono oggi convenzioni di naming usate per layout e visualizzazione, non un contratto di dominio affidabile per il pricing.

Nel codice attuale i punti più rilevanti sono:

- `backend/FilmAPI/Model/Show.cs`
- `backend/FilmAPI/Model/SalaPosto.cs`
- `backend/FilmAPI/Model/ShowPostoStato.cs`
- `backend/FilmAPI/Services/SeatHoldService.cs`
- `backend/FilmAPI/Services/CheckoutService.cs`
- `backend/FilmAPI/Services/PagamentoService.cs`
- `backend/FilmAPI/Services/BigliettoService.cs`
- `frontend/CineBase.Web/wwwroot/js/pages/acquista.js`
- `frontend/CineBase.Web/wwwroot/js/pages/shows.js`
- `backend/scripts/FilmApiSeeder/Program.cs`

Il risultato è che il sistema non può:

- differenziare il prezzo reale di due posti dello stesso show;
- rappresentare in modo robusto `Vip` e `Access` senza euristiche basate su stringhe;
- congelare in modo affidabile il prezzo di un posto tra hold, ordine e ticket se il listino cambia dopo la selezione.

---

## 3. Obiettivi e vincoli

Questa proposta mira a rispettare insieme i seguenti vincoli:

- usare `SeatCategory` come sorgente di verità per il pricing;
- mantenere `Settore` come informazione di layout e visualizzazione della piantina;
- mantenere `IsWheelchair` come informazione di accessibilità, separata dal pricing;
- permettere la configurazione del listino per show sia dalla CRUD admin sia dal `FilmApiSeeder`;
- salvare a database prezzi assoluti per categoria, non solo percentuali o moltiplicatori;
- lasciare il listino base separato da future campagne sconto, coupon e loyalty.

Non rientra nel perimetro di questo documento progettare il motore sconti. Il documento però esplicita alcuni guardrail per evitare che il futuro layer sconto costringa a rifare il modello prezzi base.

---

## 4. Decisione proposta

## 4.1 Introdurre `SeatCategory`

Si propone di introdurre una categoria prezzo esplicita per il posto.

```csharp
public enum SeatCategory
{
    Platea = 0,
    Galleria = 1,
    Vip = 2,
    Access = 3
}
```

Semantica proposta:

- `Platea`: posti standard di platea;
- `Galleria`: posti standard di galleria;
- `Vip`: posti premium con maggiorazione di default;
- `Access`: posti accessibili, tipicamente associati ai marker `ACCESS-*` e/o a `IsWheelchair = true`, con sconto di default ma listino configurabile per show.

## 4.2 Tenere separati layout, accessibilità e pricing

La proposta separa tre concetti che oggi sono parzialmente fusi:

- `Settore`: serve a layout, ordine visivo e naming nella piantina (`PLATEA-SX`, `GALLERIA-CENTRO`, `VIP`, `ACCESS-DX`);
- `IsWheelchair`: serve all'accessibilità e al rendering UI dei posti riservati o accessibili;
- `SeatCategory`: serve unicamente al pricing.

Con questa separazione:

- il frontend continua a poter disegnare i blocchi usando `Settore`;
- il badge o tooltip accessibilità continua a usare `IsWheelchair`;
- il prezzo non dipende più dal parsing di stringhe libere.

## 4.3 Introdurre un listino prezzi per show e categoria

Il prezzo canonico non deve più vivere solo in `Show.PrezzoBase`, ma in una nuova tabella dedicata, una riga per categoria supportata.

```csharp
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

Vincoli proposti:

- indice univoco su `(ShowId, SeatCategory)`;
- `PrezzoBase >= 0`;
- prezzi persistiti come valori assoluti a due decimali;
- a regime, ogni show deve avere una riga per ciascuna categoria supportata dal dominio, anche se in quella sala non esistono ancora posti di quella categoria.

Il fatto di salvare righe per tutte le categorie riduce i casi speciali e rende più semplice la CRUD admin, il seeder e l'eventuale evoluzione futura delle piantine.

## 4.4 Mantenere `SupplementoSala` come componente separata

Si propone di mantenere `Show.SupplementoSala` come componente separata e uniforme per tutti i posti dello show.

Formula proposta del prezzo base di un posto nella 5.3:

`PrezzoTotalePosto = ShowSeatPrice.PrezzoBase + Show.SupplementoSala`

Questa scelta:

- preserva il significato attuale del supplemento sala;
- evita di duplicare il supplemento in ogni riga del listino show;
- semplifica il rollout perché il sistema già conosce questo concetto.

Se in futuro serviranno supplementi diversi per categoria posto, quella sarà una estensione successiva e separata.

---

## 5. Modello dati proposto

## 5.1 `SalaPosto`

Si propone di estendere `SalaPosto` così:

```csharp
public class SalaPosto
{
    // campi esistenti

    [Required]
    public SeatCategory SeatCategory { get; set; } = SeatCategory.Platea;
}
```

Note:

- `Settore` non va rimosso;
- `IsWheelchair` non va rimosso;
- `SeatCategory` non sostituisce nessuno dei due, ma ne affianca la responsabilità.

## 5.2 `Show`

`Show` resta l'aggregato principale dello spettacolo, ma il pricing canonico va spostato su una collection dedicata.

```csharp
public class Show
{
    // campi esistenti

    public ICollection<ShowSeatPrice> SeatPrices { get; set; } = new List<ShowSeatPrice>();
}
```

### Scelta proposta su `Show.PrezzoBase`

Per minimizzare il rollout, si propone di **mantenere temporaneamente** `Show.PrezzoBase`, ma con ruolo transitorio:

- input legacy per generare il listino default quando il payload non invia ancora `SeatPrices`;
- valore di compatibilità per alcune viste/admin fino a migrazione completata;
- non più sorgente canonica del prezzo di acquisto.

Regola forte proposta: nessun nuovo calcolo ordine o ticket dovrà più leggere direttamente `Show.PrezzoBase` dopo la chiusura della FASE 2.3.3.

## 5.3 `ShowPostoStato` come snapshot prezzo del hold

Per evitare che un cambio listino dopo un hold alteri ordine o ticket già avviati, si propone di salvare in `ShowPostoStato` uno snapshot del prezzo del posto al momento della selezione.

```csharp
public class ShowPostoStato
{
    // campi esistenti

    public SeatCategory? SeatCategorySnapshot { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal? PrezzoBaseSnapshot { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal? SupplementoSalaSnapshot { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal? PrezzoTotaleSnapshot { get; set; }
}
```

Scelta proposta:

- nel breve periodo i campi possono essere introdotti nullable per agevolare la migrazione;
- a regime, ogni nuovo hold deve valorizzarli sempre;
- `CheckoutService` e `PagamentoService` devono leggere i totali dal snapshot, non dal listino corrente dello show.

Questa scelta consente di evitare un refactoring più ampio verso una tabella `OrdineRiga` già nella 5.3, ma mantiene comunque immutabile il prezzo di un posto tra selezione e pagamento.

## 5.4 `Biglietto`

`Biglietto` ha già i campi economici corretti per assorbire il nuovo modello base, ma si propone di aggiungere anche la categoria posto come snapshot storico.

```csharp
public class Biglietto
{
    // campi esistenti

    [Required]
    public SeatCategory SeatCategory { get; set; }
}
```

Semantica:

- `PrezzoBase`: prezzo base della categoria posto;
- `Supplemento`: supplemento sala applicato al ticket;
- `PrezzoTotale`: prezzo finale del biglietto prima di future scontistiche;
- `SeatCategory`: categoria usata al momento dell'acquisto, senza dipendere da cambi successivi della piantina.

Il ticket dovrà essere emesso copiando i valori dal snapshot del hold o dall'ordine già consolidato, non dal listino attuale dello show.

---

## 6. Regole default di pricing

Il listino di default va generato server-side con queste regole:

| Categoria | Formula default | Esempio con base 10,00 |
| --- | --- | --- |
| `Platea` | `base * 1.00` | `10,00` |
| `Galleria` | `base * 1.00` | `10,00` |
| `Vip` | `base * 1.20` | `12,00` |
| `Access` | `base * 0.80` | `8,00` |

Scelte proposte:

- le percentuali servono solo per generare i default;
- il database salva i valori assoluti finali per categoria;
- la generazione default usa rounding a due decimali e una regola deterministica lato backend;
- il frontend admin può mostrare la formula di default, ma il backend resta la sorgente di verità.

### Centralizzazione proposta

Per evitare duplicazioni tra CRUD admin e seeder, si propone una policy unica lato backend, ad esempio:

```csharp
internal static class ShowSeatPricingPolicy
{
    public static IReadOnlyList<ShowSeatPriceDraft> BuildDefaults(decimal basePrice) { ... }
}
```

Il `FilmApiSeeder` deve usare la stessa policy o un helper condiviso equivalente.

---

## 7. Backfill e migrazione dei dati esistenti

## 7.1 Backfill `SeatCategory` sui posti esistenti

Regola proposta per il backfill iniziale di `SalaPosto.SeatCategory`:

1. se `IsWheelchair == true`, assegnare `Access`;
2. altrimenti, se `Settore` inizia con `ACCESS`, assegnare `Access`;
3. altrimenti, se `Settore` inizia con `VIP`, assegnare `Vip`;
4. altrimenti, se `Settore` inizia con `GALLERIA`, assegnare `Galleria`;
5. altrimenti assegnare `Platea`.

Guardrail raccomandato:

- durante il rollout, loggare i `Settore` non standard trovati in DB per revisione operativa;
- dopo la migrazione, l'editor sale deve permettere di impostare `SeatCategory` esplicitamente, senza dipendere solo dal nome del settore.

## 7.2 Backfill del listino show

Per ogni show esistente:

- leggere `Show.PrezzoBase` come base standard legacy;
- creare quattro righe `ShowSeatPrice` con i default `Platea`, `Galleria`, `Vip`, `Access`;
- lasciare `Show.SupplementoSala` invariato come componente separato.

## 7.3 Transizione operativa

Durante il rollout:

- `Show.PrezzoBase` può restare valorizzato per compatibilità;
- il prezzo canonico per checkout e ticketing passa però a `ShowSeatPrice`;
- i consumatori frontend che mostrano ancora un prezzo unico devono migrare verso `PrezzoMinimo`/`PrezzoMassimo` oppure verso il prezzo del singolo posto.

---

## 8. Contratti API e DTO proposti

## 8.1 DTO show admin

Si propone di introdurre un DTO dedicato al listino.

```csharp
public class ShowSeatPriceDTO
{
    public string SeatCategory { get; set; } = string.Empty;
    public decimal PrezzoBase { get; set; }
}
```

E di estendere i DTO show così:

```csharp
public class ShowCreateDTO
{
    public int CinemaId { get; set; }
    public int SalaId { get; set; }
    public int FilmId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public int? DurataMinutiSnapshot { get; set; }
    public decimal? PrezzoBase { get; set; } // shorthand legacy per generare i default
    public List<ShowSeatPriceDTO>? SeatPrices { get; set; }
}

public class ShowUpdateDTO
{
    public int? CinemaId { get; set; }
    public int? SalaId { get; set; }
    public int? FilmId { get; set; }
    public DateTime? StartAtUtc { get; set; }
    public int? DurataMinutiSnapshot { get; set; }
    public decimal? PrezzoBase { get; set; } // solo transitorio
    public List<ShowSeatPriceDTO>? SeatPrices { get; set; }
}

public class ShowDTO
{
    // campi esistenti
    public decimal PrezzoMinimo { get; set; }
    public decimal PrezzoMassimo { get; set; }
    public List<ShowSeatPriceDTO> SeatPrices { get; set; } = new();
}
```

Precedenza proposta server-side:

- se `SeatPrices` è assente, il backend genera il listino default da `PrezzoBase`;
- se `SeatPrices` è presente, il backend lo valida e lo salva come sorgente canonica;
- `PrezzoBase` resta campo di transizione e va progressivamente rimosso dalle UI che non ne hanno più bisogno.

## 8.2 DTO seat map

Proposta di estensione:

```csharp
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

public class SeatMapDTO
{
    public int ShowId { get; set; }
    public decimal PrezzoMinimo { get; set; }
    public decimal PrezzoMassimo { get; set; }
    public List<SeatInfoDTO> Posti { get; set; } = new();
}
```

Questo permette al frontend di:

- mostrare `Prezzi da X a Y` nel box show;
- visualizzare il prezzo reale del posto in riepilogo;
- evitare la variabile globale `unitPrice` uguale per tutti i posti.

## 8.3 DTO programmazione e scheda film

Poiché oggi alcune superfici pubbliche espongono ancora `PrezzoBase` e `SupplementoSala` a livello show, si propone di migrare gradualmente verso:

- `PrezzoMinimo`
- `PrezzoMassimo`

nei DTO pubblici di discovery dove il posto non è ancora stato scelto.

Questo evita di comunicare un prezzo unico fuorviante quando lo show ha più categorie posto.

## 8.4 DTO ordine e biglietti

Estensioni minime raccomandate:

- `OrdineTicketSummaryDTO`: aggiungere `SeatCategory`;
- `BigliettoSummaryDTO` e `BigliettoDetailDTO`: aggiungere `SeatCategory`;
- mantenere `PrezzoBase`, `Supplemento` e `PrezzoTotale` come breakdown minimo già utile anche per il futuro.

Esempio sintetico:

```csharp
public class OrdineTicketSummaryDTO
{
    public int Id { get; set; }
    public int SalaPostoId { get; set; }
    public string SeatCategory { get; set; } = string.Empty;
    public decimal PrezzoTotale { get; set; }
    // altri campi esistenti
}

public class BigliettoDetailDTO : BigliettoSummaryDTO
{
    public decimal PrezzoBase { get; set; }
    public decimal Supplemento { get; set; }
    // altri campi esistenti
}
```

---

## 9. Impatti applicativi previsti

## 9.1 Editor sale

L'editor sale deve smettere di usare solo il testo `Settore` per rappresentare il pricing.

Proposta:

- aggiungere un selettore `SeatCategory` separato dal campo testo `Settore`;
- mantenere un'autocompilazione iniziale della categoria partendo dal prefisso del settore solo come comodità;
- salvare sempre la categoria esplicita nel payload `SalaPostoDTO`.

## 9.2 CRUD admin show

`shows.html` e `shows.js` devono esporre una sezione listino con le quattro categorie:

- `Platea`
- `Galleria`
- `Vip`
- `Access`

La UI può precompilare i default partendo da un base price, ma il payload inviato al backend deve sempre poter trasportare i valori assoluti di ciascuna categoria.

## 9.3 Frontend acquisto

`acquista.js` deve essere riallineato per:

- mostrare il prezzo del singolo posto selezionato;
- sommare prezzi eterogenei nello stesso ordine;
- sostituire `Prezzo: X/posto` con una semantica più corretta, ad esempio `Prezzi: da X a Y` oppure `Prezzo del posto selezionato`.

## 9.4 Backend checkout e ticketing

`SeatHoldService`, `CheckoutService`, `PagamentoService` e `BigliettoService` devono:

- leggere il listino show per categoria;
- calcolare il prezzo del posto in base a `SeatCategory`;
- salvare snapshot su hold;
- creare ordine e ticket a partire dai valori snapshotizzati.

---

## 10. Seeder e rigenerazione programmazione

Il `FilmApiSeeder` deve essere allineato alla stessa policy della CRUD admin.

Scelte proposte:

- `DEFAULT_TICKET_PRICE` continua a rappresentare il prezzo base standard usato per generare i default;
- il seeder crea per ogni show le righe `ShowSeatPrice` per tutte le categorie;
- il seeder smette di trattare `VIP` e `ACCESS` come semplici convenzioni testuali di layout e li riflette anche nel modello categoria prezzo;
- eventuali override futuri del seeder devono comunque produrre prezzi assoluti, non solo moltiplicatori calcolati al volo.

---

## 11. Validazioni e guardrail operativi

Validazioni server-side raccomandate:

- nessun duplicato di `SeatCategory` nello stesso show;
- nessuna categoria mancante nel listino a regime;
- nessun prezzo negativo;
- massimo due decimali;
- snapshot hold sempre valorizzato per i nuovi hold dopo la migrazione.

Guardrail operativi raccomandati:

- se il listino di uno show cambia mentre esistono hold attivi, il nuovo listino deve valere solo per i nuovi hold;
- i hold già esistenti mantengono il loro snapshot prezzo fino a scadenza o pagamento;
- modificare `SeatCategory` dei posti in una sala con show futuri e ordini o hold attivi dovrebbe essere almeno segnalato, idealmente bloccato o protetto da conferma forte, perché il modello attuale riusa la stessa piantina di sala su più show.

Quest'ultimo punto è importante: la proposta rende robusto il prezzo nel tempo tramite snapshot, ma non risolve da sola l'immutabilità completa della piantina per singolo show. Quello richiederebbe un livello ulteriore di snapshot layout show-specific, che viene esplicitamente lasciato fuori dal perimetro 5.3.

---

## 12. Compatibilità con future scontistiche

Per non ostacolare campagne globali, coupon e punti fedeltà, il principio guida è questo:

- `ShowSeatPrice.PrezzoBase` rappresenta il listino base per categoria posto;
- `Show.SupplementoSala` resta un'altra componente base del prezzo;
- gli sconti futuri non dovranno mai riscrivere o sovraccaricare `ShowSeatPrice`;
- gli sconti futuri dovranno aggiungere un layer separato sul prezzo dell'ordine o del ticket.

Con questa impostazione:

- la promo del mercoledì potrà applicare una riduzione percentuale sopra il totale base seat-based;
- un coupon potrà ridurre il prezzo finale senza cambiare il listino dello show;
- il sistema loyalty potrà usare il listino base come riferimento economico stabile.

Questa proposta non introduce ancora campi come `TotaleSconti`, `PrezzoNetto`, `CouponCode` o `CampaignId`, ma evita che il modello base li renda impossibili o poco puliti.

---

## 13. Alternative scartate

## 13.1 Continuare a inferire il prezzo da `Settore`

Scartata perché:

- `Settore` è testo libero;
- l'editor sale oggi non impone un vocabolario chiuso;
- il pricing diverrebbe fragile rispetto a typo, varianti maiuscole o naming non standard.

## 13.2 Salvare solo moltiplicatori o percentuali

Scartata come modello canonico perché:

- complica la leggibilità amministrativa del listino;
- rende più difficile congelare il prezzo reale usato in fase di acquisto;
- non aggiunge vero valore rispetto al salvataggio di prezzi assoluti già calcolati.

Le percentuali restano utili solo per generare i default.

## 13.3 Introdurre subito una tabella `OrdineRiga`

Non esclusa in assoluto, ma non raccomandata per la 5.3 come primo passo, perché:

- aumenterebbe il refactoring del dominio checkout oltre il minimo necessario;
- il sistema può già ottenere un livello di coerenza sufficiente usando snapshot su `ShowPostoStato` e copiando i valori su `Biglietto`.

---

## 14. Raccomandazione finale

La proposta raccomandata per la FASE 2.3.x è:

1. introdurre `SeatCategory` su `SalaPosto`;
2. introdurre `ShowSeatPrice` come listino canonico per show e categoria;
3. mantenere `Settore` e `IsWheelchair` separati dal pricing;
4. generare default server-side: `Platea = base`, `Galleria = base`, `Vip = +20%`, `Access = -20%`;
5. usare snapshot prezzo su `ShowPostoStato` per congelare il prezzo dal hold in poi;
6. salvare anche `SeatCategory` su `Biglietto` come snapshot storico;
7. mantenere `Show.PrezzoBase` solo come compatibilità transitoria, non come sorgente di verità;
8. migrare i contratti frontend e backend verso `PrezzoMinimo`, `PrezzoMassimo` e prezzo del singolo posto;
9. tenere il listino base separato dal futuro layer sconti.

Questa è la soluzione più robusta che resta compatibile con l'architettura attuale e limita il rework immediato, pur preparando correttamente il sistema alle evoluzioni future di pricing e promozioni.
