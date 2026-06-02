namespace FilmAPI.Services;

public class CatalogLifecycleHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CatalogLifecycleHostedService> _logger;
    private readonly TimeSpan _interval;

    public CatalogLifecycleHostedService(IServiceScopeFactory scopeFactory, ILogger<CatalogLifecycleHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var configuredMinutes = int.Parse(Environment.GetEnvironmentVariable("CATALOG_LIFECYCLE_INTERVAL_MINUTES") ?? "15");
        _interval = TimeSpan.FromMinutes(Math.Max(1, configuredMinutes));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Errore durante il lifecycle automatico del catalogo film");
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

    private async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var lifecycleService = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
        await lifecycleService.PromoteReleasedFilmsAsync(cancellationToken);
        await lifecycleService.PublishScheduledShowsAsync(cancellationToken);
    }
}
