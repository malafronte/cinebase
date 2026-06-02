using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.EntityFrameworkCore;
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
            bool? includeHidden,
            IShowService service,
            ICinemaAccessService accessService,
            HttpContext context) =>
        {
            var includeCancellationMetadata = CanSeeCancellationMetadata(context);
            var (includeUnpublished, allowedCinemaIds, authResult) = await ResolveHiddenAccessAsync(context, accessService, cinemaId, includeHidden == true);
            if (authResult is not null)
            {
                return authResult;
            }

            if (!page.HasValue && !pageSize.HasValue && !cinemaId.HasValue && !salaId.HasValue && !filmId.HasValue && !dateFrom.HasValue && !dateTo.HasValue)
            {
                return Results.Ok(await service.GetAllAsync(includeCancellationMetadata, includeUnpublished, allowedCinemaIds));
            }

            var result = await service.GetPagedAsync(
                page ?? 1,
                pageSize ?? 10,
                cinemaId,
                salaId,
                filmId,
                dateFrom,
                dateTo,
                includeCancellationMetadata,
                includeUnpublished,
                allowedCinemaIds);
            return Results.Ok(result);
        }).AllowAnonymous();

        group.MapGet("/occupancy", async (
            int salaId,
            DateTime from,
            DateTime to,
            IShowService service,
            FilmAPI.Data.FilmDbContext db,
            ICinemaAccessService accessService,
            HttpContext context) =>
        {
            try
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId is null || role is null)
                {
                    return Results.Unauthorized();
                }

                int? salaCinemaId = await db.Sale
                    .Where(s => s.Id == salaId)
                    .Select(s => (int?)s.CinemaId)
                    .FirstOrDefaultAsync();

                if (!salaCinemaId.HasValue)
                {
                    return Results.BadRequest("Sala non trovata.");
                }

                if (role == UserRole.CinemaStaff)
                {
                    await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, salaCinemaId.Value);
                }

                return Results.Ok(await service.GetOccupancyAsync(salaId, from, to));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(statusCode: 403, detail: ex.Message);
            }
        }).RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        group.MapGet("/{id}", async (int id, bool? includeHidden, IShowService service, ICinemaAccessService accessService, HttpContext context) =>
        {
            var includeCancellationMetadata = CanSeeCancellationMetadata(context);

            if (includeHidden == true)
            {
                var userId = GetUserId(context);
                var role = GetUserRole(context);
                if (userId is null || role is null)
                {
                    return Results.Unauthorized();
                }

                if (!CanAccessHiddenShows(role.Value))
                {
                    return Results.Problem(statusCode: 403, detail: "Non sei autorizzato a visualizzare show non pubblici.");
                }

                var hiddenShow = await service.GetByIdAsync(id, includeCancellationMetadata, includeUnpublished: true);
                if (hiddenShow is null)
                {
                    return Results.NotFound();
                }

                if (role == UserRole.CinemaStaff)
                {
                    await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, hiddenShow.CinemaId);
                }

                return Results.Ok(hiddenShow);
            }

            var result = await service.GetByIdAsync(id, includeCancellationMetadata);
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
                    var existingShow = await service.GetByIdAsync(id, includeUnpublished: true);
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
                    var existingShow = await service.GetByIdAsync(id, includeUnpublished: true);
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

    private static bool CanAccessHiddenShows(UserRole role)
    {
        return role == UserRole.Admin || role == UserRole.PowerUser || role == UserRole.CinemaStaff;
    }

    private static async Task<(bool IncludeUnpublished, IReadOnlyCollection<int>? AllowedCinemaIds, IResult? AuthResult)> ResolveHiddenAccessAsync(
        HttpContext context,
        ICinemaAccessService accessService,
        int? cinemaId,
        bool includeHidden)
    {
        if (!includeHidden)
        {
            return (false, null, null);
        }

        var userId = GetUserId(context);
        var role = GetUserRole(context);
        if (userId is null || role is null)
        {
            return (false, null, Results.Unauthorized());
        }

        if (!CanAccessHiddenShows(role.Value))
        {
            return (false, null, Results.Problem(statusCode: 403, detail: "Non sei autorizzato a visualizzare show non pubblici."));
        }

        if (role == UserRole.CinemaStaff)
        {
            if (cinemaId.HasValue)
            {
                await accessService.EnsureCanManageShowsAsync(userId.Value, role.Value, cinemaId.Value);
                return (true, new[] { cinemaId.Value }, null);
            }

            var allowedCinemaIds = (await accessService.GetOperationalCinemasAsync(userId.Value, role.Value))
                .Where(c => c.CanManageShows)
                .Select(c => c.CinemaId)
                .ToList();

            return (true, allowedCinemaIds, null);
        }

        return (true, null, null);
    }
}
