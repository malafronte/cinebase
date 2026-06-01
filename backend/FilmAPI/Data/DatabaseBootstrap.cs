using Microsoft.EntityFrameworkCore;
using FilmAPI.Services;

namespace FilmAPI.Data;

internal static class DatabaseBootstrap
{
    public static async Task BootstrapAsync(
        IServiceProvider services,
        BackendStartupOptions startupOptions,
        BackendBootstrapState bootstrapState,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (startupOptions.SkipStartupBootstrap)
        {
            logger.LogInformation("Bootstrap backend saltato da APP_SKIP_STARTUP_BOOTSTRAP.");
            bootstrapState.MarkReady();
            return;
        }

        for (var attempt = 1; attempt <= startupOptions.MaxRetries; attempt++)
        {
            try
            {
                using var scope = services.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

                if (IsSqliteProvider(dbContext))
                {
                    await dbContext.Database.EnsureCreatedAsync(cancellationToken);
                }
                else
                {
                    await dbContext.Database.MigrateAsync(cancellationToken);
                }

                var seeder = new DataSeeder(dbContext);
                await seeder.SeedAsync();

                bootstrapState.MarkReady();
                logger.LogInformation("Bootstrap backend completato: migrazioni e seed iniziale eseguiti.");
                return;
            }
            catch (Exception ex) when (attempt < startupOptions.MaxRetries)
            {
                logger.LogWarning(
                    ex,
                    "Bootstrap backend fallito al tentativo {Attempt}/{MaxRetries}. Nuovo tentativo tra {DelaySeconds} secondi.",
                    attempt,
                    startupOptions.MaxRetries,
                    startupOptions.RetryDelay.TotalSeconds);

                await Task.Delay(startupOptions.RetryDelay, cancellationToken);
            }
        }

        using (var scope = services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

            if (IsSqliteProvider(dbContext))
            {
                await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            }
            else
            {
                await dbContext.Database.MigrateAsync(cancellationToken);
            }

            var seeder = new DataSeeder(dbContext);
            await seeder.SeedAsync();
        }

        bootstrapState.MarkReady();
    }

    public static bool HasConfiguredValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return !trimmed.StartsWith("<", StringComparison.Ordinal) || !trimmed.EndsWith(">", StringComparison.Ordinal);
    }

    private static bool IsSqliteProvider(FilmDbContext dbContext)
    {
        return string.Equals(
            dbContext.Database.ProviderName,
            "Microsoft.EntityFrameworkCore.Sqlite",
            StringComparison.OrdinalIgnoreCase);
    }
}
