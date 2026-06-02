using FilmAPI.Model;
using System.Text.Json.Serialization;

namespace FilmAPI.DTO;

public class ShowSeatPriceDTO
{
    public string SeatCategory { get; set; } = string.Empty;
    public decimal PrezzoBase { get; set; }
}

public class ShowDTO
{
    public int Id { get; set; }
    public int CinemaId { get; set; }
    public int SalaId { get; set; }
    public int FilmId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public int DurataMinutiSnapshot { get; set; }
    public decimal PrezzoBase { get; set; }
    public decimal SupplementoSala { get; set; }
    public decimal PrezzoMinimo { get; set; }
    public decimal PrezzoMassimo { get; set; }
    public List<ShowSeatPriceDTO> SeatPrices { get; set; } = new();
    public string? FilmTitolo { get; set; }
    public string? CinemaNome { get; set; }
    public string? SalaNome { get; set; }
    public TipoSala? SalaTipo { get; set; }
    public bool SalaIsAttiva { get; set; } = true;
    public string State { get; set; } = "Scheduled";
    public bool IsPublished { get; set; } = true;
    public DateTime? PublishAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancellationReason { get; set; }
    public string? CancellationPublicMessage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CancellationId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ManualReviewCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RefundsPendingCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RefundsFailedCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EmailsFailedCount { get; set; }
}

public class ShowPagedResultDTO
{
    public List<ShowDTO> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}

public class ShowCreateDTO
{
    public int CinemaId { get; set; }
    public int SalaId { get; set; }
    public int FilmId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public int? DurataMinutiSnapshot { get; set; }
    public decimal? PrezzoBase { get; set; }
    public bool? IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public List<ShowSeatPriceDTO>? SeatPrices { get; set; }
}

public class ShowUpdateDTO
{
    public int? CinemaId { get; set; }
    public int? SalaId { get; set; }
    public int? FilmId { get; set; }
    public DateTime? StartAtUtc { get; set; }
    public int? DurataMinutiSnapshot { get; set; }
    public decimal? PrezzoBase { get; set; }
    public bool? IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public List<ShowSeatPriceDTO>? SeatPrices { get; set; }
}

public class OccupiedSlotDTO
{
    public int ShowId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public string FilmTitolo { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
}

public class ShowOccupancyDTO
{
    public int SalaId { get; set; }
    public List<OccupiedSlotDTO> OccupiedSlots { get; set; } = new();
}

public class BatchShowEntryDTO
{
    public int SalaId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public decimal? PrezzoBase { get; set; }
    public List<ShowSeatPriceDTO>? SeatPrices { get; set; }
}

public class BatchShowPlanRequestDTO
{
    public int FilmId { get; set; }
    public int CinemaId { get; set; }
    public bool? IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public List<BatchShowEntryDTO> Entries { get; set; } = new();
}

public class BatchShowPlanResultDTO
{
    public List<ShowDTO> Created { get; set; } = new();
    public List<BatchShowConflictDTO> Conflicts { get; set; } = new();
}

public class BatchShowConflictDTO
{
    public BatchShowEntryDTO Entry { get; set; } = null!;
    public string Reason { get; set; } = string.Empty;
}
