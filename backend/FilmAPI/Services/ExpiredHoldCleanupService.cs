using FilmAPI.Data;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class ExpiredHoldCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredHoldCleanupService> _logger;
    private readonly TimeSpan _cleanupInterval;
    private readonly TimeSpan _pendingOrderMaxAge;

    public ExpiredHoldCleanupService(IServiceScopeFactory scopeFactory, ILogger<ExpiredHoldCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var cleanupIntervalMinutes = int.Parse(Environment.GetEnvironmentVariable("HOLD_CLEANUP_INTERVAL_MINUTES") ?? "5");
        _cleanupInterval = TimeSpan.FromMinutes(Math.Max(1, cleanupIntervalMinutes));

        var pendingMaxAgeMinutes = int.Parse(Environment.GetEnvironmentVariable("PENDING_ORDER_MAX_AGE_MINUTES") ?? "30");
        _pendingOrderMaxAge = TimeSpan.FromMinutes(Math.Max(5, pendingMaxAgeMinutes));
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
        var creditoService = scope.ServiceProvider.GetRequiredService<ICreditoService>();
        var now = DateTime.UtcNow;

        var toDelete = await db.ShowPostiStato
            .Where(sps => sps.Stato == ShowPostoState.Hold && sps.ScadeAtUtc <= now)
            .ToListAsync(cancellationToken);

        if (toDelete.Count > 0)
        {
            db.ShowPostiStato.RemoveRange(toDelete);
            await db.SaveChangesAsync(cancellationToken);
        }

        var expiredHostedOrders = await db.Ordini
            .Where(o => o.Stato == OrdineState.CheckoutInProgress && o.CheckoutExpiresAtUtc != null && o.CheckoutExpiresAtUtc <= now)
            .ToListAsync(cancellationToken);

        if (expiredHostedOrders.Count > 0)
        {
            var expiredOrderIds = expiredHostedOrders.Select(o => o.Id).ToList();
            var hostedSeats = await db.ShowPostiStato
                .Where(sps => sps.OrdineId != null && expiredOrderIds.Contains(sps.OrdineId.Value))
                .ToListAsync(cancellationToken);

            if (hostedSeats.Count > 0)
            {
                db.ShowPostiStato.RemoveRange(hostedSeats);
            }

            foreach (var ordine in expiredHostedOrders)
            {
                ordine.Stato = OrdineState.Expired;
                ordine.LastPaymentError ??= "Checkout scaduto.";

                if (ordine.CreditoRiservato > 0)
                {
                    await creditoService.ReleaseReservedOrderCreditAsync(
                        ordine.UserId,
                        ordine.Id,
                        $"Rilascio credito riservato ordine {ordine.CodiceOrdine} da cleanup automatico");
                    ordine.CreditoRiservato = 0m;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("Pulizia hold scaduti completata. Rimossi: {Count}", toDelete.Count);

        var orphanedPending = await db.Ordini
            .Where(o => o.Stato == OrdineState.Pending
                && o.CreatedAtUtc <= now.Subtract(_pendingOrderMaxAge)
                && string.IsNullOrEmpty(o.StripeCheckoutSessionId))
            .ToListAsync(cancellationToken);

        if (orphanedPending.Count > 0)
        {
            var orphanedOrderIds = orphanedPending.Select(o => o.Id).ToList();
            var orphanedSeats = await db.ShowPostiStato
                .Where(sps => sps.OrdineId != null && orphanedOrderIds.Contains(sps.OrdineId.Value))
                .ToListAsync(cancellationToken);

            if (orphanedSeats.Count > 0)
                db.ShowPostiStato.RemoveRange(orphanedSeats);

            foreach (var ordine in orphanedPending)
            {
                ordine.Stato = OrdineState.Cancelled;
                ordine.LastPaymentError ??= "Ordine pending scaduto (checkout mai iniziato).";

                if (ordine.CreditoRiservato > 0)
                {
                    await creditoService.ReleaseReservedOrderCreditAsync(
                        ordine.UserId,
                        ordine.Id,
                        $"Rilascio credito ordine pending {ordine.CodiceOrdine} da cleanup automatico");
                    ordine.CreditoRiservato = 0m;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Pulizia ordini pending orfani completata. Cancellati: {Count}", orphanedPending.Count);
        }
    }
}
