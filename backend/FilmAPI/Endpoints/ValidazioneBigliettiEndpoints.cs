using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using System.Security.Claims;

namespace FilmAPI.Endpoints;

public static class ValidazioneBigliettiEndpoints
{
    public static void MapValidazioneBigliettiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var validationGroup = endpoints.MapGroup("/admin/tickets/validate")
            .RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        validationGroup.MapGet("/{code}", async (string code, int? cinemaId, HttpContext context, IValidazioneBigliettoService service, ICinemaAccessService accessService) =>
        {
            try
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId == null || role == null)
                    return Results.Unauthorized();

                if (role == UserRole.CinemaStaff)
                {
                    if (cinemaId == null)
                        return Results.BadRequest("Il parametro cinemaId è obbligatorio per CinemaStaff.");

                    await accessService.EnsureCanValidateTicketsAsync(userId.Value, role.Value, cinemaId.Value);
                }

                var result = await service.GetTicketByCodeAsync(code);

                if (result is null)
                    return Results.NotFound();

                if (role == UserRole.CinemaStaff && result.CinemaId != cinemaId)
                    return Results.NotFound();

                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        });

        validationGroup.MapPost(string.Empty, async (
            TicketValidationRequestDTO dto,
            ClaimsPrincipal user,
            HttpContext context,
            IValidazioneBigliettoService service,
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
                    if (dto.CinemaId <= 0)
                        return Results.BadRequest("Il campo CinemaId è obbligatorio per CinemaStaff.");

                    await accessService.EnsureCanValidateTicketsAsync(operatorUserId.Value, role.Value, dto.CinemaId);
                }

                var result = await service.ValidateAsync(operatorUserId.Value, dto);

                if (role == UserRole.CinemaStaff && result.Ticket.CinemaId != dto.CinemaId)
                    return Results.Problem(statusCode: 403, detail: "Non sei autorizzato a validare biglietti di questo cinema.");

                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(ex.Message);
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
