namespace FilmAPI.DTO;

public record DashboardRevenueSummaryDTO(
    decimal IncassoSettimanaCorrente,
    decimal IncassoSettimanaScorsa,
    double DeltaSettimanaPercent,
    decimal IncassoMeseCorrente,
    decimal IncassoMeseScorso,
    double DeltaMesePercent,
    decimal IncassoAnno
);

public record DashboardRevenueTrendPointDTO(
    string Label,
    decimal Importo,
    decimal Cumulativo
);

public record DashboardTopFilmDTO(
    int FilmId,
    string Titolo,
    decimal Incasso
);
