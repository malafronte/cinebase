using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class DashboardStatsService : IDashboardStatsService
{
    private readonly FilmDbContext _context;

    public DashboardStatsService(FilmDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardRevenueSummaryDTO> GetRevenueSummaryAsync(int? cinemaId)
    {
        var nowUtc = DateTime.UtcNow;

        var settimanaCorrente = await SumPaidOrdersAsync(cinemaId, CurrentWeekStart(nowUtc), nowUtc);
        var settimanaScorsa = await SumPaidOrdersAsync(cinemaId, PreviousWeekStart(nowUtc), PreviousWeekEnd(nowUtc));
        var meseCorrente = await SumPaidOrdersAsync(cinemaId, CurrentMonthStart(nowUtc), nowUtc);
        var meseScorso = await SumPaidOrdersAsync(cinemaId, PreviousMonthStart(nowUtc), PreviousMonthEnd(nowUtc));
        var anno = await SumPaidOrdersAsync(cinemaId, CurrentYearStart(nowUtc), nowUtc);

        return new DashboardRevenueSummaryDTO(
            IncassoSettimanaCorrente: settimanaCorrente,
            IncassoSettimanaScorsa: settimanaScorsa,
            DeltaSettimanaPercent: CalcDeltaPercent(settimanaCorrente, settimanaScorsa),
            IncassoMeseCorrente: meseCorrente,
            IncassoMeseScorso: meseScorso,
            DeltaMesePercent: CalcDeltaPercent(meseCorrente, meseScorso),
            IncassoAnno: anno
        );
    }

    public async Task<List<DashboardRevenueTrendPointDTO>> GetRevenueTrendAsync(int? cinemaId, string granularity)
    {
        var nowUtc = DateTime.UtcNow;

        var paidQuery = _context.Ordini.Where(o => o.Stato == OrdineState.Paid);
        if (cinemaId.HasValue)
            paidQuery = paidQuery.Where(o => o.CinemaId == cinemaId.Value);

        if (granularity == "settimanale")
            return await GetWeeklyTrendAsync(paidQuery, nowUtc);
        else
            return await GetMonthlyTrendAsync(paidQuery, nowUtc);
    }

    public async Task<List<DashboardTopFilmDTO>> GetTopFilmsByRevenueAsync(int? cinemaId, string period)
    {
        var nowUtc = DateTime.UtcNow;
        var (startUtc, endUtc) = GetPeriodBounds(period, nowUtc);

        var query = _context.Ordini
            .Where(o => o.Stato == OrdineState.Paid)
            .Where(o => o.PaidAtUtc >= startUtc && o.PaidAtUtc <= endUtc);

        if (cinemaId.HasValue)
            query = query.Where(o => o.CinemaId == cinemaId.Value);

        var grouped = await query
            .GroupBy(o => new { o.FilmId, o.Film!.Titolo })
            .Select(g => new { g.Key.FilmId, g.Key.Titolo, Incasso = g.Sum(o => o.TotaleLordo) })
            .ToListAsync();

        return grouped
            .OrderByDescending(x => x.Incasso)
            .Take(10)
            .Select(x => new DashboardTopFilmDTO(x.FilmId, x.Titolo, x.Incasso))
            .ToList();
    }

    private async Task<decimal> SumPaidOrdersAsync(int? cinemaId, DateTime startUtc, DateTime endUtc)
    {
        var query = _context.Ordini.Where(o =>
            o.Stato == OrdineState.Paid &&
            o.PaidAtUtc >= startUtc &&
            o.PaidAtUtc <= endUtc);

        if (cinemaId.HasValue)
            query = query.Where(o => o.CinemaId == cinemaId.Value);

        return await query.SumAsync(o => (decimal?)o.TotaleLordo) ?? 0m;
    }

    private static double CalcDeltaPercent(decimal corrente, decimal precedente)
    {
        if (precedente == 0)
            return corrente > 0 ? 100.0 : 0.0;
        return (double)((corrente - precedente) / precedente) * 100.0;
    }

    private async Task<List<DashboardRevenueTrendPointDTO>> GetMonthlyTrendAsync(IQueryable<Ordine> query, DateTime nowUtc)
    {
        var yearStart = new DateTime(nowUtc.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var months = Enumerable.Range(1, nowUtc.Month - 1)
            .Select(m => (
                Start: new DateTime(nowUtc.Year, m, 1, 0, 0, 0, DateTimeKind.Utc),
                End: new DateTime(nowUtc.Year, m, DateTime.DaysInMonth(nowUtc.Year, m), 23, 59, 59, DateTimeKind.Utc),
                Label: new DateTime(nowUtc.Year, m, 1).ToString("MMM", System.Globalization.CultureInfo.InvariantCulture)
            ))
            .ToList();

        decimal cumulativo = 0;
        var result = new List<DashboardRevenueTrendPointDTO>();

        foreach (var (start, end, label) in months)
        {
            var importo = await query
                .Where(o => o.PaidAtUtc >= start && o.PaidAtUtc <= end)
                .SumAsync(o => (decimal?)o.TotaleLordo) ?? 0m;

            cumulativo = Math.Round(cumulativo + importo, 2);
            result.Add(new DashboardRevenueTrendPointDTO(label, Math.Round(importo, 2), cumulativo));
        }

        return result;
    }

    private async Task<List<DashboardRevenueTrendPointDTO>> GetWeeklyTrendAsync(IQueryable<Ordine> query, DateTime nowUtc)
    {
        var result = new List<DashboardRevenueTrendPointDTO>();
        var currentWeekStart = CurrentWeekStart(nowUtc);
        decimal cumulativo = 0;

        var weekStart = new DateTime(nowUtc.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        while (weekStart.DayOfWeek != DayOfWeek.Monday)
            weekStart = weekStart.AddDays(1);

        while (weekStart < currentWeekStart)
        {
            var weekEnd = weekStart.AddDays(6).Date.AddHours(23).AddMinutes(59).AddSeconds(59);
            if (weekEnd.Kind == DateTimeKind.Unspecified)
                weekEnd = DateTime.SpecifyKind(weekEnd, DateTimeKind.Utc);

            var importo = await query
                .Where(o => o.PaidAtUtc >= weekStart && o.PaidAtUtc <= weekEnd)
                .SumAsync(o => (decimal?)o.TotaleLordo) ?? 0m;

            var label = $"W{weekStart:dd/MM}";

            cumulativo = Math.Round(cumulativo + importo, 2);
            result.Add(new DashboardRevenueTrendPointDTO(label, Math.Round(importo, 2), cumulativo));

            weekStart = weekStart.AddDays(7);
        }

        return result;
    }

    private static (DateTime startUtc, DateTime endUtc) GetPeriodBounds(string period, DateTime nowUtc)
    {
        return period switch
        {
            "settimana" => (CurrentWeekStart(nowUtc), nowUtc),
            "anno" => (CurrentYearStart(nowUtc), nowUtc),
            _ => (CurrentMonthStart(nowUtc), nowUtc)
        };
    }

    private static DateTime CurrentWeekStart(DateTime nowUtc)
    {
        var diff = (7 + ((int)nowUtc.DayOfWeek - 1)) % 7;
        return nowUtc.Date.AddDays(-diff);
    }

    private static DateTime PreviousWeekStart(DateTime nowUtc)
    {
        return CurrentWeekStart(nowUtc).AddDays(-7);
    }

    private static DateTime PreviousWeekEnd(DateTime nowUtc)
    {
        return CurrentWeekStart(nowUtc).AddTicks(-1);
    }

    private static DateTime CurrentMonthStart(DateTime nowUtc)
    {
        return new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private static DateTime PreviousMonthStart(DateTime nowUtc)
    {
        var prev = nowUtc.AddMonths(-1);
        return new DateTime(prev.Year, prev.Month, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private static DateTime PreviousMonthEnd(DateTime nowUtc)
    {
        return CurrentMonthStart(nowUtc).AddTicks(-1);
    }

    private static DateTime CurrentYearStart(DateTime nowUtc)
    {
        return new DateTime(nowUtc.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }
}
