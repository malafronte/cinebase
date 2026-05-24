using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using System.Security.Claims;

namespace FilmAPI.Endpoints;

public static class ShowsEndpoints
{
    public static void MapShowsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/shows");

        group.MapGet("", async (
            int? page,
            int? pageSize,
            int? cinemaId,
            int? salaId,
            int? filmId,
            DateTime? dateFrom,
            DateTime? dateTo,
            IShowService service,
            HttpContext context) =>
        {
            var includeCancellationMetadata = CanSeeCancellationMetadata(context);
            if (!page.HasValue && !pageSize.HasValue && !cinemaId.HasValue && !salaId.HasValue && !filmId.HasValue && !dateFrom.HasValue && !dateTo.HasValue)
            {
                return Results.Ok(await service.GetAllAsync(includeCancellationMetadata));
            }

            var result = await service.GetPagedAsync(
                page ?? 1,
                pageSize ?? 10,
                cinemaId,
                salaId,
                filmId,
                dateFrom,
                dateTo,
                includeCancellationMetadata);
            return Results.Ok(result);
        }).AllowAnonymous();

        group.MapGet("/occupancy", async (
            int salaId,
            DateTime from,
            DateTime to,
            IShowService service) =>
        {
            try
            {
                return Results.Ok(await service.GetOccupancyAsync(salaId, from, to));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).AllowAnonymous();

        group.MapGet("/{id}", async (int id, IShowService service, HttpContext context) =>
        {
            var result = await service.GetByIdAsync(id, CanSeeCancellationMetadata(context));
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).AllowAnonymous();

        group.MapPost("", async (ShowCreateDTO dto, HttpContext context, IShowService service, ICinemaAccessService accessService) =>
        {
            try
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId != null && role != null)
                {
                    await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, dto.CinemaId);
                }

                var result = await service.CreateAsync(dto);
                return Results.Created(EndpointRouteLocation.BuildCreatedLocation(context, $"/shows/{result.Id}"), result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("sala non è attiva"))
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("film non è più in cartellone"))
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        }).RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        group.MapPost("/batch", async (BatchShowPlanRequestDTO request, HttpContext context, IShowService service, ICinemaAccessService accessService) =>
        {
            try
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId != null && role != null)
                {
                    await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, request.CinemaId);
                }

                var result = await service.PlanShowsAsync(request);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        }).RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        group.MapPut("/{id}", async (int id, ShowUpdateDTO dto, HttpContext context, IShowService service, ICinemaAccessService accessService) =>
        {
            try
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId != null && role != null && role != UserRole.Admin && role != UserRole.PowerUser)
                {
                    var existingShow = await service.GetByIdAsync(id);
                    if (existingShow is not null)
                    {
                        await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, existingShow.CinemaId);
                        if (dto.CinemaId.HasValue && dto.CinemaId.Value != existingShow.CinemaId)
                        {
                            await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, dto.CinemaId.Value);
                        }
                    }
                }

                var result = await service.UpdateAsync(id, dto);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("sala non è attiva"))
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("film non è più in cartellone"))
            {
                return Results.BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        }).RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        group.MapDelete("/{id}", async (int id, HttpContext context, IShowService service, ICinemaAccessService accessService) =>
        {
            try
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId != null && role != null && role != UserRole.Admin && role != UserRole.PowerUser)
                {
                    var existingShow = await service.GetByIdAsync(id);
                    if (existingShow is not null)
                    {
                        await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, existingShow.CinemaId);
                    }
                }

                var result = await service.DeleteAsync(id);
                return result ? Results.NoContent() : Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        }).RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");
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

    private static bool CanSeeCancellationMetadata(HttpContext context)
    {
        var role = GetUserRole(context);
        return role == UserRole.Admin || role == UserRole.PowerUser;
    }
}
