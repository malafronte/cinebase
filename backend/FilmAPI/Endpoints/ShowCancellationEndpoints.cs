using System.Security.Claims;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class ShowCancellationEndpoints
{
    public static void MapShowCancellationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/shows").RequireAuthorization();

        group.MapGet("/{id}/cancellation-preview", async (int id, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            try
            {
                var (actorUserId, actorRole) = GetActor(user);
                var preview = await service.PreviewCancellationAsync(id, actorUserId, actorRole);
                return Results.Ok(preview);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 404);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 409);
            }
        }).RequireAuthorization("GlobalBackoffice");

        group.MapPost("/{id}/cancel", async (int id, ShowCancellationRequestDTO request, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            try
            {
                var (actorUserId, actorRole) = GetActor(user);
                var result = await service.CancelShowAsync(id, request, actorUserId, actorRole);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 404);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 409);
            }
            catch (ArgumentException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 400);
            }
        }).RequireAuthorization("GlobalBackoffice");

        var cancellationGroup = endpoints.MapGroup("/show-cancellations").RequireAuthorization();

        cancellationGroup.MapGet("/{id}", async (int id, IShowCancellationService service) =>
        {
            var detail = await service.GetCancellationAsync(id);
            if (detail is null)
                return Results.Json(new { error = "Cancellazione non trovata." }, statusCode: 404);
            return Results.Ok(detail);
        }).RequireAuthorization("GlobalBackoffice");

        cancellationGroup.MapPost("/{id}/refunds/process", async (int id, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            try
            {
                var (actorUserId, actorRole) = GetActor(user);
                var result = await service.ProcessRefundsAsync(id, actorUserId, actorRole);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 404);
            }
        }).RequireAuthorization("GlobalBackoffice");

        cancellationGroup.MapPost("/{id}/refunds/retry", async (int id, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            try
            {
                var (actorUserId, actorRole) = GetActor(user);
                var result = await service.RetryFailedRefundsAsync(id, actorUserId, actorRole);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 404);
            }
        }).RequireAuthorization("GlobalBackoffice");

        cancellationGroup.MapPost("/{id}/emails/retry", async (int id, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            try
            {
                var (actorUserId, actorRole) = GetActor(user);
                var result = await service.RetryFailedEmailsAsync(id, actorUserId, actorRole);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 404);
            }
        }).RequireAuthorization("GlobalBackoffice");

        cancellationGroup.MapGet("/manual-reviews", async (int? showCancellationId, string? reasonCode, string? status, string? search, int? page, int? pageSize, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            var (actorUserId, actorRole) = GetActor(user);
            var result = await service.GetManualReviewsAsync(showCancellationId, reasonCode, status, search, page ?? 1, pageSize ?? 20, actorUserId, actorRole);
            return Results.Ok(result);
        }).RequireAuthorization("GlobalBackoffice");

        cancellationGroup.MapPost("/manual-reviews/{id}/resolve", async (int id, ResolveManualRefundReviewDTO request, IShowCancellationService service, ClaimsPrincipal user) =>
        {
            try
            {
                var (actorUserId, actorRole) = GetActor(user);
                var result = await service.ResolveManualReviewAsync(id, request, actorUserId, actorRole);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 404);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 409);
            }
            catch (ArgumentException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 400);
            }
        }).RequireAuthorization("GlobalBackoffice");
    }

    private static (int actorUserId, UserRole actorRole) GetActor(ClaimsPrincipal user)
    {
        var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value;
        var roleClaim = user.FindFirst(ClaimTypes.Role)?.Value
            ?? user.FindFirst("role")?.Value;

        if (!int.TryParse(userIdClaim, out var userId))
            throw new UnauthorizedAccessException("Utente non identificato nel token.");

        var role = roleClaim switch
        {
            "Admin" => UserRole.Admin,
            "PowerUser" => UserRole.PowerUser,
            "CinemaStaff" => UserRole.CinemaStaff,
            _ => UserRole.User
        };

        return (userId, role);
    }
}
