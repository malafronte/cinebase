using FilmAPI.Data;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class ExpiredHoldCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredHoldCleanupService> _logger;
    private readonly TimeSpan _cleanupInterval;

    public ExpiredHoldCleanupService(IServiceScopeFactory scopeFactory, ILogger<ExpiredHoldCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var cleanupIntervalMinutes = int.Parse(Environment.GetEnvironmentVariable("HOLD_CLEANUP_INTERVAL_MINUTES") ?? "5");
        _cleanupInterval = TimeSpan.FromMinutes(Math.Max(1, cleanupIntervalMinutes));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_cleanupInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupHoldsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Errore durante la pulizia degli hold scaduti");
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CleanupHoldsAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var now = DateTime.UtcNow;

        var toDelete = await db.ShowPostiStato
            .Where(sps => sps.Stato == ShowPostoState.Hold && sps.ScadeAtUtc <= now)
            .ToListAsync(cancellationToken);

        if (toDelete.Count == 0) return;

        db.ShowPostiStato.RemoveRange(toDelete);
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Pulizia hold scaduti completata. Rimossi: {Count}", toDelete.Count);
    }
}
