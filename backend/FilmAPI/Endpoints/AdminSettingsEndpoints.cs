using FilmAPI.Model;
using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class AdminSettingsEndpoints
{
    public static void MapAdminSettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/admin/settings");

        group.MapGet("", async (IPlatformSettingsService service) =>
        {
            var settings = await service.GetAsync();
            return Results.Ok(settings);
        }).RequireAuthorization("AdminOnly");

        group.MapPut("", async (UpdatePlatformSettingsDTO dto, IPlatformSettingsService service) =>
        {
            if (dto.DefaultBaseTicketPrice <= 0)
                return Results.BadRequest(new { error = "Il prezzo base deve essere maggiore di zero." });

            if (dto.DefaultBufferMinutes < 0 || dto.DefaultBufferMinutes > 120)
                return Results.BadRequest(new { error = "Il buffer deve essere compreso tra 0 e 120 minuti." });

            if (dto.VipSurchargePercent < 0 || dto.VipSurchargePercent > 100)
                return Results.BadRequest(new { error = "La percentuale VIP deve essere compresa tra 0 e 100." });

            if (dto.AccessDiscountPercent < 0 || dto.AccessDiscountPercent > 100)
                return Results.BadRequest(new { error = "La percentuale Access deve essere compresa tra 0 e 100." });

            if (dto.ShowPurchaseLockMinutes < 0 || dto.ShowPurchaseLockMinutes > 120)
                return Results.BadRequest(new { error = "Il blocco acquisto deve essere compreso tra 0 e 120 minuti." });

            var settings = await service.UpdateAsync(new PlatformSettings
            {
                DefaultBaseTicketPrice = dto.DefaultBaseTicketPrice,
                DefaultBufferMinutes = dto.DefaultBufferMinutes,
                VipSurchargePercent = dto.VipSurchargePercent,
                AccessDiscountPercent = dto.AccessDiscountPercent,
                ShowPurchaseLockMinutes = dto.ShowPurchaseLockMinutes
            });

            return Results.Ok(settings);
        }).RequireAuthorization("AdminOnly");
    }
}

public record UpdatePlatformSettingsDTO(
    decimal DefaultBaseTicketPrice,
    int DefaultBufferMinutes,
    decimal VipSurchargePercent,
    decimal AccessDiscountPercent,
    int ShowPurchaseLockMinutes
);
