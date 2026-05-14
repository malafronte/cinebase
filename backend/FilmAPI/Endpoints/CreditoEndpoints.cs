using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using System.Security.Claims;

namespace FilmAPI.Endpoints;

public static class CreditoEndpoints
{
    public static void MapCreditoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/credito/me", async (ClaimsPrincipal user, ICreditoService service) =>
        {
            var userId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            if (userId == 0)
                return Results.Unauthorized();

            var result = await service.GetCreditoMeAsync(userId);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).RequireAuthorization("Authenticated");

        var adminGroup = endpoints.MapGroup("/admin/credito")
            .RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        adminGroup.MapGet("/users", async (string? email, HttpContext context, ICreditoService service, ICinemaAccessService accessService) =>
        {
            var role = GetUserRole(context);
            if (role == UserRole.CinemaStaff)
            {
                if (string.IsNullOrWhiteSpace(email) || email.Trim().Length < 3)
                    return Results.BadRequest(new { error = "Per CinemaStaff è obbligatorio specificare una email di almeno 3 caratteri." });
            }

            var result = await service.SearchUsersAsync(email);
            return Results.Ok(result);
        });

        adminGroup.MapGet("/ricariche", async (string? email, int? cinemaId, HttpContext context, ICreditoService service, ICinemaAccessService accessService) =>
        {
            var userId = GetUserId(context);
            var role = GetUserRole(context);
            if (userId == null || role == null)
                return Results.Unauthorized();

            if (role == UserRole.CinemaStaff)
            {
                var authorizedCinemas = await accessService.GetOperationalCinemasAsync(userId.Value, role.Value);
                var authorizedIds = authorizedCinemas.Where(c => c.CanTopUpCredit).Select(c => c.CinemaId).ToHashSet();

                if (cinemaId.HasValue && !authorizedIds.Contains(cinemaId.Value))
                    return Results.Problem(statusCode: 403, detail: "Non sei autorizzato a vedere lo storico di questo cinema.");

                if (!cinemaId.HasValue)
                {
                    var result = await service.GetTopUpsFilteredAsync(email, authorizedIds);
                    return Results.Ok(result);
                }
            }

            var resultAll = await service.GetTopUpsAsync(email);
            if (role == UserRole.CinemaStaff && cinemaId.HasValue)
            {
                resultAll = resultAll.Where(r => r.CinemaId == cinemaId.Value).ToList();
            }
            return Results.Ok(resultAll);
        });

        adminGroup.MapPost("/ricariche", async (
            CreditoTopUpRequestDTO dto,
            HttpContext context,
            ICreditoService service,
            ICinemaAccessService accessService) =>
        {
            var operatorUserId = GetUserId(context);
            var role = GetUserRole(context);
            if (operatorUserId == null || role == null)
                return Results.Unauthorized();

            try
            {
                if (role == UserRole.CinemaStaff)
                {
                    if (dto.CinemaId == null || dto.CinemaId <= 0)
                        return Results.BadRequest(new { error = "Il campo CinemaId è obbligatorio per CinemaStaff." });

                    await accessService.EnsureCanTopUpCreditAsync(operatorUserId.Value, role.Value, dto.CinemaId.Value);
                }

                var result = await service.TopUpAsync(operatorUserId.Value, dto);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.NotFound(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        });
    }

    private static int? GetUserId(HttpContext context)
    {
        var claim = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    private static UserRole? GetUserRole(HttpContext context)
    {
        var roleStr = context.User.FindFirst("role")?.Value
            ?? context.User.FindFirst(ClaimTypes.Role)?.Value;
        return Enum.TryParse<UserRole>(roleStr, out var role) ? role : null;
    }
}
