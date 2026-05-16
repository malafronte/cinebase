using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class AdminUtentiEndpoints
{
    public static void MapAdminUtentiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/admin/utenti");

        group.MapGet("", async (IUserAdminService service, int? page, int? pageSize, string? search, string? role) =>
        {
            var result = await service.GetUsersPagedAsync(
                page ?? 1,
                pageSize ?? 20,
                search,
                role);
            return Results.Ok(result);
        })
            .RequireAuthorization("AdminOnly");

        group.MapGet("/roles", async (IUserAdminService service) =>
        {
            var roles = await service.GetAssignableRolesAsync();
            return Results.Ok(roles);
        }).RequireAuthorization("AdminOnly");

        group.MapPost("/inviti", async (CreateAdminUserInviteDTO dto, HttpContext context, IUserAdminService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                var ctx = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                var result = await service.CreateInviteAsync(dto, requestingUserId.Value, ctx);
                return Results.Created(EndpointRouteLocation.BuildCreatedLocation(context, $"/admin/utenti/{result.Id}"), result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        group.MapPost("/{id}/password-setup", async (int id, HttpContext context, IUserAdminService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                var ctx = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.SendPasswordSetupAsync(id, requestingUserId.Value, ctx);
                return Results.Ok(new { message = "Link per impostare la password inviato" });
            }
            catch (InvalidOperationException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        group.MapPut("/{id}/ruolo", async (int id, UpdateRuoloDTO dto, HttpContext context, IUserAdminService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                var result = await service.UpdateUserRoleAsync(id, dto, requestingUserId.Value);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        group.MapGet("/{id}/security", async (int id, IUserAdminService service) =>
        {
            var result = await service.GetUserSecurityAsync(id);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).RequireAuthorization("AdminOnly");

        group.MapGet("/{id}/cinema-assignments", async (int id, IUserAdminService service) =>
        {
            var result = await service.GetUserCinemaAssignmentsAsync(id);
            return Results.Ok(result);
        }).RequireAuthorization("AdminOnly");

        group.MapPut("/{id}/cinema-assignments", async (int id, CinemaStaffAssignmentsUpdateDTO dto, HttpContext context, IUserAdminService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                var result = await service.UpdateUserCinemaAssignmentsAsync(id, dto, requestingUserId.Value);
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        group.MapDelete("/{id}", async (int id, HttpContext context, IAccountDeletionService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                var ctx = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.AdminDeleteUserAsync(id, requestingUserId.Value, ctx);
                return Results.Ok(new { message = "Utente cancellato con successo." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization("AdminOnly");

        group.MapPost("/{id}/export", async (int id, HttpContext context, IAccountDeletionService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                var export = await service.AdminExportUserDataAsync(id, requestingUserId.Value);
                return Results.Ok(export);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization("AdminOnly");

        group.MapPost("/{id}/disable", async (int id, HttpContext context, IAccountDeletionService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                await service.AdminToggleDisableAsync(id, requestingUserId.Value, true);
                return Results.Ok(new { message = "Account disabilitato con successo." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization("AdminOnly");

        group.MapPost("/{id}/enable", async (int id, HttpContext context, IAccountDeletionService service) =>
        {
            var requestingUserId = GetUserIdFromContext(context);
            if (requestingUserId == null) return Results.Unauthorized();

            try
            {
                await service.AdminToggleDisableAsync(id, requestingUserId.Value, false);
                return Results.Ok(new { message = "Account riabilitato con successo." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization("AdminOnly");

        var staffGroup = endpoints.MapGroup("/staff")
            .RequireAuthorization("CinemaStaffOrPowerUserOrAdmin");

        staffGroup.MapGet("/me/cinemas", async (HttpContext context, ICinemaAccessService accessService) =>
        {
            var userId = GetUserIdFromContext(context);
            if (userId == null) return Results.Unauthorized();

            var roleStr = context.User.FindFirst("role")?.Value
                ?? context.User.FindFirst(ClaimTypes.Role)?.Value;
            if (!Enum.TryParse<UserRole>(roleStr, out var role))
                return Results.Forbid();

            var cinemas = await accessService.GetOperationalCinemasAsync(userId.Value, role);
            return Results.Ok(new StaffOperationalCinemasResponseDTO
            {
                Ruolo = role.ToString(),
                Cinemas = cinemas.ToList()
            });
        });
    }

    private static int? GetUserIdFromContext(HttpContext context)
    {
        var userIdClaim = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
        {
            return null;
        }

        return userId;
    }
}
