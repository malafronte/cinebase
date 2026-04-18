namespace FilmAPI.DTO;

public class OrdineTicketSummaryDTO
{
    public int Id { get; set; }
    public int SalaPostoId { get; set; }
    public string CodiceBiglietto { get; set; } = string.Empty;
    public string Settore { get; set; } = string.Empty;
    public int Fila { get; set; }
    public int Numero { get; set; }
    public decimal PrezzoTotale { get; set; }
    public string Stato { get; set; } = string.Empty;
}

public class BigliettoSummaryDTO
{
    public int Id { get; set; }
    public int OrdineId { get; set; }
    public int ShowId { get; set; }
    public string CodiceBiglietto { get; set; } = string.Empty;
    public string FilmTitolo { get; set; } = string.Empty;
    public string CinemaNome { get; set; } = string.Empty;
    public string SalaNome { get; set; } = string.Empty;
    public DateTime StartAtUtc { get; set; }
    public string Settore { get; set; } = string.Empty;
    public int Fila { get; set; }
    public int Numero { get; set; }
    public decimal PrezzoTotale { get; set; }
    public string Stato { get; set; } = string.Empty;
}

public class BigliettoDetailDTO : BigliettoSummaryDTO
{
    public string BarcodeValue { get; set; } = string.Empty;
    public decimal PrezzoBase { get; set; }
    public decimal Supplemento { get; set; }
}
