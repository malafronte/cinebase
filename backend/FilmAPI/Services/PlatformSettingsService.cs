using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IPlatformSettingsService
{
    Task<PlatformSettings> GetAsync();
    Task<PlatformSettings> UpdateAsync(PlatformSettings updated);
}

public class PlatformSettingsService : IPlatformSettingsService
{
    private readonly FilmAPI.Data.FilmDbContext _context;

    public PlatformSettingsService(FilmAPI.Data.FilmDbContext context)
    {
        _context = context;
    }

    public async Task<PlatformSettings> GetAsync()
    {
        var settings = await _context.PlatformSettings.FindAsync(1);
        if (settings is not null)
            return settings;

        settings = new PlatformSettings { Id = 1 };
        _context.PlatformSettings.Add(settings);
        await _context.SaveChangesAsync();
        return settings;
    }

    public async Task<PlatformSettings> UpdateAsync(PlatformSettings updated)
    {
        var settings = await GetAsync();

        settings.DefaultBaseTicketPrice = updated.DefaultBaseTicketPrice;
        settings.DefaultBufferMinutes = updated.DefaultBufferMinutes;
        settings.VipSurchargePercent = updated.VipSurchargePercent;
        settings.AccessDiscountPercent = updated.AccessDiscountPercent;
        settings.ShowPurchaseLockMinutes = updated.ShowPurchaseLockMinutes;
        settings.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return settings;
    }
}
