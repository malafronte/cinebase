using FilmAPI.Data;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class CatalogLifecycleService : ICatalogLifecycleService
{
    private readonly FilmDbContext _context;
    private readonly ILogger<CatalogLifecycleService> _logger;

    public CatalogLifecycleService(FilmDbContext context, ILogger<CatalogLifecycleService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<int> PromoteReleasedFilmsAsync(CancellationToken cancellationToken = default)
    {
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var filmsToPromote = await _context.Films
            .Where(f => f.Stato == FilmStatus.InArrivo && f.DataRilascio.HasValue && f.DataRilascio.Value <= todayUtc)
            .ToListAsync(cancellationToken);

        if (filmsToPromote.Count == 0)
        {
            return 0;
        }

        foreach (var film in filmsToPromote)
        {
            film.Stato = FilmStatus.InCartellone;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Promozione lifecycle catalogo completata. Film promossi InArrivo -> InCartellone: {Count}",
            filmsToPromote.Count);

        return filmsToPromote.Count;
    }

    public async Task<int> PublishScheduledShowsAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var showsToPublish = await _context.Shows
            .Include(s => s.Film)
            .Where(s => s.State != ShowState.Cancelled && !s.IsPublished && s.PublishAtUtc.HasValue && s.PublishAtUtc.Value <= nowUtc)
            .ToListAsync(cancellationToken);

        if (showsToPublish.Count == 0)
        {
            return 0;
        }

        foreach (var show in showsToPublish)
        {
            show.IsPublished = true;
            show.PublishAtUtc = null;

            if (show.Film?.Stato == FilmStatus.InArrivo)
            {
                show.Film.Stato = FilmStatus.InCartellone;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Pubblicazione lifecycle show completata. Show pubblicati automaticamente: {Count}",
            showsToPublish.Count);

        return showsToPublish.Count;
    }
}
